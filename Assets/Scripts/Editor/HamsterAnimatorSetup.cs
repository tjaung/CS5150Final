using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Hamster.Editor
{
    public static class HamsterAnimatorSetup
    {
        private const string ControllerPath = "Assets/Prefabs/Characters/hamster/HamsterAnimator.controller";
        private const string ModelPath      = "Assets/Prefabs/Characters/hamster/model.fbx";

        // Maps controller state name -> FBX clip name
        private static readonly Dictionary<string, string> ClipMapping = new()
        {
            { "Idle1",  "AnimalArmature|Idle_AnimalArmature"          },
            { "Idle2",  "AnimalArmature|Idle_2_AnimalArmature"        },
            { "Eating", "AnimalArmature|Eating_AnimalArmature"        },
            { "Walk",   "AnimalArmature|Walk_Forward_AnimalArmature"  },
            { "Die",    "AnimalArmature|Die_AnimalArmature"           },
            { "Reborn", "AnimalArmature|Reborn_AnimalArmature"        },
        };

        [MenuItem("Hamster/Setup Hamster Animator")]
        public static void Run()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogError($"[HamsterAnimatorSetup] Controller not found at: {ControllerPath}");
                return;
            }

            // Load all AnimationClips from the FBX and index them by name
            Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
                .OfType<AnimationClip>()
                .ToDictionary(c => c.name);

            Debug.Log($"[HamsterAnimatorSetup] Found {clips.Count} clips in {ModelPath}:\n" +
                      string.Join("\n", clips.Keys));

            int assigned = 0;

            foreach (AnimatorControllerLayer layer in controller.layers)
                AssignClipsInStateMachine(layer.stateMachine, clips, ref assigned);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            Debug.Log($"[HamsterAnimatorSetup] Assigned {assigned} clip(s) to controller states.");
        }

        private static void AssignClipsInStateMachine(
            AnimatorStateMachine sm,
            Dictionary<string, AnimationClip> clips,
            ref int assigned)
        {
            foreach (ChildAnimatorState child in sm.states)
            {
                AnimatorState state = child.state;
                if (ClipMapping.TryGetValue(state.name, out string clipName) &&
                    clips.TryGetValue(clipName, out AnimationClip clip))
                {
                    state.motion = clip;
                    EditorUtility.SetDirty(state);
                    Debug.Log($"[HamsterAnimatorSetup] '{state.name}' ← '{clipName}'");
                    assigned++;
                }
            }

            // Recurse into sub-state machines.
            foreach (ChildAnimatorStateMachine child in sm.stateMachines)
                AssignClipsInStateMachine(child.stateMachine, clips, ref assigned);
        }
    }
}
