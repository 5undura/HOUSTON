using UnityEngine;
using UnityEngine.UI;

namespace Houston.P1
{
    // One target covers the entire modeled console, including gaps between buttons.
    public sealed class P1PanelTarget : MonoBehaviour, ICanvasRaycastFilter
    {
        public Transform View { get; private set; }
        public string Label { get; private set; }
        private P1BasicControls controls;
        private Bounds bounds;
        private bool hasBounds;

        public void Bind(P1BasicControls owner, Transform view, string label)
        {
            controls = owner;
            View = view;
            Label = label;
            hasBounds = false;
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled) continue;
                if (hasBounds) bounds.Encapsulate(renderer.bounds);
                else { bounds = renderer.bounds; hasBounds = true; }
            }
        }

        public bool Hit(Ray ray, out float distance)
        {
            distance = 0f;
            return hasBounds && bounds.IntersectRay(ray, out distance);
        }

        public bool IsRaycastLocationValid(Vector2 position, Camera eventCamera) =>
            controls && controls.CanOperate(transform);
    }
}