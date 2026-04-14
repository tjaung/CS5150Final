using UnityEngine;
using UnityEditor;

namespace AirCade.SceneIntelligence
{
    // 
    /// Helper for setting up Runtime Log Analysis in the scene
    
    public class RuntimeLogAnalysisSetup : EditorWindow
    {
        //[MenuItem("AirCade/Scene Intelligence/Setup & Test Runtime Analysis")]
        public static void ShowSetupWindow()
        {
            var window = GetWindow<RuntimeLogAnalysisSetup>("Runtime Log Analysis Setup");
            window.minSize = new Vector2(400, 300);
            window.Show();
        }
        
        private void OnGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Runtime Log Analysis Setup", EditorStyles.boldLabel);
            EditorGUILayout.Space();
            
            EditorGUILayout.HelpBox(
                "Runtime Log Analysis captures and filters Unity Debug.Log messages during gameplay to help identify issues and understand system flows.",
                MessageType.Info
            );
            
            EditorGUILayout.Space();
            
            // Status
            if (Application.isPlaying)
            {
                var analyzer = UnityEngine.Object.FindFirstObjectByType<AirCade.SceneIntelligence.RuntimeLogAnalyzer>();
                if (analyzer != null)
                {
                    EditorGUILayout.HelpBox("✅ Runtime Log Analyzer is active in the scene", MessageType.Info);
                    
                    if (GUILayout.Button("Stop & Export Analysis"))
                    {
                        analyzer.StopAndExport();
                    }
                }
                else
                {
                    EditorGUILayout.HelpBox("⚠️ No Runtime Log Analyzer found in scene", MessageType.Warning);
                    
                    if (GUILayout.Button("Start Runtime Log Analysis"))
                    {
                        AirCade.Editor.SceneIntelligenceGatherer.StartRuntimeLogAnalysis();
                    }
                }
            }
            else
            {
                EditorGUILayout.HelpBox("⏸️ Enter Play Mode to start runtime log analysis", MessageType.Warning);
            }
            
            EditorGUILayout.Space();
            
            // Help section
            EditorGUILayout.LabelField("How to Use:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("1. Enter Play Mode", EditorStyles.label);
            EditorGUILayout.LabelField("2. Start Runtime Log Analysis", EditorStyles.label);
            EditorGUILayout.LabelField("3. Play the game normally", EditorStyles.label);
            EditorGUILayout.LabelField("4. Stop & Export when done", EditorStyles.label);
            EditorGUILayout.LabelField("5. Review RUNTIME_LOG_ANALYSIS.txt", EditorStyles.label);
            
            EditorGUILayout.Space();
            
            // Features
            EditorGUILayout.LabelField("What it Captures:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("• Bot AI decisions and movement", EditorStyles.label);
            EditorGUILayout.LabelField("• Player spawn sequences", EditorStyles.label);
            EditorGUILayout.LabelField("• Network events and data flow", EditorStyles.label);
            EditorGUILayout.LabelField("• Health system events", EditorStyles.label);
            EditorGUILayout.LabelField("• Power-up and orb collection", EditorStyles.label);
            EditorGUILayout.LabelField("• UI state changes", EditorStyles.label);
            EditorGUILayout.LabelField("• Errors and warnings", EditorStyles.label);
            
            EditorGUILayout.Space();
            
            // Advanced options
            EditorGUILayout.LabelField("Filter Prefixes:", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Focuses on logs starting with: BOT, TIMER, PASS, FAIL, EASY, Bot mode, etc.", EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Ignores: Collision, Physics, Animation spam", EditorStyles.miniLabel);
            
            EditorGUILayout.Space();
            
            if (GUILayout.Button("Open Analysis Files Folder"))
            {
                EditorUtility.RevealInFinder(Application.dataPath);
            }
        }
    }
}
