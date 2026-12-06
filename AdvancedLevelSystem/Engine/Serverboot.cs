using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AdvancedLevelSystem.Language;
using BepInEx;
using BepInEx.Logging;

namespace AdvancedLevelSystem.Engine;

public static class Serverboot
{
    // CONSTANTS
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly Stack<Dictionary<string, string?>> SavedEnvStack = new();
    private static readonly object EnvSync = new();

    private static readonly string DefaultServerBepInExConfig = string.Concat(
        "[Caching]\nEnableAssemblyCache = true\n\n",
        "[Detours]\nDetourProviderType = Default\n\n",
        "[Harmony.Logger]\nLogChannels = Warn, Error\n\n",
        "[IL2CPP]\nUpdateInteropAssemblies = true\n",
        "UnityBaseLibrariesSource = https:", "/", "/unity.bepinex.dev/libraries/{VERSION}.zip\n",
        "ScanMethodRefs = true\nDumpDummyAssemblies = false\nIL2CPPInteropAssembliesPath = {BepInEx}\n",
        "PreloadIL2CPPInteropAssemblies = true\nGlobalMetadataPath = {GameDataPath}/il2cpp_data/Metadata/global-metadata.dat\n",
        "UpdateUnhollowedAssemblies = true\nIl2CppDumperType = Cpp2IL\n\n",
        "[Logging]\nUnityLogListening = true\n\n[Logging.Console]\nEnabled = false\n\n",
        "[Logging.Disk]\nAppendLog = false\nEnabled = true\nLogLevels = Fatal, Error, Warning, Message, Info\n",
        "InstantFlushing = true\nConcurrentFileLimit = 5\nWriteUnityLog = false\n");

    // PROCESS_CHECKS
    public static bool IsServerProcess()
    {
        string proc = Paths.ProcessName ?? string.Empty;
        if (proc.Contains("Server", StringComparison.OrdinalIgnoreCase))
            return true;

        string rootName = Path.GetFileName(Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return rootName.Equals("VRising_Server", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsServerExecutable(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            return false;

        string clean = executablePath.Trim().Trim('"');
        int sep = clean.LastIndexOfAny(new[] { '\\', '/' });
        string fileName = sep >= 0 ? clean[(sep + 1)..] : clean;
        return fileName.Equals("VRisingServer.exe", StringComparison.OrdinalIgnoreCase);
    }

    // DATA_PATH
    public static string ResolveSharedDataDirectory()
    {
        string gameRoot = Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string folder = Path.GetFileName(gameRoot);

        if (folder.Equals("VRising_Server", StringComparison.OrdinalIgnoreCase))
        {
            var parent = Directory.GetParent(gameRoot);
            if (parent != null)
            {
                string clientBepInEx = Path.Combine(parent.FullName, "BepInEx");
                if (Directory.Exists(clientBepInEx))
                {
                    string shared = Path.Combine(clientBepInEx, "AdvancedLevelData");
                    Directory.CreateDirectory(shared);
                    return shared;
                }
            }
        }

        string local = Path.Combine(Paths.BepInExRootPath, "AdvancedLevelData");
        Directory.CreateDirectory(local);
        return local;
    }

    // PROVISIONING
    public static void SyncLocalServer(ManualLogSource log, bool pluginsOnly)
    {
        try
        {
            string clientRoot = Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string serverDir = Path.Combine(clientRoot, "VRising_Server");
            if (!Directory.Exists(serverDir))
                return;

            string clientBepInEx = Paths.BepInExRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string serverBepInEx = Path.Combine(clientRoot, "BepInEx_Server");
            Directory.CreateDirectory(serverBepInEx);

            if (pluginsOnly)
            {
                string srcPlugins = Path.Combine(clientBepInEx, "plugins");
                if (Directory.Exists(srcPlugins))
                    CopyDirectoryIfNewer(srcPlugins, Path.Combine(serverBepInEx, "plugins"));
                return;
            }

            string winHttp = Path.Combine(clientRoot, "winhttp.dll");
            if (File.Exists(winHttp))
                CopyFileIfNewer(winHttp, Path.Combine(serverDir, "winhttp.dll"));

            string doorstopVer = Path.Combine(clientRoot, ".doorstop_version");
            if (File.Exists(doorstopVer))
                CopyFileIfNewer(doorstopVer, Path.Combine(serverDir, ".doorstop_version"));

            string[] syncDirs = { "core", "unity-libs", "plugins" };
            for (int i = 0; i < syncDirs.Length; i++)
            {
                string src = Path.Combine(clientBepInEx, syncDirs[i]);
                if (Directory.Exists(src))
                    CopyDirectoryIfNewer(src, Path.Combine(serverBepInEx, syncDirs[i]));
            }

            string cfgPath = Path.Combine(serverBepInEx, "config", "BepInEx.cfg");
            if (!File.Exists(cfgPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath)!);
                File.WriteAllText(cfgPath, DefaultServerBepInExConfig, Utf8NoBom);
            }

            string doorstopIniPath = Path.Combine(serverDir, "doorstop_config.ini");
            if (!File.Exists(doorstopIniPath))
            {
                string targetAsm = Path.Combine(serverBepInEx, "core", "BepInEx.Unity.IL2CPP.dll");
                string coreClr = Path.Combine(clientRoot, "dotnet", "coreclr.dll");
                string corlib = Path.Combine(clientRoot, "dotnet");
                File.WriteAllText(doorstopIniPath, BuildDoorstopIni(targetAsm, coreClr, corlib), Utf8NoBom);
            }
        }
        catch (Exception ex)
        {
            log.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, "SyncLocalServer", ex.Message));
        }
    }

    // DOORSTOP_ENV_SCRUB
    public static void PushCleanDoorstopEnvironment()
    {
        lock (EnvSync)
        {
            var captured = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                string? key = entry.Key?.ToString();
                if (string.IsNullOrEmpty(key))
                    continue;

                if (key.StartsWith("DOORSTOP_", StringComparison.OrdinalIgnoreCase))
                {
                    captured[key] = entry.Value?.ToString();
                    Environment.SetEnvironmentVariable(key, null);
                }
            }

            SavedEnvStack.Push(captured);
        }
    }

    public static void PopCleanDoorstopEnvironment()
    {
        lock (EnvSync)
        {
            if (SavedEnvStack.Count == 0)
                return;

            var captured = SavedEnvStack.Pop();
            foreach (var kvp in captured)
                Environment.SetEnvironmentVariable(kvp.Key, kvp.Value);
        }
    }

    // HELPERS
    private static string BuildDoorstopIni(string targetAssembly, string coreClrPath, string corlibDir)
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

    private static void CopyDirectoryIfNewer(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (string stale in Directory.GetFiles(targetDir, "*.prev_session"))
        {
            try { File.Delete(stale); }
            catch { }
        }

        foreach (string file in Directory.GetFiles(sourceDir))
        {
            if (file.EndsWith(".prev_session", StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(file); }
                catch { }
                continue;
            }

            CopyFileIfNewer(file, Path.Combine(targetDir, Path.GetFileName(file)));
        }

        foreach (string sub in Directory.GetDirectories(sourceDir))
            CopyDirectoryIfNewer(sub, Path.Combine(targetDir, Path.GetFileName(sub)));
    }

    private static void CopyFileIfNewer(string src, string dst)
    {
        var s = new FileInfo(src);
        if (!s.Exists)
            return;

        var d = new FileInfo(dst);
        if (d.Exists && d.Length == s.Length && Math.Abs((d.LastWriteTimeUtc - s.LastWriteTimeUtc).TotalSeconds) < 2.0)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        File.Copy(src, dst, true);
    }
}
