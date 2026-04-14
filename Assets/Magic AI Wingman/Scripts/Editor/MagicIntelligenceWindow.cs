using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using AirCade.SceneIntelligence;

namespace AirCade.Editor
{
    public class MagicIntelligenceWindow : EditorWindow
    {
        private Vector2 _scroll;
        private bool _foldScene = false;
        private bool _foldPrefab = false;
        private bool _foldRuntime = false;

        // Persistent keys (per-project via EditorUserSettings)
        private const string PrefabQueuePrefsKey = "MagicAIWingman_PrefabQueueGuids"; // legacy single-queue key
        private const string PrefabGroupPrefsKey = "MagicAIWingman_PrefabGroups";
        private const string SceneQueueKey = "MagicAIWingman_SceneQueue";
        private const string AutoAnalyzeOnSaveKey = "MagicAIWingman_AutoSceneAnalyzeOnSave";
        private const string ReadmeAssetPath = "Assets/Magic AI Wingman/README.md";

        private readonly List<PrefabGroupEntry> _prefabGroups = new List<PrefabGroupEntry>();
        private readonly Dictionary<string, bool> _groupFoldouts = new Dictionary<string, bool>();
        private readonly HashSet<string> _selectedRuntimeLogPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _selectedSceneQueueGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _selectedPrefabGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [MenuItem("Window/Magic AI Wingman/Magic Report Center", false, 0)]
        public static void OpenWindow()
        {
            var window = GetWindow<MagicIntelligenceWindow>(false, "Magic AI Wingman", true);
            window.minSize = new Vector2(460, 360);
            window.Show();
        }

        [MenuItem("Window/Magic AI Wingman/Open Readme", false, 30)]
        public static void OpenReadme()
        {
            var readme = AssetDatabase.LoadAssetAtPath<TextAsset>(ReadmeAssetPath);
            if (readme != null)
            {
                AssetDatabase.OpenAsset(readme);
                return;
            }

            var absolutePath = Path.Combine(Application.dataPath, "Magic AI Wingman", "README.md");
            if (File.Exists(absolutePath))
            {
                EditorUtility.OpenWithDefaultApp(absolutePath);
                return;
            }

            EditorUtility.DisplayDialog("Magic AI Wingman", $"Could not locate README at {ReadmeAssetPath}.", "OK");
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Magic AI Wingman");
            // Migrate queued scenes from old asset to per-project user settings (so it won't export in packages)
            TryMigrateSceneQueueFromAsset();

            LoadPrefabGroups();
        }

