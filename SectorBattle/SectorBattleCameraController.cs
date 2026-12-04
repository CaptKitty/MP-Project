using UnityEngine;

namespace ProjectX.SectorBattle
{
    public sealed class SectorBattleCameraController : MonoBehaviour
    {
        public RectTransform Battlefield;
        [Tooltip("Temporarily disabled: allows middle-mouse panning and wheel zooming in sector battles.")]
        public bool NavigationEnabled;
        public float MinimumZoom = .72f, MaximumZoom = 1.55f;
        private Vector2 previousMouse;
        private void Update()
        {
            if (!NavigationEnabled || Battlefield == null) return;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > .01f)
            {
                float scale = Mathf.Clamp(Battlefield.localScale.x * (1f + wheel * .08f), MinimumZoom, MaximumZoom);
                Battlefield.localScale = Vector3.one * scale;
            }
            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButton(2)) Battlefield.anchoredPosition += mouse - previousMouse;
            previousMouse = mouse;
        }
    }
}
