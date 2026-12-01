using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using TMPro;
using UnityEngine;

public static class BattleShieldReview
{
    const string Output = "Docs/WorkLogs/Evidence/2026-12-01_연계강화/shield-regression";
    static int checks;
    static void Check(bool valid,string message) { if(!valid)throw new InvalidOperationException(message);checks++; }
    static async Task Until(Func<bool> condition)
    {
        var limit=DateTime.UtcNow.AddSeconds(15);
        while(!condition()&&DateTime.UtcNow<limit)await Task.Delay(8);
        if(!condition())throw new TimeoutException("Shield review condition timed out.");
    }
    static Task Idle(BattleScreen screen)=>Until(()=>!screen.IsPresenting);
    static BattleShieldBar Bar(BattleScreen.UnitView unit)=>unit.HealthFill.GetComponent<BattleShieldBar>();
    static Transform Gauge(BattleScreen.UnitView unit)=>unit.HealthFill.parent.Find("ShieldGauge");
    static CanvasGroup Aura(BattleScreen.UnitView unit,bool harmful=false)
    {var child=unit.Illustration.transform.Find(harmful?"DebuffAura":"BuffAura");return child!=null?child.GetComponent<CanvasGroup>():null;}
    static bool Visible(CanvasGroup group)=>group!=null&&group.gameObject.activeSelf&&group.alpha>.05f;
    static void Capture(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/"+name+".png"));
    static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
    static IEnumerator Complete(IEnumerator routine,Action finished) { yield return routine;finished(); }
    static Task Playback(BattleScreen screen,BattleScreen.Bindings view,BattleAction[] actions)
    {
        bool done=false;
        screen.StartCoroutine(Complete(view.Effects.Play(actions,view.Heroes,view.Enemies,screen.State,view.Hint),()=>done=true));
        return Until(()=>done);
    }
    static async Task Reset(BattleScreen screen)
    {screen.Restart();await Idle(screen);}
    static void OneAttacker(BattleState state,int damage,int target)
    {state.Enemies[0].Attack=damage;state.Enemies[0].Target=target;for(int i=1;i<state.Enemies.Length;i++)state.Enemies[i].Health=0;}

    public static async Task<object> Run()
    {
        checks=0;Directory.CreateDirectory(Output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");
        await Reset(screen);
        var view=Field<BattleScreen.Bindings>(screen,"view");
        var impact=Field<BattleIllustration>(view.Effects,"impact");
        var number=Field<TMP_Text>(view.Effects,"floatingValue");
        var hero=view.Heroes[1];var model=screen.State.Heroes[1];
        Check(Bar(hero).Amount==0&&!Gauge(hero).gameObject.activeSelf,"No shield means no gauge.");
        OneAttacker(screen.State,6,1);
        screen.State.Hands[0].Clear();screen.State.Hands[0].Add("guard");screen.Render();screen.QueueCard("guard",1);screen.Advance();
        await Until(()=>model.Block==12);screen.Render(false);
        Check(Bar(hero).Amount==0&&!Gauge(hero).gameObject.activeSelf,"A render during support travel cannot expose the precomputed shield.");
        await Until(()=>Bar(hero).Amount==12);
        var fill=(RectTransform)Gauge(hero).Find("ShieldFill");
        Check(Mathf.Abs(fill.anchorMax.x-12f/model.MaxHealth)<.001f&&hero.Status.text.Contains("12"),"The real Guard impact displays its exact amount and HP-scaled gauge.");
        Check(impact.gameObject.activeSelf&&impact.Kind==BattleIllustration.IllustrationKind.Shield,"Shield creation uses its shield impact.");
        Check(Gauge(hero).GetComponentsInChildren<UnityEngine.UI.Graphic>().All(g=>!g.raycastTarget),"Gauge, fill and shield icon do not intercept input.");
        await Task.Delay(100);Capture("shield-gain");
        await Until(()=>Bar(hero).Amount==6);
        Check(number.text.Contains("방어 6")&&impact.Kind==BattleIllustration.IllustrationKind.Shield,"A fully absorbed actual enemy hit displays the shield and absorbed six.");
        Check(hero.Health.text.StartsWith(model.MaxHealth.ToString())&&!hero.HealthFill.parent.Find("HealthDamageTrail").GetComponent<UnityEngine.UI.Image>().enabled,"A shield-only hit does not reduce HP or create a health trail.");
        await Task.Delay(80);Capture("full-defense");await Idle(screen);
        await Until(()=>!Visible(Aura(hero)));
        Check(Bar(hero).Amount==0&&!Gauge(hero).gameObject.activeSelf,"Turn expiry clears the remaining shield gauge and its buff aura.");

        // Isolated real model actions: inject initial conditions, then use the same Effects.Play path.
        await Reset(screen);hero=view.Heroes[0];model=screen.State.Heroes[0];
        model.Block=5;model.Poison=2;OneAttacker(screen.State,8,0);screen.Render();await Task.Delay(250);
        Check(Visible(Aura(hero))&&Visible(Aura(hero,true)),"Shield and an independent debuff coexist before damage.");
        int hp=model.Health;screen.State.EndTurn();var actions=screen.State.DrainActions();
        Check(actions[0].Absorbed==5&&actions[0].Damage==3&&actions[0].BlockAfter==0&&actions[0].DebuffAfter&&!actions[0].OtherBuffAfter,"The impact snapshot retains shield loss and the independent debuff.");
        var playing=Playback(screen,view,actions);
        Check(Bar(hero).Amount==5,"Enemy model precomputation does not remove the displayed shield before impact.");
        await Until(()=>Bar(hero).Amount==0);
        Check(!Gauge(hero).GetComponent<UnityEngine.UI.Image>().enabled&&Bar(hero).Amount==0&&hero.Health.text.StartsWith((hp-3).ToString()),"A breaking shield clears its actual gauge at the same impact as three HP damage.");
        var shieldTrail=Gauge(hero).Find("HealthDamageTrail").GetComponent<UnityEngine.UI.Image>();
        Check(shieldTrail.enabled&&Gauge(hero).GetComponentInChildren<BattleHealthBar>().IsDraining,"The broken shield keeps only the same smooth loss trail used by HP.");
        Check(number.text.Contains("방어 5")&&number.text.Contains("−3")&&impact.Kind==BattleIllustration.IllustrationKind.Shield,"A mixed hit shows absorbed and HP damage separately.");
        Check(hero.HealthFill.parent.Find("HealthDamageTrail").GetComponent<UnityEngine.UI.Image>().enabled,"The overflow HP damage keeps the existing health-loss interpolation.");
        await Task.Delay(80);Capture("shield-break");await playing;
        await Until(()=>!Visible(Aura(hero))&&!Gauge(hero).gameObject.activeSelf);
        Check(Visible(Aura(hero,true)),"Shield-only positive feedback fades while the debuff remains.");

        await Reset(screen);model=screen.State.Heroes[0];model.Block=2;model.Power=3;model.Poison=2;
        OneAttacker(screen.State,2,0);screen.Render();await Task.Delay(250);
        screen.State.EndTurn();actions=screen.State.DrainActions();playing=Playback(screen,view,actions);
        await Until(()=>Bar(hero).Amount==0);await playing;
        Check(Visible(Aura(hero))&&Visible(Aura(hero,true)),"Shield depletion preserves an actual remaining power buff and debuff.");
        Capture("other-status-retained");await Task.Delay(50);

        await Reset(screen);model=screen.State.Heroes[0];model.Block=10;
        screen.State.Enemies[0].Attack=4;screen.State.Enemies[0].Target=0;
        screen.State.Enemies[1].Attack=8;screen.State.Enemies[1].Target=0;screen.Render();
        hp=model.Health;screen.State.EndTurn();actions=screen.State.DrainActions();
        Check(actions[0].BlockAfter==6&&actions[1].BlockAfter==0&&actions[1].Damage==2,"Successive attacks retain separate shield snapshots.");
        playing=Playback(screen,view,actions);await Until(()=>Bar(hero).Amount==6);
        Check(hero.Health.text.StartsWith(hp.ToString())&&Visible(Aura(hero)),"The first hit keeps six shield and its aura despite a final model shield of zero.");
        await Task.Delay(200);
        Check(Mathf.Abs(((RectTransform)Gauge(hero).Find("ShieldFill")).anchorMax.x-6f/model.MaxHealth)<.001f&&Gauge(hero).Find("HealthDamageTrail").GetComponent<UnityEngine.UI.Image>().enabled,"Partial shield loss uses the correct remaining width and the shared interpolated loss trail.");
        await Until(()=>Bar(hero).Amount==0);
        Check(hero.Health.text.StartsWith((hp-2).ToString()),"Only the second impact applies the overflow HP damage.");await playing;
        await Until(()=>!Visible(Aura(hero)));

        await Reset(screen);model=screen.State.Heroes[0];model.Block=80;screen.Render();
        Check(((RectTransform)Gauge(hero).Find("ShieldFill")).anchorMax.x==1&&hero.Status.text.Contains("80"),"Over-cap shields keep the numeric amount while the gauge stays in bounds.");
        UnityEngine.Object.DestroyImmediate(Bar(hero));hero.SetShield(80,model.MaxHealth);
        Check(hero.HealthFill.parent.Cast<Transform>().Count(t=>t.name=="ShieldGauge")==1,"Reattaching a component reuses the generated gauge after its references are lost.");
        // Presentation-only repeated shield loss, separate from the actual battle scenarios above.
        hero.SetShield(20,model.MaxHealth);hero.SetShield(12,model.MaxHealth,true);await Task.Delay(220);
        var repeatTrail=(RectTransform)Gauge(hero).Find("HealthDamageTrail");
        float edge=repeatTrail.anchorMax.x;var trailTint=repeatTrail.GetComponent<UnityEngine.UI.Image>().color;
        hero.SetShield(8,model.MaxHealth,true);
        float edgeDifference=Mathf.Abs(edge-repeatTrail.anchorMax.x);
        float colorDifference=Vector4.Distance(trailTint,repeatTrail.GetComponent<UnityEngine.UI.Image>().color);
        Check(edgeDifference<.00001f&&colorDifference<.00001f,"Repeated shield loss continues from the currently displayed edge and color without jumping.");
        screen.Restart();
        Check(Bar(hero).Amount==0&&!Gauge(hero).gameObject.activeSelf&&!repeatTrail.GetComponent<UnityEngine.UI.Image>().enabled,"Restart immediately removes the gauge and any draining shield trail.");await Idle(screen);

        model=screen.State.Heroes[0];model.Counter=8;OneAttacker(screen.State,1,0);
        var enemy=view.Enemies[0];screen.State.Enemies[0].Block=5;screen.Render();
        screen.State.EndTurn();actions=screen.State.DrainActions();
        var counter=actions.Single(a=>a.Effect==BattleEffect.Counter);
        Check(counter.Absorbed==5&&counter.Damage==3,"Counterattack snapshots now include their actual absorbed damage.");
        playing=Playback(screen,view,actions);await Until(()=>Bar(enemy).Amount==0);
        Check(number.text.Contains("방어 5")&&number.text.Contains("−3"),"Counterattacks also show defense feedback on a shielded enemy.");await playing;

        await Reset(screen);screen.State.Enemies[0].Block=2;screen.State.Enemies[0].Health=1;screen.Render();
        screen.State.Hands[0].Clear();screen.State.Hands[0].Add("slash");
        Check(screen.State.Play("slash",0),"The lethal test uses a real slash.");
        actions=screen.State.DrainActions();playing=Playback(screen,view,actions);
        await Until(()=>Bar(enemy).Amount==0);
        Check(!Gauge(enemy).gameObject.activeSelf&&!Visible(Aura(enemy)),"Death immediately removes the shield gauge and status aura.");await playing;
        await Reset(screen);
        var report=new{suite="Shield gauge and defensive impacts",passed=checks,guardAmount=12,fullAbsorbed=6,fullRemaining=6,breakAbsorbed=5,breakHealthDamage=3,sequenceRemaining=new[]{6,0},repeatEdgeDifference=edgeDifference,repeatColorDifference=colorDifference,output=Output};
        File.WriteAllText(Output+"/summary.json",JsonUtility.ToJson(new Summary{Assertions=checks,GuardAmount=12,FullAbsorbed=6,FullRemaining=6,BreakAbsorbed=5,BreakHealthDamage=3,RepeatEdgeDifference=edgeDifference,RepeatColorDifference=colorDifference},true));
        return report;
    }
    [Serializable] public sealed class Summary { public int Assertions,GuardAmount,FullAbsorbed,FullRemaining,BreakAbsorbed,BreakHealthDamage; public float RepeatEdgeDifference,RepeatColorDifference; }
}
