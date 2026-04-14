using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace AirCade.Editor
{
    public class PrefabIntelligenceAnalyzer : EditorWindow
    {
        private readonly List<GameObject> _prefabAssets = new List<GameObject>();

        // Menu moved into MagicIntelligenceWindow
        //[MenuItem("AirCade/Scene Intelligence/Analyze Prefabs...")]
        public static void OpenWindow()
        {
            var window = GetWindow<PrefabIntelligenceAnalyzer>(true, "Prefab Intelligence Analyzer");
            window.minSize = new Vector2(520, 360);
            window.Show();
        }

        //[MenuItem("AirCade/Scene Intelligence/Analyze Selected Prefabs")] 
        public static void AnalyzeSelectedPrefabs()
        {
            var selected = Selection.objects
                .Select(o => AssetDatabase.GetAssetPath(o))
                .Where(p => !string.IsNullOrEmpty(p) && p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p))
                .Where(go => go != null)
                .Distinct()
                .ToList();

            if (selected.Count == 0)
            {
                UnityEngine.Debug.LogWarning("No prefab assets selected.");
                return;
            }

            foreach (var prefab in selected)
            {
                try
                {
                    AnalyzeAndWritePrefab(prefab);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogError($"Prefab analysis failed for {prefab.name}: {e.Message}");
                }
            }

            AssetDatabase.Refresh();
            UnityEngine.Debug.Log($"Analyzed {selected.Count} prefab(s). Reports written to Assets/...");
        }

        private void OnGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("AIRCADE PREFAB INTELLIGENCE", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Drag one or more prefab assets below and click Analyze.", MessageType.Info);

            DrawDropArea();

            EditorGUILayout.Space();
            DrawPrefabList();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Analyze", GUILayout.Height(32)))
                {
                    RunAnalysis();
                }
                if (GUILayout.Button("Clear", GUILayout.Height(32), GUILayout.Width(100)))
                {
                    _prefabAssets.Clear();
                }
                if (GUILayout.Button("Open Assets Folder", GUILayout.Height(32), GUILayout.Width(170)))
                {
                    Application.OpenURL("file://" + Application.dataPath);
                }
            }
        }

        private void DrawDropArea()
        {
            Rect dropArea = GUILayoutUtility.GetRect(0.0f, 80.0f, GUILayout.ExpandWidth(true));
            GUI.Box(dropArea, "Drag & Drop Prefabs Here");

            Event evt = Event.current;
            if (!dropArea.Contains(evt.mousePosition)) return;

            switch (evt.type)
            {
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        foreach (var obj in DragAndDrop.objectReferences)
                        {
                            TryAddPrefab(obj);
                        }
                    }
                    Event.current.Use();
                    break;
            }
        }

        private void DrawPrefabList()
        {
            EditorGUILayout.LabelField($"Queued Prefabs: {_prefabAssets.Count}");
            EditorGUILayout.Space(2);

            if (_prefabAssets.Count == 0)
            {
                EditorGUILayout.HelpBox("No prefabs queued.", MessageType.None);
                return;
            }

            for (int i = 0; i < _prefabAssets.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var newVal = (GameObject)EditorGUILayout.ObjectField(_prefabAssets[i], typeof(GameObject), false);
                    if (newVal != _prefabAssets[i])
                    {
                        if (newVal == null)
                        {
                            _prefabAssets.RemoveAt(i);
                            i--;
                            continue;
                        }
                        if (!IsPrefabAsset(newVal))
                        {
                            UnityEngine.Debug.LogWarning("Only prefab assets are allowed.");
                        }
                        else
                        {
                            _prefabAssets[i] = newVal;
                        }
                    }

                    if (GUILayout.Button("Remove", GUILayout.Width(80)))
                    {
                        _prefabAssets.RemoveAt(i);
                        i--;
                    }
                }
            }
        }

        private void RunAnalysis()
        {
            var valid = _prefabAssets.Where(p => p != null && IsPrefabAsset(p)).Distinct().ToList();
            if (valid.Count == 0)
            {
                UnityEngine.Debug.LogWarning("No valid prefabs to analyze.");
                return;
            }

            foreach (var prefab in valid)
            {
                try
                {
                    AnalyzeAndWritePrefab(prefab);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogError($"Prefab analysis failed for {prefab.name}: {e.Message}");
                }
            }

            AssetDatabase.Refresh();
            UnityEngine.Debug.Log($"Prefab analysis complete. Wrote {valid.Count} file(s) to Assets/.");
        }

        private static bool IsPrefabAsset(GameObject obj)
        {
            if (obj == null) return false;
            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path)) return false;
            return path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
        }

        private void TryAddPrefab(UnityEngine.Object obj)
        {
            if (obj == null) return;
            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) return;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) return;
            if (_prefabAssets.Any(p => AssetDatabase.GetAssetPath(p) == path)) return;
            _prefabAssets.Add(go);
        }

        public static string AnalyzeAndWritePrefab(GameObject prefabAsset, string trigger = "manual")
        {
            string prefabPath = AssetDatabase.GetAssetPath(prefabAsset);
            string prefabGuid = AssetDatabase.AssetPathToGUID(prefabPath);

            var generatedAt = DateTime.Now;

            GameObject root = null;
            string outputPath = null;
            string outputDir = Path.Combine(Application.dataPath, "Magic AI Wingman", "Prefab Analysis");
            string sanitizedName = SanitizeFileName(prefabAsset.name);
            string fileBaseName = $"PREFAB_ANALYSIS_{sanitizedName}_{prefabGuid}";
            string textPath = Path.Combine(outputDir, fileBaseName + ".txt");
            string jsonPath = Path.Combine(outputDir, fileBaseName + ".json");
            MagicWingmanPrefabReportEnvelope structuredReport = null;
            MagicWingmanPrefabReportEnvelope previousStructured = null;
            var capturedErrors = new List<string>();
            try
            {
                root = UnityEditor.PrefabUtility.LoadPrefabContents(prefabPath);

                var analysis = new StringBuilder();
                var automaticNotes = new List<string>();

                analysis.AppendLine("=".PadRight(80, '='));
                analysis.AppendLine("AIRCADE PREFAB INTELLIGENCE REPORT");
                analysis.AppendLine($"Prefab: {prefabAsset.name}");
                analysis.AppendLine($"Path: {prefabPath}");
                analysis.AppendLine($"GUID: {prefabGuid}");
                analysis.AppendLine($"Generated: {generatedAt:yyyy-MM-dd HH:mm:ss}");
                analysis.AppendLine($"Unity: {Application.unityVersion}");
                analysis.AppendLine($"Project Version: {MagicWingmanReportUtils.ReadProjectVersion()}");
                analysis.AppendLine($"Lightship: {MagicWingmanReportUtils.ReadLightshipVersion()}");
                analysis.AppendLine($"JSON: {"Magic AI Wingman/Prefab Analysis/" + fileBaseName}.json");
                analysis.AppendLine("=".PadRight(80, '='));
                analysis.AppendLine("For AI agents: parse the JSON companion for structured hierarchy, components, and cross references.");
                analysis.AppendLine("Use PrefabIntelligenceAPI.RefreshPrefabIndex() to script lookups.");

                AnalyzePrefabContext(analysis, root, prefabPath);
                AnalyzePrefabHierarchy(analysis, root, automaticNotes);
                AnalyzeComponentSummary(analysis, root);
                AnalyzeTagsAndLayers(analysis, root);

                analysis.AppendLine("\nAUTOMATIC NOTES");
                analysis.AppendLine("-".PadRight(40, '-'));
                foreach (var note in automaticNotes)
                {
                    analysis.AppendLine($" - {note}");
                }

                structuredReport = PrefabReportBuilder.Build(prefabAsset, prefabGuid, prefabPath, root, generatedAt, trigger);
                structuredReport.notes.AddRange(automaticNotes);

                if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

                if (File.Exists(jsonPath))
                {
                    try
                    {
                        previousStructured = JsonUtility.FromJson<MagicWingmanPrefabReportEnvelope>(File.ReadAllText(jsonPath));
                    }
                    catch (Exception ex)
                    {
                        capturedErrors.Add($"Failed to read previous prefab report: {ex.Message}");
                    }
                }

                structuredReport.delta = PrefabReportBuilder.ComputeDelta(structuredReport, previousStructured);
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
                outputPath = textPath;

                MagicWingmanReportUtils.UpdateIndex(new MagicWingmanReportIndexEntry
                {
                    reportType = "prefab",
                    name = prefabAsset.name,
                    guid = prefabGuid,
                    assetPath = prefabPath,
                    generatedAt = structuredReport.metadata.generatedAt,
                    jsonPath = MagicWingmanReportUtils.ToProjectRelativePath(jsonPath),
                    textPath = MagicWingmanReportUtils.ToProjectRelativePath(textPath),
                    trigger = structuredReport.metadata.trigger
                });
            }
            finally
            {
                if (root != null)
                {
                    UnityEditor.PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return outputPath;
        }

        private static void AnalyzePrefabContext(StringBuilder analysis, GameObject root, string prefabPath)
        {
            analysis.AppendLine("\nPREFAB CONTEXT");
            analysis.AppendLine("-".PadRight(40, '-'));

            var allObjects = root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).ToArray();
            var allComponents = root.GetComponentsInChildren<Component>(true);
            int missingScripts = 0;
            foreach (var go in allObjects)
            {
                var comps = go.GetComponents<Component>();
                foreach (var c in comps)
                {
                    if (c == null) missingScripts++;
                }
            }

            analysis.AppendLine($"Root: {root.name}");
            analysis.AppendLine($"Total GameObjects: {allObjects.Length}");
            analysis.AppendLine($"Total Components: {allComponents.Length}");
            analysis.AppendLine($"Missing Scripts: {missingScripts}");

            // Dependencies
            try
            {
                var deps = AssetDatabase.GetDependencies(prefabPath, true);
                analysis.AppendLine($"\nAsset Dependencies: {deps.Length}");
                foreach (var dep in deps)
                {
                    if (dep.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue; // omit source files for brevity
                    analysis.AppendLine($"   - {dep}");
                }
            }
            catch { }
        }

        private static void AnalyzePrefabHierarchy(StringBuilder analysis, GameObject root, List<string> automaticNotes)
        {
            analysis.AppendLine("\nPREFAB HIERARCHY");
            analysis.AppendLine("-".PadRight(40, '-'));

            AnalyzeGameObjectRecursive(root, analysis, 0, automaticNotes);
        }

        private static void AnalyzeGameObjectRecursive(GameObject obj, StringBuilder analysis, int depth, List<string> automaticNotes)
        {
            if (obj == null) return;

            string indent = new string(' ', depth * 2);
            string icon = GetGameObjectIcon(obj);

            if (!obj.activeSelf)
            {
                automaticNotes.Add($"disabled gameobject: {GetTransformPath(obj.transform)}");
            }

            var components = obj.GetComponents<Component>();
            var keyComponents = new List<string>();
            bool hasMissing = false;
            foreach (var comp in components)
            {
                if (comp == null)
                {
                    hasMissing = true;
                    continue;
                }

                string typeName = comp.GetType().Name;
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

                if (IsComponentDisabled(comp))
                {
                    string path = GetTransformPath(obj.transform);
                    automaticNotes.Add($"disabled component: {typeName} @ {path}");
                }
            }

            string componentsStr = keyComponents.Count > 0 ? $" [{string.Join(", ", keyComponents)}]" : "";
            string missingStr = hasMissing ? " (Missing Script)" : "";
            string status = obj.activeSelf ? "[ACTIVE]" : "[INACTIVE]";
            analysis.AppendLine($"{indent}{icon} {obj.name}{componentsStr}{missingStr} {status}");

            // Tag/Layer for filtering/collision debugging
            analysis.AppendLine($"{indent}  tag: {obj.tag}");
            analysis.AppendLine($"{indent}  layer: {LayerMask.LayerToName(obj.layer)} ({obj.layer})");

            foreach (var comp in components)
            {
                if (comp == null) continue;
                if (!IsCustomScriptComponent(comp)) continue;

                var type = comp.GetType();
                analysis.AppendLine($"{indent}  script: {type.Name}");

                var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var field in fields)
                {
                    if (!ShouldIncludeField(field)) continue;
                    string valueStr;
                    try
                    {
                        object val = field.GetValue(comp);
                        valueStr = FormatFieldValue(val);
                        // If a field on a MonoBehaviour references a ScriptableObject asset, also analyze it
                        if (val is UnityEngine.Object uo)
                        {
                            string assetPath = AssetDatabase.GetAssetPath(uo);
                            if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                            {
                                var so = uo as ScriptableObject;
                                if (so != null)
                                {
                                    try
                                    {
                                        var soReport = ScriptableObjectIntelligenceAnalyzer.AnalyzeAndWriteScriptableObject(so, "prefab");
                                        if (!string.IsNullOrEmpty(soReport))
                                        {
                                            string fileName = System.IO.Path.GetFileName(soReport);
                                            analysis.AppendLine($"{indent}      -> see ScriptableObject Analysis/{fileName}");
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

            // Built-in component details useful for physics/VFX debugging
            AppendBuiltInComponentDetails(analysis, obj, indent);

            for (int i = 0; i < obj.transform.childCount; i++)
            {
                var child = obj.transform.GetChild(i).gameObject;
                AnalyzeGameObjectRecursive(child, analysis, depth + 1, automaticNotes);
            }
        }

        private static void AnalyzeComponentSummary(StringBuilder analysis, GameObject root)
        {
            analysis.AppendLine("\nCOMPONENT SUMMARY");
            analysis.AppendLine("-".PadRight(40, '-'));

            var allComponents = root.GetComponentsInChildren<Component>(true);
            var counts = new Dictionary<string, int>();
            foreach (var comp in allComponents)
            {
                string key = comp == null ? "<Missing Script>" : comp.GetType().Name;
                if (!counts.ContainsKey(key)) counts[key] = 0;
                counts[key]++;
            }

            foreach (var kv in counts.OrderByDescending(k => k.Value).ThenBy(k => k.Key))
            {
                analysis.AppendLine($"   - {kv.Key}: {kv.Value}");
            }
        }

        private static void AnalyzeTagsAndLayers(StringBuilder analysis, GameObject root)
        {
            analysis.AppendLine("\nTAGS & LAYERS");
            analysis.AppendLine("-".PadRight(40, '-'));

            var usedTags = new HashSet<string>();
            var usedLayers = new HashSet<string>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                var go = t.gameObject;
                usedTags.Add(go.tag);
                usedLayers.Add(LayerMask.LayerToName(go.layer));
            }

            analysis.AppendLine($"Used Tags ({usedTags.Count}): {string.Join(", ", usedTags.OrderBy(s => s))}");
            analysis.AppendLine($"Used Layers ({usedLayers.Count}): {string.Join(", ", usedLayers.OrderBy(s => s))}");

            // Project-wide tags/layers for reference
            try
            {
                var allTags = InternalEditorUtility.tags;
                var allLayers = InternalEditorUtility.layers;
                analysis.AppendLine($"Project Tags ({allTags.Length}): {string.Join(", ", allTags)}");
                analysis.AppendLine($"Project Layers ({allLayers.Length}): {string.Join(", ", allLayers)}");
            }
            catch { }
        }

        private static class PrefabReportBuilder
        {
            public static MagicWingmanPrefabReportEnvelope Build(GameObject prefabAsset, string prefabGuid, string prefabPath, GameObject root, DateTime generatedAt, string trigger)
            {
                var envelope = new MagicWingmanPrefabReportEnvelope();
                envelope.metadata.reportType = "prefab";
                envelope.metadata.name = prefabAsset != null ? prefabAsset.name : Path.GetFileNameWithoutExtension(prefabPath);
                envelope.metadata.guid = prefabGuid;
                envelope.metadata.assetPath = prefabPath;
                envelope.metadata.generatedAt = generatedAt.ToString("o");
                envelope.metadata.unityVersion = Application.unityVersion;
                envelope.metadata.projectVersion = MagicWingmanReportUtils.ReadProjectVersion();
                envelope.metadata.lightshipVersion = MagicWingmanReportUtils.ReadLightshipVersion();
                envelope.metadata.trigger = string.IsNullOrEmpty(trigger) ? "manual" : trigger;

                PopulateContext(envelope.data, root, prefabPath);
                PopulateHierarchy(envelope.data, root, prefabGuid);
                PopulateComponentSummary(envelope.data);
                PopulateTagsAndLayers(envelope.data, root);

                var dataJson = JsonUtility.ToJson(envelope.data);
                envelope.metadata.hash = MagicWingmanReportUtils.ComputeStableHash(dataJson);
                return envelope;
            }

            public static MagicWingmanReportDelta ComputeDelta(MagicWingmanPrefabReportEnvelope current, MagicWingmanPrefabReportEnvelope previous)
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
                    delta.addedGameObjects.AddRange(current.data.nodes.Select(n => n.path));
                    delta.addedComponents.AddRange(GetComponentSignatures(current.data.nodes));
                    delta.hasChanges = true;
                    return delta;
                }

                var currentPaths = new HashSet<string>(current.data.nodes.Select(n => n.path));
                var previousPaths = new HashSet<string>(previous.data.nodes.Select(n => n.path));
                delta.addedGameObjects.AddRange(currentPaths.Except(previousPaths).OrderBy(s => s));
                delta.removedGameObjects.AddRange(previousPaths.Except(currentPaths).OrderBy(s => s));

                var currentComponents = new HashSet<string>(GetComponentSignatures(current.data.nodes));
                var previousComponents = new HashSet<string>(GetComponentSignatures(previous.data.nodes));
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

            private static void PopulateContext(MagicWingmanPrefabReport report, GameObject root, string prefabPath)
            {
                if (report == null || root == null) return;

                var context = report.context;
                context.rootName = root.name;
                var transforms = root.GetComponentsInChildren<Transform>(true);
                context.totalGameObjects = transforms.Length;
                int componentCount = 0;
                int missingScripts = 0;
                foreach (var tr in transforms)
                {
                    if (tr == null) continue;
                    foreach (var comp in tr.gameObject.GetComponents<Component>())
                    {
                        componentCount++;
                        if (comp == null) missingScripts++;
                    }
                }
                context.totalComponents = componentCount;
                context.missingScripts = missingScripts;

                try
                {
                    var deps = AssetDatabase.GetDependencies(prefabPath, true);
                    context.assetDependencies = deps
                        .Where(d => !d.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                        .Distinct()
                        .OrderBy(d => d)
                        .ToList();
                }
                catch { }
            }

            private static void PopulateHierarchy(MagicWingmanPrefabReport report, GameObject root, string prefabGuid)
            {
                if (report == null || root == null) return;
                var nodes = new List<MagicWingmanPrefabNode>();
                Traverse(root.transform, prefabGuid, nodes);
                report.nodes = nodes;
            }

            private static void Traverse(Transform transform, string prefabGuid, List<MagicWingmanPrefabNode> nodes)
            {
                if (transform == null) return;
                var go = transform.gameObject;
                var path = GetTransformPath(transform);
                var node = new MagicWingmanPrefabNode
                {
                    path = path,
                    name = go.name,
                    stableId = string.IsNullOrEmpty(prefabGuid) ? path : ($"{prefabGuid}:{path}"),
                    activeSelf = go.activeSelf,
                    activeInHierarchy = go.activeInHierarchy,
                    tag = go.tag,
                    layer = LayerMask.LayerToName(go.layer)
                };

                var components = go.GetComponents<Component>();
                foreach (var comp in components)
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
                    Traverse(transform.GetChild(i), prefabGuid, nodes);
                }
            }

            private static void AppendFields(List<MagicWingmanPrefabFieldInfo> list, Component component)
            {
                if (list == null || component == null) return;
                var type = component.GetType();
                var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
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

            private static void PopulateComponentSummary(MagicWingmanPrefabReport report)
            {
                if (report == null || report.nodes == null) return;
                var counts = new Dictionary<string, int>();
                foreach (var node in report.nodes)
                {
                    if (node.components == null) continue;
                    foreach (var comp in node.components)
                    {
                        if (string.IsNullOrEmpty(comp.typeName)) continue;
                        var shortName = comp.typeName.Substring(comp.typeName.LastIndexOf('.') + 1);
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

            private static void PopulateTagsAndLayers(MagicWingmanPrefabReport report, GameObject root)
            {
                if (report == null || root == null) return;
                var tags = new HashSet<string>();
                var layers = new HashSet<string>();
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null) continue;
                    var go = tr.gameObject;
                    if (!string.IsNullOrEmpty(go.tag)) tags.Add(go.tag);
                    layers.Add(LayerMask.LayerToName(go.layer));
                }

                report.tags.usedTags = tags.OrderBy(t => t).ToList();
                report.tags.usedLayers = layers.OrderBy(l => l).ToList();

                try
                {
                    report.tags.projectTags = InternalEditorUtility.tags.ToList();
                    report.tags.projectLayers = InternalEditorUtility.layers.ToList();
                }
                catch { }
            }
        }

        private static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (var ch in name)
            {
                sb.Append(invalid.Contains(ch) ? '_' : ch);
            }
            return sb.ToString().Replace(' ', '_');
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

        private static void AppendOptionalProperty(StringBuilder analysis, string indent, string label, object source, string propertyName)
        {
            if (!TryGetPropertyValue(source, propertyName, out var value)) return;
            analysis.AppendLine($"{indent}{label}: {FormatFieldValue(value)}");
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

        private static string GetGameObjectIcon(GameObject obj)
        {
            if (obj.GetComponent<Canvas>()) return "[Canvas]";
            if (obj.GetComponent<Camera>()) return "[Camera]";
            if (obj.GetComponent<Light>()) return "[Light]";
            if (obj.GetComponent<AudioSource>()) return "[Audio]";
            if (obj.GetComponent<Rigidbody>()) return "[Rigidbody]";
            if (obj.GetComponent<Collider>()) return "[Collider]";
            if (obj.GetComponent<UnityEngine.UI.Button>()) return "[Button]";
            if (obj.GetComponent<TMPro.TMP_Text>() || obj.GetComponent<UnityEngine.UI.Text>()) return "[Text]";
            if (obj.GetComponent<UnityEngine.UI.Image>()) return "[Image]";
            if (obj.GetComponent<UnityEngine.UI.Slider>()) return "[Slider]";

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

            return "[Object]";
        }

        private static bool IsComponentDisabled(Component component)
        {
            if (component == null) return false;
            var behaviour = component as Behaviour;
            if (behaviour != null)
            {
                if (!behaviour.enabled) return true;
            }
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
            var graphic = component as UnityEngine.UI.Graphic;
            if (graphic != null)
            {
                if (!graphic.enabled) return true;
            }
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

        private static void AppendBuiltInComponentDetails(StringBuilder analysis, GameObject obj, string indent)
        {
            // Colliders
            var colliders = obj.GetComponents<Collider>();
            foreach (var col in colliders)
            {
                if (col == null) continue;
                string typeName = col.GetType().Name;
                analysis.AppendLine($"{indent}  collider: {typeName}");
                analysis.AppendLine($"{indent}    - enabled: {col.enabled}");
                analysis.AppendLine($"{indent}    - isTrigger: {col.isTrigger}");
                analysis.AppendLine($"{indent}    - material: {(col.sharedMaterial ? col.sharedMaterial.name : "NULL ❌")}");

                var box = col as BoxCollider;
                if (box != null)
                {
                    analysis.AppendLine($"{indent}    - size: {box.size}");
                    analysis.AppendLine($"{indent}    - center: {box.center}");
                }
                var sphere = col as SphereCollider;
                if (sphere != null)
                {
                    analysis.AppendLine($"{indent}    - radius: {sphere.radius}");
                    analysis.AppendLine($"{indent}    - center: {sphere.center}");
                }
                var capsule = col as CapsuleCollider;
                if (capsule != null)
                {
                    analysis.AppendLine($"{indent}    - radius: {capsule.radius}");
                    analysis.AppendLine($"{indent}    - height: {capsule.height}");
                    analysis.AppendLine($"{indent}    - direction: {capsule.direction}");
                    analysis.AppendLine($"{indent}    - center: {capsule.center}");
                }
                var meshCol = col as MeshCollider;
                if (meshCol != null)
                {
                    analysis.AppendLine($"{indent}    - convex: {meshCol.convex}");
                    string meshName = meshCol.sharedMesh ? meshCol.sharedMesh.name : "NULL ❌";
                    analysis.AppendLine($"{indent}    - mesh: {meshName}");
                }
            }

            var colliders2D = obj.GetComponents<Collider2D>();
            foreach (var col2D in colliders2D)
            {
                if (col2D == null) continue;
                string typeName = col2D.GetType().Name;
                analysis.AppendLine($"{indent}  collider2D: {typeName}");
                analysis.AppendLine($"{indent}    - enabled: {col2D.enabled}");
                analysis.AppendLine($"{indent}    - isTrigger: {col2D.isTrigger}");
                analysis.AppendLine($"{indent}    - usedByComposite: {col2D.usedByComposite}");
                analysis.AppendLine($"{indent}    - usedByEffector: {col2D.usedByEffector}");
                analysis.AppendLine($"{indent}    - offset: {col2D.offset}");
                analysis.AppendLine($"{indent}    - density: {col2D.density}");
                analysis.AppendLine($"{indent}    - material: {(col2D.sharedMaterial ? col2D.sharedMaterial.name : "NULL ❌")}");

                if (col2D is BoxCollider2D box2D)
                {
                    analysis.AppendLine($"{indent}    - size: {box2D.size}");
                    analysis.AppendLine($"{indent}    - edgeRadius: {box2D.edgeRadius}");
                }
                else if (col2D is CircleCollider2D circle2D)
                {
                    analysis.AppendLine($"{indent}    - radius: {circle2D.radius}");
                }
                else if (col2D is CapsuleCollider2D capsule2D)
                {
                    analysis.AppendLine($"{indent}    - size: {capsule2D.size}");
                    analysis.AppendLine($"{indent}    - direction: {capsule2D.direction}");
                }
                else if (col2D is PolygonCollider2D poly2D)
                {
                    analysis.AppendLine($"{indent}    - pathCount: {poly2D.pathCount}");
                    analysis.AppendLine($"{indent}    - totalPoints: {poly2D.GetTotalPointCount()}");
                }
                else if (col2D is CompositeCollider2D composite2D)
                {
                    analysis.AppendLine($"{indent}    - geometryType: {composite2D.geometryType}");
                    analysis.AppendLine($"{indent}    - generationType: {composite2D.generationType}");
                    analysis.AppendLine($"{indent}    - vertexDistance: {composite2D.vertexDistance}");
                }
                else if (col2D is TilemapCollider2D tilemap2D)
                {
                    if (TryGetPropertyValue(tilemap2D, "autoTiling", out var autoTiling))
                    {
                        analysis.AppendLine($"{indent}    - autoTiling: {FormatFieldValue(autoTiling)}");
                    }
                    if (TryGetPropertyValue(tilemap2D, "extrusionFactor", out var extrusionFactor))
                    {
                        analysis.AppendLine($"{indent}    - extrusionFactor: {FormatFieldValue(extrusionFactor)}");
                    }
                }
                else if (col2D is EdgeCollider2D edge2D)
                {
                    analysis.AppendLine($"{indent}    - pointCount: {edge2D.pointCount}");
                    analysis.AppendLine($"{indent}    - edgeRadius: {edge2D.edgeRadius}");
                }
            }

            // Rigidbody
            var rb = obj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                analysis.AppendLine($"{indent}  rigidbody:");
                analysis.AppendLine($"{indent}    - mass: {rb.mass}");
                AppendOptionalProperty(analysis, indent, "    - linearDamping", rb, "linearDamping");
                AppendOptionalProperty(analysis, indent, "    - angularDamping", rb, "angularDamping");
                analysis.AppendLine($"{indent}    - drag: {rb.linearDamping}");
                analysis.AppendLine($"{indent}    - angularDrag: {rb.angularDamping}");
                analysis.AppendLine($"{indent}    - useGravity: {rb.useGravity}");
                analysis.AppendLine($"{indent}    - isKinematic: {rb.isKinematic}");
                analysis.AppendLine($"{indent}    - interpolation: {rb.interpolation}");
                analysis.AppendLine($"{indent}    - collisionDetection: {rb.collisionDetectionMode}");
                analysis.AppendLine($"{indent}    - constraints: {rb.constraints}");
                analysis.AppendLine($"{indent}    - detectCollisions: {rb.detectCollisions}");
                AppendOptionalProperty(analysis, indent, "    - sleepMode", rb, "sleepMode");
                analysis.AppendLine($"{indent}    - solverIterations: {rb.solverIterations}");
                analysis.AppendLine($"{indent}    - solverVelocityIterations: {rb.solverVelocityIterations}");
                analysis.AppendLine($"{indent}    - maxAngularVelocity: {rb.maxAngularVelocity}");
                analysis.AppendLine($"{indent}    - maxDepenetrationVelocity: {rb.maxDepenetrationVelocity}");
                analysis.AppendLine($"{indent}    - centerOfMass: {rb.centerOfMass}");
                analysis.AppendLine($"{indent}    - inertiaTensor: {rb.inertiaTensor}");
                analysis.AppendLine($"{indent}    - inertiaTensorRotation: {rb.inertiaTensorRotation.eulerAngles}");
                analysis.AppendLine($"{indent}    - velocity: {ReadLinearVelocity(rb)}");
                analysis.AppendLine($"{indent}    - angularVelocity: {rb.angularVelocity}");
            }

            var rb2D = obj.GetComponent<Rigidbody2D>();
            if (rb2D != null)
            {
                analysis.AppendLine($"{indent}  rigidbody2D:");
                analysis.AppendLine($"{indent}    - bodyType: {rb2D.bodyType}");
                analysis.AppendLine($"{indent}    - simulated: {rb2D.simulated}");
                analysis.AppendLine($"{indent}    - useAutoMass: {rb2D.useAutoMass}");
                analysis.AppendLine($"{indent}    - mass: {rb2D.mass}");
                analysis.AppendLine($"{indent}    - drag: {rb2D.linearDamping}");
                analysis.AppendLine($"{indent}    - angularDrag: {rb2D.angularDamping}");
                analysis.AppendLine($"{indent}    - gravityScale: {rb2D.gravityScale}");
                analysis.AppendLine($"{indent}    - interpolation: {rb2D.interpolation}");
                analysis.AppendLine($"{indent}    - collisionDetection: {rb2D.collisionDetectionMode}");
                analysis.AppendLine($"{indent}    - constraints: {rb2D.constraints}");
                analysis.AppendLine($"{indent}    - freezeRotation: {rb2D.freezeRotation}");
                AppendOptionalProperty(analysis, indent, "    - sleepMode", rb2D, "sleepMode");
                analysis.AppendLine($"{indent}    - sharedMaterial: {(rb2D.sharedMaterial ? rb2D.sharedMaterial.name : "NULL ❌")}");
                analysis.AppendLine($"{indent}    - velocity: {ReadLinearVelocity(rb2D)}");
                analysis.AppendLine($"{indent}    - angularVelocity: {rb2D.angularVelocity}");
                analysis.AppendLine($"{indent}    - centerOfMass: {rb2D.centerOfMass}");
                analysis.AppendLine($"{indent}    - inertia: {rb2D.inertia}");
            }

            // Particle Systems (deep)
            var particleSystems = obj.GetComponents<ParticleSystem>();
            foreach (var ps in particleSystems)
            {
                if (ps == null) continue;
                var main = ps.main;
                var emission = ps.emission;
                var shape = ps.shape;
                var vel = ps.velocityOverLifetime;
                var colOver = ps.colorOverLifetime;
                var sizeOver = ps.sizeOverLifetime;
                var rotOver = ps.rotationOverLifetime;
                var noise = ps.noise;
                var trails = ps.trails;
                var collision = ps.collision;
                var sub = ps.subEmitters;
                var psRenderer = ps.GetComponent<ParticleSystemRenderer>();

                analysis.AppendLine($"{indent}  particleSystem:");
                analysis.AppendLine($"{indent}    - playOnAwake: {main.playOnAwake}");
                analysis.AppendLine($"{indent}    - loop: {main.loop}");
                analysis.AppendLine($"{indent}    - duration: {main.duration}");
                analysis.AppendLine($"{indent}    - simulationSpace: {main.simulationSpace}");
                analysis.AppendLine($"{indent}    - scalingMode: {main.scalingMode}");
                analysis.AppendLine($"{indent}    - gravityModifier: {FormatMinMaxCurve(main.gravityModifier)}");
                analysis.AppendLine($"{indent}    - startLifetime: {FormatMinMaxCurve(main.startLifetime)}");
                analysis.AppendLine($"{indent}    - startSpeed: {FormatMinMaxCurve(main.startSpeed)}");
                analysis.AppendLine($"{indent}    - startSize: {FormatMinMaxCurve(main.startSize)}");
                analysis.AppendLine($"{indent}    - startColor: {main.startColor.mode}");
                analysis.AppendLine($"{indent}    - maxParticles: {main.maxParticles}");

                analysis.AppendLine($"{indent}    - emission.enabled: {emission.enabled}");
                if (emission.enabled)
                {
                    analysis.AppendLine($"{indent}      rateOverTime: {FormatMinMaxCurve(emission.rateOverTime)}");
                    analysis.AppendLine($"{indent}      bursts: {emission.burstCount}");
                }

                analysis.AppendLine($"{indent}    - shape.enabled: {shape.enabled}");
                if (shape.enabled)
                {
                    analysis.AppendLine($"{indent}      shapeType: {shape.shapeType}");
                    analysis.AppendLine($"{indent}      radius: {shape.radius}");
                    analysis.AppendLine($"{indent}      angle: {shape.angle}");
                    analysis.AppendLine($"{indent}      arc: {shape.arc}");
                }

                analysis.AppendLine($"{indent}    - velocityOverLifetime.enabled: {vel.enabled}");
                if (vel.enabled)
                {
                    analysis.AppendLine($"{indent}      space: {vel.space}");
                    analysis.AppendLine($"{indent}      x: {FormatMinMaxCurve(vel.x)}");
                    analysis.AppendLine($"{indent}      y: {FormatMinMaxCurve(vel.y)}");
                    analysis.AppendLine($"{indent}      z: {FormatMinMaxCurve(vel.z)}");
                }

                analysis.AppendLine($"{indent}    - colorOverLifetime.enabled: {colOver.enabled}");
                if (colOver.enabled)
                {
                    analysis.AppendLine($"{indent}      color.mode: {colOver.color.mode}");
                }

                analysis.AppendLine($"{indent}    - sizeOverLifetime.enabled: {sizeOver.enabled}");
                if (sizeOver.enabled)
                {
                    analysis.AppendLine($"{indent}      separateAxes: {sizeOver.separateAxes}");
                }

                analysis.AppendLine($"{indent}    - rotationOverLifetime.enabled: {rotOver.enabled}");
                if (rotOver.enabled)
                {
                    analysis.AppendLine($"{indent}      separateAxes: {rotOver.separateAxes}");
                }

                analysis.AppendLine($"{indent}    - noise.enabled: {noise.enabled}");
                if (noise.enabled)
                {
                    analysis.AppendLine($"{indent}      strength: {FormatMinMaxCurve(noise.strength)}");
                    analysis.AppendLine($"{indent}      frequency: {noise.frequency}");
                }

                analysis.AppendLine($"{indent}    - trails.enabled: {trails.enabled}");
                if (trails.enabled)
                {
                    analysis.AppendLine($"{indent}      ratio: {trails.ratio}");
                    analysis.AppendLine($"{indent}      worldSpace: {trails.worldSpace}");
                }

                analysis.AppendLine($"{indent}    - collision.enabled: {collision.enabled}");
                if (collision.enabled)
                {
                    analysis.AppendLine($"{indent}      type: {collision.type}");
                    analysis.AppendLine($"{indent}      quality: {collision.quality}");
                    analysis.AppendLine($"{indent}      collidesWith: 0x{collision.collidesWith.value:X}");
                }

                if (psRenderer != null)
                {
                    analysis.AppendLine($"{indent}    - renderer.renderMode: {psRenderer.renderMode}");
                    var matNames = psRenderer.sharedMaterials != null && psRenderer.sharedMaterials.Length > 0
                        ? string.Join(", ", psRenderer.sharedMaterials.Select(m => m ? m.name : "NULL ❌")) : "<none>";
                    analysis.AppendLine($"{indent}    - renderer.materials: {matNames}");
                }

                analysis.AppendLine($"{indent}    - subEmitters.count: {sub.subEmittersCount}");
            }

            // VisualEffect (VFX Graph) via reflection (avoids hard dependency)
            foreach (var c in obj.GetComponents<Component>())
            {
                if (c == null) continue;
                var full = c.GetType().FullName;
                if (full == "UnityEngine.VFX.VisualEffect")
                {
                    analysis.AppendLine($"{indent}  visualEffect:");
                    TryAppendReflectedProperty(analysis, indent + "    ", c, "visualEffectAsset");
                    TryAppendReflectedProperty(analysis, indent + "    ", c, "playRate");
                    TryAppendReflectedProperty(analysis, indent + "    ", c, "playOnAwake");
                    TryAppendReflectedProperty(analysis, indent + "    ", c, "initialEventName");
                }
            }

            // Renderers (basic)
            var renderer = obj.GetComponent<Renderer>();
            if (renderer != null)
            {
                analysis.AppendLine($"{indent}  renderer:");
                analysis.AppendLine($"{indent}    - enabled: {renderer.enabled}");
                analysis.AppendLine($"{indent}    - shadowCastingMode: {renderer.shadowCastingMode}");
                analysis.AppendLine($"{indent}    - receiveShadows: {renderer.receiveShadows}");
                var mats = renderer.sharedMaterials != null && renderer.sharedMaterials.Length > 0
                    ? string.Join(", ", renderer.sharedMaterials.Select(m => m ? m.name : "NULL ❌"))
                    : "<none>";
                analysis.AppendLine($"{indent}    - materials: {mats}");
                analysis.AppendLine($"{indent}    - sortingLayer: {renderer.sortingLayerName} ({renderer.sortingLayerID})");
                analysis.AppendLine($"{indent}    - sortingOrder: {renderer.sortingOrder}");
            }

            // Trail Renderer (often used for bullets)
            var trail = obj.GetComponent<TrailRenderer>();
            if (trail != null)
            {
                analysis.AppendLine($"{indent}  trailRenderer:");
                analysis.AppendLine($"{indent}    - time: {trail.time}");
                analysis.AppendLine($"{indent}    - minVertexDistance: {trail.minVertexDistance}");
                analysis.AppendLine($"{indent}    - width: {trail.startWidth} -> {trail.endWidth}");
                analysis.AppendLine($"{indent}    - color: {trail.startColor} -> {trail.endColor}");
            }

            // Line Renderer
            var lr = obj.GetComponent<LineRenderer>();
            if (lr != null)
            {
                analysis.AppendLine($"{indent}  lineRenderer:");
                analysis.AppendLine($"{indent}    - width: {lr.startWidth} -> {lr.endWidth}");
                var lmats = lr.sharedMaterials != null && lr.sharedMaterials.Length > 0
                    ? string.Join(", ", lr.sharedMaterials.Select(m => m ? m.name : "NULL ❌"))
                    : "<none>";
                analysis.AppendLine($"{indent}    - materials: {lmats}");
            }

            // Audio Source
            var audio = obj.GetComponent<AudioSource>();
            if (audio != null)
            {
                analysis.AppendLine($"{indent}  audioSource:");
                analysis.AppendLine($"{indent}    - clip: {(audio.clip ? audio.clip.name : "NULL ❌")}");
                analysis.AppendLine($"{indent}    - playOnAwake: {audio.playOnAwake}");
                analysis.AppendLine($"{indent}    - loop: {audio.loop}");
                analysis.AppendLine($"{indent}    - spatialBlend: {audio.spatialBlend}");
                analysis.AppendLine($"{indent}    - volume: {audio.volume}");
            }

            var controller = obj.GetComponent<CharacterController>();
            if (controller != null)
            {
                analysis.AppendLine($"{indent}  characterController:");
                analysis.AppendLine($"{indent}    - center: {controller.center}");
                analysis.AppendLine($"{indent}    - radius: {controller.radius}");
                analysis.AppendLine($"{indent}    - height: {controller.height}");
                analysis.AppendLine($"{indent}    - slopeLimit: {controller.slopeLimit}");
                analysis.AppendLine($"{indent}    - stepOffset: {controller.stepOffset}");
                analysis.AppendLine($"{indent}    - skinWidth: {controller.skinWidth}");
                analysis.AppendLine($"{indent}    - minMoveDistance: {controller.minMoveDistance}");
                analysis.AppendLine($"{indent}    - detectCollisions: {controller.detectCollisions}");
                analysis.AppendLine($"{indent}    - enableOverlapRecovery: {controller.enableOverlapRecovery}");
            }
        }

        private static void TryAppendReflectedProperty(StringBuilder analysis, string indent, Component component, string propertyName)
        {
            try
            {
                var prop = component.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
                if (prop == null) return;
                object value = prop.GetValue(component, null);
                string formatted;
                if (value is UnityEngine.Object uo)
                {
                    formatted = uo ? $"{uo.name} ({uo.GetType().Name})" : "NULL ❌";
                }
                else
                {
                    formatted = value == null ? "NULL ❌" : value.ToString();
                }
                analysis.AppendLine($"{indent}- {propertyName}: {formatted}");
            }
            catch { }
        }

        private static string FormatMinMaxCurve(ParticleSystem.MinMaxCurve curve)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    return $"Const({curve.constant:F3})";
                case ParticleSystemCurveMode.TwoConstants:
                    return $"Const({curve.constantMin:F3}-{curve.constantMax:F3})";
                case ParticleSystemCurveMode.Curve:
                    return $"Curve({(curve.curve != null ? curve.curve.keys.Length + " keys" : "null")})";
                case ParticleSystemCurveMode.TwoCurves:
                    return $"Curves(min:{(curve.curveMin != null ? curve.curveMin.keys.Length + " keys" : "null")}, max:{(curve.curveMax != null ? curve.curveMax.keys.Length + " keys" : "null")})";
                default:
                    return curve.mode.ToString();
            }
        }
    }
}
