using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VContainer;

namespace Lighthouse.Scene.SceneCamera
{
    /// <summary>
    /// Implementation of ISceneCameraManager. Collects active cameras from the transition diff,
    /// assigns Base/Overlay roles and depths, and rebuilds the URP camera stack.
    /// Camera order is determined by SceneCameraType and default depth.
    /// </summary>
    public sealed class SceneCameraManager : ISceneCameraManager
    {
        readonly ICanvasSceneObject canvasSceneObject;

        public ISceneCamera BaseCamera { get; private set; }
        public ISceneCamera UICamera => canvasSceneObject.UICamera;

        public ISceneCamera[] OverlayCameraList { get; private set; }

        [Inject]
        public SceneCameraManager(ICanvasSceneObject canvasSceneObject)
        {
            this.canvasSceneObject = canvasSceneObject;
        }

        // The stack is always rebuilt from the current list only, independent of each camera's history
        // (a stack built in the Inspector, or a camera that switched between Base and Overlay, leaves nothing behind).
        // ClearStackCamera is called only on live cameras whose render type is Base:
        // URP returns null from cameraStack for non-Base cameras, and only the Base camera ever receives AddStackCamera,
        // so the previous Overlay cameras are not cleared.
        void ISceneCameraManager.UpdateCameraStack(
            IMainSceneManager mainSceneManager,
            SceneTransitionDiff sceneTransitionDiff)
        {
            var sceneCameras = mainSceneManager
                .GetSceneCameraList(sceneTransitionDiff)
                .Concat(new[] { UICamera })
                .Distinct()
                .OrderBy(x => (x.SceneCameraType, x.CameraDefaultDepth))
                .ToArray();

            if (!sceneCameras.Any())
            {
                LHLogger.LogError("[SceneCameraManager] No cameras found. At least UICamera must exist.");
                return;
            }

            var baseCamera = sceneCameras.First();
            var overlayCameraList = sceneCameras.Skip(1).ToArray();

            if (ReferenceEquals(BaseCamera, baseCamera) && OverlayCameraList.SequenceEqual(overlayCameraList))
            {
                return;
            }

            // Clear the previous Base while it is still a Base camera: it may become an Overlay in the new list
            // or stay alive outside the list, and neither should keep a stale stack.
            // An Exclusive transition unloads the previous scene before this runs, so the previous Base may already be destroyed.
            if (BaseCamera != null && !ReferenceEquals(BaseCamera, baseCamera) && BaseCamera.GetCamera() != null)
            {
                BaseCamera.ClearStackCamera();
            }

            BaseCamera = baseCamera;
            OverlayCameraList = overlayCameraList;

            var depth = 0.0f;
            BaseCamera.SetupCamera(CameraRenderType.Base, depth);
            BaseCamera.ClearStackCamera();

            foreach (var overlayCamera in overlayCameraList)
            {
                depth++;

                overlayCamera.SetupCamera(CameraRenderType.Overlay, depth);
                BaseCamera.AddStackCamera(overlayCamera);
            }
        }
    }
}
