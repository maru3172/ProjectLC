using UnityEngine;

namespace ProjectLC.Battle
{
    [DisallowMultipleComponent]
    public sealed class BattleHealthBar : MonoBehaviour
    {
        public bool IsDraining => draining;
        [SerializeField] RectTransform fill, trail;
        [SerializeField] UnityEngine.UI.Image fillGraphic, trailGraphic;
        [SerializeField, Min(0)] float holdDuration = .12f;
        [SerializeField, Min(.01f)] float drainDuration = .65f;
        float current, trailing, drainFrom, elapsed;
        Color refreshFrom, highlight;
        bool draining;

        public static BattleHealthBar Attach(RectTransform healthFill)
        {
            if (healthFill == null) return null;
            var bar = healthFill.GetComponent<BattleHealthBar>();
            if (bar == null) bar = healthFill.gameObject.AddComponent<BattleHealthBar>();
            bar.Initialize(healthFill);
            return bar;
        }

        void Initialize(RectTransform healthFill)
        {
            if (fill == healthFill && trail != null) return;
            fill = healthFill; fillGraphic = fill.GetComponent<UnityEngine.UI.Image>();
            var existing = fill.parent.Find("HealthDamageTrail");
            if (existing == null)
            {
                existing = new GameObject("HealthDamageTrail", typeof(RectTransform), typeof(UnityEngine.UI.Image)).transform;
                existing.SetParent(fill.parent, false);
            }
            trail = (RectTransform)existing;
            trail.SetSiblingIndex(fill.GetSiblingIndex());
            trailGraphic = trail.GetComponent<UnityEngine.UI.Image>();
            trailGraphic.raycastTarget = false;
            trail.localScale = Vector3.one; trail.localRotation = Quaternion.identity;
            current = Mathf.Clamp01(fill.anchorMax.x);
            ClearTrail();
        }

        public void SetValue(float value, bool animateDamage)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, current)) return;
            float previous = current;
            current = value;
            fill.anchorMax = new Vector2(current, 1); fill.offsetMax = Vector2.zero;
            if (!animateDamage || current >= previous || !isActiveAndEnabled)
            {
                ClearTrail();
                return;
            }

            // Keep the visible edge and tint when another hit arrives mid-drain.
            bool continuing = draining;
            trailing = Mathf.Max(trailing, previous);
            drainFrom = trailing; elapsed = 0;
            highlight = Color.Lerp(fillGraphic.color, Color.white, .65f);
            highlight.a = fillGraphic.color.a * .8f;
            refreshFrom = continuing ? trailGraphic.color : fillGraphic.color;
            draining = true; trailGraphic.enabled = true;
            DrawTrail(refreshFrom);
        }

        void Update()
        {
            if (!draining) return;
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01((elapsed - holdDuration) / drainDuration);
            float eased = Smooth(progress);
            trailing = Mathf.Lerp(drainFrom, current, eased);
            var refreshed = Color.Lerp(refreshFrom, highlight, Smooth(Mathf.Clamp01(elapsed / .08f)));
            var faded = fillGraphic.color; faded.a = 0;
            DrawTrail(Color.Lerp(refreshed, faded, eased));
            if (progress >= 1) ClearTrail();
        }

        void DrawTrail(Color color)
        {
            // Only the lost interval is drawn, leaving the remaining health untouched.
            trail.anchorMin = new Vector2(current, 0);
            trail.anchorMax = new Vector2(trailing, 1);
            trail.offsetMin = trail.offsetMax = Vector2.zero;
            trailGraphic.color = color;
        }

        public void ClearTrail()
        {
            draining = false; trailing = current;
            if (trailGraphic == null) return;
            DrawTrail(Color.clear); trailGraphic.enabled = false;
        }

        static float Smooth(float t) => t * t * t * (t * (t * 6 - 15) + 10);
        void OnDisable() => ClearTrail();
    }
}
