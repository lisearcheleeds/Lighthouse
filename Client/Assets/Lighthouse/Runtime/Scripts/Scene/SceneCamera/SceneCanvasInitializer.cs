using UnityEngine;

namespace Lighthouse.Scene.SceneCamera
{
    /// <summary>
    /// Injects the UI camera into scene Canvases and enables them.
    /// All Canvases are disabled on Awake and activated only when Initialize is called.
    /// </summary>
    public class SceneCanvasInitializer : MonoBehaviour
    {
        [SerializeField] Canvas[] sceneCanvasList;

        // The Inspector of a Canvas shows its plane distance only while a camera is assigned, and here the camera is assigned at runtime.
        [Tooltip("The distance of all these Canvases from the UI camera. With 0, each Canvas keeps its own plane distance.")]
        [SerializeField, Min(0f)] float planeDistance;

        void Awake()
        {
            foreach (var canvas in sceneCanvasList)
            {
                canvas.enabled = false;
            }
        }

        public void Initialize(ISceneCamera canvasCamera)
        {
            foreach (var canvas in sceneCanvasList)
            {
                canvas.enabled = true;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = canvasCamera.GetCamera();
                if (0f < planeDistance)
                {
                    canvas.planeDistance = planeDistance;
                }
            }
        }
    }
}