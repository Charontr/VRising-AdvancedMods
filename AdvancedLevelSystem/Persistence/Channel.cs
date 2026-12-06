using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AdvancedLevelSystem.Persistence;

public readonly record struct FloatingPacket(
    ulong PlatformId,
    float PosX,
    float PosY,
    float PosZ,
    bool HasWorldPosition,
    float ColorR,
    float ColorG,
    float ColorB,
    string Text,
    bool StrictWorldAnchor = false);

public sealed class Channel : IDisposable
{
    // SINGLETON
    public static Channel? Instance { get; private set; }

    // RING_LAYOUT
    private const int HeaderSize = 16;
    private const int SlotSize = 256;
    private const int SlotCount = 256;
    private const int TotalSize = HeaderSize + SlotSize * SlotCount;
    private const uint MagicHeader = 0x414C5332;
    private const int MaxTextBytes = 200;

    // STATE
    private readonly object _ioLock = new();
    private readonly ConcurrentQueue<FloatingPacket> _outbox = new();
    private readonly ConcurrentQueue<FloatingPacket> _clientInbox = new();
    private readonly byte[] _slotBuffer = new byte[SlotSize];
    private readonly byte[] _headerBuffer = new byte[HeaderSize];
    private readonly bool _isWriter;
    private SafeFileHandle? _handle;
    private Timer? _readerTimer;
    private long _writerSequence;
    private long _lastReadSequence;
    private int _drainQueued;
    private int _readerBusy;
    private volatile bool _disposed;

    // LIFECYCLE
    public Channel(string dataDirectory, bool isWriter)
    {
        _isWriter = isWriter;
        Directory.CreateDirectory(dataDirectory);
        string ringPath = Path.Combine(dataDirectory, "floating.ring");

        try
        {
            _handle = File.OpenHandle(ringPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite, FileOptions.None);
            if (RandomAccess.GetLength(_handle) < TotalSize)
            {
                RandomAccess.Write(_handle, new byte[1], TotalSize - 1);
                if (isWriter)
                    WriteHeader(0L);
            }

            long currentSeq = ReadSequenceUnsafe();
            if (currentSeq < 0)
            {
                currentSeq = 0;
                if (isWriter)
                    WriteHeader(0L);
            }

            _writerSequence = currentSeq;
            _lastReadSequence = currentSeq;
        }
        catch
        {
            _handle = null;
        }

        Instance = this;

        if (!_isWriter && _handle is { IsInvalid: false })
            _readerTimer = new Timer(PollRingOnBackground, null, 40, Timeout.Infinite);
    }

