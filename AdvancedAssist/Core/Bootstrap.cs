using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AdvancedAssist.Localization;
using BepInEx;
using BepInEx.Logging;

namespace AdvancedAssist.Core;

public static class Bootstrap
{
    // CONSTANTS
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly Stack<Dictionary<string, string?>> EnvStack = new();
    private static readonly object EnvLock = new();

    private const string ServerBepInExConfig = @"[Caching]
EnableAssemblyCache = true

[Detours]
DetourProviderType = Default

[Harmony.Logger]
LogChannels = Warn, Error

[IL2CPP]
UpdateInteropAssemblies = true
UnityBaseLibrariesSource = https://unity.bepinex.dev/libraries/{VERSION}.zip
ScanMethodRefs = true
DumpDummyAssemblies = false
IL2CPPInteropAssembliesPath = {BepInEx}
PreloadIL2CPPInteropAssemblies = true
GlobalMetadataPath = {GameDataPath}/il2cpp_data/Metadata/global-metadata.dat
UpdateUnhollowedAssemblies = true
Il2CppDumperType = Cpp2IL

[Logging]
UnityLogListening = true

[Logging.Console]
Enabled = false

[Logging.Disk]
AppendLog = false
Enabled = true
LogLevels = Fatal, Error, Warning, Message, Info
InstantFlushing = true
ConcurrentFileLimit = 5
WriteUnityLog = false";

