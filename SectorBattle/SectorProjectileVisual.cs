using UnityEngine;

namespace ProjectX.SectorBattle
{
    public sealed class SectorProjectileVisual : MonoBehaviour
    {
        public bool IsEmbedded { get; private set; }
        public float LaunchedAt { get; private set; }
        private RectTransform rect;
        private Vector2 start, end;
        private float startedAt, duration, arcHeight, angleOffset;
        public void Launch(Vector2 from, Vector2 to, float travelSeconds, float height, float spriteAngleOffset)
        {
            if (rect == null) rect = (RectTransform)transform;
            start = from; end = to; duration = Mathf.Max(.08f, travelSeconds);
            arcHeight = height; angleOffset = spriteAngleOffset; startedAt = Time.unscaledTime;
            LaunchedAt = startedAt; IsEmbedded = false; rect.anchoredPosition = start; gameObject.SetActive(true); UpdateVisual(0f);
        }
        private void Update()
        {
            if (IsEmbedded) return;
            float progress = Mathf.Clamp01((Time.unscaledTime - startedAt) / duration);
            UpdateVisual(progress); if (progress >= 1f) IsEmbedded = true;
        }
        private void UpdateVisual(float progress)
        {
            Vector2 travel = end - start; Vector2 position = Vector2.Lerp(start, end, progress);
            position.y += 4f * arcHeight * progress * (1f - progress); rect.anchoredPosition = position;
            Vector2 tangent = travel + Vector2.up * (4f * arcHeight * (1f - 2f * progress));
            if (tangent.sqrMagnitude > .001f) rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg + angleOffset);
        }
    }
}
