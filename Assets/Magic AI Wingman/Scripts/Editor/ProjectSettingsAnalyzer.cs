using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace AirCade.Editor
{
    public static class ProjectSettingsAnalyzer
    {
        [MenuItem("Window/Magic AI Wingman/Analyze Project Settings", false, 10)] 
        public static void Analyze()
        {
            try
            {
                var sb = new StringBuilder(4096);
                sb.AppendLine("MAGIC AI WINGMAN — PROJECT SETTINGS REPORT");
                sb.AppendLine(new string('=', 80));
                sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"Unity: {Application.unityVersion}");
                sb.AppendLine();

                AppendCurrentPlatform(sb);
                AppendPlayerSettings(sb);
                AppendQualitySettings(sb);
                AppendGraphicsSettings(sb);
                AppendBuildSettings(sb);
                AppendScriptingDefines(sb);
                AppendInputSettings(sb);
                AppendTimeSettings(sb);
                AppendPhysicsSettings(sb);
                AppendURPSettings(sb);
                AppendPlatformSettings(sb);
                var packages = FetchInstalledPackages();
                AppendPackages(sb, packages);

                string dir = Path.Combine(Application.dataPath, "Magic AI Wingman", "Project Settings analysis");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "PROJECT_SETTINGS.txt");
                File.WriteAllText(file, sb.ToString());
                SavePackageSnapshot(packages, dir);
                AssetDatabase.Refresh();
                Debug.Log($"Magic AI Wingman: Project settings exported to {file}");
            }
            catch (Exception e)
            {
                Debug.LogError($"Project settings analysis failed: {e.Message}");
            }
        }

        private static void AppendPlayerSettings(StringBuilder sb)
        {
            sb.AppendLine("\nPLAYER SETTINGS");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine($"Company Name: {PlayerSettings.companyName}");
            sb.AppendLine($"Product Name: {PlayerSettings.productName}");
            sb.AppendLine($"Bundle Version: {PlayerSettings.bundleVersion}");
            sb.AppendLine($"Default Screen Width: {PlayerSettings.defaultScreenWidth}");
            sb.AppendLine($"Default Screen Height: {PlayerSettings.defaultScreenHeight}");
            sb.AppendLine($"Run In Background: {PlayerSettings.runInBackground}");
            sb.AppendLine($"Full Screen Mode: {PlayerSettings.fullScreenMode}");
            var standaloneTarget = NamedBuildTarget.Standalone;
            sb.AppendLine($"Scripting Backend (Standalone): {PlayerSettings.GetScriptingBackend(standaloneTarget)}");
            sb.AppendLine($"Api Compatibility: {PlayerSettings.GetApiCompatibilityLevel(standaloneTarget)}");
            sb.AppendLine($"Color Space: {PlayerSettings.colorSpace}");
            sb.AppendLine($"Active Input Handling: {GetActiveInputHandlingString()}");
            sb.AppendLine($"Default Orientation: {PlayerSettings.defaultInterfaceOrientation}");
            sb.AppendLine($"Target Frame Rate: {Application.targetFrameRate}");
            sb.AppendLine($"Resizable Window: {PlayerSettings.resizableWindow}");
            sb.AppendLine($"Use Incremental GC: {PlayerSettings.gcIncremental}");
        }

        private static void AppendQualitySettings(StringBuilder sb)
        {
            sb.AppendLine("\nQUALITY SETTINGS");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine($"Current Quality Level: {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                sb.AppendLine($" - {i}: {QualitySettings.names[i]}");
            }
            sb.AppendLine($"VSync Count: {QualitySettings.vSyncCount}");
            sb.AppendLine($"Anti Aliasing: {QualitySettings.antiAliasing}");
            sb.AppendLine($"Realtime Reflection Probes: {QualitySettings.realtimeReflectionProbes}");
            sb.AppendLine($"Soft Particles: {QualitySettings.softParticles}");
        }

        private static void AppendGraphicsSettings(StringBuilder sb)
        {
            sb.AppendLine("\nGRAPHICS SETTINGS");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine($"Render Pipeline Asset: {UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline}");
            sb.AppendLine($"Transparency Sort Mode: {UnityEngine.Rendering.GraphicsSettings.transparencySortMode}");
            sb.AppendLine($"Lights Use Linear Intensity: {UnityEngine.Rendering.GraphicsSettings.lightsUseLinearIntensity}");
        }

        private static void AppendBuildSettings(StringBuilder sb)
        {
            sb.AppendLine("\nBUILD SETTINGS");
            sb.AppendLine(new string('-', 40));
            var scenes = EditorBuildSettings.scenes;
            sb.AppendLine($"Scenes in Build: {scenes.Length}");
            for (int i = 0; i < scenes.Length; i++)
            {
                sb.AppendLine($" [{i}] {(scenes[i].enabled ? "ENABLED" : "DISABLED")} {scenes[i].path}");
            }
        }

        private static void AppendScriptingDefines(StringBuilder sb)
        {
            sb.AppendLine("\nSCRIPTING DEFINES");
            sb.AppendLine(new string('-', 40));
            var groups = (BuildTargetGroup[])Enum.GetValues(typeof(BuildTargetGroup));
            foreach (var g in groups)
            {
                if ((int)g == -1) continue; // Unknown
                try
                {
                    var namedTarget = NamedBuildTarget.FromBuildTargetGroup(g);
                    var defs = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
                    if (!string.IsNullOrEmpty(defs))
                    {
                        sb.AppendLine($" {g}: {defs}");
                    }
                }
                catch { }
            }
        }

        private static void AppendInputSettings(StringBuilder sb)
        {
            sb.AppendLine("\nINPUT SETTINGS (Old Input Manager)");
            sb.AppendLine(new string('-', 40));
            // Not easily accessible via API. Indicate current handling:
            sb.AppendLine($"Active Input Handling: {GetActiveInputHandlingString()}");
        }

        private static void AppendTimeSettings(StringBuilder sb)
        {
            sb.AppendLine("\nTIME SETTINGS");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine($"Fixed Timestep: {Time.fixedDeltaTime}");
            sb.AppendLine($"Maximum Allowed Timestep: {Time.maximumDeltaTime}");
            sb.AppendLine($"Time Scale: {Time.timeScale}");
        }

        private static void AppendPhysicsSettings(StringBuilder sb)
        {
            sb.AppendLine("\nPHYSICS SETTINGS");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine($"Default Material: {GetPhysicsDefaultMaterialString()}");
            sb.AppendLine($"Gravity: {Physics.gravity}");
            sb.AppendLine($"Solver Iterations: {Physics.defaultSolverIterations}");
            sb.AppendLine($"Solver Velocity Iterations: {Physics.defaultSolverVelocityIterations}");
        }

        private static void AppendURPSettings(StringBuilder sb)
        {
            sb.AppendLine("\nRENDER PIPELINE (URP/HDRP)");
            sb.AppendLine(new string('-', 40));
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp != null)
            {
                sb.AppendLine($"Pipeline Asset: {rp}");
            }
            else
            {
                sb.AppendLine("Built-in Render Pipeline");
            }
        }

        private static void AppendPackages(StringBuilder sb, IReadOnlyList<UnityEditor.PackageManager.PackageInfo> packages)
        {
            sb.AppendLine("\nPACKAGES");
            sb.AppendLine(new string('-', 40));
            if (packages == null || packages.Count == 0)
            {
                sb.AppendLine(" No packages found.");
                return;
            }
            foreach (var p in packages.OrderBy(p => p.name, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($" - {p.name} @ {p.version}");
            }
        }

        private static List<UnityEditor.PackageManager.PackageInfo> FetchInstalledPackages()
        {
            var packages = new List<UnityEditor.PackageManager.PackageInfo>();
            try
            {
                var request = Client.List(true, false);
                while (!request.IsCompleted) { }
                if (request.Status == StatusCode.Success && request.Result != null)
                {
                    packages.AddRange(request.Result);
                }
                else if (request.Error != null)
                {
                    Debug.LogWarning($"Magic AI Wingman: package listing failed ({request.Error.message}).");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Magic AI Wingman: exception while listing packages: {e.Message}");
            }
            return packages;
        }

        private static void SavePackageSnapshot(IReadOnlyList<UnityEditor.PackageManager.PackageInfo> packages, string directory)
        {
            if (packages == null) return;
            try
            {
                var snapshot = new PackageSnapshot();
                foreach (var p in packages.OrderBy(p => p.name, StringComparer.OrdinalIgnoreCase))
                {
                    snapshot.packages.Add(new PackageEntry
                    {
                        name = p.name,
                        displayName = p.displayName,
                        version = p.version,
                        source = p.source.ToString()
                    });
                }

                string path = Path.Combine(directory, "INSTALLED_PACKAGES.json");
                File.WriteAllText(path, JsonUtility.ToJson(snapshot, true));
            }
            catch (Exception e)
            {
                Debug.LogError($"Magic AI Wingman: failed to save package snapshot: {e.Message}");
            }
        }

        [Serializable]
        private class PackageSnapshot
        {
            public List<PackageEntry> packages = new List<PackageEntry>();
        }

        [Serializable]
        private class PackageEntry
        {
            public string name;
            public string displayName;
            public string version;
            public string source;
        }

        private static void AppendCurrentPlatform(StringBuilder sb)
        {
            sb.AppendLine("\nCURRENT PLATFORM");
            sb.AppendLine(new string('-', 40));
            var group = EditorUserBuildSettings.selectedBuildTargetGroup;
            var target = EditorUserBuildSettings.activeBuildTarget;
            sb.AppendLine($"Selected Build Target Group: {group}");
            sb.AppendLine($"Active Build Target: {target}");
        }

        private static void AppendPlatformSettings(StringBuilder sb)
        {
            sb.AppendLine("\nPLATFORM-SPECIFIC PLAYER SETTINGS");
            sb.AppendLine(new string('-', 40));
            var groups = (BuildTargetGroup[])Enum.GetValues(typeof(BuildTargetGroup));
            foreach (var g in groups)
            {
                if ((int)g == -1) continue;
                try
                {
                    var namedTarget = NamedBuildTarget.FromBuildTargetGroup(g);
                    var appId = PlayerSettings.GetApplicationIdentifier(namedTarget);
                    var backend = PlayerSettings.GetScriptingBackend(namedTarget);
                    var api = PlayerSettings.GetApiCompatibilityLevel(namedTarget);
                    sb.AppendLine($"{g}: appId={appId} backend={backend} api={api}");
                }
                catch { }
            }
        }

        private static string GetActiveInputHandlingString()
        {
            try
            {
                var method = typeof(PlayerSettings).GetMethod("GetActiveInputHandling", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (method != null)
                {
                    var val = method.Invoke(null, null);
                    return val != null ? val.ToString() : "Unknown";
                }
                // Try property name variants
                var prop = typeof(PlayerSettings).GetProperty("activeInputHandler", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (prop != null)
                {
                    var val = prop.GetValue(null, null);
                    return val != null ? val.ToString() : "Unknown";
                }
            }
            catch { }
            return "Unknown";
        }

        private static string GetPhysicsDefaultMaterialString()
        {
            try
            {
                var prop = typeof(Physics).GetProperty("defaultMaterial", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (prop != null)
                {
                    var val = prop.GetValue(null, null) as PhysicsMaterial;
                    return val != null ? val.name : "<none>";
                }
            }
            catch { }
            return "N/A";
        }
    }
}
