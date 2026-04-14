using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace AirCade.SceneIntelligence
{
    // Minimal runtime logger: captures all logs, strips stack trace, and writes to timestamped log files.
    public static class RuntimeMinimalLogger
    {
        private static bool _active;
        private static float _startTime;
        private static readonly List<Entry> _entries = new List<Entry>(2048);
        // Spam control per normalized signature
        private static readonly Dictionary<string, int> _sigCounts = new Dictionary<string, int>();
        private static readonly Dictionary<string, float> _sigLastSaved = new Dictionary<string, float>();
        private const int SigKeepAllUntil = 100;         // keep first N occurrences unthrottled
        private const int SigSampleEvery = 10;           // then keep every Nth occurrence
        private const float SigMinInterval = 0.25f;      // and at least this many seconds between saved entries
        private const string LogPrefix = "RUNTIME_LOG_MINIMAL";
        private const string LogExtension = ".txt";

        private static string _currentLogPath;
        private static System.DateTime _sessionStartUtc;
        private static string _sessionParrelSyncDescriptor;

        private struct Entry { public float t; public string msg; public LogType type; public string src; }

        public readonly struct RuntimeLogFileInfo
        {
            public RuntimeLogFileInfo(string filePath, System.DateTime createdUtc, System.DateTime modifiedUtc, long sizeBytes, bool isCurrentSession)
            {
                FilePath = filePath;
                FileName = Path.GetFileName(filePath);
                CreatedUtc = createdUtc;
                LastModifiedUtc = modifiedUtc;
                SizeBytes = sizeBytes;
                IsCurrentSession = isCurrentSession;
            }

            public string FilePath { get; }
            public string FileName { get; }
            public System.DateTime CreatedUtc { get; }
            public System.DateTime LastModifiedUtc { get; }
            public long SizeBytes { get; }
            public bool IsCurrentSession { get; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (PlayerPrefs.GetInt("MagicAIWingman_RuntimeAutoStart_Min", 0) == 1)
            {
                Start();
            }
        }

        public static void Start()
        {
            if (_active) return;
            _active = true;
            _startTime = Time.time;
            _sessionStartUtc = System.DateTime.UtcNow;
            _entries.Clear();
            _sigCounts.Clear();
            _sigLastSaved.Clear();
            EnsureDirectoryExists();
            _currentLogPath = GenerateLogFilePath(_sessionStartUtc);
#if UNITY_EDITOR
            _sessionParrelSyncDescriptor = DetectParrelSyncDescriptor();
#else
            _sessionParrelSyncDescriptor = null;
#endif
            Application.logMessageReceived += OnLog;
            Debug.Log("[Wingman] Minimal runtime logging started");
        }

        public static bool IsActive()
        {
            return _active;
        }

        public static void StopAndExport()
        {
            if (!_active)
            {
                Export();
                return;
            }
            _active = false;
            Application.logMessageReceived -= OnLog;
            Debug.Log("[Wingman] Minimal runtime logging stopped");
            Export();
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (!_active) return;
            string src = ExtractSourceScript(condition);

            // Spam control: throttle by normalized signature
            string sig = NormalizeSignature(condition);
            int count = 0; _sigCounts.TryGetValue(sig, out count); count++; _sigCounts[sig] = count;
            bool allow = true;
            if (count > SigKeepAllUntil)
            {
                allow = (count % SigSampleEvery == 0);
                float last;
                if (_sigLastSaved.TryGetValue(sig, out last))
                {
                    if (Time.time - last < SigMinInterval) allow = false;
                }
            }
            if (!allow) return;

            _entries.Add(new Entry
            {
                t = Time.time - _startTime,
                msg = condition,
                type = type,
                src = src
            });
            _sigLastSaved[sig] = Time.time;
            if (_entries.Count > 20000)
            {
                // Prevent runaway memory usage
                _entries.RemoveRange(0, _entries.Count - 20000);
            }
        }

        private static string ExtractSourceScript(string message)
        {
            // Heuristic: messages commonly include "ClassName:" prefix or brackets. Keep it simple.
            int colon = message.IndexOf(':');
            if (colon > 0 && colon < 64)
            {
                var head = message.Substring(0, colon).Trim();
                if (head.Length > 0 && head.IndexOf(' ') < 0) return head;
            }
            return "<unknown>";
        }

        private static void Export()
        {
            try
            {
                EnsureDirectoryExists();
                if (string.IsNullOrEmpty(_currentLogPath))
                {
                    _currentLogPath = GenerateLogFilePath(System.DateTime.UtcNow);
                }
                if (string.IsNullOrEmpty(_sessionParrelSyncDescriptor))
                {
#if UNITY_EDITOR
                    _sessionParrelSyncDescriptor = DetectParrelSyncDescriptor();
#endif
                }
                string file = _currentLogPath;

                var sb = new StringBuilder(1024);
                sb.AppendLine("MAGIC AI WINGMAN — MINIMAL RUNTIME LOG");
                sb.AppendLine(new string('=', 60));
                sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"Unity: {Application.unityVersion}");
                if (!string.IsNullOrEmpty(_sessionParrelSyncDescriptor))
                {
                    sb.AppendLine(_sessionParrelSyncDescriptor);
                }
                sb.AppendLine();

                foreach (var e in _entries)
                {
                    string level = e.type == LogType.Error || e.type == LogType.Exception ? "ERROR" : (e.type == LogType.Warning ? "WARN" : "INFO");
                    sb.AppendLine($"[{e.t:F2}s] {level} {e.src} - {e.msg}");
                }

                File.WriteAllText(file, sb.ToString());
                Debug.Log($"[Wingman] Minimal runtime log exported: {file}");
                _currentLogPath = null;
                _sessionParrelSyncDescriptor = null;
#if UNITY_EDITOR
                RefreshAssetDatabaseIfNeeded(file);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Wingman] Failed to export minimal runtime log: {ex.Message}");
            }
        }

        private static string NormalizeSignature(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            // Strip numbers and timestamps to stabilize repetitive messages
            string r = System.Text.RegularExpressions.Regex.Replace(s, @"\d+\.\d+", "#.#"); // floats
            r = System.Text.RegularExpressions.Regex.Replace(r, @"\b\d+\b", "#"); // ints
            if (r.Length > 120) r = r.Substring(0, 120);
            return r;
        }

        public static IReadOnlyList<RuntimeLogFileInfo> GetExistingLogs()
        {
            try
            {
                string dir = GetLogDirectory();
                if (!Directory.Exists(dir)) return Array.Empty<RuntimeLogFileInfo>();

                var files = Directory.GetFiles(dir, $"{LogPrefix}*{LogExtension}", SearchOption.TopDirectoryOnly);
                if (files.Length == 0) return Array.Empty<RuntimeLogFileInfo>();

                var infos = new List<RuntimeLogFileInfo>(files.Length);
                string currentFull = string.IsNullOrEmpty(_currentLogPath) ? null : Path.GetFullPath(_currentLogPath);
                foreach (var file in files)
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        bool isCurrent = currentFull != null && string.Equals(Path.GetFullPath(file), currentFull, StringComparison.OrdinalIgnoreCase);
                        infos.Add(new RuntimeLogFileInfo(file, fi.CreationTimeUtc, fi.LastWriteTimeUtc, fi.Exists ? fi.Length : 0L, isCurrent));
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[Wingman] Unable to inspect runtime log '{file}': {ex.Message}");
                    }
                }

                infos.Sort((a, b) => b.CreatedUtc.CompareTo(a.CreatedUtc));
                return infos;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Wingman] Failed to enumerate runtime logs: {ex.Message}");
                return Array.Empty<RuntimeLogFileInfo>();
            }
        }

        public static bool DeleteLog(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return false;
            return DeleteLogs(new[] { filePath });
        }

        public static bool DeleteLogs(IEnumerable<string> filePaths)
        {
            if (filePaths == null) return false;

            try
            {
                string dir = GetLogDirectory();
                string fullDir = Path.GetFullPath(dir);
                bool deletedAny = false;
#if UNITY_EDITOR
                string lastDeletedPath = null;
                int deletedCount = 0;
#endif

                foreach (var filePath in filePaths)
                {
                    if (string.IsNullOrEmpty(filePath)) continue;

                    string fullPath;
                    try
                    {
                        fullPath = Path.GetFullPath(filePath);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[Wingman] Unable to resolve runtime log path '{filePath}': {ex.Message}");
                        continue;
                    }

                    if (!fullPath.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogWarning($"[Wingman] Refusing to delete log outside runtime analysis folder: {filePath}");
                        continue;
                    }

                    bool deletedThis = false;
                    if (File.Exists(fullPath))
                    {
                        File.Delete(fullPath);
                        deletedThis = true;
                    }

                    string metaPath = fullPath + ".meta";
                    if (File.Exists(metaPath))
                    {
                        File.Delete(metaPath);
                        deletedThis = true;
                    }

                    if (deletedThis)
                    {
                        deletedAny = true;
#if UNITY_EDITOR
                        lastDeletedPath = fullPath;
                        deletedCount++;
#endif
                    }
                }

#if UNITY_EDITOR
                if (deletedAny)
                {
                    if (deletedCount == 1 && !string.IsNullOrEmpty(lastDeletedPath))
                    {
                        RefreshAssetDatabaseIfNeeded(lastDeletedPath);
                    }
                    else
                    {
                        AssetDatabase.Refresh();
                    }
                }
#endif

                return deletedAny;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Wingman] Failed to delete minimal runtime logs: {ex.Message}");
                return false;
            }
        }

        private static string GenerateLogFilePath(System.DateTime timestampUtc)
        {
            string dir = GetLogDirectory();
            string baseName = $"{LogPrefix}_{timestampUtc:yyyyMMdd_HHmmss}";
            int index = 0;
            while (true)
            {
                string suffix = index == 0 ? string.Empty : $"_{index:D2}";
                string file = Path.Combine(dir, baseName + suffix + LogExtension);
                if (!File.Exists(file))
                {
                    return file;
                }
                index++;
            }
        }

        private static string GetLogDirectory()
        {
            return Path.Combine(Application.dataPath, "Magic AI Wingman", "Runtime Analysis");
        }

        private static void EnsureDirectoryExists()
        {
            string dir = GetLogDirectory();
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        public static string GetLogDirectoryPath()
        {
            EnsureDirectoryExists();
            return GetLogDirectory();
        }

#if UNITY_EDITOR
        private static string DetectParrelSyncDescriptor()
        {
            try
            {
                var clonesManagerType = FindParrelSyncType();
                if (clonesManagerType == null) return null;

                var isCloneMethod = clonesManagerType.GetMethod("IsClone", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (isCloneMethod == null) return null;

                bool isClone = false;
                object isCloneResult = isCloneMethod.Invoke(null, null);
                if (isCloneResult is bool flag) isClone = flag;

                var getArgumentMethod = clonesManagerType.GetMethod("GetArgument", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                string argument = getArgumentMethod != null ? getArgumentMethod.Invoke(null, null) as string : string.Empty;

                if (isClone)
                {
                    argument = string.IsNullOrWhiteSpace(argument) ? "client" : argument.Trim();
                    return $"ParrelSync Role: Client clone ({argument})";
                }

                return "ParrelSync Role: Host (original project)";
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Wingman] Unable to determine ParrelSync role: {ex.Message}");
                return null;
            }
        }

        private static Type FindParrelSyncType()
        {
            const string typeName = "ParrelSync.ClonesManager";
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in assemblies)
            {
                try
                {
                    var type = asm.GetType(typeName, false);
                    if (type != null) return type;
                }
                catch
                {
                    // ignore broken assembly load
                }
            }
            return null;
        }

        private static void RefreshAssetDatabaseIfNeeded(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath)) return;
            string assetPath = ConvertToProjectRelativePath(absolutePath);
            if (!string.IsNullOrEmpty(assetPath))
            {
                if (File.Exists(absolutePath))
                {
                    AssetDatabase.ImportAsset(assetPath);
                }
                else
                {
                    AssetDatabase.Refresh();
                }
            }
            else
            {
                AssetDatabase.Refresh();
            }
        }

        private static string ConvertToProjectRelativePath(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath)) return null;
            string dataPath = Application.dataPath;
            if (!absolutePath.StartsWith(dataPath)) return null;
            string relative = "Assets" + absolutePath.Substring(dataPath.Length);
            return relative.Replace(Path.DirectorySeparatorChar, '/');
        }
#endif
    }
}
