using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace AirCade.SceneIntelligence
{
    // 
    /// Runtime log analyzer that captures and filters Unity Debug.Log messages
    /// for intelligent analysis during gameplay. Focuses on key systems and events.
    
    public class RuntimeLogAnalyzer : MonoBehaviour
    {
        [Header("Analysis Settings")]
        [SerializeField] private bool enableAnalysis = true;
        [SerializeField] private int maxLogsPerType = 20; // Prevent spam
        [SerializeField] private float analysisTimeLimit = 300f; // 5 minutes max
        [SerializeField] private bool autoStartOnAwake = true;
        
        [Header("Debug")]
        [SerializeField] private bool showDebugInfo = false;
        
        // Singleton pattern for persistence across scenes
        public static RuntimeLogAnalyzer Instance { get; private set; }
        
        // Log tracking
        private Dictionary<string, LogTypeData> logCounts = new Dictionary<string, LogTypeData>();
        private List<CapturedLog> capturedLogs = new List<CapturedLog>();
        private float analysisStartTime;
        private bool isAnalyzing = false;
        
        // Log type classification
        private readonly string[] priorityPrefixes = {
            "🤖", "⏰", "✅", "❌", "🔍", "🎯", "🚀", "⚠️", "🎮", "🎵", "✈️", "🔫", "💥", "🔇", "🔥",
            "EASY", "Bot mode", "Player", "Spawn", "Network", "Orb", "PowerUp", "Health",
            "AI:", "AudioManager:", "AI Bot", "AI State", "AI Decision", "AI Combat", "AI Movement",
            "Background music", "Engine sound", "Weapon sound", "Crash sound", "Audio system",
            "Weapon Sound Loop:", "Position Updater:", "Music Status", "Music Debug:", "Music Monitor:", "Music Warning:",
            "Audio Data Status", "Find And Reassign", "Singleton instance", "Duplicate instance",
            "STARTED", "STOPPED", "overheating", "cooldown", "3D positioned", "Playing=", "Volume=", "Loop=", "Muted=",
            "MusicData:", "PlaneData:", "WeaponData:", "PowerUpData:", "ImpactData:", "OrbData:",
            "Skip Timer", "Timer sync", "BroadcastTimerSync", "DelayedLocalTimerSync", "SetTimerFromNetwork", "singleplayer mode",
            "Scanner UI", "scanner panel", "AnimatedScanner_Panel", "PersisentCanvasUI", "mesh scanning", "Bot mode", "🔍", "📱",
            "🧹", "Cleanup", "singleton cleanup", "NetworkManager", "PowerUpEffectManager", "EntityTracker", "CloudPersistence", "destroyed",
            "📊", "DontDestroyOnLoad objects", "BEFORE CLEANUP", "AFTER CLEANUP", "persistent fight scene", "🎯", "Easy*", "Manual cleanup",
            "🎬", "Scene transition", "RuntimeLogAnalyzer", "Singleton", "Analysis continuing", "🔍", "started capturing", "stopped capturing",
            "🏠", "MainMenuCleanupTrigger", "MAIN MENU FALLBACK", "CLEANUP SYSTEM STARTING", "FIGHT SCENE CLEANUP COMPLETED", "🚨",
            "🔍", "PLATFORM DEBUG", "PLATFORM FIX", "SetupBotMode", "SetupMultiplayerMode", "📱", "Device detected", "playerConfigs", "Bot mode configured",
            "🚨", "DEVICE FIX", "CRITICAL ERROR", "IsBotOnlyMode() returned FALSE", "EasyFightSceneHandleCreateJoinUI", "force bot mode setup", "Bot mode now working"
        };
        
        private readonly string[] ignorePrefixes = {
            "Collision", "Raycast", "Physics", "Animation", "Shader", "Texture"
        };
        
        [System.Serializable]
        public class LogTypeData
        {
            public int count;
            public float firstSeen;
            public float lastSeen;
            public string category;
            public bool isSpammy;
            
            public LogTypeData(float time, string cat)
            {
                count = 1;
                firstSeen = time;
                lastSeen = time;
                category = cat;
                isSpammy = false;
            }
        }
        
        [System.Serializable]
        public class CapturedLog
        {
            public string message;
            public LogType type;
            public float timestamp;
            public string category;
            public string stackTrace;
            
            public CapturedLog(string msg, LogType logType, float time, string cat, string stack = "")
            {
                message = msg;
                type = logType;
                timestamp = time;
                category = cat;
                stackTrace = stack;
            }
        }
        
        // 
        /// 🔧 Singleton setup and auto-start analysis
        
        private void Awake()
        {
            // Singleton pattern with DontDestroyOnLoad for cross-scene persistence
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                
                if (showDebugInfo)
                    Debug.Log("🔍 RuntimeLogAnalyzer: Singleton created and marked as DontDestroyOnLoad");
                
                // Auto-start analysis if enabled
                // Force runtime analyzer to remain idle unless explicitly started from the window
                bool autoStartFlag = false;
                if (autoStartFlag && enableAnalysis)
                {
                    StartAnalysis();
                }
            }
            else if (Instance != this)
            {
                if (showDebugInfo)
                    Debug.Log("🔍 RuntimeLogAnalyzer: Duplicate instance found - destroying this one");
                Destroy(gameObject);
            }
        }
        
        // 
        /// 🎬 Track scene changes for continuous analysis
        
        private void Start()
        {
            // Subscribe to scene loading events to track transitions
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            // Begin lifecycle polling a little after start to avoid editor-created objects
            _lastLifecyclePoll = Time.time;
        }
        
        // 
        /// 🎬 Log scene transitions for analysis continuity
        
        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (isAnalyzing)
            {
                Debug.Log($"🎬 RuntimeLogAnalyzer: Scene transition detected - '{scene.name}' loaded (Mode: {mode})");
                Debug.Log($"🔍 RuntimeLogAnalyzer: Analysis continuing across scene transition");
            }
        }
        
        // 
        /// 🧹 Cleanup when being destroyed
        
        private void OnDestroy()
        {
            // Unsubscribe from scene events
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            
            // Stop analysis if this is the active instance
            if (Instance == this)
            {
                StopAnalysis();
                Instance = null;
                
                if (showDebugInfo)
                    Debug.Log("🔍 RuntimeLogAnalyzer: Singleton instance destroyed - analysis stopped");
            }
        }
        
        public void StartAnalysis()
        {
            if (isAnalyzing)
            {
                Debug.Log("🔄 RuntimeLogAnalyzer: Restarting analysis...");
                StopAnalysis();
            }
            
            analysisStartTime = Time.time;
            isAnalyzing = true;
            logCounts.Clear();
            capturedLogs.Clear();
            _trackedObjects.Clear();
            _lifecycleEvents.Clear();
            
            // Subscribe to Unity's log handler
            Application.logMessageReceived += OnLogReceived;
            
            string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (showDebugInfo)
                Debug.Log($"🔍 RuntimeLogAnalyzer: Started capturing logs in scene '{currentScene}'");

            // Load prefab watcher config from PlayerPrefs
            _prefabWatchers = LoadRuntimePrefabWatchers();
        }
        
        public void StopAnalysis()
        {
            if (!isAnalyzing) return;
            
            isAnalyzing = false;
            Application.logMessageReceived -= OnLogReceived;
            
            if (showDebugInfo)
                Debug.Log("⏹️ RuntimeLogAnalyzer: Stopped capturing logs");
        }
        
        public void StopAndExport()
        {
            StopAnalysis();
            ExportAnalysis();
        }
        
        private void OnLogReceived(string logString, string stackTrace, LogType type)
        {
            if (!isAnalyzing || !enableAnalysis) return;
            
            float currentTime = Time.time - analysisStartTime;
            
            // Time limit check
            if (currentTime > analysisTimeLimit)
            {
                StopAndExport();
                return;
            }
            
            // Quick filtering (noise)
            if (ShouldIgnoreLog(logString)) return;

            // Focus scripts filter (optional): only keep logs that include any focus script class name
            var focus = PlayerPrefs.GetString("MagicAIWingman_FocusScriptClasses", string.Empty);
            if (!string.IsNullOrEmpty(focus))
            {
                var any = false;
                var classes = focus.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var cls in classes)
                {
                    if (logString.Contains(cls)) { any = true; break; }
                }
                if (!any) return;
            }
            
            // Get log signature for deduplication
            string logSignature = GetLogSignature(logString);
            
            // Track log counts and detect spam
            if (!logCounts.ContainsKey(logSignature))
            {
                logCounts[logSignature] = new LogTypeData(currentTime, "FOCUS");
            }
            else
            {
                var logData = logCounts[logSignature];
                logData.count++;
                logData.lastSeen = currentTime;
                
                // Mark as spammy if it exceeds threshold
                if (logData.count > maxLogsPerType)
                {
                    logData.isSpammy = true;
                    // Keep every 10th occurrence beyond the threshold
                    if (logData.count % 10 != 0) return;
                }
            }
            
            // Capture the log if it's not spammy
            capturedLogs.Add(new CapturedLog(logString, type, currentTime, "FOCUS", ""));

            // Global cap
            if (capturedLogs.Count > 1000)
            {
                // Drop oldest to keep at cap
                capturedLogs.RemoveRange(0, capturedLogs.Count - 1000);
            }
        }
        
        private bool ShouldIgnoreLog(string logString)
        {
            // Ignore very common Unity spam
            if (string.IsNullOrEmpty(logString)) return true;
            
            foreach (var prefix in ignorePrefixes)
            {
                if (logString.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            
            // Ignore very short or generic messages
            if (logString.Length < 10) return true;
            if (logString.StartsWith("Update ") || logString.StartsWith("FixedUpdate ")) return true;
            
            return false;
        }
        
        private string CategorizeLog(string logString)
        {
            // Check for priority prefixes
            foreach (var prefix in priorityPrefixes)
            {
                if (logString.Contains(prefix))
                {
                    if (prefix.Length == 1) // Emoji
                        return $"PRIORITY_{prefix}";
                    else
                        return $"SYSTEM_{prefix.ToUpper()}";
                }
            }
            
            // Specific system detection
            if (logString.Contains("Bot") || logString.Contains("AI") || logString.Contains("🤖"))
                return "BOT_SYSTEM";
            if (logString.Contains("Spawn") || logString.Contains("Place"))
                return "SPAWN_SYSTEM";
            if (logString.Contains("Network") || logString.Contains("Peer") || logString.Contains("Datastore"))
                return "NETWORK_SYSTEM";
            if (logString.Contains("Health") || logString.Contains("Damage") || logString.Contains("Death"))
                return "HEALTH_SYSTEM";
            if (logString.Contains("PowerUp") || logString.Contains("Orb") || logString.Contains("Collect"))
                return "COLLECTIBLES";
            if (logString.Contains("UI") || logString.Contains("Canvas") || logString.Contains("Button"))
                return "UI_SYSTEM";
            if (logString.Contains("Timer") || logString.Contains("Countdown"))
                return "TIMER_SYSTEM";
            
            // Check log levels
            if (logString.Contains("ERROR") || logString.Contains("Error"))
                return "ERRORS";
            if (logString.Contains("WARNING") || logString.Contains("Warning"))
                return "WARNINGS";
            
            return "GENERAL";
        }
        
        private string GetLogSignature(string logString)
        {
            // Create a signature for deduplication
            // Remove timestamps, object names, and variable data
            string signature = logString;
            
            // Remove common variable patterns
            signature = System.Text.RegularExpressions.Regex.Replace(signature, @"\d+\.\d+", "#.#"); // Floats
            signature = System.Text.RegularExpressions.Regex.Replace(signature, @"\b\d+\b", "#"); // Integers
            signature = System.Text.RegularExpressions.Regex.Replace(signature, @"CHAR_[A-F0-9-]+", "CHAR_ID"); // Character IDs
            signature = System.Text.RegularExpressions.Regex.Replace(signature, @"Player \d+", "Player #"); // Player indices
            
            // Take first 100 characters for signature
            return signature.Length > 100 ? signature.Substring(0, 100) : signature;
        }
        
        private void ExportAnalysis()
        {
            try
            {
                string analysis = GenerateAnalysisReport();
                string dir = Path.Combine(Application.dataPath, "Magic AI Wingman", "Runtime Analysis");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string filePath = Path.Combine(dir, "RUNTIME_LOG_ANALYSIS.txt");
                File.WriteAllText(filePath, analysis);
                
                Debug.Log($"✅ Runtime log analysis exported to: {filePath}");
                Debug.Log($"📊 Captured {capturedLogs.Count} logs, {logCounts.Count} unique types");
            }
            catch (Exception e)
            {
                Debug.LogError($"❌ Failed to export runtime analysis: {e.Message}");
            }
        }
        
        private string GenerateAnalysisReport()
        {
            var report = new StringBuilder();
            float totalTime = Time.time - analysisStartTime;
            
            // Header
            report.AppendLine("🔍 AIRCADE RUNTIME LOG ANALYSIS");
            report.AppendLine("=".PadRight(60, '='));
            report.AppendLine($"📅 Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            report.AppendLine($"⏱️ Analysis Duration: {totalTime:F1} seconds");
            report.AppendLine($"📊 Total Logs Captured: {capturedLogs.Count}");
            report.AppendLine($"🔢 Unique Log Types: {logCounts.Count}");
            report.AppendLine();
            
            // Simplified logs summary
            report.AppendLine("📋 LOG SUMMARY");
            report.AppendLine("-".PadRight(40, '-'));
            int samples = Mathf.Min(30, capturedLogs.Count);
            foreach (var l in capturedLogs.Take(samples))
            {
                report.AppendLine($"[{l.timestamp:F1}s] {l.message}");
            }
            report.AppendLine(capturedLogs.Count > samples ? $"... (+{capturedLogs.Count - samples} more)" : "");
            
            // Error and warning summary
            var errors = capturedLogs.Where(l => l.type == LogType.Error || l.type == LogType.Exception).ToList();
            var warnings = capturedLogs.Where(l => l.type == LogType.Warning).ToList();
            
            if (errors.Any() || warnings.Any())
            {
                report.AppendLine("⚠️ ERRORS & WARNINGS");
                report.AppendLine("-".PadRight(40, '-'));
                report.AppendLine($"❌ Errors: {errors.Count}");
                report.AppendLine($"⚠️ Warnings: {warnings.Count}");
                
                foreach (var error in errors.Take(10))
                {
                    report.AppendLine($"  [{error.timestamp:F1}s] {error.message}");
                }
                report.AppendLine();
            }
            
            // Removed project-specific flow groupings to stay generic
            
            // Spam detection report
            var spammyLogs = logCounts.Where(kvp => kvp.Value.isSpammy).OrderByDescending(kvp => kvp.Value.count);
            if (spammyLogs.Any())
            {
                report.AppendLine("🚫 SPAM DETECTION");
                report.AppendLine("-".PadRight(40, '-'));
                foreach (var spam in spammyLogs.Take(10))
                {
                    report.AppendLine($"  {spam.Value.count}x: {spam.Key.Substring(0, Math.Min(60, spam.Key.Length))}...");
                }
                report.AppendLine();
            }
            
            // Timeline of critical events
            report.AppendLine("⏰ CRITICAL EVENTS TIMELINE");
            report.AppendLine("-".PadRight(40, '-'));
            var criticalLogs = capturedLogs.Where(l => 
                l.category.Contains("PRIORITY") || 
                l.type == LogType.Error || 
                l.message.Contains("✅") || 
                l.message.Contains("❌") ||
                l.message.Contains("🚀")).OrderBy(l => l.timestamp).Take(30);
            
            foreach (var log in criticalLogs)
            {
                string icon = GetLogIcon(log);
                report.AppendLine($"{icon} [{log.timestamp:F1}s] {log.message}");
            }
            
            // Append motion trace section if any
            AppendTraceSection(report);
            AppendLifecycleSection(report);
            return report.ToString();
        }
        
        private string GetLogIcon(CapturedLog log)
        {
            if (log.type == LogType.Error || log.type == LogType.Exception) return "❌";
            if (log.type == LogType.Warning) return "⚠️";
            if (log.message.Contains("✅")) return "✅";
            if (log.message.Contains("🤖")) return "🤖";
            if (log.message.Contains("🎯")) return "🎯";
            if (log.message.Contains("🚀")) return "🚀";
            return "📝";
        }

        private void AppendTraceSection(StringBuilder report)
        {
            if (_traceData == null || _traceData.Count == 0) return;
            report.AppendLine();
            report.AppendLine("🚶 OBJECT MOTION TRACES");
            report.AppendLine("-".PadRight(40, '-'));
            foreach (var kv in _traceData)
            {
                report.AppendLine($"🧭 {kv.Key}");
                var samples = kv.Value;
                // Limit output to keep report readable
                int start = Mathf.Max(0, samples.Count - 20);
                for (int i = start; i < samples.Count; i++)
                {
                    var s = samples[i];
                    report.AppendLine($"  [{s.t:F2}s] pos=({s.pos.x:F2},{s.pos.y:F2},{s.pos.z:F2}) rot=({s.rot.eulerAngles.x:F1},{s.rot.eulerAngles.y:F1},{s.rot.eulerAngles.z:F1})");
                    if (s.compStates != null && s.compStates.Count > 0)
                    {
                        // Summarize a few components and any disabled ones
                        int shown = 0; int maxShow = 6;
                        foreach (var (comp, enabled) in s.compStates)
                        {
                            if (shown++ >= maxShow) break;
                            report.AppendLine($"    • {comp}: {(enabled ? "ENABLED" : "DISABLED")}");
                        }
                        int disabledCount = 0;
                        foreach (var (comp, enabled) in s.compStates) if (!enabled) disabledCount++;
                        if (disabledCount > 0) report.AppendLine($"    ⚠️ Disabled components: {disabledCount}");
                    }
                }
            }
        }

        private void AppendLifecycleSection(StringBuilder report)
        {
            if (_lifecycleEvents.Count == 0) return;
            report.AppendLine();
            report.AppendLine("🧬 OBJECT LIFECYCLE EVENTS");
            report.AppendLine("-".PadRight(40, '-'));
            foreach (var ev in _lifecycleEvents.OrderBy(e => e.t))
            {
                report.AppendLine($"[{ev.t:F2}s] {ev.type}: {ev.name} @ {ev.path}");
                report.AppendLine($"   pos=({ev.pos.x:F2},{ev.pos.y:F2},{ev.pos.z:F2}) rot=({ev.rot.eulerAngles.x:F1},{ev.rot.eulerAngles.y:F1},{ev.rot.eulerAngles.z:F1}) scale=({ev.scale.x:F2},{ev.scale.y:F2},{ev.scale.z:F2})");
                if (ev.materials != null && ev.materials.Count > 0)
                {
                    var matStr = string.Join(", ", ev.materials);
                    report.AppendLine($"   materials: {matStr}");
                }
                // If this object is being watched (by prefab watchers), dump selected script field values
                if (_prefabWatchers != null && _prefabWatchers.Count > 0 && !string.IsNullOrEmpty(ev.path))
                {
                    try
                    {
                        var go = GameObject.Find(ev.path);
                        if (go != null)
                        {
                            foreach (var w in _prefabWatchers)
                            {
                                if (!string.IsNullOrEmpty(w.prefabName) && ev.name.StartsWith(w.prefabName))
                                {
                                    foreach (var className in w.scriptClassNames)
                                    {
                                        var type = System.Type.GetType(className);
                                        if (type == null) continue;
                                        var comp = go.GetComponent(type);
                                        if (comp == null) continue;
                                        report.AppendLine($"   ▶ {className} fields:");
                                        var fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                        foreach (var f in fields)
                                        {
                                            if (f.IsStatic) continue;
                                            bool include = f.IsPublic || f.GetCustomAttributes(typeof(SerializeField), true).Length > 0;
                                            if (!include) continue;
                                            object val = null; string valStr = "<unavailable>";
                                            try
                                            {
                                                val = f.GetValue(comp);
                                                if (val == null) valStr = "NULL ❌";
                                                else if (val is UnityEngine.Object uo) valStr = uo ? uo.name : "NULL ❌";
                                                else valStr = val.ToString();
                                            }
                                            catch {}
                                            report.AppendLine($"      - {f.Name}: {valStr}");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch {}
                }
            }
        }

        private List<(string comp, bool enabled)> CaptureComponentStates(GameObject go)
        {
            var list = new List<(string, bool)>();
            var components = go.GetComponents<Component>();
            foreach (var c in components)
            {
                if (c == null) { list.Add(("<Missing>", false)); continue; }
                bool enabled = true;
                var behaviour = c as Behaviour;
                if (behaviour != null) enabled = behaviour.enabled;
                else
                {
                    var renderer = c as Renderer; if (renderer != null) enabled = renderer.enabled;
                    var collider = c as Collider; if (collider != null) enabled = collider.enabled;
                    var graphic = c as UnityEngine.UI.Graphic; if (graphic != null) enabled = graphic.enabled;
                }
                list.Add((c.GetType().Name, enabled));
            }
            return list;
        }

        private void PollLifecycle()
        {
            // Track current objects
            var current = UnityEngine.Object
                .FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(t => t.gameObject)
                .Where(go => go.scene.IsValid())
                .ToList();

            var seenIds = new HashSet<int>();
            foreach (var go in current)
            {
                int id = go.GetInstanceID();
                seenIds.Add(id);
                if (!_trackedObjects.ContainsKey(id))
                {
                    // New object
                    var snap = Snapshot(go);
                    _trackedObjects[id] = snap;
                    _lifecycleEvents.Add(new LifecycleEvent
                    {
                        t = Time.time - analysisStartTime,
                        type = "Instantiate",
                        name = snap.name,
                        path = snap.path,
                        pos = snap.pos,
                        rot = snap.rot,
                        scale = snap.scale,
                        materials = snap.materials
                    });

                    // If this object matches a watched prefab (by name or material signature), start tracing it
                    if (_prefabWatchers != null && _prefabWatchers.Count > 0)
                    {
                        foreach (var w in _prefabWatchers)
                        {
                            if (!string.IsNullOrEmpty(w.prefabName) && go.name.StartsWith(w.prefabName))
                            {
                                // Add its path to trace list so it gets sampled
                                var traceList = PlayerPrefs.GetString("MagicAIWingman_TracePaths", string.Empty).Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                                string path = GetPath(go.transform);
                                if (!traceList.Contains(path))
                                {
                                    traceList.Add(path);
                                    PlayerPrefs.SetString("MagicAIWingman_TracePaths", string.Join("|", traceList));
                                    PlayerPrefs.Save();
                                }
                            }
                        }
                    }
                }
            }

            // Detect destroyed (missing from current list)
            var toRemove = new List<int>();
            foreach (var kv in _trackedObjects)
            {
                if (!seenIds.Contains(kv.Key))
                {
                    var snap = kv.Value;
                    _lifecycleEvents.Add(new LifecycleEvent
                    {
                        t = Time.time - analysisStartTime,
                        type = "Destroy",
                        name = snap.name,
                        path = snap.path,
                        pos = snap.pos,
                        rot = snap.rot,
                        scale = snap.scale,
                        materials = snap.materials
                    });
                    toRemove.Add(kv.Key);
                }
            }
            foreach (var id in toRemove) _trackedObjects.Remove(id);
        }

        private TrackedSnapshot Snapshot(GameObject go)
        {
            var mats = new List<string>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.sharedMaterials != null)
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        mats.Add(m ? m.name : "NULL ❌");
                    }
                }
            }
            return new TrackedSnapshot
            {
                name = go.name,
                path = GetPath(go.transform),
                pos = go.transform.position,
                rot = go.transform.rotation,
                scale = go.transform.lossyScale,
                materials = mats
            };
        }

        private string GetPath(Transform t)
        {
            if (t == null) return "<null>";
            var stack = new System.Collections.Generic.Stack<string>();
            var cur = t;
            while (cur != null)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack.ToArray());
        }
        
        private void Update()
        {
            // Auto-stop if running too long
            if (isAnalyzing && (Time.time - analysisStartTime) > analysisTimeLimit)
            {
                Debug.Log("⏰ Runtime log analysis auto-stopped due to time limit");
                StopAndExport();
            }

            // Runtime object tracing
            if (isAnalyzing)
            {
                if (_nextTraceTime <= 0f) _nextTraceTime = Time.time + Mathf.Max(0.1f, PlayerPrefs.GetFloat("MagicAIWingman_TraceInterval", 0.5f));
                if (Time.time >= _nextTraceTime)
                {
                    _nextTraceTime = Time.time + Mathf.Max(0.1f, PlayerPrefs.GetFloat("MagicAIWingman_TraceInterval", 0.5f));
                    SampleTraces();
                }

                // Lifecycle polling (every ~0.5s)
                if (Time.time - _lastLifecyclePoll >= 0.5f)
                {
                    _lastLifecyclePoll = Time.time;
                    PollLifecycle();
                }
            }
        }

        private float _lastLifecyclePoll = 0f;
        private List<RuntimePrefabWatch> _prefabWatchers = new List<RuntimePrefabWatch>();

        [Serializable]
        private class RuntimePrefabWatch
        {
            public string prefabGuid;
            public string prefabName;
            public List<string> scriptClassNames = new List<string>();
        }

        private List<RuntimePrefabWatch> LoadRuntimePrefabWatchers()
        {
            var json = PlayerPrefs.GetString("MagicAIWingman_PrefabWatchers", string.Empty);
            if (string.IsNullOrEmpty(json)) return new List<RuntimePrefabWatch>();
            try
            {
                // Reuse the same schema
                var cfg = JsonUtility.FromJson<RuntimePrefabWatchConfig>(json);
                return cfg?.entries ?? new List<RuntimePrefabWatch>();
            }
            catch { return new List<RuntimePrefabWatch>(); }
        }

        [Serializable]
        private class RuntimePrefabWatchConfig { public List<RuntimePrefabWatch> entries = new List<RuntimePrefabWatch>(); }

        private float _nextTraceTime = 0f;
        private struct TraceSample 
        { 
            public float t; 
            public Vector3 pos; 
            public Quaternion rot; 
            public List<(string comp, bool enabled)> compStates; 
            public TraceSample(float t, Vector3 pos, Quaternion rot, List<(string, bool)> compStates)
            { 
                this.t=t; this.pos=pos; this.rot=rot; this.compStates = compStates; 
            } 
        }
        private readonly Dictionary<string, List<TraceSample>> _traceData = new Dictionary<string, List<TraceSample>>();

        // Lifecycle tracking (instantiated/destroyed objects)
        private class TrackedSnapshot
        {
            public string name;
            public string path;
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;
            public List<string> materials;
        }

        private class LifecycleEvent
        {
            public float t;
            public string type; // "Instantiate" or "Destroy"
            public string name;
            public string path;
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;
            public List<string> materials;
        }

        private readonly Dictionary<int, TrackedSnapshot> _trackedObjects = new Dictionary<int, TrackedSnapshot>();
        private readonly List<LifecycleEvent> _lifecycleEvents = new List<LifecycleEvent>();

        private void SampleTraces()
        {
            var data = PlayerPrefs.GetString("MagicAIWingman_TracePaths", string.Empty);
            if (string.IsNullOrEmpty(data)) return;
            var paths = data.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var path in paths)
            {
                var go = GameObject.Find(path);
                if (go == null) continue;
                if (!_traceData.ContainsKey(path)) _traceData[path] = new List<TraceSample>();
                var compStates = CaptureComponentStates(go);
                _traceData[path].Add(new TraceSample(Time.time - analysisStartTime, go.transform.position, go.transform.rotation, compStates));
            }
        }
        
        private void OnDisable()
        {
            StopAnalysis();
        }
        
        // Debug context menu
        [ContextMenu("Export Analysis Now")]
        public void DebugExportNow()
        {
            ExportAnalysis();
        }
        
        [ContextMenu("Show Current Stats")]
        public void DebugShowStats()
        {
            Debug.Log($"📊 Current stats: {capturedLogs.Count} logs, {logCounts.Count} types, " +
                     $"{logCounts.Values.Count(l => l.isSpammy)} spammy types");
        }
        
        [ContextMenu("🔍 Check Singleton Status")]
        public void DebugSingletonStatus()
        {
            string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool thisIsInstance = Instance == this;
            Debug.Log($"🔍 RuntimeLogAnalyzer Status:");
            Debug.Log($"  • Current Scene: {currentScene}");
            Debug.Log($"  • This is Instance: {thisIsInstance}");
            Debug.Log($"  • Instance exists: {Instance != null}");
            Debug.Log($"  • Analysis running: {isAnalyzing}");
            Debug.Log($"  • GameObject scene: {gameObject.scene.name}");
            Debug.Log($"  • Auto-start enabled: {autoStartOnAwake}");
        }
        
        [ContextMenu("🚀 Force Start Analysis")]
        public void DebugForceStart()
        {
            Debug.Log("🚀 Manually forcing analysis start...");
            StartAnalysis();
        }
        
        [ContextMenu("⏹️ Force Stop Analysis")]  
        public void DebugForceStop()
        {
            Debug.Log("⏹️ Manually stopping analysis...");
            StopAnalysis();
        }
        
        [ContextMenu("📊 Log Scene Persistence")]
        public void DebugLogPersistence()
        {
            var allAnalyzers = UnityEngine.Object
                .FindObjectsByType<RuntimeLogAnalyzer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Debug.Log($"📊 Found {allAnalyzers.Length} RuntimeLogAnalyzer instances:");
            
            for (int i = 0; i < allAnalyzers.Length; i++)
            {
                var analyzer = allAnalyzers[i];
                string status = analyzer == Instance ? "(ACTIVE SINGLETON)" : "(DUPLICATE)";
                Debug.Log($"  {i+1}. {analyzer.gameObject.name} in scene '{analyzer.gameObject.scene.name}' {status}");
            }
        }
    }
}