        private void OnGUI()
        {
            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;

                DrawHeader();
                EditorGUILayout.Space(6);

                _foldScene = EditorGUILayout.BeginFoldoutHeaderGroup(_foldScene, "Scene Analysis");
                if (_foldScene)
                {
                    DrawSceneAnalysisSection();
                    EditorGUILayout.Space(6);
                    // Offline scene analysis
                    EditorGUILayout.LabelField("Analyze Closed Scenes (drag .unity assets)", EditorStyles.miniBoldLabel);
                    var sceneDrop = GUILayoutUtility.GetRect(0.0f, 50.0f, GUILayout.ExpandWidth(true));
                    GUI.Box(sceneDrop, "Drag & Drop Scenes Here");
                    HandleSceneDragAndDrop(sceneDrop);
                    var scenes = LoadQueuedSceneGuids();
                    TrimSceneSelections(scenes);
                    if (scenes.Count == 0)
                    {
                        EditorGUILayout.HelpBox("No scenes queued.", MessageType.None);
                        _selectedSceneQueueGuids.Clear();
                    }
                    else
                    {
                        EditorGUILayout.Space(4);
                        EditorGUILayout.BeginHorizontal();
                        GUILayout.Label("Queued Scenes", EditorStyles.miniBoldLabel);
                        GUILayout.FlexibleSpace();
                        bool anySceneSelected = scenes.Any(g => _selectedSceneQueueGuids.Contains(g));
                        bool allScenesSelected = scenes.Count > 0 && scenes.All(g => _selectedSceneQueueGuids.Contains(g));
                        EditorGUI.BeginChangeCheck();
                        EditorGUI.showMixedValue = anySceneSelected && !allScenesSelected;
                        bool selectAllScenes = GUILayout.Toggle(allScenesSelected, "Select All", GUILayout.Width(100));
                        EditorGUI.showMixedValue = false;
                        if (EditorGUI.EndChangeCheck())
                        {
                            SetSceneSelections(scenes, selectAllScenes);
                        }
                        EditorGUILayout.EndHorizontal();

                        for (int i = 0; i < scenes.Count; i++)
                        {
                            EditorGUILayout.BeginHorizontal();
                            bool selected = _selectedSceneQueueGuids.Contains(scenes[i]);
                            bool newSelected = GUILayout.Toggle(selected, GUIContent.none, GUILayout.Width(18));
                            if (newSelected != selected)
                            {
                                if (newSelected) _selectedSceneQueueGuids.Add(scenes[i]); else _selectedSceneQueueGuids.Remove(scenes[i]);
                            }
                            if (GUILayout.Button(new GUIContent("Copy Path", "Copy the scene analysis file path to the clipboard"), GUILayout.Width(80)))
                            {
                                CopySceneAnalysisPath(scenes[i]);
                            }
                            if (GUILayout.Button("Show", GUILayout.Width(60)))
                            {
                                var path = AssetDatabase.GUIDToAssetPath(scenes[i]);
                                var asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                                if (asset != null)
                                {
                                    Selection.activeObject = asset;
                                    EditorGUIUtility.PingObject(asset);
                                }
                            }
                            var p = AssetDatabase.GUIDToAssetPath(scenes[i]);
                            var displayName = string.IsNullOrEmpty(p) ? "<missing>" : Path.GetFileNameWithoutExtension(p);
                            var tooltip = string.IsNullOrEmpty(p) ? scenes[i] : p;
                            EditorGUILayout.LabelField(new GUIContent(displayName, tooltip), GUILayout.ExpandWidth(true));
                            GUILayout.FlexibleSpace();
                            if (GUILayout.Button("Remove", GUILayout.Width(80)))
                            {
                                _selectedSceneQueueGuids.Remove(scenes[i]);
                                scenes.RemoveAt(i);
                                SaveQueuedSceneGuids(scenes);
                                i--;
                            }
                            EditorGUILayout.EndHorizontal();
                        }

                        if (_selectedSceneQueueGuids.Count > 0)
                        {
                            EditorGUILayout.Space(6);
                            EditorGUILayout.HelpBox($"{_selectedSceneQueueGuids.Count} queued scene(s) selected", MessageType.Info);
                            EditorGUILayout.BeginHorizontal();
                            if (GUILayout.Button("Analyze Selected", GUILayout.Height(24)))
                            {
                                AnalyzeScenes(scenes.Where(g => _selectedSceneQueueGuids.Contains(g)).ToList());
                            }
                            if (GUILayout.Button("Copy Paths of Selected", GUILayout.Height(24)))
                            {
                                CopySelectedSceneAnalysisPaths(scenes);
                            }
                            if (GUILayout.Button("Remove Selected", GUILayout.Height(24)))
                            {
                                RemoveSelectedScenes(scenes);
                                TrimSceneSelections(scenes);
                                Repaint();
                            }
                            EditorGUILayout.EndHorizontal();
                        }

                        if (GUILayout.Button("Analyze Queued Scenes", GUILayout.Height(24)))
                        {
                            AnalyzeScenes(scenes.ToList());
                        }
                    }
                }
                EditorGUILayout.EndFoldoutHeaderGroup();
                EditorGUILayout.Space(6);

                _foldPrefab = EditorGUILayout.BeginFoldoutHeaderGroup(_foldPrefab, "Prefab Analysis");
                if (_foldPrefab)
                {
                    DrawPrefabAnalysisSection();
                }
                EditorGUILayout.EndFoldoutHeaderGroup();
                EditorGUILayout.Space(6);

                _foldRuntime = EditorGUILayout.BeginFoldoutHeaderGroup(_foldRuntime, "Runtime Logging");
                if (_foldRuntime)
                {
                    DrawRuntimeLoggingMinimal();
                }
                EditorGUILayout.EndFoldoutHeaderGroup();

                EditorGUILayout.Space(12);
                // Single reports folder button at bottom
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Open Report folder", GUILayout.Width(180), GUILayout.Height(26)))
                    {
                        var root = System.IO.Path.Combine(Application.dataPath, "Magic AI Wingman");
                        if (!System.IO.Directory.Exists(root)) System.IO.Directory.CreateDirectory(root);
                        EditorUtility.RevealInFinder(root);
                    }
                    GUILayout.FlexibleSpace();
                }
            }
        }

        private void DrawHeader()
        {
            GUILayout.Label("Magic AI Wingman", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("AI-friendly tools to analyze your Unity project.", EditorStyles.miniLabel);
        }

        private void DrawSceneAnalysisSection()
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.Label("Scene Analysis", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Generate a scene report (build settings, hierarchy, health).", EditorStyles.miniLabel);
            EditorGUILayout.Space(4);

            EditorGUILayout.HelpBox("Deep prefab analysis is always enabled. Referenced prefabs are included automatically.", MessageType.Info);
            EditorGUILayout.Space(4);

            // Auto analyze on Save toggle
            bool autoAnalyzeOnSave = EditorPrefs.GetBool(AutoAnalyzeOnSaveKey, false);
            EditorGUI.BeginChangeCheck();
            autoAnalyzeOnSave = EditorGUILayout.ToggleLeft("Auto analyze current scene on Save", autoAnalyzeOnSave);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool(AutoAnalyzeOnSaveKey, autoAnalyzeOnSave);
            }
            EditorGUILayout.Space(4);

            bool gatherSceneAnalysisRequested = false;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Gather Scene Analysis", GUILayout.Height(26)))
            {
                gatherSceneAnalysisRequested = true;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            if (gatherSceneAnalysisRequested)
            {
                EditorApplication.delayCall += SceneIntelligenceGatherer.GatherSceneAnalysisManual;
            }
        }

        private bool TryGetSceneAnalysisReportPath(string sceneGuid, out string absolutePath, out bool reportExists)
        {
            absolutePath = null;
            reportExists = false;
            if (string.IsNullOrEmpty(sceneGuid)) return false;

            var assetPath = AssetDatabase.GUIDToAssetPath(sceneGuid);
            if (string.IsNullOrEmpty(assetPath)) return false;

            var sceneName = Path.GetFileNameWithoutExtension(assetPath);
            if (string.IsNullOrEmpty(sceneName)) return false;

            string sanitizedSceneName = sceneName.Replace(" ", "_").Replace("-", "_");
            string sceneAnalysisDirectory = Path.Combine(MagicWingmanReportUtils.ReportsRoot, "Scene Analysis");
            string editorReportPath = Path.Combine(sceneAnalysisDirectory, $"SCENE_ANALYSIS_{sanitizedSceneName}.txt");
            string runtimeReportPath = Path.Combine(sceneAnalysisDirectory, $"SCENE_ANALYSIS_{sanitizedSceneName}_RUNTIME.txt");

            string selectedPath = editorReportPath;
            if (File.Exists(editorReportPath))
            {
                reportExists = true;
            }
            else if (File.Exists(runtimeReportPath))
            {
                selectedPath = runtimeReportPath;
                reportExists = true;
            }
            else
            {
                reportExists = false;
            }

            absolutePath = selectedPath;
            return true;
        }

        private void CopySceneAnalysisPath(string sceneGuid)
        {
            if (!TryGetSceneAnalysisReportPath(sceneGuid, out var absolutePath, out var reportExists))
            {
                ShowNotification(new GUIContent("Scene asset missing"));
                return;
            }

            string projectRelative = MagicWingmanReportUtils.ToProjectRelativePath(absolutePath);
            EditorGUIUtility.systemCopyBuffer = "@" + projectRelative;

            ShowNotification(new GUIContent(reportExists ? "Scene analysis path copied" : "Path copied (report missing)"));
        }

        private bool TryGetPrefabAnalysisReportPath(string prefabGuid, out string absolutePath, out bool reportExists)
        {
            absolutePath = null;
            reportExists = false;
            if (string.IsNullOrEmpty(prefabGuid)) return false;

            var assetPath = AssetDatabase.GUIDToAssetPath(prefabGuid);
            if (string.IsNullOrEmpty(assetPath)) return false;

            var prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefabAsset == null) return false;

            return TryGetPrefabAnalysisReportPath(prefabGuid, prefabAsset.name, out absolutePath, out reportExists);
        }

        private bool TryGetPrefabAnalysisReportPath(string prefabGuid, string prefabName, out string absolutePath, out bool reportExists)
        {
            absolutePath = null;
            reportExists = false;
            if (string.IsNullOrEmpty(prefabGuid) || string.IsNullOrEmpty(prefabName)) return false;

            string sanitizedName = SanitizeFileName(prefabName);
            string prefabAnalysisDirectory = Path.Combine(MagicWingmanReportUtils.ReportsRoot, "Prefab Analysis");
            string textPath = Path.Combine(prefabAnalysisDirectory, $"PREFAB_ANALYSIS_{sanitizedName}_{prefabGuid}.txt");
            string jsonPath = Path.Combine(prefabAnalysisDirectory, $"PREFAB_ANALYSIS_{sanitizedName}_{prefabGuid}.json");

            absolutePath = File.Exists(textPath) ? textPath : (File.Exists(jsonPath) ? jsonPath : textPath);
            reportExists = File.Exists(textPath) || File.Exists(jsonPath);
            return true;
        }

        private void CopyPrefabAnalysisPath(GameObject prefabAsset)
        {
            if (prefabAsset == null)
            {
                ShowNotification(new GUIContent("Prefab reference missing"));
                return;
            }

            var assetPath = AssetDatabase.GetAssetPath(prefabAsset);
            if (string.IsNullOrEmpty(assetPath))
            {
                ShowNotification(new GUIContent("Prefab asset path missing"));
                return;
            }

            var prefabGuid = AssetDatabase.AssetPathToGUID(assetPath);
            if (string.IsNullOrEmpty(prefabGuid))
            {
                ShowNotification(new GUIContent("Prefab GUID unavailable"));
                return;
            }

            if (!TryGetPrefabAnalysisReportPath(prefabGuid, prefabAsset.name, out var selectedPath, out var reportExists))
            {
                ShowNotification(new GUIContent("Prefab analysis path unavailable"));
                return;
            }

            string projectRelative = MagicWingmanReportUtils.ToProjectRelativePath(selectedPath);
            EditorGUIUtility.systemCopyBuffer = "@" + projectRelative;

            ShowNotification(new GUIContent(reportExists ? "Prefab analysis path copied" : "Path copied (report missing)"));
        }

        private void CopyRuntimeLogPath(string absolutePath)
        {
            if (string.IsNullOrEmpty(absolutePath))
            {
                ShowNotification(new GUIContent("Log path unavailable"));
                return;
            }

            string projectRelative = MagicWingmanReportUtils.ToProjectRelativePath(absolutePath);
            EditorGUIUtility.systemCopyBuffer = "@" + projectRelative;

            ShowNotification(new GUIContent(File.Exists(absolutePath) ? "Runtime log path copied" : "Path copied (log missing)"));
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Unnamed";
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (var ch in name)
            {
                sb.Append(invalid.Contains(ch) ? '_' : ch);
            }
            return sb.ToString().Replace(' ', '_');
        }

        private void DrawPrefabAnalysisSection()
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.Label("Prefab Analysis", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Organize prefabs into groups, then analyze per group or all at once.", EditorStyles.miniLabel);
            EditorGUILayout.Space(4);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Group", GUILayout.Width(110), GUILayout.Height(22)))
                {
                    AddPrefabGroup();
                }
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField($"Queued Prefabs: {GetTotalQueuedPrefabs()}", GUILayout.Width(160));
            }

            EditorGUILayout.Space(6);
            TrimPrefabSelections();

            if (_prefabGroups.Count == 0)
            {
                EditorGUILayout.HelpBox("No prefab groups yet. Add one to start queueing prefabs for analysis.", MessageType.Info);
            }
            else
            {
                for (int i = 0; i < _prefabGroups.Count; i++)
                {
                    if (DrawPrefabGroup(_prefabGroups[i], i))
                    {
                        i--;
                    }
                }

                if (_selectedPrefabGuids.Count > 0)
                {
                    EditorGUILayout.Space(6);
                    EditorGUILayout.HelpBox($"{_selectedPrefabGuids.Count} prefab(s) selected", MessageType.Info);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Analyze Selected", GUILayout.Height(24)))
                    {
                        AnalyzeSelectedPrefabs();
                    }
                    if (GUILayout.Button("Copy Paths of Selected", GUILayout.Height(24)))
                    {
                        CopySelectedPrefabAnalysisPaths();
                    }
                    bool removeSelected = GUILayout.Button("Remove Selected", GUILayout.Height(24));
                    EditorGUILayout.EndHorizontal();
                    if (removeSelected)
                    {
                        RemoveSelectedPrefabs();
                        TrimPrefabSelections();
                        Repaint();
                        EditorGUILayout.EndVertical();
                        GUIUtility.ExitGUI();
                        return;
                    }
                }

                EditorGUILayout.Space(6);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Analyze All Groups", GUILayout.Height(26)))
                    {
                        AnalyzeAllGroups();
                    }
                    GUILayout.FlexibleSpace();
                }
            }
            EditorGUILayout.EndVertical();
        }

        private bool DrawPrefabGroup(PrefabGroupEntry group, int index)
        {
            if (group == null) return false;

            group.prefabAssets ??= new List<GameObject>();
            group.prefabGuids ??= new List<string>();

            if (!_groupFoldouts.ContainsKey(group.id))
            {
                _groupFoldouts[group.id] = true;
            }

            string header = $"{group.name} ({group.prefabAssets.Count})";
            bool isOpen = _groupFoldouts[group.id];
            bool newState = EditorGUILayout.Foldout(isOpen, header, toggleOnLabelClick: true);
            if (newState != isOpen)
            {
                _groupFoldouts[group.id] = newState;
                EditorPrefs.SetBool(GetGroupFoldoutKey(group.id), newState);
                isOpen = newState;
            }

            bool removed = false;
            if (isOpen)
            {
                using (new EditorGUI.IndentLevelScope())
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    EditorGUI.BeginChangeCheck();
                    string newName = EditorGUILayout.TextField("Group Name", group.name);
                    if (EditorGUI.EndChangeCheck())
                    {
                        string trimmed = string.IsNullOrWhiteSpace(newName) ? group.name : newName.Trim();
                        if (trimmed != group.name)
                        {
                            group.name = trimmed;
                            SavePrefabGroups();
                        }
                    }

                    if (!removed)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.FlexibleSpace();
                            if (GUILayout.Button("Remove Group", GUILayout.Width(120), GUILayout.Height(22)))
                            {
                                RemovePrefabGroupAt(index);
                                removed = true;
                            }
                        }
                    }

                    if (!removed)
                    {
                        EditorGUILayout.Space(4);
                        var dropRect = GUILayoutUtility.GetRect(0f, 50f, GUILayout.ExpandWidth(true));
                        GUI.Box(dropRect, "Drag & Drop Prefabs Here");
                        HandlePrefabDragAndDrop(dropRect, group);

                        EditorGUILayout.Space(4);

                        if (group.prefabAssets.Count == 0)
                        {
                            EditorGUILayout.HelpBox("No prefabs queued in this group.", MessageType.None);
                        }
                        else
                        {
                            EditorGUILayout.BeginHorizontal();
                            GUILayout.Label("Queued Prefabs", EditorStyles.miniBoldLabel);
                            GUILayout.FlexibleSpace();
                            var validGuids = new List<string>();
                            for (int gi = 0; gi < group.prefabAssets.Count; gi++)
                            {
                                var guid = GetPrefabGuidAt(group, gi);
                                if (!string.IsNullOrEmpty(guid) && !validGuids.Contains(guid))
                                {
                                    validGuids.Add(guid);
                                }
                            }
                            bool anySelected = validGuids.Any(g => _selectedPrefabGuids.Contains(g));
                            bool allSelected = validGuids.Count > 0 && validGuids.All(g => _selectedPrefabGuids.Contains(g));
                            EditorGUI.BeginChangeCheck();
                            EditorGUI.showMixedValue = anySelected && !allSelected;
                            bool selectAllPrefabs = GUILayout.Toggle(allSelected, "Select All", GUILayout.Width(100));
                            EditorGUI.showMixedValue = false;
                            if (EditorGUI.EndChangeCheck())
                            {
                                SetPrefabGroupSelection(group, selectAllPrefabs);
                            }
                            EditorGUILayout.EndHorizontal();

                            for (int i = 0; i < group.prefabAssets.Count; i++)
                            {
                                EditorGUILayout.BeginHorizontal();
                                string prefabGuid = GetPrefabGuidAt(group, i);
                                bool hasGuid = !string.IsNullOrEmpty(prefabGuid);
                                EditorGUI.BeginDisabledGroup(!hasGuid);
                                bool rowSelected = hasGuid && _selectedPrefabGuids.Contains(prefabGuid);
                                bool newRowSelected = GUILayout.Toggle(rowSelected, GUIContent.none, GUILayout.Width(18));
                                EditorGUI.EndDisabledGroup();
                                if (hasGuid && newRowSelected != rowSelected)
                                {
                                    if (newRowSelected) _selectedPrefabGuids.Add(prefabGuid);
                                    else _selectedPrefabGuids.Remove(prefabGuid);
                                }
                                if (GUILayout.Button(new GUIContent("Copy Path", "Copy the prefab analysis file path to the clipboard"), GUILayout.Width(80)))
                                {
                                    CopyPrefabAnalysisPath(group.prefabAssets[i]);
                                }
                                var newVal = (GameObject)EditorGUILayout.ObjectField(group.prefabAssets[i], typeof(GameObject), false);
                                if (newVal != group.prefabAssets[i])
                                {
                                    if (newVal == null)
                                    {
                                        RemovePrefabFromGroup(group, i);
                                        i--;
                                    }
                                    else
                                    {
                                        TryAddPrefabToGroup(newVal, group);
                                        RemovePrefabFromGroup(group, i);
                                        i--;
                                    }
                                }

                                if (GUILayout.Button("Remove", GUILayout.Width(80)))
                                {
                                    if (!string.IsNullOrEmpty(prefabGuid))
                                    {
                                        _selectedPrefabGuids.Remove(prefabGuid);
                                    }
                                    RemovePrefabFromGroup(group, i);
                                    i--;
                                }
                                EditorGUILayout.EndHorizontal();
                            }
                        }

                        EditorGUILayout.Space(6);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.FlexibleSpace();
                            using (new EditorGUI.DisabledScope(group.prefabAssets.Count == 0))
                            {
                                if (GUILayout.Button("Analyze Group", GUILayout.Height(28), GUILayout.MaxWidth(260), GUILayout.ExpandWidth(true)))
                                {
                                    AnalyzeGroup(group);
                                }
                            }
                            GUILayout.FlexibleSpace();
                        }
                    }
                }
            }

            EditorGUILayout.Space(4);
            return removed;
        }

        private void DrawRuntimeAnalysisSection()
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.Label("Runtime Analysis", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Capture filtered runtime logs and optional motion traces during Play Mode.", EditorStyles.miniLabel);
            EditorGUILayout.Space(4);

            // Auto-start toggle
            bool autoStart = EditorPrefs.GetBool("MagicAIWingman_RuntimeAutoStart", false);
            EditorGUI.BeginChangeCheck();
            autoStart = EditorGUILayout.ToggleLeft("Start analysis with next Play", autoStart);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool("MagicAIWingman_RuntimeAutoStart", autoStart);
                PlayerPrefs.SetInt("MagicAIWingman_RuntimeAutoStart", autoStart ? 1 : 0);
                PlayerPrefs.Save();
            }

            EditorGUILayout.Space(6);
            // Focus scripts UI
            EditorGUILayout.LabelField("Focus Scripts (drag MonoScripts here):", EditorStyles.miniBoldLabel);
            var scriptDropRect = GUILayoutUtility.GetRect(0.0f, 60.0f, GUILayout.ExpandWidth(true));
            GUI.Box(scriptDropRect, "Drag & Drop Scripts Here");
            HandleFocusScriptsDragAndDrop(scriptDropRect);

            var focusList = LoadFocusScripts();
            if (focusList.Count == 0)
            {
                EditorGUILayout.HelpBox("No focus scripts selected. Only logs from these scripts are saved.", MessageType.None);
            }
            else
            {
                for (int i = 0; i < focusList.Count; i++)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(focusList[i]);
                    if (GUILayout.Button("Remove", GUILayout.Width(80)))
                    {
                        focusList.RemoveAt(i);
                        SaveFocusScripts(focusList);
                        i--;
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Auto add scripts from current scene", GUILayout.Height(22)))
            {
                AutoAddSceneScriptsToFocus();
            }
            if (GUILayout.Button("Auto add CUSTOM scripts", GUILayout.Height(22)))
            {
                AutoAddCustomScriptsFromScene();
            }
            if (GUILayout.Button("Remove all", GUILayout.Height(22), GUILayout.Width(110)))
            {
                ClearAllFocusScripts();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);

            // Motion trace UI
            float traceInterval = EditorPrefs.GetFloat("MagicAIWingman_TraceInterval", 1.0f);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Trace Interval (s)", GUILayout.Width(130));
            float newInterval = EditorGUILayout.Slider(traceInterval, 0.1f, 5f);
            EditorGUILayout.EndHorizontal();
            if (Mathf.Abs(newInterval - traceInterval) > 0.0001f)
            {
                EditorPrefs.SetFloat("MagicAIWingman_TraceInterval", newInterval);
                PlayerPrefs.SetFloat("MagicAIWingman_TraceInterval", newInterval);
                PlayerPrefs.Save();
            }
            EditorGUILayout.HelpBox("Lower intervals increase sampling frequency and may impact performance.", MessageType.Warning);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Objects to trace (drag scene objects here):", EditorStyles.miniBoldLabel);
            var traceDropRect = GUILayoutUtility.GetRect(0.0f, 60.0f, GUILayout.ExpandWidth(true));
            GUI.Box(traceDropRect, "Drag & Drop Scene Objects Here");
            HandleTraceDragAndDrop(traceDropRect);

            // Show current trace list
            var traceList = LoadTracePaths();
            if (traceList.Count == 0)
            {
                EditorGUILayout.HelpBox("No objects queued for tracing.", MessageType.None);
            }
            else
            {
                for (int i = 0; i < traceList.Count; i++)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(traceList[i]);
                    if (GUILayout.Button("Remove", GUILayout.Width(80)))
                    {
                        traceList.RemoveAt(i);
                        SaveTracePaths(traceList);
                        i--;
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.Space(6);

            // Prefab Watchers UI
            EditorGUILayout.LabelField("Prefab Watchers (track transforms and selected script fields)", EditorStyles.miniBoldLabel);
            var pwDrop = GUILayoutUtility.GetRect(0.0f, 50.0f, GUILayout.ExpandWidth(true));
            GUI.Box(pwDrop, "Drag & Drop Prefabs to Watch");
            HandlePrefabWatchDragAndDrop(pwDrop);

            var watchers = LoadPrefabWatchers();
            if (watchers.Count == 0)
            {
                EditorGUILayout.HelpBox("No prefab watchers configured.", MessageType.None);
            }
            else
            {
                for (int i = 0; i < watchers.Count; i++)
                {
                    var w = watchers[i];
                    EditorGUILayout.BeginVertical("box");
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField($"{w.prefabName} ({w.prefabGuid})");
                    if (GUILayout.Button("Remove", GUILayout.Width(80)))
                    {
                        watchers.RemoveAt(i);
                        SavePrefabWatchers(watchers);
                        i--; EditorGUILayout.EndHorizontal(); EditorGUILayout.EndVertical();
                        continue;
                    }
                    EditorGUILayout.EndHorizontal();

                    // Script toggles
                    EditorGUILayout.LabelField("Scripts to track:");
                    if (w.scriptClassNames == null) w.scriptClassNames = new List<string>();
                    if (w.availableScripts == null || w.availableScripts.Count == 0)
                    {
                        // Try to refresh available scripts from prefab asset
                        RefreshWatcherAvailableScripts(w);
                    }
                    if (w.availableScripts != null)
                    {
                        foreach (var cls in w.availableScripts)
                        {
                            bool has = w.scriptClassNames.Contains(cls);
                            bool newHas = EditorGUILayout.ToggleLeft(cls, has);
                            if (newHas != has)
                            {
                                if (newHas) w.scriptClassNames.Add(cls); else w.scriptClassNames.Remove(cls);
                                SavePrefabWatchers(watchers);
                            }
                        }
                    }
                    EditorGUILayout.EndVertical();
                }
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Start", GUILayout.Height(26)))
            {
                SceneIntelligenceGatherer.StartRuntimeLogAnalysis();
            }
            if (GUILayout.Button("Stop & Export", GUILayout.Height(26)))
            {
                SceneIntelligenceGatherer.StopRuntimeLogAnalysis();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawRuntimeLoggingMinimal()
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.Label("Runtime Logging (Minimal)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Capture all Debug.Log messages during Play, strip stack traces, and save to a file.", EditorStyles.miniLabel);
            EditorGUILayout.Space(4);

            bool autoStart = PlayerPrefs.GetInt("MagicAIWingman_RuntimeAutoStart_Min", 0) == 1;
            EditorGUI.BeginChangeCheck();
            autoStart = EditorGUILayout.ToggleLeft("Start logging with next Play", autoStart);
            if (EditorGUI.EndChangeCheck())
            {
                PlayerPrefs.SetInt("MagicAIWingman_RuntimeAutoStart_Min", autoStart ? 1 : 0);
                PlayerPrefs.Save();
            }

            bool autoStop = PlayerPrefs.GetInt("MagicAIWingman_RuntimeAutoStop_Min", 0) == 1;
            EditorGUI.BeginChangeCheck();
            autoStop = EditorGUILayout.ToggleLeft("Stop logging with Stop Play", autoStop);
            if (EditorGUI.EndChangeCheck())
            {
                PlayerPrefs.SetInt("MagicAIWingman_RuntimeAutoStop_Min", autoStop ? 1 : 0);
                PlayerPrefs.Save();
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(RuntimeMinimalLogger.IsActive());
            if (GUILayout.Button(RuntimeMinimalLogger.IsActive() ? "Logging…" : "Start", GUILayout.Height(26)))
            {
                RuntimeMinimalLogger.Start();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUI.BeginDisabledGroup(!RuntimeMinimalLogger.IsActive());
            if (GUILayout.Button("Stop & Export", GUILayout.Height(26)))
            {
                RuntimeMinimalLogger.StopAndExport();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            var logs = RuntimeMinimalLogger.GetExistingLogs();
            if (logs.Count == 0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.HelpBox("No runtime logs exported yet.", MessageType.Info);
                _selectedRuntimeLogPaths.Clear();
            }
            else
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label("Existing Runtime Logs", EditorStyles.miniBoldLabel);
                GUILayout.FlexibleSpace();

                bool anySelected = logs.Any(l => _selectedRuntimeLogPaths.Contains(l.FilePath));
                bool allSelected = logs.Count > 0 && logs.All(l => _selectedRuntimeLogPaths.Contains(l.FilePath));
                EditorGUI.BeginChangeCheck();
                EditorGUI.showMixedValue = anySelected && !allSelected;
                bool selectAll = GUILayout.Toggle(allSelected, "Select All", GUILayout.Width(100));
                EditorGUI.showMixedValue = false;
                if (EditorGUI.EndChangeCheck())
                {
                    SetRuntimeLogSelection(logs, selectAll);
                }

                if (GUILayout.Button("Delete All", GUILayout.Width(100), GUILayout.Height(22)))
                {
                    if (EditorUtility.DisplayDialog("Delete all runtime logs?",
                            $"Delete all {logs.Count} runtime log(s)? This cannot be undone.", "Delete", "Cancel"))
                    {
                        var targets = logs.Select(l => l.FilePath).ToList();
                        if (RuntimeMinimalLogger.DeleteLogs(targets))
                        {
                            _selectedRuntimeLogPaths.Clear();
                            EditorGUILayout.EndHorizontal();
                            EditorGUILayout.EndVertical();
                            Repaint();
                            GUIUtility.ExitGUI();
                            return;
                        }
                    }
                }
                EditorGUILayout.EndHorizontal();
                TrimRuntimeLogSelections(logs);
                bool deleted = false;
                for (int i = 0; i < logs.Count; i++)
                {
                    var log = logs[i];
                        var createdLocal = log.CreatedUtc.ToLocalTime();
                        string createdLabel = createdLocal.ToString("yyyy-MM-dd HH:mm:ss");
                        string tooltip = $"Created: {createdLabel}\nUpdated: {log.LastModifiedUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}\nSize: {FormatFileSize(log.SizeBytes)}\nPath: {log.FilePath}";

                        EditorGUILayout.BeginHorizontal();
                        bool selected = _selectedRuntimeLogPaths.Contains(log.FilePath);
                        bool newSelected = GUILayout.Toggle(selected, GUIContent.none, GUILayout.Width(18));
                        if (newSelected != selected)
                        {
                            if (newSelected) _selectedRuntimeLogPaths.Add(log.FilePath);
                            else _selectedRuntimeLogPaths.Remove(log.FilePath);
                        }
                        if (GUILayout.Button(new GUIContent("Copy Path", "Copy the runtime log path to the clipboard"), GUILayout.Width(80)))
                        {
                            CopyRuntimeLogPath(log.FilePath);
                        }
                        EditorGUILayout.LabelField(new GUIContent(log.FileName, tooltip), GUILayout.ExpandWidth(true));
                        GUILayout.Label(createdLabel, EditorStyles.miniLabel, GUILayout.Width(150));
                        GUILayout.Label(FormatFileSize(log.SizeBytes), EditorStyles.miniLabel, GUILayout.Width(60));
                        if (GUILayout.Button("Open", GUILayout.Width(58)))
                        {
                        EditorUtility.OpenWithDefaultApp(log.FilePath);
                    }
                    if (GUILayout.Button("Reveal", GUILayout.Width(58)))
                    {
                        EditorUtility.RevealInFinder(log.FilePath);
                    }
                    if (GUILayout.Button("Delete", GUILayout.Width(58)))
                    {
                        if (EditorUtility.DisplayDialog("Delete runtime log?",
                                $"Delete '{log.FileName}'? This cannot be undone.", "Delete", "Cancel"))
                        {
                            if (RuntimeMinimalLogger.DeleteLog(log.FilePath))
                            {
                                _selectedRuntimeLogPaths.Remove(log.FilePath);
                                deleted = true;
                            }
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                    if (deleted) break;
                }

                if (!deleted && _selectedRuntimeLogPaths.Count > 0)
                {
                    EditorGUILayout.Space(6);
                    EditorGUILayout.HelpBox($"{_selectedRuntimeLogPaths.Count} runtime log(s) selected", MessageType.Info);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Delete Selected", GUILayout.Height(24)))
                    {
                        if (EditorUtility.DisplayDialog("Delete selected runtime logs?",
                                $"Delete {_selectedRuntimeLogPaths.Count} selected log(s)? This cannot be undone.", "Delete", "Cancel"))
                        {
                            var targets = logs.Where(l => _selectedRuntimeLogPaths.Contains(l.FilePath))
                                              .Select(l => l.FilePath)
                                              .ToList();
                            if (RuntimeMinimalLogger.DeleteLogs(targets))
                            {
                                _selectedRuntimeLogPaths.Clear();
                                EditorGUILayout.EndHorizontal();
                                EditorGUILayout.EndVertical();
                                Repaint();
                                GUIUtility.ExitGUI();
                                return;
                            }
                        }
                    }
                    if (GUILayout.Button("Copy Paths of Selected", GUILayout.Height(24)))
                    {
                        var paths = logs.Where(l => _selectedRuntimeLogPaths.Contains(l.FilePath))
                                        .Select(l => l.FilePath)
                                        .ToList();
                        if (paths.Count > 0)
                        {
                            var formatted = paths
                                .Select(p => "@" + MagicWingmanReportUtils.ToProjectRelativePath(p))
                                .ToList();
                            EditorGUIUtility.systemCopyBuffer = string.Join("\n", formatted);
                            ShowNotification(new GUIContent("Copied selected runtime log paths"));
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }

                if (deleted)
                {
                    Repaint();
                    EditorGUILayout.EndVertical();
                    GUIUtility.ExitGUI();
                    return;
                }

                EditorGUILayout.Space(4);
                if (GUILayout.Button("Open Log Folder", GUILayout.Height(22)))
                {
                    var directory = RuntimeMinimalLogger.GetLogDirectoryPath();
                    EditorUtility.RevealInFinder(directory);
                }
            }
            EditorGUILayout.EndVertical();
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes <= 0) return "0B";
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            int unit = 0;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }
            return unit == 0 ? $"{bytes}{units[unit]}" : $"{size:0.0}{units[unit]}";
        }

        [System.Serializable]
        private class PrefabGroupSaveData
        {
            public string id;
            public string name;
            public List<string> prefabGuids = new List<string>();
        }

        [System.Serializable]
        private class PrefabGroupSaveCollection
        {
            public List<PrefabGroupSaveData> groups = new List<PrefabGroupSaveData>();
        }

        private class PrefabGroupEntry
        {
            public string id;
            public string name;
            public List<string> prefabGuids = new List<string>();
            public List<GameObject> prefabAssets = new List<GameObject>();
        }

        [System.Serializable]
        private class PrefabWatchEntry
        {
            public string prefabGuid;
            public string prefabName;
            public List<string> scriptClassNames = new List<string>();
            // Editor-only helper cache
            public List<string> availableScripts = new List<string>();
        }

        [System.Serializable]
        private class PrefabWatchConfig { public List<PrefabWatchEntry> entries = new List<PrefabWatchEntry>(); }

        private void HandlePrefabWatchDragAndDrop(Rect dropArea)
        {
            var evt = Event.current;
            if (!dropArea.Contains(evt.mousePosition)) return;
            switch (evt.type)
            {
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        var list = LoadPrefabWatchers();
                        foreach (var obj in DragAndDrop.objectReferences)
                        {
                            var go = obj as GameObject; if (go == null) continue;
                            var path = AssetDatabase.GetAssetPath(go);
                            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)) continue;
                            var guid = AssetDatabase.AssetPathToGUID(path);
                            if (list.Any(e => e.prefabGuid == guid)) continue;
                            var entry = new PrefabWatchEntry { prefabGuid = guid, prefabName = go.name };
                            entry.availableScripts = GetPrefabScriptClasses(go);
                            list.Add(entry);
                        }
                        SavePrefabWatchers(list);
                    }
                    evt.Use();
                    break;
            }
        }

        private List<string> GetPrefabScriptClasses(GameObject prefabAsset)
        {
            var set = new HashSet<string>();
            var tmp = prefabAsset.GetComponentsInChildren<MonoBehaviour>(true);
            foreach (var mb in tmp)
            {
                if (mb == null) continue;
                var t = mb.GetType(); if (t == null) continue;
                string full = string.IsNullOrEmpty(t.Namespace) ? t.Name : (t.Namespace + "." + t.Name);
                set.Add(full);
            }
            return set.OrderBy(s => s).ToList();
        }

        private List<PrefabWatchEntry> LoadPrefabWatchers()
        {
            var json = EditorPrefs.GetString("MagicAIWingman_PrefabWatchers", string.Empty);
            if (string.IsNullOrEmpty(json)) return new List<PrefabWatchEntry>();
            var cfg = JsonUtility.FromJson<PrefabWatchConfig>(json);
            return cfg?.entries ?? new List<PrefabWatchEntry>();
        }

        private void SavePrefabWatchers(List<PrefabWatchEntry> entries)
        {
            var cfg = new PrefabWatchConfig { entries = entries };
            var json = JsonUtility.ToJson(cfg);
            EditorPrefs.SetString("MagicAIWingman_PrefabWatchers", json);
            PlayerPrefs.SetString("MagicAIWingman_PrefabWatchers", json); // runtime reads from here
            PlayerPrefs.Save();
        }

        private void RefreshWatcherAvailableScripts(PrefabWatchEntry w)
        {
            var path = AssetDatabase.GUIDToAssetPath(w.prefabGuid);
            if (string.IsNullOrEmpty(path)) return;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) return;
            w.availableScripts = GetPrefabScriptClasses(go);
        }

        // Offline scenes helpers
        private List<string> LoadQueuedSceneGuids()
        {
            var data = EditorUserSettings.GetConfigValue(SceneQueueKey);
            if (string.IsNullOrEmpty(data)) return new List<string>();
            var entries = data.Split(new[] { '|' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
            bool mutated = false;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                // Migrate old path-based storage to GUIDs
                if (e.EndsWith(".unity") || e.Contains("/"))
                {
                    var guid = AssetDatabase.AssetPathToGUID(e);
                    if (!string.IsNullOrEmpty(guid))
                    {
                        entries[i] = guid;
                        mutated = true;
                    }
                }
            }
            if (mutated) SaveQueuedSceneGuids(entries);
            return entries.Distinct().ToList();
        }

        private void SaveQueuedSceneGuids(List<string> guids)
        {
            var compact = string.Join("|", guids.Distinct().ToArray());
            EditorUserSettings.SetConfigValue(SceneQueueKey, compact);
        }

        private void TryMigrateSceneQueueFromAsset()
        {
            // If an old asset exists, migrate once and delete it so it won't be exported in packages
            const string oldPath = "Assets/Magic AI Wingman/Config/MagicWingmanConfig.asset";
            var obj = AssetDatabase.LoadAssetAtPath<MagicWingmanConfig>(oldPath);
            if (obj == null) return;
            try
            {
                if (obj.queuedScenePaths != null && obj.queuedScenePaths.Count > 0)
                {
                    var guids = new System.Collections.Generic.List<string>();
                    foreach (var p in obj.queuedScenePaths)
                    {
                        var g = AssetDatabase.AssetPathToGUID(p);
                        if (!string.IsNullOrEmpty(g)) guids.Add(g);
                    }
                    if (guids.Count > 0) SaveQueuedSceneGuids(guids);
                }
            }
            catch { }
            finally
            {
                AssetDatabase.DeleteAsset(oldPath);
                // Optionally remove empty folder
                if (AssetDatabase.IsValidFolder("Assets/Magic AI Wingman/Config") &&
                    AssetDatabase.FindAssets(string.Empty, new[] { "Assets/Magic AI Wingman/Config" }).Length == 0)
                {
                    AssetDatabase.DeleteAsset("Assets/Magic AI Wingman/Config");
                }
                AssetDatabase.Refresh();
            }
        }

        private void HandleSceneDragAndDrop(Rect dropArea)
        {
            var evt = Event.current;
            if (!dropArea.Contains(evt.mousePosition)) return;
            switch (evt.type)
            {
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        var list = LoadQueuedSceneGuids();
                        foreach (var obj in DragAndDrop.objectReferences)
                        {
                            var scn = obj as SceneAsset;
                            if (scn == null) continue;
                            var path = AssetDatabase.GetAssetPath(scn);
                            if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity", System.StringComparison.OrdinalIgnoreCase)) continue;
                            var guid = AssetDatabase.AssetPathToGUID(path);
                            if (!string.IsNullOrEmpty(guid) && !list.Contains(guid)) list.Add(guid);
                        }
                        SaveQueuedSceneGuids(list);
                    }
                    evt.Use();
                    break;
            }
        }

        private void TrimRuntimeLogSelections(IReadOnlyList<RuntimeMinimalLogger.RuntimeLogFileInfo> logs)
        {
            if (_selectedRuntimeLogPaths.Count == 0) return;
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var log in logs)
            {
                existing.Add(log.FilePath);
            }

            var toRemove = _selectedRuntimeLogPaths.Where(p => !existing.Contains(p)).ToList();
            foreach (var path in toRemove)
            {
                _selectedRuntimeLogPaths.Remove(path);
            }
        }

        private void SetRuntimeLogSelection(IReadOnlyList<RuntimeMinimalLogger.RuntimeLogFileInfo> logs, bool selectAll)
        {
            if (logs == null) return;
            if (selectAll)
            {
                foreach (var log in logs)
                {
                    _selectedRuntimeLogPaths.Add(log.FilePath);
                }
            }
            else
            {
                _selectedRuntimeLogPaths.Clear();
            }
        }

        private void TrimSceneSelections(IReadOnlyList<string> scenes)
        {
            if (_selectedSceneQueueGuids.Count == 0) return;
            var existing = new HashSet<string>(scenes ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _selectedSceneQueueGuids.RemoveWhere(g => !existing.Contains(g));
        }

        private void SetSceneSelections(IReadOnlyList<string> scenes, bool selectAll)
        {
            if (scenes == null) return;
            if (selectAll)
            {
                foreach (var guid in scenes)
                {
                    if (string.IsNullOrEmpty(guid)) continue;
                    _selectedSceneQueueGuids.Add(guid);
                }
            }
            else
            {
                _selectedSceneQueueGuids.Clear();
            }
        }

        private void CopySelectedSceneAnalysisPaths(IEnumerable<string> currentScenes)
        {
            if (currentScenes == null) return;
            var formatted = new List<string>();
            foreach (var guid in currentScenes)
            {
                if (!_selectedSceneQueueGuids.Contains(guid)) continue;
                if (!TryGetSceneAnalysisReportPath(guid, out var absolutePath, out _)) continue;
                var projectRelative = MagicWingmanReportUtils.ToProjectRelativePath(absolutePath);
                if (string.IsNullOrEmpty(projectRelative)) continue;
                formatted.Add("@" + projectRelative);
            }

            if (formatted.Count > 0)
            {
                EditorGUIUtility.systemCopyBuffer = string.Join("\n", formatted);
                ShowNotification(new GUIContent("Copied selected scene analysis paths"));
            }
            else
            {
                ShowNotification(new GUIContent("No scene analysis paths available"));
            }
        }

        private void RemoveSelectedScenes(List<string> scenes)
        {
            if (scenes == null || _selectedSceneQueueGuids.Count == 0) return;
            scenes.RemoveAll(g => _selectedSceneQueueGuids.Contains(g));
            SaveQueuedSceneGuids(scenes);
            TrimSceneSelections(scenes);
        }

        private void AnalyzeScenes(IEnumerable<string> sceneGuids)
        {
            if (sceneGuids == null) return;
            bool analyzed = false;
            foreach (var guid in sceneGuids)
            {
                if (string.IsNullOrEmpty(guid)) continue;
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;
                SceneIntelligenceGatherer.AnalyzeSceneAtPath(path);
                analyzed = true;
            }
            if (analyzed)
            {
                AssetDatabase.Refresh();
            }
        }

        private void TrimPrefabSelections()
        {
            if (_selectedPrefabGuids.Count == 0) return;
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in _prefabGroups)
            {
                if (group?.prefabGuids == null) continue;
                foreach (var guid in group.prefabGuids)
                {
                    if (string.IsNullOrEmpty(guid)) continue;
                    existing.Add(guid);
                }
            }
            _selectedPrefabGuids.RemoveWhere(g => !existing.Contains(g));
        }

        private void SetPrefabGroupSelection(PrefabGroupEntry group, bool selectAll)
        {
            if (group?.prefabGuids == null) return;
            if (selectAll)
            {
                foreach (var guid in group.prefabGuids)
                {
                    if (string.IsNullOrEmpty(guid)) continue;
                    _selectedPrefabGuids.Add(guid);
                }
            }
            else
            {
                foreach (var guid in group.prefabGuids)
                {
                    if (string.IsNullOrEmpty(guid)) continue;
                    _selectedPrefabGuids.Remove(guid);
                }
            }
        }

        private void CopySelectedPrefabAnalysisPaths()
        {
            if (_selectedPrefabGuids.Count == 0) return;
            var formatted = new List<string>();
            foreach (var guid in _selectedPrefabGuids)
            {
                if (string.IsNullOrEmpty(guid)) continue;
                if (!TryGetPrefabAnalysisReportPath(guid, out var absolutePath, out _)) continue;
                var projectRelative = MagicWingmanReportUtils.ToProjectRelativePath(absolutePath);
                if (string.IsNullOrEmpty(projectRelative)) continue;
                formatted.Add("@" + projectRelative);
            }

            if (formatted.Count > 0)
            {
                EditorGUIUtility.systemCopyBuffer = string.Join("\n", formatted);
                ShowNotification(new GUIContent("Copied selected prefab analysis paths"));
            }
            else
            {
                ShowNotification(new GUIContent("No prefab analysis paths available"));
            }
        }

        private void RemoveSelectedPrefabs()
        {
            if (_selectedPrefabGuids.Count == 0) return;
            foreach (var group in _prefabGroups)
            {
                if (group?.prefabGuids == null) continue;
                for (int i = group.prefabGuids.Count - 1; i >= 0; i--)
                {
                    var guid = group.prefabGuids[i];
                    if (string.IsNullOrEmpty(guid) || !_selectedPrefabGuids.Contains(guid)) continue;
                    if (group.prefabAssets != null && i < group.prefabAssets.Count)
                    {
                        group.prefabAssets.RemoveAt(i);
                    }
                    group.prefabGuids.RemoveAt(i);
                }
            }
            _selectedPrefabGuids.Clear();
            SavePrefabGroups();
        }

        private void AnalyzeSelectedPrefabs()
        {
            if (_selectedPrefabGuids.Count == 0) return;
            int analyzed = 0;
            foreach (var guid in _selectedPrefabGuids.ToList())
            {
                if (string.IsNullOrEmpty(guid)) continue;
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                PrefabIntelligenceAnalyzer.AnalyzeAndWritePrefab(go);
                analyzed++;
            }

            if (analyzed > 0)
            {
                AssetDatabase.Refresh();
                ShowNotification(new GUIContent($"Analyzed {analyzed} prefab(s)"));
            }
            else
            {
                ShowNotification(new GUIContent("No prefabs available to analyze"));
            }
        }

        private string GetPrefabGuidAt(PrefabGroupEntry group, int index)
        {
            if (group == null) return null;
            if (group.prefabGuids != null && index >= 0 && index < group.prefabGuids.Count)
            {
                var guid = group.prefabGuids[index];
                if (!string.IsNullOrEmpty(guid)) return guid;
            }

            if (group.prefabAssets == null || index < 0 || index >= group.prefabAssets.Count) return null;
            var asset = group.prefabAssets[index];
            if (asset == null) return null;
            var path = AssetDatabase.GetAssetPath(asset);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.AssetPathToGUID(path);
        }

        private void HandleFocusScriptsDragAndDrop(Rect dropArea)
        {
            var evt = Event.current;
            if (!dropArea.Contains(evt.mousePosition)) return;
            switch (evt.type)
            {
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        var list = LoadFocusScripts();
                        foreach (var obj in DragAndDrop.objectReferences)
                        {
                            var ms = obj as MonoScript;
                            if (ms == null) continue;
                            var t = ms.GetClass();
                            if (t == null) continue;
                            string full = string.IsNullOrEmpty(t.Namespace) ? t.Name : (t.Namespace + "." + t.Name);
                            if (!string.IsNullOrEmpty(full) && !list.Contains(full)) list.Add(full);
                        }
                        SaveFocusScripts(list);
                    }
                    evt.Use();
                    break;
            }
        }

        private List<string> LoadFocusScripts()
        {
            var data = EditorPrefs.GetString("MagicAIWingman_FocusScriptClasses", string.Empty);
            if (string.IsNullOrEmpty(data)) return new List<string>();
            return data.Split(new[] { '|' }, System.StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
        }

        private void SaveFocusScripts(List<string> classes)
        {
            var compact = string.Join("|", classes.Distinct().ToArray());
            EditorPrefs.SetString("MagicAIWingman_FocusScriptClasses", compact);
            PlayerPrefs.SetString("MagicAIWingman_FocusScriptClasses", compact);
            PlayerPrefs.Save();
        }

        private void AutoAddSceneScriptsToFocus()
        {
            var existing = new HashSet<string>(LoadFocusScripts());
            var activeScene = SceneManager.GetActiveScene();
            var roots = activeScene.IsValid() ? activeScene.GetRootGameObjects() : new GameObject[0];
            foreach (var root in roots)
            {
                if (root == null) continue;
                var behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
                foreach (var mb in behaviours)
                {
                    if (mb == null) continue;
                    var t = mb.GetType();
                    if (t == null) continue;
                    string full = string.IsNullOrEmpty(t.Namespace) ? t.Name : (t.Namespace + "." + t.Name);
                    if (!string.IsNullOrEmpty(full)) existing.Add(full);
                }
            }
            SaveFocusScripts(existing.ToList());
        }

        private void AutoAddCustomScriptsFromScene()
        {
            var existing = new HashSet<string>(LoadFocusScripts());
            var activeScene = SceneManager.GetActiveScene();
            var roots = activeScene.IsValid() ? activeScene.GetRootGameObjects() : new GameObject[0];
            foreach (var root in roots)
            {
                if (root == null) continue;
                var behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
                foreach (var mb in behaviours)
                {
                    if (mb == null) continue;
                    // Resolve MonoScript to check asset path
                    var script = MonoScript.FromMonoBehaviour(mb);
                    if (script == null) continue;
                    var path = AssetDatabase.GetAssetPath(script);
                    if (string.IsNullOrEmpty(path)) continue;
                    // Only include scripts inside the project's Assets folder (exclude packages/built-ins)
                    if (!path.StartsWith("Assets/")) continue;
                    var t = mb.GetType();
                    if (t == null) continue;
                    string full = string.IsNullOrEmpty(t.Namespace) ? t.Name : (t.Namespace + "." + t.Name);
                    if (!string.IsNullOrEmpty(full)) existing.Add(full);
                }
            }
            SaveFocusScripts(existing.ToList());
        }

        private void ClearAllFocusScripts()
        {
            EditorPrefs.DeleteKey("MagicAIWingman_FocusScriptClasses");
            PlayerPrefs.DeleteKey("MagicAIWingman_FocusScriptClasses");
            PlayerPrefs.Save();
        }

        private void HandleTraceDragAndDrop(Rect dropArea)
        {
            var evt = Event.current;
            if (!dropArea.Contains(evt.mousePosition)) return;
            switch (evt.type)
            {
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        var list = LoadTracePaths();
                        foreach (var obj in DragAndDrop.objectReferences)
                        {
                            var go = obj as GameObject;
                            if (go == null) continue;
                            // Only allow scene objects (not assets)
                            if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(go))) continue;
                            string path = GetTransformPath(go.transform);
                            if (!string.IsNullOrEmpty(path) && !list.Contains(path)) list.Add(path);
                        }
                        SaveTracePaths(list);
                    }
                    evt.Use();
                    break;
            }
        }

        private List<string> LoadTracePaths()
        {
            var data = EditorPrefs.GetString("MagicAIWingman_TracePaths", string.Empty);
            if (string.IsNullOrEmpty(data)) return new List<string>();
            return data.Split(new[] { '|' }, System.StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
        }

        private void SaveTracePaths(List<string> paths)
        {
            var compact = string.Join("|", paths.Distinct().ToArray());
            EditorPrefs.SetString("MagicAIWingman_TracePaths", compact);
            PlayerPrefs.SetString("MagicAIWingman_TracePaths", compact);
            PlayerPrefs.Save();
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

        private void HandlePrefabDragAndDrop(Rect dropArea, PrefabGroupEntry targetGroup)
        {
            var evt = Event.current;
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
                            if (obj is GameObject go)
                            {
                                TryAddPrefabToGroup(go, targetGroup);
                            }
                        }
                    }
                    evt.Use();
                    break;
            }
        }

        private void TryAddPrefabToGroup(GameObject go, PrefabGroupEntry group)
        {
            if (go == null || group == null) return;
            group.prefabGuids ??= new List<string>();
            group.prefabAssets ??= new List<GameObject>();
            var path = AssetDatabase.GetAssetPath(go);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)) return;
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid)) return;
            if (group.prefabGuids.Contains(guid)) return;

            group.prefabGuids.Add(guid);
            group.prefabAssets.Add(go);
            SavePrefabGroups();
        }

        private void RemovePrefabFromGroup(PrefabGroupEntry group, int index)
        {
            if (group == null) return;
            if (index < 0 || index >= group.prefabAssets.Count) return;
            group.prefabGuids ??= new List<string>();

            var asset = group.prefabAssets[index];
            var path = AssetDatabase.GetAssetPath(asset);
            var guid = string.IsNullOrEmpty(path) ? null : AssetDatabase.AssetPathToGUID(path);

            group.prefabAssets.RemoveAt(index);
            if (!string.IsNullOrEmpty(guid))
            {
                _selectedPrefabGuids.Remove(guid);
                group.prefabGuids.Remove(guid);
            }
            else if (index < group.prefabGuids.Count)
            {
                var fallbackGuid = group.prefabGuids[index];
                if (!string.IsNullOrEmpty(fallbackGuid))
                {
                    _selectedPrefabGuids.Remove(fallbackGuid);
                }
                group.prefabGuids.RemoveAt(index);
            }

            SavePrefabGroups();
        }

        private bool RefreshGroupAssets(PrefabGroupEntry group)
        {
            if (group == null) return false;

            var uniqueGuids = new HashSet<string>();
            var resolvedGuids = new List<string>();
            var resolvedAssets = new List<GameObject>();

            if (group.prefabGuids == null)
            {
                group.prefabGuids = new List<string>();
            }

            foreach (var guid in group.prefabGuids)
            {
                if (string.IsNullOrEmpty(guid)) continue;
                if (!uniqueGuids.Add(guid)) continue;

                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;

                resolvedGuids.Add(guid);
                resolvedAssets.Add(go);
            }

            bool changed = false;
            var currentGuids = group.prefabGuids ?? new List<string>();
            if (currentGuids.Count != resolvedGuids.Count || !currentGuids.SequenceEqual(resolvedGuids))
            {
                changed = true;
            }
            var currentAssets = group.prefabAssets ?? new List<GameObject>();
            if (currentAssets.Count != resolvedAssets.Count || !currentAssets.SequenceEqual(resolvedAssets))
            {
                changed = true;
            }

            group.prefabGuids = resolvedGuids;
            group.prefabAssets = resolvedAssets;
            return changed;
        }

        private void LoadPrefabGroups()
        {
            _prefabGroups.Clear();
            _groupFoldouts.Clear();

            var json = EditorPrefs.GetString(PrefabGroupPrefsKey, string.Empty);
            bool loaded = false;
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var payload = JsonUtility.FromJson<PrefabGroupSaveCollection>(json);
                    if (payload != null && payload.groups != null)
                    {
                        foreach (var groupData in payload.groups)
                        {
                            if (groupData == null) continue;
                            var entry = new PrefabGroupEntry
                            {
                                id = string.IsNullOrEmpty(groupData.id) ? System.Guid.NewGuid().ToString("N") : groupData.id,
                                name = string.IsNullOrWhiteSpace(groupData.name) ? "Prefab Group" : groupData.name.Trim(),
                                prefabGuids = groupData.prefabGuids != null ? new List<string>(groupData.prefabGuids) : new List<string>()
                            };
                            RefreshGroupAssets(entry);
                            _prefabGroups.Add(entry);
                            _groupFoldouts[entry.id] = EditorPrefs.GetBool(GetGroupFoldoutKey(entry.id), true);
                        }
                        loaded = _prefabGroups.Count > 0;
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"Magic AI Wingman: Failed to load prefab groups. Resetting queue. {e.Message}");
                }
            }

            if (!loaded)
            {
                var data = EditorPrefs.GetString(PrefabQueuePrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(data))
                {
                    var group = new PrefabGroupEntry
                    {
                        id = System.Guid.NewGuid().ToString("N"),
                        name = "Default Group"
                    };
                    var guids = data.Split(new[] { '|' }, System.StringSplitOptions.RemoveEmptyEntries).Distinct();
                    foreach (var guid in guids)
                    {
                        var path = AssetDatabase.GUIDToAssetPath(guid);
                        if (string.IsNullOrEmpty(path)) continue;
                        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        if (go == null) continue;
                        group.prefabGuids.Add(guid);
                        group.prefabAssets.Add(go);
                    }
                    if (group.prefabGuids.Count > 0)
                    {
                        _prefabGroups.Add(group);
                        _groupFoldouts[group.id] = true;
                    }
                    SavePrefabGroups();
                }
            }
        }

        private void SavePrefabGroups()
        {
            var payload = new PrefabGroupSaveCollection();
            foreach (var group in _prefabGroups)
            {
                if (group == null) continue;
                var serialized = new PrefabGroupSaveData
                {
                    id = string.IsNullOrEmpty(group.id) ? System.Guid.NewGuid().ToString("N") : group.id,
                    name = string.IsNullOrWhiteSpace(group.name) ? "Prefab Group" : group.name.Trim(),
                    prefabGuids = new List<string>(group.prefabGuids ?? new List<string>())
                };
                payload.groups.Add(serialized);

                bool isOpen = _groupFoldouts.TryGetValue(serialized.id, out var open) ? open : true;
                _groupFoldouts[serialized.id] = isOpen;
                EditorPrefs.SetBool(GetGroupFoldoutKey(serialized.id), isOpen);
            }

            if (payload.groups.Count == 0)
            {
                EditorPrefs.DeleteKey(PrefabGroupPrefsKey);
            }
            else
            {
                var json = JsonUtility.ToJson(payload);
                EditorPrefs.SetString(PrefabGroupPrefsKey, json);
            }
        }

        private PrefabGroupEntry AddPrefabGroup(string initialName = null)
        {
            var entry = new PrefabGroupEntry
            {
                id = System.Guid.NewGuid().ToString("N"),
                name = string.IsNullOrWhiteSpace(initialName) ? $"Group {_prefabGroups.Count + 1}" : initialName.Trim(),
                prefabGuids = new List<string>(),
                prefabAssets = new List<GameObject>()
            };
            _prefabGroups.Add(entry);
            _groupFoldouts[entry.id] = true;
            SavePrefabGroups();
            return entry;
        }

        private void RemovePrefabGroupAt(int index)
        {
            if (index < 0 || index >= _prefabGroups.Count) return;
            var group = _prefabGroups[index];
            _prefabGroups.RemoveAt(index);
            if (group != null)
            {
                if (group.prefabGuids != null)
                {
                    foreach (var guid in group.prefabGuids)
                    {
                        if (string.IsNullOrEmpty(guid)) continue;
                        _selectedPrefabGuids.Remove(guid);
                    }
                }
                EditorPrefs.DeleteKey(GetGroupFoldoutKey(group.id));
            }
            SavePrefabGroups();
        }

        private void RemovePrefabGroup(PrefabGroupEntry group)
        {
            if (group == null) return;
            var index = _prefabGroups.IndexOf(group);
            if (index >= 0)
            {
                RemovePrefabGroupAt(index);
            }
        }

        private string GetGroupFoldoutKey(string groupId)
        {
            return $"MagicAIWingman_PrefabGroupFoldout_{groupId}";
        }

        private int GetTotalQueuedPrefabs()
        {
            int total = 0;
            foreach (var group in _prefabGroups)
            {
                if (group?.prefabAssets == null) continue;
                total += group.prefabAssets.Count;
            }
            return total;
        }

        private void AnalyzeGroup(PrefabGroupEntry group)
        {
            if (group == null)
            {
                return;
            }

            bool changed = RefreshGroupAssets(group);
            if (changed)
            {
                SavePrefabGroups();
            }

            if (group.prefabAssets.Count == 0)
            {
                Debug.LogWarning("Magic AI Wingman: No prefabs queued in this group to analyze.");
                return;
            }

            int analyzed = 0;
            foreach (var go in group.prefabAssets.ToList())
            {
                if (go == null) continue;
                try
                {
                    PrefabIntelligenceAnalyzer.AnalyzeAndWritePrefab(go);
                    analyzed++;
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Prefab analysis failed for {go?.name}: {e.Message}");
                }
            }
            AssetDatabase.Refresh();
            Debug.Log($"Magic AI Wingman: Analyzed {analyzed} prefab(s) from '{group.name}'. Reports in Assets/Magic AI Wingman/Prefab Analysis");
        }

        private void AnalyzeAllGroups()
        {
            if (_prefabGroups.Count == 0)
            {
                Debug.LogWarning("Magic AI Wingman: No prefab groups configured.");
                return;
            }

            int analyzed = 0;
            bool refreshed = false;
            foreach (var group in _prefabGroups)
            {
                if (group == null) continue;
                if (RefreshGroupAssets(group))
                {
                    refreshed = true;
                }
                if (group.prefabAssets == null) continue;
                foreach (var go in group.prefabAssets.ToList())
                {
                    if (go == null) continue;
                    try
                    {
                        PrefabIntelligenceAnalyzer.AnalyzeAndWritePrefab(go);
                        analyzed++;
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"Prefab analysis failed for {go?.name}: {e.Message}");
                    }
                }
            }

            if (refreshed)
            {
                SavePrefabGroups();
            }

            if (analyzed == 0)
            {
                Debug.LogWarning("Magic AI Wingman: No prefabs queued to analyze.");
                return;
            }

            AssetDatabase.Refresh();
            Debug.Log($"Magic AI Wingman: Analyzed {analyzed} queued prefab(s). Reports in Assets/Magic AI Wingman/Prefab Analysis");
        }
    }
}
