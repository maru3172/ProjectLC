using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using UnityEngine;

// Run in SampleScene Play Mode via Pipeline, outside Assets to avoid runtime test components.
public static class BattleHealthBarReview
{
    const string Output = "Docs/WorkLogs/Evidence/2026-12-01_연계강화/health-regression";
    [Serializable] public sealed class Sample
    {
        public string Phase;
        public float Milliseconds, Health, Left, Right, HeroHealth;
        public bool Visible, ImpactOnTarget, HeroTrailVisible, ImpactOnHero;
        public Color Tint;
    }
    [Serializable] public sealed class Report
    {
        public int Assertions, FrameSamples;
        public float RepeatEdgeBefore, RepeatEdgeAfter, RepeatColorDifference, DrainMilliseconds;
    }
    static int checks;
    static void Check(bool condition, string reason)
    { if (!condition) throw new InvalidOperationException(reason); checks++; }
    static async Task Until(Func<bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(15);
        while (!condition() && DateTime.UtcNow < until) await Task.Delay(8);
        if (!condition()) throw new TimeoutException("Review condition did not complete.");
    }
    static Task Idle(BattleScreen screen) => Until(() => !screen.IsPresenting);
    static void Slash(BattleScreen screen)
    {
        screen.State.Hands[0].Clear(); screen.State.Hands[0].Add("slash");
        screen.Render(); screen.QueueCard("slash", 0); screen.Advance();
    }
    public static async Task<object> Run()
    {
        checks = 0;
        var screen = UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen != null && Application.isPlaying, "Run this review in SampleScene Play Mode.");
        screen.Restart(); await Idle(screen);
        var view = (BattleScreen.Bindings)typeof(BattleScreen).GetField("view", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
        var target = view.Enemies[0]; var fill = target.HealthFill;
        var trail = (RectTransform)fill.parent.Find("HealthDamageTrail");
        var graphic = trail.GetComponent<UnityEngine.UI.Image>();
        var impact = (BattleIllustration)typeof(BattleEffects).GetField("impact", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view.Effects);
        bool earlyDamage = false; float displayedHealth = fill.anchorMax.x;
        Check(!graphic.raycastTarget && !graphic.enabled, "The initial trail is hidden and does not block clicks.");
        Check(fill.parent.Cast<Transform>().Count(i => i.name == "HealthDamageTrail") == 1, "A health bar has exactly one direct trail; the nested shield gauge owns its separate trail.");
        Directory.CreateDirectory(Output);
        var samples = new List<Sample>(); string phase = "attack";
        double began = Time.realtimeSinceStartupAsDouble; int previousFrame = -1;
        var report = new Report(); bool shieldTrail = false;
        var heroTrail = view.Heroes[0].HealthFill.parent.Find("HealthDamageTrail").GetComponent<UnityEngine.UI.Image>();
        float displayedHeroHealth = view.Heroes[0].HealthFill.anchorMax.x;
        Canvas.WillRenderCanvases observe = () =>
        {
            if (previousFrame == Time.frameCount) return; previousFrame = Time.frameCount;
            if (phase == "shield") shieldTrail |= heroTrail.enabled;
            bool hitHere = impact.gameObject.activeSelf && Vector3.Distance(impact.rectTransform.position, target.Illustration.rectTransform.TransformPoint(target.Illustration.rectTransform.rect.center)) < 30;
            bool hitHero = impact.gameObject.activeSelf && Vector3.Distance(impact.rectTransform.position, view.Heroes[0].Illustration.rectTransform.TransformPoint(view.Heroes[0].Illustration.rectTransform.rect.center)) < 30;
            if ((phase == "attack" || phase == "lethal" || phase == "projectile" || phase == "enemy" || phase == "area") && fill.anchorMax.x < displayedHealth - .0001f && !hitHere) earlyDamage = true;
            if (phase == "enemy" && view.Heroes[0].HealthFill.anchorMax.x < displayedHeroHealth - .0001f && !hitHero) earlyDamage = true;
            displayedHealth = fill.anchorMax.x;
            displayedHeroHealth = view.Heroes[0].HealthFill.anchorMax.x;
            samples.Add(new Sample { Phase = phase, Milliseconds = (float)((Time.realtimeSinceStartupAsDouble - began) * 1000),
                Health = fill.anchorMax.x, Left = trail.anchorMin.x, Right = trail.anchorMax.x, Visible = graphic.enabled, ImpactOnTarget = hitHere,
                HeroHealth = displayedHeroHealth, HeroTrailVisible = heroTrail.enabled, ImpactOnHero = hitHero, Tint = graphic.color });
        };
        Canvas.willRenderCanvases += observe;
        try
        {
            Slash(screen);
            await Until(() => screen.State.Enemies[0].Health == 16);
            screen.Render(false);
            Check(fill.anchorMax.x == 1 && target.Health.text.StartsWith("24"), "A render during the attack windup cannot expose the precomputed damage.");
            await Until(() => graphic.enabled);
            Check(impact.gameObject.activeSelf, "HP and its loss trail begin at the visible impact.");
            Check(Mathf.Abs(fill.anchorMax.x - 16f / 24) < .0001f, "A real slash immediately shows the remaining 16/24 HP.");
            Check(Mathf.Abs(trail.anchorMin.x - fill.anchorMax.x) < .0001f && trail.anchorMax.x > .99f, "Only the lost HP interval remains as a trail.");
            float edge = trail.anchorMax.x; var tint = graphic.color;
            screen.Render(false);
            Check(graphic.enabled && Mathf.Abs(edge - trail.anchorMax.x) < .0001f, "Rendering unchanged HP does not erase or rewind the trail.");
            await Task.Delay(90);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output + "/normal-hit.png"));
            await Task.Delay(220);
            report.RepeatEdgeBefore = trail.anchorMax.x; tint = graphic.color;
            screen.State.Enemies[0].Health = 12; target.SetHealth(.5f, true); phase = "repeat";
            report.RepeatEdgeAfter = trail.anchorMax.x;
            report.RepeatColorDifference = Vector4.Distance(tint, graphic.color);
            Check(Mathf.Abs(report.RepeatEdgeBefore - report.RepeatEdgeAfter) < .0001f, "A repeat hit preserves the currently displayed trailing edge.");
            Check(report.RepeatColorDifference < .0001f, "A repeat hit preserves the currently displayed tint.");
            Check(Mathf.Abs(trail.anchorMin.x - .5f) < .0001f, "The repeated loss begins at the new remaining HP.");
            double repeatedAt = Time.realtimeSinceStartupAsDouble;
            await Task.Delay(250);
            Check(trail.anchorMax.x > .5f && trail.anchorMax.x < report.RepeatEdgeBefore, "The trail smoothly drains toward the new remaining HP.");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output + "/repeat-hit.png"));
            await Until(() => !graphic.enabled);
            report.DrainMilliseconds = (float)((Time.realtimeSinceStartupAsDouble - repeatedAt) * 1000);
            Check(Mathf.Abs(trail.anchorMax.x - .5f) < .0001f && Mathf.Abs(fill.anchorMax.x - .5f) < .0001f, "The trail closes exactly at the remaining HP.");
            await Idle(screen);

            phase = "shield";
            foreach (var enemy in screen.State.Enemies) { enemy.Attack = 0; enemy.Target = 0; }
            screen.State.Enemies[0].Attack = 7;
            screen.State.Heroes[0].Health = screen.State.Heroes[0].MaxHealth; screen.State.Heroes[0].Block = 100;
            screen.Render(); screen.Advance(); await Idle(screen);
            Check(screen.State.Heroes[0].Health == screen.State.Heroes[0].MaxHealth && !shieldTrail, "Fully absorbed damage creates no HP loss trail.");

            phase = "enemy"; foreach (var enemy in screen.State.Enemies) enemy.Target = 0;
            screen.State.Heroes[0].Counter = 5; screen.Render(); screen.Advance();
            await Until(() => screen.State.Heroes[0].Health == screen.State.Heroes[0].MaxHealth - 7);
            screen.Render(false);
            Check(view.Heroes[0].HealthFill.anchorMax.x == 1, "Enemy attack windup also keeps the hero's visible HP unchanged.");
            await Until(() => heroTrail.enabled);
            Check(impact.gameObject.activeSelf && Mathf.Abs(view.Heroes[0].HealthFill.anchorMax.x - 35f / 42) < .0001f, "A hero loses HP and starts a trail when the enemy hit lands.");
            await Idle(screen);
            Check(screen.State.Enemies[0].Health == 7, "The hero's real counter damages the attacker by five.");

            phase = "prepare"; screen.State.Enemies[0].Health = 8; screen.Render();
            displayedHealth = fill.anchorMax.x; phase = "lethal";
            Slash(screen); await Until(() => graphic.enabled && fill.anchorMax.x == 0);
            Check(trail.anchorMax.x > 0, "A lethal real hit still leaves the lost HP interval visible.");
            await Task.Delay(90);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output + "/lethal-hit.png"));
            await Task.Delay(30);
            phase = "reset"; screen.Restart();
            Check(!graphic.enabled && fill.anchorMax.x == 1, "Restart cancels an in-progress trail and restores full HP without a flash.");
            await Idle(screen);

            phase = "projectile"; displayedHealth = fill.anchorMax.x;
            screen.State.Hands[1].Clear(); screen.State.Hands[1].Add("poison"); screen.Render();
            screen.QueueCard("poison", 0); screen.Advance();
            await Until(() => screen.State.Enemies[0].Health == 21);
            screen.Render(false);
            Check(fill.anchorMax.x == 1 && !impact.gameObject.activeSelf, "A flying projectile cannot drain HP before arriving.");
            await Until(() => graphic.enabled);
            Check(Mathf.Abs(fill.anchorMax.x - 21f / 24) < .0001f && impact.gameObject.activeSelf, "An arrow starts the same trail at impact.");
            await Idle(screen);
            Check(screen.State.Enemies[0].Health == 16, "The following poison tick also applies its real five damage.");
            screen.Restart(); await Idle(screen);

            phase = "area"; displayedHealth = fill.anchorMax.x;
            screen.State.Hands[0].Clear(); screen.State.Hands[0].Add("cleave"); screen.Render();
            screen.QueueCard("cleave", 0); screen.Advance();
            await Until(() => screen.State.Enemies[0].Health == 14 && screen.State.Enemies[1].Health == 20);
            screen.Render(false);
            Check(fill.anchorMax.x == 1 && view.Enemies[1].HealthFill.anchorMax.x == 1, "Area damage also stays hidden until each target's impact.");
            await Until(() => graphic.enabled);
            Check(view.Enemies[1].HealthFill.anchorMax.x == 1, "The second area target retains its old HP until its own hit.");
            var secondTrail = view.Enemies[1].HealthFill.parent.Find("HealthDamageTrail").GetComponent<UnityEngine.UI.Image>();
            await Until(() => secondTrail.enabled);
            Check(Mathf.Abs(view.Enemies[1].HealthFill.anchorMax.x - 20f / 30) < .0001f, "The second area impact starts its own loss trail.");
            await Idle(screen);
            Check(!earlyDamage, "Observed melee, lethal, projectile, poison, enemy and counter HP drops coincide with impact on that target.");
            screen.Restart(); await Idle(screen);
            report.Assertions = checks; report.FrameSamples = samples.Count;
            File.WriteAllText(Output + "/measurements.json", JsonUtility.ToJson(report, true));
            File.WriteAllLines(Output + "/frames.jsonl", samples.Select(sample => JsonUtility.ToJson(sample)));
            return new { suite = "Health loss trail in real battle UI", passed = checks, frames = samples.Count,
                report.RepeatEdgeBefore, report.RepeatEdgeAfter, report.RepeatColorDifference, report.DrainMilliseconds, output = Output };
        }
        finally { Canvas.willRenderCanvases -= observe; }
    }
}
