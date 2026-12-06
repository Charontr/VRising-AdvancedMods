using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using AdvancedAssist.Configuration;
using AdvancedAssist.Localization;
using BepInEx;
using BepInEx.Logging;

namespace AdvancedAssist.Storage;

public sealed class Recorder : IDisposable
{
    // SINGLETON
    public static Recorder Instance { get; private set; } = null!;

    // SERIALIZATION
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions LineJsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // STATE
    private readonly ManualLogSource _log;
    private readonly Channel<string> _channel;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _writerTask;
    private readonly StreamWriter _streamWriter;
    private long _sequence;
    private long _errorCount;
    private int _disposed;
    private DateTime _lastCatalogFlushUtc = DateTime.MinValue;

    public Catalog Catalog { get; } = new();
    public string SessionFilePath { get; }
    public string CatalogFilePath { get; }
    public long TotalRecorded => Interlocked.Read(ref _sequence);

    // INITIALIZATION
    public Recorder(ManualLogSource log, Settings settings)
    {
        _log = log;
        string sessionsDir = Path.Combine(settings.OutputDirectory, "Sessions");
        Directory.CreateDirectory(sessionsDir);

        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        SessionFilePath = Path.Combine(sessionsDir, $"session_{stamp}.jsonl");
        CatalogFilePath = Path.Combine(settings.OutputDirectory, "catalog.json");

        Catalog.LoadIfExists(CatalogFilePath);

        var fileStream = new FileStream(SessionFilePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite, 32768, FileOptions.Asynchronous);
        _streamWriter = new StreamWriter(fileStream, Utf8NoBom, 32768)
        {
            AutoFlush = false
        };

        _channel = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        Instance = this;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        _writerTask = Task.Run(BackgroundWriteLoopAsync);

        Emit(new TelemetryEvent
        {
            EventType = "SESSION_START",
            World = "Server",
            SuggestedBranch = "Sistem",
            Extra = new()
            {
                ["processName"] = Paths.ProcessName ?? "VRisingServer",
                ["sessionFile"] = SessionFilePath,
                ["catalogFile"] = CatalogFilePath,
                ["autoSaveMode"] = "ContinuousImmediateFlush",
                ["playerRelatedOnly"] = settings.PlayerRelatedOnly.Value,
                ["includeComponentDump"] = settings.IncludeComponentDump.Value
            }
        }, true);
    }

    // EVENT_RECORDING
    public void Emit(TelemetryEvent ev, bool bypassPause = false)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;

        if (!bypassPause && !Settings.Instance.Enabled.Value)
            return;

        DateTime utcNow = DateTime.UtcNow;
        DateTime localNow = utcNow.ToLocalTime();

        ev.Sequence = Interlocked.Increment(ref _sequence);
        ev.TimestampUtc = utcNow.ToString("O");
        ev.TimestampLocal = localNow.ToString("dd MMMM yyyy HH:mm:ss.fff", Messages.TurkishCulture);

        try
        {
            string line = JsonSerializer.Serialize(ev, LineJsonOptions);
            _channel.Writer.TryWrite(line);
        }
        catch (Exception ex)
        {
            RecordError("Serialize", ex);
        }
    }

    public void RecordError(string context, Exception ex)
    {
        long count = Interlocked.Increment(ref _errorCount);
        if (count <= 20 || count % 100 == 0)
            _log.LogWarning(string.Format(Messages.TurkishCulture, Messages.RecorderError, context, ex.Message));
    }

    // BACKGROUND_LOOP
    private async Task BackgroundWriteLoopAsync()
    {
        var reader = _channel.Reader;
        Task<bool>? pendingRead = null;

        try
        {
            while (!_cts.IsCancellationRequested)
            {
                pendingRead ??= reader.WaitToReadAsync(_cts.Token).AsTask();
                var finished = await Task.WhenAny(pendingRead, Task.Delay(1000, _cts.Token)).ConfigureAwait(false);

                if (finished == pendingRead)
                {
                    bool canRead = await pendingRead.ConfigureAwait(false);
                    pendingRead = null;
                    if (!canRead)
                        break;

                    while (reader.TryRead(out string? line))
                    {
                        await _streamWriter.WriteLineAsync(line).ConfigureAwait(false);
                    }

                    await _streamWriter.FlushAsync().ConfigureAwait(false);
                }

                int intervalSec = Math.Max(1, Settings.Instance.FlushIntervalSeconds.Value);
                if ((DateTime.UtcNow - _lastCatalogFlushUtc).TotalSeconds >= intervalSec)
                {
                    _lastCatalogFlushUtc = DateTime.UtcNow;
                    Catalog.SaveIfDirty(CatalogFilePath);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            RecordError("WriterLoop", ex);
        }
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        Dispose();
    }

    // SHUTDOWN
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        _channel.Writer.TryComplete();

        try
        {
            _cts.Cancel();
            _writerTask.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
        }

        try
        {
            while (_channel.Reader.TryRead(out string? remaining))
            {
                _streamWriter.WriteLine(remaining);
            }

            _streamWriter.Flush();
            _streamWriter.Dispose();
        }
        catch
        {
        }

        try
        {
            Catalog.SaveIfDirty(CatalogFilePath, true);
        }
        catch
        {
        }

        _cts.Dispose();
    }
}
