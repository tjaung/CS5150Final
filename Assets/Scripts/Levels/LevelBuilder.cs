using System.Collections.Generic;
using Hamster.Gameplay;
using UnityEngine;

namespace Hamster.Levels
{
    // Spawns and manages the active level's content under LevelRoot.
    // Reads the selected LevelConfig from LevelDatabase via LevelLoader,
    // instantiates the level prefab, applies the AR play area scale from
    // PlayAreaSettings, and records initial transforms of all grabbable
    // Interactables so the level can be restarted cleanly.
    public class LevelBuilder : MonoBehaviour
    {
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private PlayAreaSettings playAreaSettings;

        private GameObject _levelInstance;
        private readonly Dictionary<Interactable, (Vector3 localPosition, Quaternion localRotation)> _initialPoses = new();

        private void Start()
        {
            BuildLevel();
        }

        // Instantiates the level prefab from the current LevelConfig,
        // applies AR scale, and records initial grabbable poses.
        public void BuildLevel()
        {
            ClearLevel();

            LevelConfig config = GetCurrentConfig();
            if (config == null)
            {
                Debug.LogError("LevelBuilder: No valid LevelConfig found in LevelDatabase.");
                return;
            }

            if (config.levelPrefab == null)
            {
                Debug.LogError($"LevelBuilder: LevelConfig '{config.levelName}' has no level prefab assigned.");
                return;
            }

            _levelInstance = Instantiate(config.levelPrefab, transform);
            _levelInstance.transform.localPosition = Vector3.zero;

            RecordInitialPoses();
        }

        // Full restart — destroys and re-instantiates the level prefab,
        // resetting all object states cleanly including physics.
        public void RestartLevel()
        {
            BuildLevel();
        }

        // Soft reset — moves all grabbable Interactables back to their recorded
        // positions without destroying the level instance. Also zeroes Rigidbody velocity.
        public void ResetInteractablePoses()
        {
            foreach (var kvp in _initialPoses)
            {
                Interactable interactable = kvp.Key;
                if (interactable == null)
                    continue;

                (Vector3 pos, Quaternion rot) = kvp.Value;
                interactable.transform.SetLocalPositionAndRotation(pos, rot);

                if (interactable.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }

        //The currently active level instance, or null if none is built
        public GameObject LevelInstance => _levelInstance;

        //The active PlayAreaSettings asset
        public PlayAreaSettings PlayAreaSettings => playAreaSettings;

        private LevelConfig GetCurrentConfig()
        {
            if (levelDatabase == null || levelDatabase.levels == null || levelDatabase.levels.Length == 0)
                return null;

            int index = LevelLoader.GetSelectedLevelIndex();
            if (index < 0 || index >= levelDatabase.levels.Length)
                return null;

            return levelDatabase.levels[index];
        }

        private void ApplyPlayAreaScale()
        {
            if (playAreaSettings == null)
                return;

            transform.localScale = playAreaSettings.LevelScale;
        }

        private void RecordInitialPoses()
        {
            _initialPoses.Clear();

            if (_levelInstance == null)
                return;

            foreach (var interactable in _levelInstance.GetComponentsInChildren<Interactable>())
            {
                if (!interactable.isGrabbable)
                    continue;

                _initialPoses[interactable] = (
                    interactable.transform.localPosition,
                    interactable.transform.localRotation
                );
            }
        }

        private void ClearLevel()
        {
            if (_levelInstance != null)
            {
                Destroy(_levelInstance);
                _levelInstance = null;
            }

            _initialPoses.Clear();
        }
    }
}
