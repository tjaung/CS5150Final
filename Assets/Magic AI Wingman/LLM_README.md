# Magic AI Wingman — LLM Field Manual

The Magic AI Wingman reports give you structured, always-on context for this Unity project. Start with the index, follow the JSON companions for precise data, and use the plain-text reports when you need narrative context or human-friendly summaries.

## 1. Quick Start
- Load `Assets/Magic AI Wingman/MAGIC_AI_WINGMAN_INDEX.json` to see every known report (scenes, prefabs, ScriptableObjects) with their latest timestamps, triggers, and file paths.
- For any entry, open the JSON companion first (`...Analysis/<NAME>.json`) for machine-friendly metadata, hierarchy, serialized fields, and deltas. Use the `.txt` file as optional commentary.
- Need fresh data? Either ask the user to press the relevant button in the Magic AI Wingman window or call `MagicWingmanAgentAPI` (see §4) to regenerate reports from code.
- Unity assemblies compile through the Unity editor; running `dotnet build ...` on this project is not meaningful and often fails. Prefer triggering recompiles by focusing the editor or using Unity’s build pipeline.

## 2. Report Directory Overview
- `Scene Analysis/SCENE_ANALYSIS_<Scene>[_RUNTIME].{json,txt}` — full scene hierarchy, build settings, component inventory, delta from previous run.
- `Prefab Analysis/PREFAB_ANALYSIS_<PrefabName>_<GUID>.{json,txt}` — prefab hierarchy with stable `guid:path` IDs, component summaries, dependencies, change history.
- `ScriptableObject Analysis/SCRIPTABLE_ANALYSIS_<Name>_<GUID>.{json,txt}` — serialized fields, nested references, asset dependencies, and field-level deltas.
- `Runtime Analysis/` — minimal runtime log captures (per play session) and any future instrumentation.
- `Project Settings analysis/` — high-level build, quality, render pipeline, and scripting symbol snapshots. Use `INSTALLED_PACKAGES.json` here to see every installed package with its pinned version.
- `Solution Memory/` — confirmed fixes captured as short markdown case studies.

## 3. Structured JSON Schema (applies to scene/prefab/scriptable reports)
- `metadata` — `reportType`, `name`, `guid`, `assetPath`, `generatedAt` (ISO), `unityVersion`, `projectVersion`, `lightshipVersion`, `trigger`, `hash`.
- `data` — report-specific payload (`context`, `nodes/hierarchy`, `componentSummary`, `fields`, `dependencies`, etc.). Nodes include `stableId` (`<guid>:path`), activation state, tag/layer, components with `typeName`, `enabled`, and serialized `fields`.
- `delta` — comparison with the previous JSON snapshot: lists of added/removed objects/components/fields and previous/current hashes. `hasChanges` flags meaningful diffs.
- `notes` — auto-captured observations (disabled objects, cross-asset references).
- `errors` — any issues encountered while generating the report (e.g., stale paths, load failures).

## 4. Magic Wingman Agent API (Editor-only helpers)
```csharp
MagicWingmanAgentAPI.AnalyzePrefabs(IEnumerable<GameObject>) // returns project-relative .txt paths
MagicWingmanAgentAPI.AnalyzeScriptableObject(ScriptableObject) // returns project-relative .txt path
MagicWingmanAgentAPI.AnalyzeActiveScene(bool includeDeepPrefabs) // regenerate active scene report
MagicWingmanAgentAPI.LoadIndex() // deserialize MAGIC_AI_WINGMAN_INDEX.json
MagicWingmanAgentAPI.LoadReport<T>(string relativeJsonPath) // JSON → strongly typed envelope
```
- Triggers recorded in metadata (`manual`, `api`, `api-deep`, `prefab`, `scene`, `dependency`, etc.) help you judge freshness.
- When calling these APIs, remember they write files into the repository. Ask the user before running them if you are not executing directly in the editor.

## 5. Workflow Playbook
1. **Understand the current scene**
   - Find the scene entry in the index, load the `.json`, inspect `metadata.generatedAt` and `delta`. Use `data.hierarchy` with `stableId` to map GameObjects to components.
2. **Inspect a prefab**
   - Use the scene report’s inline hints (`→ see Prefab Analysis/...`) or the index. Prefab JSON shows hierarchy, serialized fields, and any linked ScriptableObjects.
3. **Review ScriptableObjects**
   - Open the ScriptableObject JSON to inspect `data.fields` and `notes`. Follow referenced assets (prefabs/SOs) through their own reports when needed.
4. **Update stale data**
   - Prefabs: queue items in the Prefab Analysis window or run `AnalyzePrefabs`. Scenes: `Gather Scene Analysis` button or `AnalyzeActiveScene`. ScriptableObjects: call the analyzer directly or re-run the originating prefab/scene analysis.
5. **Investigate runtime issues**
   - Check `Runtime Analysis/` logs for the relevant session; corroborate with scene/prefab data to locate components or scripts involved.

## 6. Collaboration Guidance
- Quote specific report paths and JSON fields when referencing data; this keeps explanations verifiable.
- When you notice missing or outdated info, propose the precise action (e.g., “Press Analyze Group X” or “Call `MagicWingmanAgentAPI.AnalyzeActiveScene(includeDeepPrefabs: true)`”).
- Use the `delta` blocks to highlight regressions or newly introduced objects/components/fields.
- Add follow-up items to `Solution Memory/` only after the user confirms a fix.
- Prefer JSON-first reasoning; use the `.txt` files for human-readable context, especially when summarizing hierarchies or automatic notes.

With this manual and the live index, you can reason about the project programmatically, keep analysis snapshots fresh, and communicate changes clearly to the development team.