    // NON_BLOCKING_SERVER_PUBLISH
    public void Publish(
        ulong platformId,
        float posX,
        float posY,
        float posZ,
        bool hasWorldPos,
        (float R, float G, float B) color,
        string text,
        bool strictWorldAnchor = false)
    {
        if (_disposed || _handle == null || _handle.IsInvalid || string.IsNullOrWhiteSpace(text))
            return;

        if (_outbox.Count >= SlotCount)
            _outbox.TryDequeue(out _);

        _outbox.Enqueue(new FloatingPacket(platformId, posX, posY, posZ, hasWorldPos, color.R, color.G, color.B, text, strictWorldAnchor));

        if (Interlocked.CompareExchange(ref _drainQueued, 1, 0) == 0)
        {
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                try
                {
                    DrainOutboxToRing();
                }
                finally
                {
                    Interlocked.Exchange(ref _drainQueued, 0);
                    if (!_outbox.IsEmpty && !_disposed && Interlocked.CompareExchange(ref _drainQueued, 1, 0) == 0)
                        DrainOutboxToRingInline();
                }
            }, null);
        }
    }

    private void DrainOutboxToRingInline()
    {
        try
        {
            DrainOutboxToRing();
        }
        finally
        {
            Interlocked.Exchange(ref _drainQueued, 0);
        }
    }

    private void DrainOutboxToRing()
    {
        if (_disposed || _handle == null || _handle.IsInvalid)
            return;

        lock (_ioLock)
        {
            if (_disposed || _handle == null || _handle.IsInvalid)
                return;

            bool wroteAny = false;
            try
            {
                while (_outbox.TryDequeue(out var pkt))
                {
                    long nextSeq = ++_writerSequence;
                    if (nextSeq <= 0)
                    {
                        _writerSequence = 1;
                        nextSeq = 1;
                    }

                    int slotIndex = (int)((nextSeq - 1) % SlotCount);
                    Array.Clear(_slotBuffer, 0, SlotSize);

                    BinaryPrimitives.WriteInt64LittleEndian(_slotBuffer.AsSpan(0, 8), nextSeq);
                    BinaryPrimitives.WriteUInt64LittleEndian(_slotBuffer.AsSpan(8, 8), pkt.PlatformId);
                    BinaryPrimitives.WriteInt32LittleEndian(_slotBuffer.AsSpan(16, 4), BitConverter.SingleToInt32Bits(pkt.PosX));
                    BinaryPrimitives.WriteInt32LittleEndian(_slotBuffer.AsSpan(20, 4), BitConverter.SingleToInt32Bits(pkt.PosY));
                    BinaryPrimitives.WriteInt32LittleEndian(_slotBuffer.AsSpan(24, 4), BitConverter.SingleToInt32Bits(pkt.PosZ));
                    _slotBuffer[28] = pkt.HasWorldPosition ? (byte)1 : (byte)0;
                    _slotBuffer[29] = pkt.StrictWorldAnchor ? (byte)1 : (byte)0;

                    BinaryPrimitives.WriteInt32LittleEndian(_slotBuffer.AsSpan(32, 4), BitConverter.SingleToInt32Bits(pkt.ColorR));
                    BinaryPrimitives.WriteInt32LittleEndian(_slotBuffer.AsSpan(36, 4), BitConverter.SingleToInt32Bits(pkt.ColorG));
                    BinaryPrimitives.WriteInt32LittleEndian(_slotBuffer.AsSpan(40, 4), BitConverter.SingleToInt32Bits(pkt.ColorB));

                    int copyLen = EncodeUtf8Truncated(pkt.Text, _slotBuffer.AsSpan(45, MaxTextBytes));
                    _slotBuffer[44] = (byte)copyLen;

                    long offset = HeaderSize + (long)slotIndex * SlotSize;
                    RandomAccess.Write(_handle, _slotBuffer, offset);
                    wroteAny = true;
                }

                if (wroteAny)
                    WriteHeader(_writerSequence);
            }
            catch
            {
            }
        }
    }

    private static int EncodeUtf8Truncated(string text, Span<byte> destination)
    {
        if (string.IsNullOrEmpty(text) || destination.IsEmpty)
            return 0;

        if (Encoding.UTF8.GetByteCount(text) <= destination.Length)
            return Encoding.UTF8.GetBytes(text.AsSpan(), destination);

        int charCount = 0;
        int usedBytes = 0;
        while (charCount < text.Length)
        {
            int step = char.IsHighSurrogate(text[charCount]) && charCount + 1 < text.Length && char.IsLowSurrogate(text[charCount + 1]) ? 2 : 1;
            int bytesNeeded = Encoding.UTF8.GetByteCount(text.AsSpan(charCount, step));
            if (usedBytes + bytesNeeded > destination.Length)
                break;

            usedBytes += bytesNeeded;
            charCount += step;
        }

        return charCount > 0 ? Encoding.UTF8.GetBytes(text.AsSpan(0, charCount), destination) : 0;
    }

    // BACKGROUND_CLIENT_RING_READER
    private void PollRingOnBackground(object? _)
    {
        if (_disposed)
            return;

        if (Interlocked.CompareExchange(ref _readerBusy, 1, 0) == 0)
        {
            try
            {
                ReadRingIntoClientQueue();
            }
            finally
            {
                Interlocked.Exchange(ref _readerBusy, 0);
            }
        }

        if (!_disposed)
        {
            try
            {
                _readerTimer?.Change(38, Timeout.Infinite);
            }
            catch
            {
            }
        }
    }

    private void ReadRingIntoClientQueue()
    {
        if (_disposed || _handle == null || _handle.IsInvalid)
            return;

        lock (_ioLock)
        {
            try
            {
                long writerSeq = ReadSequenceUnsafe();
                if (writerSeq <= 0)
                    return;

                if (writerSeq < _lastReadSequence)
                    _lastReadSequence = writerSeq;

                if (writerSeq == _lastReadSequence)
                    return;

                long startSeq = Math.Max(_lastReadSequence + 1, writerSeq - SlotCount + 1);
                for (long seq = startSeq; seq <= writerSeq; seq++)
                {
                    int slotIndex = (int)((seq - 1) % SlotCount);
                    long offset = HeaderSize + (long)slotIndex * SlotSize;
                    if (RandomAccess.Read(_handle, _slotBuffer, offset) < SlotSize)
                        break;

                    if (BinaryPrimitives.ReadInt64LittleEndian(_slotBuffer.AsSpan(0, 8)) != seq)
                        continue;

                    int textLen = _slotBuffer[44];
                    if (textLen <= 0 || textLen > MaxTextBytes)
                        continue;

                    ulong pid = BinaryPrimitives.ReadUInt64LittleEndian(_slotBuffer.AsSpan(8, 8));
                    float px = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_slotBuffer.AsSpan(16, 4)));
                    float py = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_slotBuffer.AsSpan(20, 4)));
                    float pz = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_slotBuffer.AsSpan(24, 4)));
                    bool hasPos = _slotBuffer[28] != 0;
                    bool strictWorld = _slotBuffer[29] != 0;

                    float cr = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_slotBuffer.AsSpan(32, 4)));
                    float cg = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_slotBuffer.AsSpan(36, 4)));
                    float cb = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(_slotBuffer.AsSpan(40, 4)));

                    string str = Encoding.UTF8.GetString(_slotBuffer, 45, textLen);
                    while (_clientInbox.Count >= 192)
                        _clientInbox.TryDequeue(out _);

                    _clientInbox.Enqueue(new FloatingPacket(pid, px, py, pz, hasPos, cr, cg, cb, str, strictWorld));
                }

                _lastReadSequence = writerSeq;
            }
            catch
            {
            }
        }
    }

    // LOCK_FREE_MAIN_THREAD_CONSUME
    public void ConsumeNew(List<FloatingPacket> output)
    {
        if (_disposed)
            return;

        int cap = 32;
        while (cap-- > 0 && _clientInbox.TryDequeue(out var pkt))
            output.Add(pkt);
    }

    private long ReadSequenceUnsafe()
    {
        if (_handle == null || _handle.IsInvalid)
            return 0;

        int n = RandomAccess.Read(_handle, _headerBuffer, 0);
        if (n < HeaderSize)
            return 0;

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(_headerBuffer.AsSpan(0, 4));
        return magic == MagicHeader ? BinaryPrimitives.ReadInt64LittleEndian(_headerBuffer.AsSpan(8, 8)) : -1;
    }

    private void WriteHeader(long sequence)
    {
        if (_handle == null || _handle.IsInvalid)
            return;

        BinaryPrimitives.WriteUInt32LittleEndian(_headerBuffer.AsSpan(0, 4), MagicHeader);
        BinaryPrimitives.WriteUInt32LittleEndian(_headerBuffer.AsSpan(4, 4), 1u);
        BinaryPrimitives.WriteInt64LittleEndian(_headerBuffer.AsSpan(8, 8), sequence);
        RandomAccess.Write(_handle, _headerBuffer, 0);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        if (_isWriter)
            DrainOutboxToRing();

        _disposed = true;
        try
        {
            _readerTimer?.Dispose();
            _readerTimer = null;
        }
        catch
        {
        }

        lock (_ioLock)
        {
            _handle?.Dispose();
            _handle = null;
        }
    }
}
