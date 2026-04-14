using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Hamster.AR
{
    // manages AR surface scanning and level placement
    // uses OnSurfaceFound once a plane is detected under screen center
    // then waits for player to place the level
    public class ARPlacementManager : MonoBehaviour
    {
        [SerializeField] private ARRaycastManager raycastManager;
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private GameObject placementIndicator;
        [SerializeField] private GameObject levelRoot;

        public event Action OnSurfaceFound;
        public event Action OnLevelPlaced;

        public bool SurfaceFound { get; private set; }
        public bool LevelPlaced { get; private set; }

        private static readonly TrackableType RaycastMask =
            TrackableType.PlaneWithinPolygon | TrackableType.PlaneWithinBounds;

        private readonly System.Collections.Generic.List<ARRaycastHit> _hits = new();
        private Pose _currentPose;

        private void Awake()
        {
            if (placementIndicator != null)
                placementIndicator.SetActive(false);

            if (levelRoot != null)
                levelRoot.SetActive(false);
        }

        private void Update()
        {
            if (LevelPlaced)
                return;

            UpdatePlacementPose();
        }

        private void UpdatePlacementPose()
        {
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            if (!raycastManager.Raycast(screenCenter, _hits, RaycastMask))
            {
                SetIndicatorVisible(false);
                return;
            }

            _currentPose = _hits[0].pose;
            SetIndicatorVisible(true);

            if (placementIndicator != null)
                placementIndicator.transform.SetPositionAndRotation(_currentPose.position, _currentPose.rotation);

            if (!SurfaceFound)
            {
                SurfaceFound = true;
                OnSurfaceFound?.Invoke();
            }
        }
        // attempts to place the level at the current detected surface
        // returns true if placement succeeds, else false if no surface ready yet
        public bool TryPlace()
        {
            if (!SurfaceFound || LevelPlaced)
                return false;

            LevelPlaced = true;
            SetIndicatorVisible(false);

            planeManager.requestedDetectionMode = PlaneDetectionMode.None;
            foreach (var plane in planeManager.trackables)
                plane.gameObject.SetActive(false);

            if (levelRoot != null)
            {
                levelRoot.transform.SetPositionAndRotation(_currentPose.position, _currentPose.rotation);
                levelRoot.SetActive(true);
            }

            OnLevelPlaced?.Invoke();
            return true;
        }

        private void SetIndicatorVisible(bool visible)
        {
            if (placementIndicator != null && placementIndicator.activeSelf != visible)
                placementIndicator.SetActive(visible);
        }
    }
}
