using UnityEngine;

namespace ProjectLC.Battle
{
    [DisallowMultipleComponent]
    public sealed class BattleShieldBar : MonoBehaviour
    {
        RectTransform fill;
        GameObject gauge;
        BattleHealthBar lossBar;
        UnityEngine.UI.Image track;
        GameObject icon;
        public int Amount { get; private set; }

        public static BattleShieldBar Attach(RectTransform healthFill)
        {
            var bar = healthFill.GetComponent<BattleShieldBar>();
            if (bar == null) bar = healthFill.gameObject.AddComponent<BattleShieldBar>();
            if (bar.gauge == null) bar.Initialize((RectTransform)healthFill.parent);
            return bar;
        }

        void Initialize(RectTransform healthTrack)
        {
            var existing = healthTrack.Find("ShieldGauge");
            if (existing != null)
            {
                gauge = existing.gameObject; fill = (RectTransform)existing.Find("ShieldFill");
                track = gauge.GetComponent<UnityEngine.UI.Image>(); icon = existing.Find("ShieldIcon").gameObject;
                lossBar = BattleHealthBar.Attach(fill); Clear(); return;
            }
            gauge = new GameObject("ShieldGauge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = (RectTransform)gauge.transform; rect.SetParent(healthTrack, false);
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, 8); rect.offsetMax = new Vector2(0, 14);
            track = gauge.GetComponent<UnityEngine.UI.Image>();
            track.color = BattleScreen.Hex("3D3B2E"); track.raycastTarget = false;
            var graphic = new GameObject("ShieldFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fill = (RectTransform)graphic.transform; fill.SetParent(rect, false);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var image = graphic.GetComponent<UnityEngine.UI.Image>(); image.color = BattleScreen.Gold; image.raycastTarget = false;
            icon = new GameObject("ShieldIcon", typeof(RectTransform), typeof(BattleIllustration));
            var iconRect = (RectTransform)icon.transform; iconRect.SetParent(rect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0, .5f);
            iconRect.anchoredPosition = new Vector2(-10, 0); iconRect.sizeDelta = new Vector2(12, 14);
            var art = icon.GetComponent<BattleIllustration>(); art.Kind = BattleIllustration.IllustrationKind.Shield;
            art.color = BattleScreen.Gold; art.raycastTarget = false;
            lossBar = BattleHealthBar.Attach(fill);
            Clear();
        }

        public void SetValue(int amount, int maximumHealth, bool animateLoss = false)
        {
            amount = Mathf.Max(0, amount);
            float next = Mathf.Clamp01((float)amount / Mathf.Max(1, maximumHealth));
            bool hadShield = Amount > 0;
            Amount = amount;
            if (amount > 0) gauge.SetActive(true);
            track.enabled = amount > 0; icon.SetActive(amount > 0);
            lossBar.SetValue(next, animateLoss && isActiveAndEnabled);
            // Once broken, only the lost interval remains; the actual gauge and buff are gone.
            if (amount == 0 && (!animateLoss || !hadShield && !lossBar.IsDraining)) Clear();
        }

        void Update()
        {
            if (Amount == 0 && gauge != null && gauge.activeSelf && !lossBar.IsDraining) gauge.SetActive(false);
        }
        public void Clear()
        {
            Amount = 0;
            if (lossBar != null) { lossBar.SetValue(0, false); lossBar.ClearTrail(); }
            if (gauge != null) gauge.SetActive(false);
        }
        void OnDisable() => Clear();
    }
}
