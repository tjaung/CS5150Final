using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using AirCade.SceneIntelligence;
using UnityEngine.UI;
using TMPro;

namespace AirCade.Editor
{
    public class SceneIntelligenceGatherer : EditorWindow
    {
        private static bool autoGatherEnabled = true;
        private static double lastGatherTime = 0;
        private static double gatherInterval = 60.0; // 60 seconds
            private static bool sceneChangeHookAttached = false;
        
        // Menu moved to MagicIntelligenceWindow
        //[MenuItem("AirCade/Scene Intelligence/Gather Scene Analysis")]
        public static void GatherSceneAnalysisManual()
        {
            GatherSceneAnalysis(true);
        }

        // Analyze a specific scene by path without permanently changing the editor state
        public static void AnalyzeSceneAtPath(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath))
            {
                Debug.LogWarning("Magic AI Wingman: AnalyzeSceneAtPath called with empty path.");
                return;
            }
            // Resolve via AssetDatabase if a GUID is passed
            if (!scenePath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && scenePath.Length == 32)
            {
                var byGuid = AssetDatabase.GUIDToAssetPath(scenePath);
                if (!string.IsNullOrEmpty(byGuid)) scenePath = byGuid;
            }
            // Validate path exists to avoid confusing errors when folders are renamed
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(scenePath)))
            {
                Debug.LogError($"Magic AI Wingman: Scene file not found: '{scenePath}'.");
                return;
            }
            Scene prevActive = SceneManager.GetActiveScene();
            Scene opened = default(Scene);
            bool didOpen = false;
            try
            {
                // Open additively if not loaded
                bool alreadyLoaded = false;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var sc = SceneManager.GetSceneAt(i);
                    if (sc.path == scenePath) { opened = sc; alreadyLoaded = true; break; }
                }
                if (!alreadyLoaded)
                {
                    opened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    didOpen = true;
                }
                if (!opened.IsValid())
                {
                    Debug.LogWarning($"Magic AI Wingman: Could not open scene '{scenePath}'.");
                    return;
                }

                // Set active to target scene for analysis
                var prevWasValid = prevActive.IsValid();
                EditorSceneManager.SetActiveScene(opened);
                GatherSceneAnalysis(true);

                // Restore previous active scene
                if (prevWasValid)
                {
                    EditorSceneManager.SetActiveScene(prevActive);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Magic AI Wingman: AnalyzeSceneAtPath failed for '{scenePath}': {e.Message}");
            }
            finally
            {
                // Close the scene we opened additively
                if (didOpen && opened.IsValid())
                {
                    EditorSceneManager.CloseScene(opened, true);
                }
                AssetDatabase.Refresh();
            }
        }
        
        //[MenuItem("AirCade/Scene Intelligence/Toggle Auto Gather")]
        public static void ToggleAutoGather()
        {
            autoGatherEnabled = !autoGatherEnabled;
            Debug.Log($"Scene Intelligence Auto Gather: {(autoGatherEnabled ? "ENABLED" : "DISABLED")}");
            
            if (autoGatherEnabled) AttachHooks(); else DetachHooks();
        }
        
        //[MenuItem("AirCade/Scene Intelligence/Open Scene Analysis File")]
        public static void OpenSceneAnalysisFile()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            string sanitized = sceneName.Replace(" ", "_").Replace("-", "_");
            string dir = Path.Combine(Application.dataPath, "Magic AI Wingman", "Scene Analysis");
            string editorPath = Path.Combine(dir, $"SCENE_ANALYSIS_{sanitized}.txt");
            string runtimePath = Path.Combine(dir, $"SCENE_ANALYSIS_{sanitized}_RUNTIME.txt");
            string toOpen = File.Exists(runtimePath) ? runtimePath : (File.Exists(editorPath) ? editorPath : null);
            if (!string.IsNullOrEmpty(toOpen))
            {
                Application.OpenURL("file://" + toOpen);
            }
            else
            {
                Debug.LogWarning("Scene analysis file not found for current scene. Opening folder instead.");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                EditorUtility.RevealInFinder(dir);
            }
        }
        
        //[MenuItem("AirCade/Scene Intelligence/Start Runtime Log Analysis")]
        public static void StartRuntimeLogAnalysis()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Runtime Log Analysis requires Play Mode. Please enter Play Mode first.");
                return;
            }
            
            // Find or create the runtime log analyzer
            var existingAnalyzer = UnityEngine.Object.FindFirstObjectByType<AirCade.SceneIntelligence.RuntimeLogAnalyzer>();
            if (existingAnalyzer == null)
            {
                var analyzerObject = new GameObject("RuntimeLogAnalyzer");
                var analyzer = analyzerObject.AddComponent<AirCade.SceneIntelligence.RuntimeLogAnalyzer>();
                analyzer.StartAnalysis();
                Debug.Log("Runtime Log Analysis started - monitoring debug logs...");
            }
            else
            {
                existingAnalyzer.StartAnalysis();
                Debug.Log("Runtime Log Analysis restarted");
            }
        }
        
        //[MenuItem("AirCade/Scene Intelligence/Stop & Export Runtime Analysis")]
        public static void StopRuntimeLogAnalysis()
        {
            var analyzer = UnityEngine.Object.FindFirstObjectByType<AirCade.SceneIntelligence.RuntimeLogAnalyzer>();
            if (analyzer != null)
            {
                analyzer.StopAndExport();
                Debug.Log("Runtime Log Analysis stopped and exported");
            }
            else
            {
                Debug.LogWarning("No active Runtime Log Analyzer found");
            }
        }
        
        //[MenuItem("AirCade/Scene Intelligence/Open Runtime Log Analysis")]
        public static void OpenRuntimeLogAnalysis()
        {
            string dir = Path.Combine(Application.dataPath, "Magic AI Wingman", "Runtime Analysis");
            string filePath = Path.Combine(dir, "RUNTIME_LOG_ANALYSIS.txt");
            if (File.Exists(filePath))
            {
                Application.OpenURL("file://" + filePath);
            }
            else
            {
                Debug.LogWarning("Runtime log analysis file not found. Opening folder instead.");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                EditorUtility.RevealInFinder(dir);
            }
        }
        
        // Disable all automatic hooks to avoid work during editor load
        static SceneIntelligenceGatherer() { }
        
        private static void AutoGatherUpdate()
        {
            if (!AirCade.Editor.MagicWingmanSettings.IsEnabled()) return;
            if (!autoGatherEnabled) return;
            
            double currentTime = EditorApplication.timeSinceStartup;
            if (currentTime - lastGatherTime >= gatherInterval)
            {
                lastGatherTime = currentTime;
                if (Application.isPlaying)
                {
                    GatherSceneAnalysis(false);
                }
            }
        }

        public static void AttachHooks()
        {
            // Periodic
            EditorApplication.update -= AutoGatherUpdate;
            EditorApplication.update += AutoGatherUpdate;

            // On entering play mode, gather immediately
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            // Track scene changes during play mode
            if (!sceneChangeHookAttached)
            {
                SceneManager.activeSceneChanged += OnActiveSceneChanged;
                sceneChangeHookAttached = true;
            }
        }

        public static void DetachHooks()
        {
            EditorApplication.update -= AutoGatherUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            if (sceneChangeHookAttached)
            {
                SceneManager.activeSceneChanged -= OnActiveSceneChanged;
                sceneChangeHookAttached = false;
            }
        }

        // public static void RefreshHooksBySettings() { }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (!autoGatherEnabled) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                // Delay a tick so the scene is fully initialized
                EditorApplication.delayCall += () =>
                {
                    if (Application.isPlaying) GatherSceneAnalysis(false);
                };
            }
        }

        private static void OnActiveSceneChanged(Scene oldScene, Scene newScene)
        {
            if (!autoGatherEnabled) return;
            if (Application.isPlaying)
            {
                // Small delay to let scene objects spawn
                EditorApplication.delayCall += () =>
                {
                    if (Application.isPlaying) GatherSceneAnalysis(false);
                };
            }
        }
        
        public static void GatherSceneAnalysis(bool isManual = false, string triggerOverride = null)
        {
            var capturedErrors = new List<string>();
            var generatedAt = DateTime.Now;
            MagicWingmanSceneReportEnvelope structuredReport = null;
            MagicWingmanSceneReportEnvelope previousReport = null;
            try
            {
                StringBuilder analysis = new StringBuilder();
                var automaticNotes = new List<string>();
                var deepPrefabNotes = new List<string>();
                var activeScene = SceneManager.GetActiveScene();
                string sceneName = activeScene.name;
                string sanitizedSceneName = string.IsNullOrEmpty(sceneName) ? "UnnamedScene" : sceneName.Replace(" ", "_").Replace("-", "_");
                bool isRuntime = Application.isPlaying;
                string suffix = isRuntime ? "_RUNTIME" : string.Empty;
                string fileBaseName = $"SCENE_ANALYSIS_{sanitizedSceneName}{suffix}";
                const bool doDeepPrefab = true;
                var analyzedPrefabs = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

                string outputDir = MagicWingmanReportUtils.EnsureSubDirectory("Scene Analysis");
                string textPath = Path.Combine(outputDir, fileBaseName + ".txt");
                string jsonPath = Path.Combine(outputDir, fileBaseName + ".json");

                // Header
                analysis.AppendLine("=".PadRight(80, '='));
                analysis.AppendLine("MAGIC AI WINGMAN SCENE REPORT");
                analysis.AppendLine($"Scene: {sceneName}");
                analysis.AppendLine($"Generated: {generatedAt:yyyy-MM-dd HH:mm:ss}");
                analysis.AppendLine($"Trigger: {(isManual ? "MANUAL" : "AUTO")}");
                analysis.AppendLine($"Play Mode: {(isRuntime ? "ACTIVE" : "INACTIVE")}");
                analysis.AppendLine($"Project Version: {MagicWingmanReportUtils.ReadProjectVersion()}");
                analysis.AppendLine($"Lightship: {MagicWingmanReportUtils.ReadLightshipVersion()}");
                analysis.AppendLine($"JSON: {"Magic AI Wingman/Scene Analysis/" + fileBaseName}.json");
                analysis.AppendLine("=".PadRight(80, '='));
                analysis.AppendLine("Agents: ingest the JSON companion for structured hierarchy, component inventory, and deltas.");

                // Scene Context & Build Settings
                AnalyzeSceneContext(analysis);

                // Complete GameObject Hierarchy
                AnalyzeCompleteHierarchy(analysis, automaticNotes, doDeepPrefab, deepPrefabNotes, analyzedPrefabs);

                // Performance & Health Check
                AnalyzePerformanceAndHealth(analysis);

                // Automatic Notes
                analysis.AppendLine("\nAUTOMATIC NOTES");
                analysis.AppendLine("-".PadRight(40, '-'));
                foreach (var note in automaticNotes)
                {
                    analysis.AppendLine($" - {note}");
                }
                if (doDeepPrefab && deepPrefabNotes.Count > 0)
                {
                    analysis.AppendLine("\nPREFAB ANALYSIS NOTES");
                    analysis.AppendLine("-".PadRight(40, '-'));
                    foreach (var note in deepPrefabNotes)
                    {
                        analysis.AppendLine($" - {note}");
                    }
                }

                structuredReport = SceneReportBuilder.Build(activeScene, generatedAt, isManual, isRuntime, triggerOverride);
                structuredReport.notes.AddRange(automaticNotes);
                structuredReport.notes.AddRange(deepPrefabNotes);

                if (File.Exists(jsonPath))
                {
                    try
                    {
                        previousReport = JsonUtility.FromJson<MagicWingmanSceneReportEnvelope>(File.ReadAllText(jsonPath));
                    }
                    catch (Exception ex)
                    {
                        capturedErrors.Add($"Failed to read previous scene report: {ex.Message}");
                    }
                }

                structuredReport.delta = SceneReportBuilder.ComputeDelta(structuredReport, previousReport);
                structuredReport.errors.Clear();
                structuredReport.errors.AddRange(capturedErrors);

                analysis.AppendLine("\nDELTA VS PREVIOUS RUN");
                analysis.AppendLine("-".PadRight(40, '-'));
                if (structuredReport.delta != null && structuredReport.delta.hasChanges)
                {
                    if (structuredReport.delta.addedGameObjects.Count > 0)
                    {
                        analysis.AppendLine($" + Added Objects: {string.Join(", ", structuredReport.delta.addedGameObjects)}");
                    }
                    if (structuredReport.delta.removedGameObjects.Count > 0)
                    {
                        analysis.AppendLine($" - Removed Objects: {string.Join(", ", structuredReport.delta.removedGameObjects)}");
                    }
                    if (structuredReport.delta.addedComponents.Count > 0)
                    {
                        analysis.AppendLine($" + Added Components: {string.Join(", ", structuredReport.delta.addedComponents)}");
                    }
                    if (structuredReport.delta.removedComponents.Count > 0)
                    {
                        analysis.AppendLine($" - Removed Components: {string.Join(", ", structuredReport.delta.removedComponents)}");
                    }
                }
                else
                {
                    analysis.AppendLine(" - No structural changes detected since the last analysis.");
                }

                File.WriteAllText(textPath, analysis.ToString());
                File.WriteAllText(jsonPath, JsonUtility.ToJson(structuredReport, true));

                if (!isRuntime)
                {
                    AssetDatabase.Refresh();
                }

                MagicWingmanReportUtils.UpdateIndex(new MagicWingmanReportIndexEntry
                {
                    reportType = "scene",
                    name = sceneName,
                    guid = SceneReportBuilder.GetSceneGuid(activeScene),
                    assetPath = string.IsNullOrEmpty(activeScene.path) ? sceneName : activeScene.path,
                    generatedAt = structuredReport.metadata.generatedAt,
                    jsonPath = MagicWingmanReportUtils.ToProjectRelativePath(jsonPath),
                    textPath = MagicWingmanReportUtils.ToProjectRelativePath(textPath),
                    trigger = structuredReport.metadata.trigger
                });

                if (isManual)
                {
                    Debug.Log($"Scene analysis exported to {fileBaseName}.txt");
                }
            }
            catch (Exception e)
            {
                capturedErrors.Add(e.Message);
                Debug.LogError($"❌ Scene analysis failed: {e.Message}");
                if (!string.IsNullOrEmpty(e.StackTrace))
                {
                    Debug.LogException(e);
                }
            }
        }
        
        private static void AnalyzeSceneContext(StringBuilder analysis)
        {
            analysis.AppendLine("SCENE CONTEXT");
            analysis.AppendLine("-".PadRight(40, '-'));
            
            // Current Scene
            var currentScene = SceneManager.GetActiveScene();
            analysis.AppendLine($"Current Scene: {currentScene.name}");
            analysis.AppendLine($"   Path: {currentScene.path}");
            analysis.AppendLine($"   Build Index: {currentScene.buildIndex}");
            analysis.AppendLine($"   Is Loaded: {currentScene.isLoaded}");
            analysis.AppendLine($"   Is Valid: {currentScene.IsValid()}");
            analysis.AppendLine("");
            
            // Build Settings Scenes
            analysis.AppendLine("Build Settings Scenes:");
            var buildScenes = EditorBuildSettings.scenes;
            analysis.AppendLine($"   Total Scenes in Build: {buildScenes.Length}");
            analysis.AppendLine("");
            
            for (int i = 0; i < buildScenes.Length; i++)
            {
                var scene = buildScenes[i];
                string sceneName = System.IO.Path.GetFileNameWithoutExtension(scene.path);
                string status = scene.enabled ? "ENABLED" : "DISABLED";
                string current = (sceneName == currentScene.name) ? "  (CURRENT)" : string.Empty;
                
                analysis.AppendLine($"   [{i}] {sceneName} - {status}{current}");
                analysis.AppendLine($"       Path: {scene.path}");
                
                if (!string.IsNullOrEmpty(scene.guid.ToString()))
                {
                    analysis.AppendLine($"       GUID: {scene.guid}");
                }
            }
            
            // Scene Load Order Analysis
            analysis.AppendLine("");
            analysis.AppendLine("Scene Load Analysis:");
            var enabledScenes = buildScenes.Where(s => s.enabled).ToArray();
            analysis.AppendLine($"   Enabled Scenes: {enabledScenes.Length}/{buildScenes.Length}");
            
            if (enabledScenes.Length > 0)
            {
                string firstScene = System.IO.Path.GetFileNameWithoutExtension(enabledScenes[0].path);
                analysis.AppendLine($"   Launch Scene: {firstScene}");
            }
            
            // Additional loaded scenes (if any)
            var loadedScenes = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                loadedScenes.Add(SceneManager.GetSceneAt(i));
            }
            
            if (loadedScenes.Count > 1)
            {
                analysis.AppendLine($"   Currently Loaded Scenes: {loadedScenes.Count}");
                foreach (var scene in loadedScenes)
                {
                    string activeIndicator = scene == currentScene ? "  (ACTIVE)" : string.Empty;
                    analysis.AppendLine($"     - {scene.name}{activeIndicator}");
                }
            }
        }
        
        // Critical systems section removed for general-purpose scope
        
        // UI System analysis removed for general-purpose scope

        // XR/AR diagnostics removed for general-purpose scope

        // UI depth and occlusion analysis removed for general-purpose scope

        private static string GetOwningCanvasName(Transform t)
        {
            if (t == null) return "<none>";
            var canvas = t.GetComponentInParent<Canvas>(true);
            return canvas != null ? canvas.gameObject.name : "<no-canvas>";
        }

        private static string GetTransformPath(Transform t)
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

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            var invalid = System.IO.Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (var ch in name)
            {
                sb.Append(invalid.Contains(ch) ? '_' : ch);
            }
            return sb.ToString().Replace(' ', '_');
        }
        
        private static void AnalyzeCompleteHierarchy(StringBuilder analysis, List<string> automaticNotes, bool doDeepPrefab, List<string> deepPrefabNotes, HashSet<string> analyzedPrefabs)
        {
            analysis.AppendLine("\nCOMPLETE SCENE HIERARCHY");
            analysis.AppendLine("-".PadRight(40, '-'));
            
            var rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();
            analysis.AppendLine($"Root GameObjects: {rootObjects.Length}");
            analysis.AppendLine("");
            
            foreach (var rootObj in rootObjects)
            {
                AnalyzeGameObjectRecursive(rootObj, analysis, 0, automaticNotes, doDeepPrefab, deepPrefabNotes, analyzedPrefabs);
            }
        }
        
        private static void AnalyzeGameObjectRecursive(GameObject obj, StringBuilder analysis, int depth, List<string> automaticNotes, bool doDeepPrefab, List<string> deepPrefabNotes, HashSet<string> analyzedPrefabs)
        {
            if (obj == null) return;
            
            string indent = new string(' ', depth * 2);
            string icon = GetGameObjectIcon(obj);
            string status = "";
            
            if (Application.isPlaying)
            {
                status = obj.activeInHierarchy ? "[ACTIVE]" : "[INACTIVE]";
            }
            
            // Note disabled GameObject (only if disabled)
            if (!obj.activeInHierarchy)
            {
                automaticNotes.Add($"disabled gameobject: {GetTransformPath(obj.transform)}");
            }
            
            // Get key components
            var components = obj.GetComponents<Component>();
            var keyComponents = new List<string>();
            
            foreach (var comp in components)
            {
                if (comp == null) continue;
                
                string typeName = comp.GetType().Name;
                
                // Skip common Unity components, focus on custom ones
                if (!typeName.StartsWith("Transform") && 
                    !typeName.StartsWith("RectTransform") &&
                    !typeName.StartsWith("CanvasRenderer") &&
                    !typeName.StartsWith("GraphicRaycaster") &&
                    !typeName.StartsWith("Canvas") &&
                    !typeName.Contains("MeshRenderer") &&
                    !typeName.Contains("MeshFilter") &&
                    !typeName.Contains("Collider"))
                {
                    keyComponents.Add(typeName);
                }
                
                // Note disabled component (only if disabled)
                if (IsComponentDisabled(comp))
                {
                    string path = GetTransformPath(obj.transform);
                    automaticNotes.Add($"disabled component: {typeName} @ {path}");
                }
            }
            
            string componentsStr = keyComponents.Count > 0 ? 
                $" [{string.Join(", ", keyComponents)}]" : "";
            
            string inlineHint = string.Empty;
            if (doDeepPrefab)
            {
                try
                {
                    var prefabRoot = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(obj);
                    if (prefabRoot != null)
                    {
                        string prefabAssetPath = AssetDatabase.GetAssetPath(prefabRoot);
                        if (!string.IsNullOrEmpty(prefabAssetPath) && prefabAssetPath.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                        {
                            var prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
                            if (prefabAsset != null)
                            {
                                string prefabGuid = AssetDatabase.AssetPathToGUID(prefabAssetPath);
                                string nameForHint = prefabAsset.name;
                                string hintedFile = $"PREFAB_ANALYSIS_{SanitizeFileName(nameForHint)}_{prefabGuid}.txt";
                                inlineHint = $" -> see Prefab Analysis/{hintedFile}";
                            }
                        }
                    }
                }
                catch { }
            }
            analysis.AppendLine($"{indent}{icon} {obj.name}{componentsStr} {status}{inlineHint}");

            // Transform values (world and local)
            var t = obj.transform;
            var wp = t.position; var wr = t.rotation.eulerAngles; var ws = t.lossyScale;
            var lp = t.localPosition; var lr = t.localRotation.eulerAngles; var ls = t.localScale;
            analysis.AppendLine($"{indent}  transform (world): pos=({wp.x:F2},{wp.y:F2},{wp.z:F2}) rot=({wr.x:F1},{wr.y:F1},{wr.z:F1}) scale=({ws.x:F2},{ws.y:F2},{ws.z:F2})");
            analysis.AppendLine($"{indent}  transform (local): pos=({lp.x:F2},{lp.y:F2},{lp.z:F2}) rot=({lr.x:F1},{lr.y:F1},{lr.z:F1}) scale=({ls.x:F2},{ls.y:F2},{ls.z:F2})");
            
            // UI: RawImage details
            try
            {
                var rawImage = obj.GetComponent<RawImage>();
                if (rawImage != null)
                {
                    analysis.AppendLine($"{indent}  ui: RawImage");
                    string texSummary = FormatTextureSummary(rawImage.texture);
                    analysis.AppendLine($"{indent}    texture: {texSummary}");
                    analysis.AppendLine($"{indent}    color: {FormatColor(rawImage.color)}");
                    var mat = rawImage.material;
                    if (mat != null)
                    {
                        string shaderName = mat.shader != null ? mat.shader.name : "<no-shader>";
                        analysis.AppendLine($"{indent}    material: {mat.name} (shader={shaderName})");
                    }
                    else
                    {
                        analysis.AppendLine($"{indent}    material: <none>");
                    }
                    analysis.AppendLine($"{indent}    raycastTarget: {rawImage.raycastTarget}");
                    analysis.AppendLine($"{indent}    maskable: {rawImage.maskable}");
                    var uv = rawImage.uvRect;
                    analysis.AppendLine($"{indent}    uvRect: x={uv.x:F3} y={uv.y:F3} w={uv.width:F3} h={uv.height:F3}");
                }
            }
            catch { }
            
            // Deep prefab analysis: if this GameObject is part of a prefab instance, analyze its source prefab once
            if (doDeepPrefab)
            {
                try
                {
                    var prefabRoot = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(obj);
                    if (prefabRoot != null)
                    {
                        string prefabAssetPath = AssetDatabase.GetAssetPath(prefabRoot);
                        if (!string.IsNullOrEmpty(prefabAssetPath) && prefabAssetPath.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                        {
                            if (!analyzedPrefabs.Contains(prefabAssetPath))
                            {
                                var prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
                                if (prefabAsset != null)
                                {
                                    string reportPath = PrefabIntelligenceAnalyzer.AnalyzeAndWritePrefab(prefabAsset);
                                    if (!string.IsNullOrEmpty(reportPath))
                                    {
                                        analyzedPrefabs.Add(prefabAssetPath);
                                        string fileName = System.IO.Path.GetFileName(reportPath);
                                        deepPrefabNotes.Add($"Prefab '{prefabAsset.name}' referenced by {GetTransformPath(obj.transform)} → report: Magic AI Wingman/Prefab Analysis/{fileName}");
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            // Detailed script component dump (serialized/public fields)
            foreach (var comp in components)
            {
                if (comp == null) continue;
                if (!IsCustomScriptComponent(comp)) continue;
                
                var type = comp.GetType();
                analysis.AppendLine($"{indent}  script: {type.Name}");
                // Inline disabled components summary
                if (IsComponentDisabled(comp))
                {
                    analysis.AppendLine($"{indent}    (disabled)");
                }
                
                var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var field in fields)
                {
                    if (!ShouldIncludeField(field)) continue;
                    string valueStr;
                    try
                    {
                        object val = field.GetValue(comp);
                        valueStr = FormatFieldValue(val);
                        // Deep analysis: if field references a prefab or ScriptableObject asset, analyze it
                        if (doDeepPrefab && val is UnityEngine.Object uo)
                        {
                            string assetPath = AssetDatabase.GetAssetPath(uo);
                            if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                            {
                                if (!analyzedPrefabs.Contains(assetPath))
                                {
                                    var prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                                    if (prefabAsset != null)
                                    {
                                        string reportPath = PrefabIntelligenceAnalyzer.AnalyzeAndWritePrefab(prefabAsset);
                                        if (!string.IsNullOrEmpty(reportPath))
                                        {
                                            analyzedPrefabs.Add(assetPath);
                                            string fileName = System.IO.Path.GetFileName(reportPath);
                                            deepPrefabNotes.Add($"Field '{field.Name}' on {GetTransformPath(obj.transform)} references prefab '{prefabAsset.name}' → report: Magic AI Wingman/Prefab Analysis/{fileName}");
                                        }
                                    }
                                }
                            }
                            else if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase))
                            {
                                var so = uo as ScriptableObject;
                                if (so != null)
                                {
                                    try
                                    {
                                            var soReport = ScriptableObjectIntelligenceAnalyzer.AnalyzeAndWriteScriptableObject(so, "scene");
                                        if (!string.IsNullOrEmpty(soReport))
                                        {
                                            string fileName = System.IO.Path.GetFileName(soReport);
                                            deepPrefabNotes.Add($"Field '{field.Name}' on {GetTransformPath(obj.transform)} references ScriptableObject '{so.name}' → report: Magic AI Wingman/ScriptableObject Analysis/{fileName}");
                                        }
                                    }
                                    catch { }
                                }
                            }
                        }
                    }
                    catch
                    {
                        valueStr = "<unavailable>";
                    }
                    analysis.AppendLine($"{indent}    - {field.Name}: {valueStr}");
                }
            }
            
            // Recurse through all children (no depth limit)
            for (int i = 0; i < obj.transform.childCount; i++)
            {
                var child = obj.transform.GetChild(i).gameObject;
                AnalyzeGameObjectRecursive(child, analysis, depth + 1, automaticNotes, doDeepPrefab, deepPrefabNotes, analyzedPrefabs);
            }
        }
        
        private static bool IsCustomScriptComponent(Component comp)
        {
            if (!(comp is MonoBehaviour)) return false;
            var type = comp.GetType();
            string ns = type.Namespace ?? string.Empty;
            if (ns.StartsWith("UnityEngine")) return false;
            if (ns.StartsWith("UnityEditor")) return false;
            if (ns.StartsWith("Unity.")) return false;
            if (ns.StartsWith("TMPro")) return false;
            if (ns.StartsWith("UnityEngine.UI")) return false;
            return true;
        }
        
        private static bool ShouldIncludeField(FieldInfo field)
        {
            if (field == null) return false;
            if (field.IsStatic) return false;
            bool isPublic = field.IsPublic;
            bool isSerializedPrivate = field.GetCustomAttributes(typeof(SerializeField), true).Length > 0;
            if (!(isPublic || isSerializedPrivate)) return false;
            var decl = field.DeclaringType;
            if (decl == typeof(MonoBehaviour) || decl == typeof(Behaviour) || decl == typeof(Component)) return false;
            return true;
        }
        
        private static bool TryGetPropertyValue(object source, string propertyName, out object value)
        {
            value = null;
            if (source == null || string.IsNullOrEmpty(propertyName)) return false;
            try
            {
                var prop = source.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
                if (prop == null) return false;
                value = prop.GetValue(source, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string FormatFieldValue(object value)
        {
            if (value == null) return "NULL ❌";
            if (value is UnityEngine.Object uo)
            {
                return uo == null ? "NULL ❌" : $"{uo.name} ({uo.GetType().Name})";
            }
            if (value is string s)
            {
                return s == null ? "NULL ❌" : $"\"{s}\"";
            }
            if (value is IList list)
            {
                int count = list.Count;
                int preview = Math.Min(count, 3);
                var items = new List<string>(preview);
                for (int i = 0; i < preview; i++)
                {
                    items.Add(FormatSimpleValue(list[i]));
                }
                string previewStr = preview > 0 ? $"[{string.Join(", ", items)}]" : "[]";
                return $"{previewStr} (Count={count})";
            }
            return value.ToString();
        }
        
        private static string FormatSimpleValue(object value)
        {
            if (value == null) return "NULL";
            if (value is UnityEngine.Object uo)
            {
                return uo == null ? "NULL" : uo.name;
            }
            return value.ToString();
        }

        private static Vector3 ReadLinearVelocity(Rigidbody rigidbody)
        {
            if (rigidbody == null) return Vector3.zero;
            try
            {
                var property = typeof(Rigidbody).GetProperty("linearVelocity", BindingFlags.Public | BindingFlags.Instance);
                if (property != null && property.PropertyType == typeof(Vector3))
                {
                    return (Vector3)property.GetValue(rigidbody, null);
                }
            }
            catch { }
            return rigidbody.linearVelocity;
        }

        private static Vector2 ReadLinearVelocity(Rigidbody2D rigidbody)
        {
            if (rigidbody == null) return Vector2.zero;
            try
            {
                var property = typeof(Rigidbody2D).GetProperty("linearVelocity", BindingFlags.Public | BindingFlags.Instance);
                if (property != null && property.PropertyType == typeof(Vector2))
                {
                    return (Vector2)property.GetValue(rigidbody, null);
                }
            }
            catch { }
            return rigidbody.linearVelocity;
        }
        
        private static string FormatColor(Color c)
        {
            return $"rgba({c.r:F3},{c.g:F3},{c.b:F3},{c.a:F3})";
        }

        private static string FormatTextureSummary(Texture tex)
        {
            if (tex == null) return "<none>";
            try
            {
                var rt = tex as RenderTexture;
                if (rt != null)
                {
                    return $"{tex.name} (RenderTexture {rt.width}x{rt.height} fmt={rt.graphicsFormat})";
                }
                var t2d = tex as Texture2D;
                if (t2d != null)
                {
                    return $"{tex.name} (Texture2D {t2d.width}x{t2d.height} fmt={t2d.format})";
                }
                return $"{tex.name} ({tex.GetType().Name})";
            }
            catch
            {
                return $"{tex.name} ({tex.GetType().Name})";
            }
        }
        
        private static string GetGameObjectIcon(GameObject obj)
        {
            // Determine icon based on components or name
            if (obj.GetComponent<Canvas>()) return "[Canvas]";
            if (obj.GetComponent<Camera>()) return "[Camera]";
            if (obj.GetComponent<Light>()) return "[Light]";
            if (obj.GetComponent<AudioSource>()) return "[Audio]";
            if (obj.GetComponent<Rigidbody>()) return "[Rigidbody]";
            if (obj.GetComponent<Collider>()) return "[Collider]";
            if (obj.GetComponent<Button>()) return "[Button]";
            if (obj.GetComponent<TMP_Text>() || obj.GetComponent<Text>()) return "[Text]";
            if (obj.GetComponent<RawImage>()) return "[RawImage]";
            if (obj.GetComponent<Image>()) return "[Image]";
            if (obj.GetComponent<Slider>()) return "[Slider]";
            
            // Custom components
            if (obj.name.Contains("Plane") || obj.name.Contains("plane")) return "[Plane]";
            if (obj.name.Contains("UI") || obj.name.Contains("Canvas")) return "[UI]";
            if (obj.name.Contains("Manager")) return "[Manager]";
            if (obj.name.Contains("Logic")) return "[Logic]";
            if (obj.name.Contains("Effect") || obj.name.Contains("Particle")) return "[VFX]";
            if (obj.name.Contains("Network")) return "[Network]";
            if (obj.name.Contains("Bot")) return "[Bot]";
            if (obj.name.Contains("Health")) return "[Health]";
            if (obj.name.Contains("Points") || obj.name.Contains("Score")) return "[Score]";
            if (obj.name.Contains("Timer") || obj.name.Contains("Count")) return "[Timer]";
            if (obj.name.Contains("Orb")) return "[Orb]";
            if (obj.name.Contains("Power")) return "[Power]";
            
            return "[Object]"; // Default
        }
        
        private static void AnalyzePerformanceAndHealth(StringBuilder analysis)
        {
            analysis.AppendLine("\nPERFORMANCE & HEALTH");
            analysis.AppendLine("-".PadRight(40, '-'));
            
            var allObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            analysis.AppendLine($"Total GameObjects: {allObjects.Length}");
            
            var allComponents = UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            analysis.AppendLine($"Total Components: {allComponents.Length}");
            
            // Missing references check
            int missingReferences = 0;
            var monoBehaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var mb in monoBehaviours)
            {
                if (mb == null)
                {
                    missingReferences++;
                }
            }
            
            analysis.AppendLine($"Missing References: {missingReferences}");
            
            if (Application.isPlaying)
            {
                analysis.AppendLine($"FPS: {(1.0f / Time.deltaTime):F1}");
                analysis.AppendLine($"Time Scale: {Time.timeScale}");
            }
        }

        private static class SceneReportBuilder
        {
            public static MagicWingmanSceneReportEnvelope Build(Scene scene, DateTime generatedAt, bool isManual, bool isRuntime, string triggerOverride)
            {
                var envelope = new MagicWingmanSceneReportEnvelope();
                envelope.metadata.reportType = "scene";
                envelope.metadata.name = scene.name;
                envelope.metadata.guid = GetSceneGuid(scene);
                envelope.metadata.assetPath = scene.path;
                envelope.metadata.generatedAt = generatedAt.ToString("o");
                envelope.metadata.unityVersion = Application.unityVersion;
                envelope.metadata.projectVersion = MagicWingmanReportUtils.ReadProjectVersion();
                envelope.metadata.lightshipVersion = MagicWingmanReportUtils.ReadLightshipVersion();
                envelope.metadata.trigger = string.IsNullOrEmpty(triggerOverride) ? DetermineTrigger(isManual, isRuntime) : triggerOverride;

                PopulateContext(envelope.data, scene);
                PopulateHierarchy(envelope.data, scene);
                PopulateComponentSummary(envelope.data);
                PopulateSceneLists(envelope.data, scene);

                envelope.metadata.hash = MagicWingmanReportUtils.ComputeStableHash(JsonUtility.ToJson(envelope.data));
                return envelope;
            }

            public static MagicWingmanReportDelta ComputeDelta(MagicWingmanSceneReportEnvelope current, MagicWingmanSceneReportEnvelope previous)
            {
                var delta = new MagicWingmanReportDelta();
                if (current == null || current.data == null)
                {
                    delta.hasChanges = false;
                    return delta;
                }

                delta.currentHash = current.metadata != null ? current.metadata.hash : string.Empty;
                if (previous != null && previous.metadata != null)
                {
                    delta.previousHash = previous.metadata.hash;
                }

                if (previous == null || previous.data == null)
                {
                    delta.addedGameObjects.AddRange(current.data.hierarchy.Select(n => n.path));
                    delta.addedComponents.AddRange(GetComponentSignatures(current.data.hierarchy));
                    delta.hasChanges = true;
                    return delta;
                }

                var currentPaths = new HashSet<string>(current.data.hierarchy.Select(n => n.path));
                var previousPaths = new HashSet<string>(previous.data.hierarchy.Select(n => n.path));
                delta.addedGameObjects.AddRange(currentPaths.Except(previousPaths).OrderBy(s => s));
                delta.removedGameObjects.AddRange(previousPaths.Except(currentPaths).OrderBy(s => s));

                var currentComponents = new HashSet<string>(GetComponentSignatures(current.data.hierarchy));
                var previousComponents = new HashSet<string>(GetComponentSignatures(previous.data.hierarchy));
                delta.addedComponents.AddRange(currentComponents.Except(previousComponents).OrderBy(s => s));
                delta.removedComponents.AddRange(previousComponents.Except(currentComponents).OrderBy(s => s));

                delta.hasChanges =
                    delta.addedGameObjects.Count > 0 ||
                    delta.removedGameObjects.Count > 0 ||
                    delta.addedComponents.Count > 0 ||
                    delta.removedComponents.Count > 0 ||
                    !string.Equals(delta.currentHash, delta.previousHash, StringComparison.Ordinal);

                return delta;
            }

            public static string GetSceneGuid(Scene scene)
            {
                if (!scene.IsValid()) return string.Empty;
                if (string.IsNullOrEmpty(scene.path)) return string.Empty;
                return AssetDatabase.AssetPathToGUID(scene.path);
            }

            private static string DetermineTrigger(bool isManual, bool isRuntime)
            {
                if (isManual)
                {
                    return isRuntime ? "manual-playmode" : "manual-editor";
                }
                return isRuntime ? "auto-playmode" : "auto-editor";
            }

            private static IEnumerable<string> GetComponentSignatures(IEnumerable<MagicWingmanPrefabNode> nodes)
            {
                foreach (var node in nodes)
                {
                    if (node.components == null) continue;
                    foreach (var comp in node.components)
                    {
                        yield return $"{node.path}:{comp.typeName}";
                    }
                }
            }

            private static void PopulateContext(MagicWingmanSceneReport report, Scene scene)
            {
                if (report == null || !scene.IsValid()) return;
                var context = report.context;
                context.path = scene.path;
                context.buildIndex = scene.buildIndex;
                context.isLoaded = scene.isLoaded;

                var roots = scene.GetRootGameObjects();
                int goCount = 0;
                int componentCount = 0;
                int missingScripts = 0;
                foreach (var root in roots)
                {
                    if (root == null) continue;
                    foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr == null) continue;
                        goCount++;
                        foreach (var comp in tr.gameObject.GetComponents<Component>())
                        {
                            componentCount++;
                            if (comp == null) missingScripts++;
                        }
                    }
                }
                context.totalGameObjects = goCount;
                context.totalComponents = componentCount;
                context.missingScripts = missingScripts;
            }

            private static void PopulateHierarchy(MagicWingmanSceneReport report, Scene scene)
            {
                if (report == null || !scene.IsValid()) return;
                var nodes = new List<MagicWingmanPrefabNode>();
                var guid = GetSceneGuid(scene);
                var roots = scene.GetRootGameObjects();
                foreach (var root in roots)
                {
                    if (root == null) continue;
                    Traverse(root.transform, guid, nodes);
                }
                report.hierarchy = nodes;
            }

            private static void Traverse(Transform transform, string sceneGuid, List<MagicWingmanPrefabNode> nodes)
            {
                if (transform == null) return;
                var go = transform.gameObject;
                var path = GetTransformPath(transform);
                var node = new MagicWingmanPrefabNode
                {
                    path = path,
                    name = go.name,
                    stableId = string.IsNullOrEmpty(sceneGuid) ? path : ($"{sceneGuid}:{path}"),
                    activeSelf = go.activeSelf,
                    activeInHierarchy = go.activeInHierarchy,
                    tag = go.tag,
                    layer = LayerMask.LayerToName(go.layer)
                };

                foreach (var comp in go.GetComponents<Component>())
                {
                    if (comp == null)
                    {
                        node.hasMissingScripts = true;
                        continue;
                    }

                    var type = comp.GetType();
                    var info = new MagicWingmanPrefabComponentInfo
                    {
                        typeName = type.FullName,
                        enabled = ResolveEnabledState(comp),
                        editorOnly = type.Namespace != null && type.Namespace.StartsWith("UnityEditor", StringComparison.Ordinal)
                    };

                    if (comp is MonoBehaviour)
                    {
                        AppendFields(info.fields, comp);
                    }

                    AppendComponentProperties(info, comp);

                    node.components.Add(info);
                }

                nodes.Add(node);

                for (int i = 0; i < transform.childCount; i++)
                {
                    Traverse(transform.GetChild(i), sceneGuid, nodes);
                }
            }

            private static void AppendFields(List<MagicWingmanPrefabFieldInfo> list, Component component)
            {
                if (list == null || component == null) return;
                var fields = component.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var field in fields)
                {
                    if (!ShouldIncludeField(field)) continue;
                    try
                    {
                        var value = field.GetValue(component);
                        list.Add(new MagicWingmanPrefabFieldInfo
                        {
                            name = field.Name,
                            value = FormatFieldValue(value)
                        });
                    }
                    catch
                    {
                        list.Add(new MagicWingmanPrefabFieldInfo
                        {
                            name = field.Name,
                            value = "<unavailable>"
                        });
                    }
                }
            }

            private static void AppendComponentProperties(MagicWingmanPrefabComponentInfo info, Component component)
            {
                if (info == null || component == null) return;
                switch (component)
                {
                    case CharacterController characterController:
                        AppendCharacterControllerProperties(info, characterController);
                        break;
                    case Collider collider:
                        AppendColliderProperties(info, collider);
                        break;
                    case Collider2D collider2D:
                        AppendCollider2DProperties(info, collider2D);
                        break;
                    case Rigidbody rigidbody:
                        AppendRigidbodyProperties(info, rigidbody);
                        break;
                    case Rigidbody2D rigidbody2D:
                        AppendRigidbody2DProperties(info, rigidbody2D);
                        break;
                }
            }

            private static void AppendColliderProperties(MagicWingmanPrefabComponentInfo info, Collider collider)
            {
                if (info == null || collider == null) return;
                AddProperty(info, "isTrigger", collider.isTrigger);
                AddProperty(info, "material", collider.sharedMaterial);
                AddProperty(info, "contactOffset", collider.contactOffset);
                AddProperty(info, "boundsCenter", collider.bounds.center);
                AddProperty(info, "boundsSize", collider.bounds.size);
                if (collider.attachedRigidbody != null)
                {
                    AddProperty(info, "attachedRigidbody", collider.attachedRigidbody);
                }

                switch (collider)
                {
                    case BoxCollider boxCollider:
                        AddProperty(info, "center", boxCollider.center);
                        AddProperty(info, "size", boxCollider.size);
                        break;
                    case SphereCollider sphereCollider:
                        AddProperty(info, "center", sphereCollider.center);
                        AddProperty(info, "radius", sphereCollider.radius);
                        break;
                    case CapsuleCollider capsuleCollider:
                        AddProperty(info, "center", capsuleCollider.center);
                        AddProperty(info, "radius", capsuleCollider.radius);
                        AddProperty(info, "height", capsuleCollider.height);
                        AddProperty(info, "direction", capsuleCollider.direction);
                        break;
                    case MeshCollider meshCollider:
                        AddProperty(info, "convex", meshCollider.convex);
                        AddProperty(info, "sharedMesh", meshCollider.sharedMesh);
                        AddProperty(info, "cookingOptions", meshCollider.cookingOptions);
                        break;
                    case TerrainCollider terrainCollider:
                        AddProperty(info, "terrainData", terrainCollider.terrainData);
                        break;
                    case WheelCollider wheelCollider:
                        AddProperty(info, "radius", wheelCollider.radius);
                        AddProperty(info, "suspensionDistance", wheelCollider.suspensionDistance);
                        AddProperty(info, "forceAppPointDistance", wheelCollider.forceAppPointDistance);
                        AddProperty(info, "mass", wheelCollider.mass);
                        AddProperty(info, "center", wheelCollider.center);
                        break;
                }
            }

            private static void AppendCollider2DProperties(MagicWingmanPrefabComponentInfo info, Collider2D collider)
            {
                if (info == null || collider == null) return;
                AddProperty(info, "isTrigger", collider.isTrigger);
                AddProperty(info, "usedByComposite", collider.usedByComposite);
                AddProperty(info, "usedByEffector", collider.usedByEffector);
                AddProperty(info, "offset", collider.offset);
                AddProperty(info, "density", collider.density);
                AddProperty(info, "sharedMaterial", collider.sharedMaterial);

                switch (collider)
                {
                    case BoxCollider2D boxCollider2D:
                        AddProperty(info, "size", boxCollider2D.size);
                        AddProperty(info, "edgeRadius", boxCollider2D.edgeRadius);
                        break;
                    case CircleCollider2D circleCollider2D:
                        AddProperty(info, "radius", circleCollider2D.radius);
                        break;
                    case CapsuleCollider2D capsuleCollider2D:
                        AddProperty(info, "size", capsuleCollider2D.size);
                        AddProperty(info, "direction", capsuleCollider2D.direction);
                        break;
                    case PolygonCollider2D polygonCollider2D:
                        AddProperty(info, "pathCount", polygonCollider2D.pathCount);
                        AddProperty(info, "pointCount", polygonCollider2D.GetTotalPointCount());
                        break;
                    case CompositeCollider2D compositeCollider2D:
                        AddProperty(info, "geometryType", compositeCollider2D.geometryType);
                        AddProperty(info, "generationType", compositeCollider2D.generationType);
                        AddProperty(info, "vertexDistance", compositeCollider2D.vertexDistance);
                        break;
                    case EdgeCollider2D edgeCollider2D:
                        AddProperty(info, "pointCount", edgeCollider2D.pointCount);
                        AddProperty(info, "edgeRadius", edgeCollider2D.edgeRadius);
                        break;
                    case TilemapCollider2D tilemapCollider2D:
                        if (TryGetPropertyValue(tilemapCollider2D, "autoTiling", out var autoTiling))
                        {
                            AddProperty(info, "autoTiling", autoTiling);
                        }
                        if (TryGetPropertyValue(tilemapCollider2D, "extrusionFactor", out var extrusionFactor))
                        {
                            AddProperty(info, "extrusionFactor", extrusionFactor);
                        }
                        break;
                }
            }

            private static void AppendRigidbodyProperties(MagicWingmanPrefabComponentInfo info, Rigidbody rigidbody)
            {
                if (info == null || rigidbody == null) return;
                AddProperty(info, "mass", rigidbody.mass);
                AddProperty(info, "linearDamping", TryGetLinearDamping(rigidbody));
                AddProperty(info, "angularDamping", TryGetAngularDamping(rigidbody));
                AddProperty(info, "drag", rigidbody.linearDamping);
                AddProperty(info, "angularDrag", rigidbody.angularDamping);
                AddProperty(info, "useGravity", rigidbody.useGravity);
                AddProperty(info, "isKinematic", rigidbody.isKinematic);
                AddProperty(info, "interpolation", rigidbody.interpolation);
                AddProperty(info, "collisionDetection", rigidbody.collisionDetectionMode);
                AddProperty(info, "constraints", rigidbody.constraints);
                AddProperty(info, "detectCollisions", rigidbody.detectCollisions);
                if (TryGetPropertyValue(rigidbody, "sleepMode", out var sleepMode))
                {
                    AddProperty(info, "sleepMode", sleepMode);
                }
                AddProperty(info, "solverIterations", rigidbody.solverIterations);
                AddProperty(info, "solverVelocityIterations", rigidbody.solverVelocityIterations);
                AddProperty(info, "maxAngularVelocity", rigidbody.maxAngularVelocity);
                AddProperty(info, "maxDepenetrationVelocity", rigidbody.maxDepenetrationVelocity);
                AddProperty(info, "centerOfMass", rigidbody.centerOfMass);
                AddProperty(info, "inertiaTensor", rigidbody.inertiaTensor);
                AddProperty(info, "inertiaTensorRotation", rigidbody.inertiaTensorRotation);
                AddProperty(info, "velocity", ReadLinearVelocity(rigidbody));
                AddProperty(info, "angularVelocity", rigidbody.angularVelocity);
            }

            private static void AppendRigidbody2DProperties(MagicWingmanPrefabComponentInfo info, Rigidbody2D rigidbody2D)
            {
                if (info == null || rigidbody2D == null) return;
                AddProperty(info, "bodyType", rigidbody2D.bodyType);
                AddProperty(info, "simulated", rigidbody2D.simulated);
                AddProperty(info, "useAutoMass", rigidbody2D.useAutoMass);
                AddProperty(info, "mass", rigidbody2D.mass);
                AddProperty(info, "drag", rigidbody2D.linearDamping);
                AddProperty(info, "angularDrag", rigidbody2D.angularDamping);
                AddProperty(info, "gravityScale", rigidbody2D.gravityScale);
                AddProperty(info, "interpolation", rigidbody2D.interpolation);
                if (TryGetPropertyValue(rigidbody2D, "sleepMode", out var sleepMode2D))
                {
                    AddProperty(info, "sleepMode", sleepMode2D);
                }
                AddProperty(info, "collisionDetection", rigidbody2D.collisionDetectionMode);
                AddProperty(info, "constraints", rigidbody2D.constraints);
                AddProperty(info, "freezeRotation", rigidbody2D.freezeRotation);
                AddProperty(info, "sharedMaterial", rigidbody2D.sharedMaterial);
                AddProperty(info, "velocity", ReadLinearVelocity(rigidbody2D));
                AddProperty(info, "angularVelocity", rigidbody2D.angularVelocity);
                AddProperty(info, "centerOfMass", rigidbody2D.centerOfMass);
                AddProperty(info, "inertia", rigidbody2D.inertia);
            }

            private static void AppendCharacterControllerProperties(MagicWingmanPrefabComponentInfo info, CharacterController controller)
            {
                if (info == null || controller == null) return;
                AddProperty(info, "center", controller.center);
                AddProperty(info, "radius", controller.radius);
                AddProperty(info, "height", controller.height);
                AddProperty(info, "slopeLimit", controller.slopeLimit);
                AddProperty(info, "stepOffset", controller.stepOffset);
                AddProperty(info, "skinWidth", controller.skinWidth);
                AddProperty(info, "minMoveDistance", controller.minMoveDistance);
                AddProperty(info, "detectCollisions", controller.detectCollisions);
                AddProperty(info, "enableOverlapRecovery", controller.enableOverlapRecovery);
            }

            private static void AddProperty(MagicWingmanPrefabComponentInfo info, string name, object value)
            {
                if (info == null || info.properties == null || string.IsNullOrEmpty(name)) return;
                string formatted;
                try
                {
                    formatted = FormatFieldValue(value);
                }
                catch
                {
                    formatted = "<unavailable>";
                }
                info.properties.Add(new MagicWingmanPrefabComponentProperty
                {
                    name = name,
                    value = formatted
                });
            }

            private static object TryGetLinearDamping(Rigidbody rigidbody)
            {
                try
                {
                    var property = typeof(Rigidbody).GetProperty("linearDamping", BindingFlags.Public | BindingFlags.Instance);
                    if (property != null && property.PropertyType == typeof(float))
                    {
                        return property.GetValue(rigidbody, null);
                    }
                }
                catch { }
                return rigidbody.linearDamping;
            }

            private static object TryGetAngularDamping(Rigidbody rigidbody)
            {
                try
                {
                    var property = typeof(Rigidbody).GetProperty("angularDamping", BindingFlags.Public | BindingFlags.Instance);
                    if (property != null && property.PropertyType == typeof(float))
                    {
                        return property.GetValue(rigidbody, null);
                    }
                }
                catch { }
                return rigidbody.angularDamping;
            }

            private static bool ResolveEnabledState(Component component)
            {
                if (component == null) return false;
                switch (component)
                {
                    case Collider collider:
                        return collider.enabled;
                    case Collider2D collider2D:
                        return collider2D.enabled;
                    case Renderer renderer:
                        return renderer.enabled;
                    case Behaviour behaviour:
                        return behaviour.enabled;
                }

                var prop = component.GetType().GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.PropertyType == typeof(bool))
                {
                    try
                    {
                        return (bool)prop.GetValue(component, null);
                    }
                    catch { }
                }

                return true;
            }

            private static void PopulateComponentSummary(MagicWingmanSceneReport report)
            {
                if (report == null || report.hierarchy == null) return;
                var counts = new Dictionary<string, int>();
                foreach (var node in report.hierarchy)
                {
                    if (node.components == null) continue;
                    foreach (var comp in node.components)
                    {
                        if (string.IsNullOrEmpty(comp.typeName)) continue;
                        string shortName = comp.typeName.Substring(comp.typeName.LastIndexOf('.') + 1);
                        if (!counts.ContainsKey(shortName)) counts[shortName] = 0;
                        counts[shortName]++;
                    }
                }

                report.componentSummary = counts
                    .Select(kv => new MagicWingmanKeyValue { key = kv.Key, value = kv.Value })
                    .OrderByDescending(kv => kv.value)
                    .ThenBy(kv => kv.key)
                    .ToList();
            }

            private static void PopulateSceneLists(MagicWingmanSceneReport report, Scene activeScene)
            {
                if (report == null) return;

                var loaded = new List<string>();
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    string marker = scene == activeScene ? " (active)" : string.Empty;
                    loaded.Add(string.IsNullOrEmpty(scene.name) ? "<unnamed>" : scene.name + marker);
                }
                report.loadedScenes = loaded;

                var build = new List<string>();
                var buildScenes = EditorBuildSettings.scenes;
                for (int i = 0; i < buildScenes.Length; i++)
                {
                    var info = buildScenes[i];
                    string name = Path.GetFileNameWithoutExtension(info.path);
                    build.Add($"[{i}] {name} ({(info.enabled ? "enabled" : "disabled")})");
                }
                report.buildScenes = build;
            }
        }

		private static bool IsComponentDisabled(Component component)
		{
			if (component == null) return false;
			// Behaviour has enabled flag
			var behaviour = component as Behaviour;
			if (behaviour != null)
			{
				if (!behaviour.enabled) return true;
			}
			// Renderer and Collider enabled flags when not deriving from Behaviour in some cases
			var renderer = component as Renderer;
			if (renderer != null)
			{
				if (!renderer.enabled) return true;
			}
			var collider = component as Collider;
			if (collider != null)
			{
				if (!collider.enabled) return true;
			}
			// Check common UI components
			var graphic = component as UnityEngine.UI.Graphic;
			if (graphic != null)
			{
				if (!graphic.enabled) return true;
			}
			// Fallback via reflection for components exposing "enabled" bool
			try
			{
				var prop = component.GetType().GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance);
				if (prop != null && prop.PropertyType == typeof(bool))
				{
					bool val = (bool)prop.GetValue(component, null);
					if (!val) return true;
				}
			}
			catch { }
			return false;
		}
    }
}
