using UnityEditor;
using UnityEngine;
using System.IO;

namespace AirCade.Editor
{
    public class SceneIntelligenceSetup
    {
        public static void SetupAndTest()
        {
            Debug.Log("Setting up Scene Intelligence Gatherer...");
            
            // Ensure the output directory exists
            string assetsPath = Application.dataPath;
            Debug.Log($"Assets path: {assetsPath}");
            
            // Test the gatherer
            SceneIntelligenceGatherer.GatherSceneAnalysisManual();
            
            // Check if file was created
            string filePath = Path.Combine(assetsPath, "SCENE_ANALYSIS.txt");
            if (File.Exists(filePath))
            {
                Debug.Log("Scene Intelligence Gatherer setup complete.");
                Debug.Log($"Analysis file created at: {filePath}");
                Debug.Log("Auto-gather is enabled by default (runs every 60 seconds in play mode).");
                Debug.Log("Menu: Window/Magic AI Wingman/Scene Intelligence/ for all options.");
            }
            else
            {
                Debug.LogError("Setup failed: analysis file not created.");
            }
        }
        public static void ShowHelp()
        {
            string help = @"AIRCADE SCENE INTELLIGENCE GATHERER
======================================

FEATURES:
- Manual Analysis: Window/Magic AI Wingman/Scene Intelligence/Gather Scene Analysis
- Auto Analysis: Runs every 60 seconds in play mode (toggleable)
- Runtime Analysis: Separate file for play mode data
- Comprehensive Reports: UI, networking, game state, performance

MENU OPTIONS:
- Gather Scene Analysis - Run analysis now
- Toggle Auto Gather - Enable or disable automatic gathering
- Open Scene Analysis File - View the generated report

OUTPUT FILES:
- SCENE_ANALYSIS.txt - Editor mode analysis
- SCENE_ANALYSIS_RUNTIME.txt - Play mode analysis

USAGE FOR AI COLLABORATION:
1. Run analysis before major changes
2. Share analysis file with an AI assistant
3. Auto-gather captures runtime state changes
4. Use for debugging and optimization

The analysis includes:
- Critical game systems status
- UI system structure and state
- Key GameObjects and their status
- Script dependencies and references
- Event system mapping
- Networking and bot mode detection
- Performance metrics and health checks
- Runtime game state (in play mode)
";
            Debug.Log(help);
        }
    }
}
