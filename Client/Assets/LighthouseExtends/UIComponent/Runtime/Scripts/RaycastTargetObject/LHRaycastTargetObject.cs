using UnityEngine;
using UnityEngine.UI;

namespace LighthouseExtends.UIComponent.RaycastTargetObject
{
    /// <summary>
    /// A Graphic that receives raycasts and draws nothing.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class LHRaycastTargetObject : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }
    }
}