    // PROCESS_DETECTION
    public static bool IsServerProcess()
    {
        string proc = Paths.ProcessName ?? string.Empty;
        if (proc.Contains("Server", StringComparison.OrdinalIgnoreCase))
            return true;

        string rootName = Path.GetFileName(Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return rootName.Equals("VRising_Server", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsServerExecutable(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return false;

        string trimmed = filePath.Trim().Trim('"');
        int sep = trimmed.LastIndexOfAny(new[] { '\\', '/' });
        string fileName = sep >= 0 ? trimmed[(sep + 1)..] : trimmed;
        return fileName.Equals("VRisingServer.exe", StringComparison.OrdinalIgnoreCase);
    }

    // SHARED_OUTPUT_PATH
    public static string ResolveSharedDataDirectory()
    {
        string gameRoot = Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string folderName = Path.GetFileName(gameRoot);

        if (folderName.Equals("VRising_Server", StringComparison.OrdinalIgnoreCase))
        {
            var parent = Directory.GetParent(gameRoot);
            if (parent != null)
            {
                string clientBepInEx = Path.Combine(parent.FullName, "BepInEx");
                if (Directory.Exists(clientBepInEx))
                {
                    string shared = Path.Combine(clientBepInEx, "AdvancedAssistData");
                    Directory.CreateDirectory(shared);
                    return shared;
                }
            }
        }

        string local = Path.Combine(Paths.BepInExRootPath, "AdvancedAssistData");
        Directory.CreateDirectory(local);
        return local;
    }

    // LOCAL_SERVER_PROVISIONING
    public static void EnsureLocalServerReady(ManualLogSource log, bool quickPluginsSyncOnly = false)
    {
        try
        {
            string clientRoot = Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string serverExeDir = Path.Combine(clientRoot, "VRising_Server");
            if (!Directory.Exists(serverExeDir))
                return;

            string clientBepInEx = Paths.BepInExRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string serverBepInEx = Path.Combine(clientRoot, "BepInEx_Server");
            Directory.CreateDirectory(serverBepInEx);

            string winHttpSrc = Path.Combine(clientRoot, "winhttp.dll");
            if (File.Exists(winHttpSrc))
                CopyFileIfNewer(winHttpSrc, Path.Combine(serverExeDir, "winhttp.dll"));

            string doorstopVerSrc = Path.Combine(clientRoot, ".doorstop_version");
            if (File.Exists(doorstopVerSrc))
                CopyFileIfNewer(doorstopVerSrc, Path.Combine(serverExeDir, ".doorstop_version"));

            if (quickPluginsSyncOnly)
            {
                string pluginsSrc = Path.Combine(clientBepInEx, "plugins");
                if (Directory.Exists(pluginsSrc))
                    CopyDirectoryIfNewer(pluginsSrc, Path.Combine(serverBepInEx, "plugins"));
            }
            else
            {
                string[] foldersToSync = { "core", "unity-libs", "plugins" };
                for (int i = 0; i < foldersToSync.Length; i++)
                {
                    string srcDir = Path.Combine(clientBepInEx, foldersToSync[i]);
                    if (Directory.Exists(srcDir))
                        CopyDirectoryIfNewer(srcDir, Path.Combine(serverBepInEx, foldersToSync[i]));
                }
            }

            string serverConfigDir = Path.Combine(serverBepInEx, "config");
            Directory.CreateDirectory(serverConfigDir);
            File.WriteAllText(Path.Combine(serverConfigDir, "BepInEx.cfg"), ServerBepInExConfig, Utf8NoBom);

            string targetAssembly = Path.Combine(serverBepInEx, "core", "BepInEx.Unity.IL2CPP.dll");
            string coreClrExe = Path.Combine(clientRoot, "dotnet", "coreclr.dll");
            string corlibDir = Path.Combine(clientRoot, "dotnet");

            string doorstopIni = BuildDoorstopConfig(targetAssembly, coreClrExe, corlibDir);
            File.WriteAllText(Path.Combine(serverExeDir, "doorstop_config.ini"), doorstopIni, Utf8NoBom);

            WriteBootstrapStatus(ResolveSharedDataDirectory(), serverExeDir, serverBepInEx, targetAssembly);
        }
        catch (Exception ex)
        {
            log.LogWarning(string.Format(Messages.TurkishCulture, Messages.ClientBootstrapWarning, "EnsureLocalServerReady", ex.Message));
        }
    }

    private static string BuildDoorstopConfig(string targetAssembly, string coreClrPath, string corlibDir)
    {
        var sb = new StringBuilder(512);
        sb.AppendLine("[General]");
        sb.AppendLine("enabled = true");
        sb.AppendLine($"target_assembly = {targetAssembly}");
        sb.AppendLine("redirect_output_log = false");
        sb.AppendLine("boot_config_override =");
        sb.AppendLine("ignore_disable_switch = true");
        sb.AppendLine();
        sb.AppendLine("[UnityMono]");
        sb.AppendLine("dll_search_path_override =");
        sb.AppendLine("debug_enabled = false");
        sb.AppendLine("debug_start_server = true");
        sb.AppendLine("debug_address = 127.0.0.1:10000");
        sb.AppendLine("debug_suspend = false");
        sb.AppendLine();
        sb.AppendLine("[Il2Cpp]");
        sb.AppendLine($"coreclr_path = {coreClrPath}");
        sb.AppendLine($"corlib_dir = {corlibDir}");
        return sb.ToString();
    }

    private static void WriteBootstrapStatus(string dataDir, string serverExeDir, string serverBepInEx, string targetAssembly)
    {
        var status = new Dictionary<string, object>
        {
            ["preparedAtLocal"] = DateTime.Now.ToString("dd MMMM yyyy HH:mm:ss", Messages.TurkishCulture),
            ["clientProcess"] = Paths.ProcessName ?? "VRising",
            ["serverDirectory"] = serverExeDir,
            ["serverBepInExDirectory"] = serverBepInEx,
            ["targetAssemblyExists"] = File.Exists(targetAssembly),
            ["winHttpInstalled"] = File.Exists(Path.Combine(serverExeDir, "winhttp.dll"))
        };

        string json = JsonSerializer.Serialize(status, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        File.WriteAllText(Path.Combine(dataDir, "bootstrap_status.json"), json, Utf8NoBom);
    }

    // DOORSTOP_ENVIRONMENT_SCRUBBING
    public static void PushCleanDoorstopEnv()
    {
        lock (EnvLock)
        {
            var saved = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                if (entry.Key is not string key || !key.StartsWith("DOORSTOP_", StringComparison.OrdinalIgnoreCase))
                    continue;

                saved[key] = entry.Value as string;
                Environment.SetEnvironmentVariable(key, null);
            }

            EnvStack.Push(saved);
        }
    }

    public static void PopDoorstopEnv()
    {
        lock (EnvLock)
        {
            if (EnvStack.Count == 0)
                return;

            var saved = EnvStack.Pop();
            foreach (var kv in saved)
            {
                Environment.SetEnvironmentVariable(kv.Key, kv.Value);
            }
        }
    }

    // FILE_SYNC
    private static void CopyDirectoryIfNewer(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);

        foreach (string file in Directory.GetFiles(sourceDir))
        {
            string destFile = Path.Combine(destDir, Path.GetFileName(file));
            CopyFileIfNewer(file, destFile);
        }

        foreach (string subDir in Directory.GetDirectories(sourceDir))
        {
            string name = Path.GetFileName(subDir);
            if (name.Equals("AdvancedAssistData", StringComparison.OrdinalIgnoreCase))
                continue;

            CopyDirectoryIfNewer(subDir, Path.Combine(destDir, name));
        }
    }

    private static void CopyFileIfNewer(string sourceFile, string destFile)
    {
        if (File.Exists(destFile))
        {
            var srcInfo = new FileInfo(sourceFile);
            var dstInfo = new FileInfo(destFile);
            if (srcInfo.Length == dstInfo.Length && srcInfo.LastWriteTimeUtc <= dstInfo.LastWriteTimeUtc)
                return;
        }

        File.Copy(sourceFile, destFile, true);
    }
}
