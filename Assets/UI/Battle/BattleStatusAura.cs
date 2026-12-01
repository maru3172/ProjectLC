using UnityEngine;
using UnityEngine.UI;

namespace ProjectLC.Battle
{
    [DisallowMultipleComponent]
    public sealed class BattleStatusAura : MonoBehaviour
    {
        sealed class Channel
        {
            public CanvasGroup Group;
            public RectTransform Ring, OuterRing, Badge;
            public Vector2 BadgeHome;
            public float Visibility, Velocity, Pulse;
            public bool Active, Rising;
        }
        Channel positive, negative;

        public static BattleStatusAura Attach(RectTransform illustration)
        {
            var aura = illustration.GetComponent<BattleStatusAura>();
            return aura != null ? aura : illustration.gameObject.AddComponent<BattleStatusAura>();
        }

        Channel Create(bool harmful)
        {
            var root = new GameObject(harmful ? "DebuffAura" : "BuffAura", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)root.transform;
            rect.SetParent(transform, false); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var group = root.GetComponent<CanvasGroup>(); group.alpha = 0;
            group.interactable = false; group.blocksRaycasts = false;
            var tint = harmful ? BattleScreen.Hex("C4A4DC") : Color.Lerp(BattleScreen.Gold, BattleScreen.Paper, .2f);
            Graphic("StatusGlow", rect, BattleIllustration.IllustrationKind.AuraGlow, tint, harmful ? .16f : .12f,
                new Vector2(.5f, .48f), Vector2.zero, new Vector2(288, 400));
            var size = new Vector2(harmful ? 202 : 184, harmful ? 68 : 58);
            var position = new Vector2(0, harmful ? 39 : 29);
            var outer = Graphic("StatusOuterRing", rect, BattleIllustration.IllustrationKind.Ring, tint, .28f,
                new Vector2(.5f, 0), position, size + new Vector2(20, 14));
            var ring = Graphic("StatusRing", rect, BattleIllustration.IllustrationKind.Ring, tint, harmful ? .68f : .62f,
                new Vector2(.5f, 0), position, size);
            var badgeObject = new GameObject("StatusBadge", typeof(RectTransform), typeof(Image), typeof(Outline));
            var badge = (RectTransform)badgeObject.transform; badge.SetParent(rect, false);
            badge.anchorMin = badge.anchorMax = new Vector2(harmful ? .89f : .11f, .83f);
            badge.sizeDelta = Vector2.one * 36;
            var plate = badgeObject.GetComponent<Image>(); plate.color = new Color(.055f, .1f, .11f, .94f); plate.raycastTarget = false;
            var outline = badgeObject.GetComponent<Outline>(); outline.effectColor = new Color(tint.r, tint.g, tint.b, .8f);
            outline.effectDistance = Vector2.one * 1.2f;
            Graphic("StatusGlyph", badge, harmful ? BattleIllustration.IllustrationKind.Debuff : BattleIllustration.IllustrationKind.Buff,
                tint, 1, Vector2.one * .5f, Vector2.zero, Vector2.one * 29);
            return new Channel { Group = group, Ring = ring, OuterRing = outer, Badge = badge, BadgeHome = badge.anchoredPosition };
        }

        static RectTransform Graphic(string name, RectTransform parent, BattleIllustration.IllustrationKind kind, Color tint,
            float alpha, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(BattleIllustration));
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor; rect.anchoredPosition = position; rect.sizeDelta = size;
            var graphic = go.GetComponent<BattleIllustration>(); graphic.Kind = kind;
            tint.a = alpha; graphic.color = tint; graphic.raycastTarget = false;
            return rect;
        }

        public void Apply(bool buff, bool debuff)
        {
            if (buff) { if (positive == null) positive = Create(false); Receive(positive); }
            if (debuff) { if (negative == null) negative = Create(true); Receive(negative); }
        }
        static void Receive(Channel channel)
        { channel.Active = true; channel.Rising = true; channel.Group.gameObject.SetActive(true); }

        public void Synchronize(bool buff, bool debuff)
        {
            if (buff && positive == null) positive = Create(false);
            if (debuff && negative == null) negative = Create(true);
            if (positive != null) { positive.Active = buff; if (buff) positive.Group.gameObject.SetActive(true); }
            if (negative != null) { negative.Active = debuff; if (debuff) negative.Group.gameObject.SetActive(true); }
        }

        void Update() { Animate(positive, 0); Animate(negative, 1.4f); }
        static void Animate(Channel channel, float phase)
        {
            if (channel == null || !channel.Group.gameObject.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            channel.Visibility = Mathf.SmoothDamp(channel.Visibility, channel.Active ? 1 : 0, ref channel.Velocity, .14f, Mathf.Infinity, dt);
            channel.Pulse = Mathf.MoveTowards(channel.Pulse, channel.Rising ? 1 : 0, dt * (channel.Rising ? 6 : 2.4f));
            if (channel.Pulse >= 1) channel.Rising = false;
            float breath = .5f + .5f * Mathf.Sin(Time.unscaledTime * 2.2f + phase);
            channel.Group.alpha = channel.Visibility * (.88f + breath * .06f + channel.Pulse * .06f);
            channel.Ring.localScale = Vector3.one * (1 + breath * .035f + channel.Pulse * .1f);
            channel.OuterRing.localScale = Vector3.one * (1 + breath * .025f + channel.Pulse * .13f);
            channel.Badge.localScale = Vector3.one * (1 + channel.Pulse * .16f);
            channel.Badge.anchoredPosition = channel.BadgeHome + Vector2.up * Mathf.Sin(Time.unscaledTime * 1.8f + phase);
            if (!channel.Active && channel.Visibility < .001f) Reset(channel);
        }

        static void Reset(Channel channel)
        {
            if (channel == null) return;
            channel.Active = channel.Rising = false; channel.Visibility = channel.Velocity = channel.Pulse = 0;
            channel.Group.alpha = 0; channel.Group.gameObject.SetActive(false);
        }
        public void Clear() { Reset(positive); Reset(negative); }
        void OnDisable() => Clear();
    }
}
