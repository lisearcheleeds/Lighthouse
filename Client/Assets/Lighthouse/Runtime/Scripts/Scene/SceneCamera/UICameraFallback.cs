using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lighthouse.Scene.SceneCamera
{
    /// <summary>
    /// For the UI camera. Renders it also while no Base camera is on that has it in its stack, so that a loading screen stays visible
    /// between two scenes when one of them has a camera of its own. Without this, the screen keeps its last picture.
    /// The cameras are only changed while a frame is rendered.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class UICameraFallback : MonoBehaviour
    {
        static Camera[] cameras = new Camera[8];

        [Tooltip("The color behind the UI while it is rendered alone.")]
        [SerializeField] Color backgroundColor = Color.black;

        Camera uiCamera;
        Action restoreCameras;

        void Awake()
        {
            uiCamera = GetComponent<Camera>();
        }

        void OnEnable()
        {
            RenderPipelineManager.beginContextRendering += OnBeginRendering;
            RenderPipelineManager.endContextRendering += OnEndRendering;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginContextRendering -= OnBeginRendering;
            RenderPipelineManager.endContextRendering -= OnEndRendering;
            RestoreCameras();
        }

        // URP looks at the types and stacks of the cameras after this.
        void OnBeginRendering(ScriptableRenderContext context, List<Camera> renderedCameras)
        {
            if (!renderedCameras.Contains(uiCamera))
            {
                return;
            }

            // An exception in the last rendering has prevented its end.
            RestoreCameras();

            if (!IsBase(uiCamera) && !IsInAStack())
            {
                RenderUICamera();
            }
        }

        void OnEndRendering(ScriptableRenderContext context, List<Camera> renderedCameras)
        {
            if (renderedCameras.Contains(uiCamera))
            {
                RestoreCameras();
            }
        }

        // In every frame. So this does not allocate memory.
        bool IsInAStack()
        {
            if (cameras.Length < Camera.allCamerasCount)
            {
                cameras = new Camera[Camera.allCamerasCount];
            }

            var count = Camera.GetAllCameras(cameras);
            for (var i = 0; i < count; i++)
            {
                if (GetStack(cameras[i])?.Contains(uiCamera) == true)
                {
                    return true;
                }
            }

            return false;
        }

        void RenderUICamera()
        {
            // The camera of a scene has the depth 0. A camera of the product can be behind that, and stays visible there.
            var cameraBehind = Camera.allCameras.Where(x => IsBase(x) && x.depth <= 0 && HasSameOutput(x)).OrderBy(x => x.depth).LastOrDefault();
            if (cameraBehind != null && CanRenderUICamera(cameraBehind))
            {
                var stack = GetStack(cameraBehind);
                stack.Add(uiCamera);
                restoreCameras = () => stack.Remove(uiCamera);
                return;
            }

            RenderAlone();
        }

        // Does not set the depth. That is too late here: a player would leave out the canvases of the camera in this frame.
        void RenderAlone()
        {
            var cameraData = uiCamera.GetUniversalAdditionalCameraData();
            var ownClearFlags = uiCamera.clearFlags;
            var ownBackgroundColor = uiCamera.backgroundColor;
            restoreCameras = () =>
            {
                cameraData.renderType = CameraRenderType.Overlay;
                uiCamera.clearFlags = ownClearFlags;
                uiCamera.backgroundColor = ownBackgroundColor;
            };

            cameraData.renderType = CameraRenderType.Base;
            uiCamera.clearFlags = CameraClearFlags.SolidColor;
            uiCamera.backgroundColor = backgroundColor;
        }

        void RestoreCameras()
        {
            restoreCameras?.Invoke();
            restoreCameras = null;
        }

        bool HasSameOutput(Camera other)
        {
            return other.targetTexture == uiCamera.targetTexture && other.targetDisplay == uiCamera.targetDisplay;
        }

        // A camera in a stack gets the rect of the Base camera, and URP leaves it out when the types of the renderers are different.
        bool CanRenderUICamera(Camera baseCamera)
        {
            return GetStack(baseCamera) != null
                && baseCamera.rect == uiCamera.rect
                && GetRenderer(baseCamera).GetType() == GetRenderer(uiCamera).GetType();
        }

        static bool IsBase(Camera camera)
        {
            return !camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData) || cameraData.renderType == CameraRenderType.Base;
        }

        // Null for a camera that cannot have a stack. The property of URP logs a warning in this case.
        static List<Camera> GetStack(Camera camera)
        {
            return IsBase(camera) && GetRenderer(camera)?.SupportsCameraStackingType(CameraRenderType.Base) == true
                ? camera.GetComponent<UniversalAdditionalCameraData>().cameraStack
                : null;
        }

        static ScriptableRenderer GetRenderer(Camera camera)
        {
            return camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData) ? cameraData.scriptableRenderer : null;
        }
    }
}
