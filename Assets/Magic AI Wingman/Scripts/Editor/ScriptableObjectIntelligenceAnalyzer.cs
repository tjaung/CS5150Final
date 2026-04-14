using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AirCade.Editor
{
	public static class ScriptableObjectIntelligenceAnalyzer
	{
		private const int MaxRecursionDepth = 3;

		public static string AnalyzeAndWriteScriptableObject(ScriptableObject asset, string trigger = "manual")
		{
			return AnalyzeAndWriteScriptableObjectInternal(asset, 0, new HashSet<string>(StringComparer.OrdinalIgnoreCase), trigger);
		}

		private static string AnalyzeAndWriteScriptableObjectInternal(ScriptableObject asset, int depth, HashSet<string> visitedGuids, string trigger)
		{
			if (asset == null) return null;
			string assetPath = AssetDatabase.GetAssetPath(asset);
			if (string.IsNullOrEmpty(assetPath)) return null;
			string guid = AssetDatabase.AssetPathToGUID(assetPath);
			string sanitizedName = SanitizeFileName(asset.name);
			var outputDir = MagicWingmanReportUtils.EnsureSubDirectory("ScriptableObject Analysis");
			string baseName = $"SCRIPTABLE_ANALYSIS_{sanitizedName}_{guid}";
			string textPath = Path.Combine(outputDir, baseName + ".txt");
			string jsonPath = Path.Combine(outputDir, baseName + ".json");
			if (visitedGuids.Contains(guid))
			{
				// Already analyzed in this chain; avoid cycles
				return textPath;
			}
			visitedGuids.Add(guid);

			var generatedAt = DateTime.Now;
			var analysis = new StringBuilder();
			var errors = new List<string>();
			MagicWingmanScriptableReportEnvelope structured = new MagicWingmanScriptableReportEnvelope();
			MagicWingmanScriptableReportEnvelope previous = null;

			structured.metadata.reportType = "scriptable";
			structured.metadata.name = asset.name;
			structured.metadata.guid = guid;
			structured.metadata.assetPath = assetPath;
			structured.metadata.generatedAt = generatedAt.ToString("o");
			structured.metadata.unityVersion = Application.unityVersion;
			structured.metadata.projectVersion = MagicWingmanReportUtils.ReadProjectVersion();
			structured.metadata.lightshipVersion = MagicWingmanReportUtils.ReadLightshipVersion();
			structured.metadata.trigger = depth == 0 ? (string.IsNullOrEmpty(trigger) ? "manual" : trigger) : "dependency";
			structured.data.type = asset.GetType().FullName;

			analysis.AppendLine("=".PadRight(80, '='));
			analysis.AppendLine("AIRCADE SCRIPTABLE OBJECT INTELLIGENCE REPORT");
			analysis.AppendLine($"Name: {asset.name}");
			analysis.AppendLine($"Type: {asset.GetType().FullName}");
			analysis.AppendLine($"Path: {assetPath}");
			analysis.AppendLine($"GUID: {guid}");
			analysis.AppendLine($"Generated: {generatedAt:yyyy-MM-dd HH:mm:ss}");
			analysis.AppendLine($"Unity: {Application.unityVersion}");
			analysis.AppendLine($"Project Version: {structured.metadata.projectVersion}");
			analysis.AppendLine($"Lightship: {structured.metadata.lightshipVersion}");
			analysis.AppendLine($"Depth: {depth}/{MaxRecursionDepth}");
			analysis.AppendLine($"JSON: {"Magic AI Wingman/ScriptableObject Analysis/" + baseName}.json");
			analysis.AppendLine("=".PadRight(80, '='));
			analysis.AppendLine("Agents: use the JSON to inspect field values, references, and deltas.");

			AppendAssignedFields(analysis, asset, depth, visitedGuids, structured, string.Empty);
			structured.data.fields = structured.data.fields
				.OrderBy(f => f.path)
				.ToList();
			AppendDependencies(analysis, assetPath, structured);
			structured.data.dependencies = structured.data.dependencies
				.Distinct()
				.OrderBy(d => d)
				.ToList();

			structured.metadata.hash = MagicWingmanReportUtils.ComputeStableHash(JsonUtility.ToJson(structured.data));

			if (File.Exists(jsonPath))
			{
				try
				{
					previous = JsonUtility.FromJson<MagicWingmanScriptableReportEnvelope>(File.ReadAllText(jsonPath));
				}
				catch (Exception ex)
				{
					errors.Add($"Failed to read previous scriptable report: {ex.Message}");
				}
			}

			structured.delta = ComputeDelta(structured, previous);
			structured.errors.Clear();
			structured.errors.AddRange(errors);

			analysis.AppendLine("\nDELTA VS PREVIOUS RUN");
			analysis.AppendLine("-".PadRight(40, '-'));
			if (structured.delta != null && structured.delta.hasChanges)
			{
				if (structured.delta.addedComponents.Count > 0)
				{
					analysis.AppendLine($" + Added Fields: {string.Join(", ", structured.delta.addedComponents)}");
				}
				if (structured.delta.removedComponents.Count > 0)
				{
					analysis.AppendLine($" - Removed Fields: {string.Join(", ", structured.delta.removedComponents)}");
				}
				if (structured.delta.addedGameObjects.Count > 0)
				{
					analysis.AppendLine($" + Changed Values: {string.Join(", ", structured.delta.addedGameObjects)}");
				}
			}
			else
			{
				analysis.AppendLine(" - No field changes detected since the last analysis.");
			}

			File.WriteAllText(textPath, analysis.ToString());
			File.WriteAllText(jsonPath, JsonUtility.ToJson(structured, true));

			MagicWingmanReportUtils.UpdateIndex(new MagicWingmanReportIndexEntry
			{
				reportType = "scriptable",
				name = asset.name,
				guid = guid,
				assetPath = assetPath,
				generatedAt = structured.metadata.generatedAt,
				jsonPath = MagicWingmanReportUtils.ToProjectRelativePath(jsonPath),
				textPath = MagicWingmanReportUtils.ToProjectRelativePath(textPath),
				trigger = structured.metadata.trigger
			});

			return textPath;
		}

		private static void AppendAssignedFields(StringBuilder analysis, ScriptableObject asset, int depth, HashSet<string> visitedGuids, MagicWingmanScriptableReportEnvelope structured, string fieldPrefix)
		{
			analysis.AppendLine();
			analysis.AppendLine("ASSIGNED FIELDS");
			analysis.AppendLine("-".PadRight(40, '-'));

			var type = asset.GetType();
			var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
			foreach (var field in fields)
			{
				if (!ShouldIncludeField(field)) continue;
				string valueStr;
				try
				{
					object val = field.GetValue(asset);
					valueStr = FormatFieldValue(val);
					analysis.AppendLine($" - {field.Name}: {valueStr}");
					structured.data.fields.Add(new MagicWingmanScriptableField
					{
						path = string.IsNullOrEmpty(fieldPrefix) ? field.Name : ($"{fieldPrefix}.{field.Name}"),
						value = valueStr,
						valueType = field.FieldType.FullName
					});
					if (depth < MaxRecursionDepth)
					{
						TryRecurseIntoValue(analysis, val, field.Name, depth, visitedGuids, structured, string.IsNullOrEmpty(fieldPrefix) ? field.Name : ($"{fieldPrefix}.{field.Name}"));
					}
				}
				catch
				{
					valueStr = "<unavailable>";
					analysis.AppendLine($" - {field.Name}: {valueStr}");
					structured.data.fields.Add(new MagicWingmanScriptableField
					{
						path = string.IsNullOrEmpty(fieldPrefix) ? field.Name : ($"{fieldPrefix}.{field.Name}"),
						value = valueStr,
						valueType = field.FieldType.FullName
					});
				}
			}
		}

		private static void TryRecurseIntoValue(StringBuilder analysis, object val, string fieldName, int depth, HashSet<string> visitedGuids, MagicWingmanScriptableReportEnvelope structured, string fieldPath)
		{
			if (val == null) return;
			// Direct ScriptableObject
			var so = val as ScriptableObject;
			if (so != null)
			{
				var childPath = AnalyzeAndWriteScriptableObjectInternal(so, depth + 1, visitedGuids, "dependency");
				if (!string.IsNullOrEmpty(childPath))
				{
					analysis.AppendLine($"   -> see ScriptableObject Analysis/{Path.GetFileName(childPath)}");
					structured.notes.Add($"{fieldPath} references {Path.GetFileNameWithoutExtension(childPath)}");
				}
				return;
			}

			// Lists/arrays of objects
			var list = val as IList;
			if (list != null)
			{
				for (int i = 0; i < list.Count; i++)
				{
					var itemSo = list[i] as ScriptableObject;
					if (itemSo == null) continue;
					var childPath = AnalyzeAndWriteScriptableObjectInternal(itemSo, depth + 1, visitedGuids, "dependency");
					if (!string.IsNullOrEmpty(childPath))
					{
						analysis.AppendLine($"   -> item[{i}] see ScriptableObject Analysis/{Path.GetFileName(childPath)}");
						structured.notes.Add($"{fieldPath}[{i}] references {Path.GetFileNameWithoutExtension(childPath)}");
					}
				}
			}
		}

		private static void AppendDependencies(StringBuilder analysis, string assetPath, MagicWingmanScriptableReportEnvelope structured)
		{
			try
			{
				var deps = AssetDatabase.GetDependencies(assetPath, true);
				analysis.AppendLine();
				analysis.AppendLine($"Asset Dependencies: {deps.Length}");
				foreach (var dep in deps)
				{
					if (dep.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
					analysis.AppendLine($"   - {dep}");
					structured.data.dependencies.Add(dep);
				}
			}
			catch { }
		}

		private static bool ShouldIncludeField(FieldInfo field)
		{
			if (field == null) return false;
			if (field.IsStatic) return false;
			bool isPublic = field.IsPublic;
			bool isSerializedPrivate = field.GetCustomAttributes(typeof(SerializeField), true).Length > 0;
			if (!(isPublic || isSerializedPrivate)) return false;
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

		private static string SanitizeFileName(string name)
		{
			if (string.IsNullOrEmpty(name)) return string.Empty;
			var invalid = Path.GetInvalidFileNameChars();
			var sb = new StringBuilder(name.Length);
			foreach (var ch in name)
			{
				sb.Append(invalid.Contains(ch) ? '_' : ch);
			}
			return sb.ToString().Replace(' ', '_');
		}


		private static MagicWingmanReportDelta ComputeDelta(MagicWingmanScriptableReportEnvelope current, MagicWingmanScriptableReportEnvelope previous)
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
				delta.addedComponents.AddRange(current.data.fields.Select(f => f.path));
				delta.hasChanges = true;
				return delta;
			}

			var currentFields = current.data.fields.ToDictionary(f => f.path, f => f.value);
			var previousFields = previous.data.fields.ToDictionary(f => f.path, f => f.value);

			delta.addedComponents.AddRange(currentFields.Keys.Except(previousFields.Keys).OrderBy(s => s));
			delta.removedComponents.AddRange(previousFields.Keys.Except(currentFields.Keys).OrderBy(s => s));

			var changed = new List<string>();
			foreach (var kvp in currentFields)
			{
				if (previousFields.TryGetValue(kvp.Key, out var prevValue))
				{
					if (!string.Equals(prevValue, kvp.Value, StringComparison.Ordinal))
					{
						changed.Add(kvp.Key);
					}
				}
			}
			delta.addedGameObjects.AddRange(changed.OrderBy(s => s));
			delta.hasChanges = delta.addedComponents.Count > 0 || delta.removedComponents.Count > 0 || delta.addedGameObjects.Count > 0 || !string.Equals(delta.currentHash, delta.previousHash, StringComparison.Ordinal);
			return delta;
		}
	}
}
