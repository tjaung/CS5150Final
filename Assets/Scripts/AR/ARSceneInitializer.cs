using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Hamster.AR
{
    // ensures ARCameraBackground enabled on scene load
    // ARSession.Reset() called by LevelLoader before scene transition
    // so this script only needs to re enable the background component
    [RequireComponent(typeof(ARSession))]
    public class ARSceneInitializer : MonoBehaviour
    {
        [SerializeField] private ARCameraBackground cameraBackground;

        private IEnumerator Start()
        {
            // Wait two frames for the AR subsystem to finish binding
            // the camera texture after scene load.
            yield return null;
            yield return null;

            if (cameraBackground != null)
                cameraBackground.enabled = true;
        }
    }
}
