# Magic AI Wingman — Developer Guide

Magic AI Wingman makes working with AI assistants in Unity a breeze.
It generates machine-readable reports for scenes, prefabs, project setting and runtime sessions, and offers a compact UI to drive analyses.
Through these reports, the AI can better understand your project and provide more helpful responses.

## Install & Open
- Open the window: `Window → Magic AI Wingman → Magic Report Center`
- Read this guide in-editor: `Window → Magic AI Wingman → Open Readme`
- Reports for the AI are written under: `Assets/Magic AI Wingman/`
  - `Scene Analysis/`
  - `Prefab Analysis/`
  - `Runtime Analysis/`
  - `Project Settings analysis/`
  - `ScriptableObject analysis/`


## Scene Analysis
Generates a snapshot of the current scene:
- Build & scene settings (current scene, build list, load order)
- Full hierarchy with key scripts and serialized field values
- Disabled GameObjects/components in “Automatic Notes”
- Performance/health snapshot (object/component counts; FPS/timeScale in Play)

Referenced prefabs are analyzed automatically and inline notes link to their generated reports.

How to run:
- In the window, open “Scene Analysis” and click “Gather Scene Analysis”.

## Prefab Analysis
Analyze specific prefabs without opening scenes:
- Drag prefabs into the Prefab Analysis section; they persist across sessions
- Click “Analyze” to generate reports in `Prefab Analysis/`
- Filenames include the prefab’s GUID to avoid duplicates; re-running overwrites the same file

Each report includes:
- Context summary (object/component counts, missing scripts, dependencies)
- Full prefab hierarchy + key scripts/fields
- Component summary by type

## Runtime Analysis
Capture only the logs that matter and (optionally) trace object movement:

Features:
- Start analysis with next Play: auto-starts when you hit Play
- Auto saves all Debug Log files without slack trace into the runtime analysis folder, 
so AI can read them while not maxing out the context window

Buttons:
- Start: begin capturing during Play
- Stop & Export: stop and write `Runtime Analysis/RUNTIME_LOG_ANALYSIS.txt`


## Working with AI
- Share the generated reports with your AI assistant. They’re designed to be read by LLMs. You can do that by using "@" and then type "@analysisscene" 
or "@analysismyprefabname" or "@analysisproject" or "@analysisruntime". and then link to the specific report. Also you can add "@LLM_README.md", which contains instructions for the LLM. 
Moreover, it is ofter enought to type "@anscenename", to get the right suggestions. 
- You can link either the txt or json file.
- LLM guidance is in `Assets/Magic AI Wingman/LLM_README.md`.
- When giving an AI instructions you can optinally also include in your prompts:

"Use the instructions in LLM_Readme.md in Assets/Magic AI Wingman to produce better answers."

Alternatively, link to the file in the window as discusswd before.

## Quick Start
1) Open: `Window → Magic AI Wingman → Magic Report Center`
2) Scene Analysis: Expand the section and click “Gather Scene Analysis” (referenced prefabs are inspected automatically)
3) Prefab Analysis: Drag prefabs into the list and click “Analyze”
4) Runtime (Minimal Logs): Toggle “Start logging with next Play” or click Start/Stop manually, use Export to save
5) Project Settings: Use the menu item `Window → Magic AI Wingman → Analyze Project Settings`

## Tutorial (Short)
- Scene analysis captures full hierarchy (including disabled components) and transform values, plus build settings.
- Prefab analysis creates GUID-stable reports and dives deep into ParticleSystem modules, tags, and layers.
- Runtime logging saves timestamped compact logs (with spam control) to `Runtime Analysis/`.
- Share reports with an LLM and include the phrase above so the assistant follows `LLM_README.md`.

## Tips
- Re-run Scene Analysis after structural changes
- Scene Analysis already includes referenced prefabs, so re-run it after prefab tweaks
- Tell the LLM to use Debug Logs and provide a runtime analysis
- Collapsible sections let you keep the window tidy
