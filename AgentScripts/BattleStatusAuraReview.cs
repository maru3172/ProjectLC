using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using UnityEngine;

public static class BattleStatusAuraReview
{
    const string Output = "Docs/WorkLogs/Evidence/2026-11-30_보호막/status-regression";
    static int checks;
    static void Check(bool value,string reason) { if(!value)throw new InvalidOperationException(reason);checks++; }
    static async Task Until(Func<bool> condition)
    {
        var limit=DateTime.UtcNow.AddSeconds(15);
        while(!condition()&&DateTime.UtcNow<limit)await Task.Delay(10);
        if(!condition())throw new TimeoutException("Status aura review condition did not complete.");
    }
    static Task Idle(BattleScreen screen)=>Until(()=>!screen.IsPresenting);
    static CanvasGroup Aura(BattleScreen.UnitView unit,bool harmful)
    {var child=unit.Illustration.transform.Find(harmful?"DebuffAura":"BuffAura");return child!=null?child.GetComponent<CanvasGroup>():null;}
    static bool Visible(CanvasGroup group)=>group!=null&&group.gameObject.activeSelf&&group.alpha>.05f;
    static void Queue(BattleScreen screen,int hero,string card,int target)
    {screen.State.Hands[hero].Clear();screen.State.Hands[hero].Add(card);screen.Render();screen.QueueCard(card,target);screen.Advance();}
    static void Capture(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/"+name+".png"));
    public static async Task<object> Run()
    {
        checks=0;var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");
        screen.Restart();await Idle(screen);Directory.CreateDirectory(Output);
        var view=(BattleScreen.Bindings)typeof(BattleScreen).GetField("view",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(screen);
        var hero=view.Heroes[0];var enemy=view.Enemies[0];
        Check(!Visible(Aura(hero,false))&&!Visible(Aura(enemy,true)),"Unmodified units have no status aura.");

        Queue(screen,2,"spark",0);await Until(()=>screen.State.Heroes[0].Power==3);screen.Render(false);
        Check(!Visible(Aura(hero,false)),"The buff aura cannot appear during the incoming support projectile.");
        await Until(()=>Visible(Aura(hero,false)));await Task.Delay(200);
        var buff=Aura(hero,false);float buffAlpha=buff.alpha;
        Check(screen.State.Heroes[0].Power==3,"The real support card grants its three power.");
        Check(!buff.blocksRaycasts&&!buff.interactable&&buff.GetComponentsInChildren<UnityEngine.UI.Graphic>().All(g=>!g.raycastTarget),"The aura does not intercept pointer input.");
        var buffBadge=(RectTransform)buff.transform.Find("StatusBadge");
        Check(buffBadge.rect.width>=36&&buffBadge.GetComponentInChildren<BattleIllustration>().Kind==BattleIllustration.IllustrationKind.Buff,"The buff has a clear upward crest at least 36 UI units wide.");
        Capture("buff");await Idle(screen);
        Check(Visible(buff)&&screen.State.Heroes[0].Power==3,"An unconsumed power buff keeps its subtle marker across the turn.");
        await Task.Delay(800);Capture("buff-steady");await Task.Delay(50);
        Check(buff.alpha>=.87f,"The sustained buff keeps strong contrast after its receipt pulse ends.");

        Queue(screen,1,"poison",0);await Until(()=>screen.State.Enemies[0].Poison==5);screen.Render(false);
        Check(!Visible(Aura(enemy,true)),"A debuff also waits until the arrow arrives.");
        await Until(()=>Visible(Aura(enemy,true)));await Task.Delay(220);
        var debuff=Aura(enemy,true);float debuffAlpha=debuff.alpha;
        Check(debuff.GetComponentsInChildren<UnityEngine.UI.Graphic>().All(g=>!g.raycastTarget),"The debuff marker also leaves targeting unobstructed.");
        var debuffBadge=(RectTransform)debuff.transform.Find("StatusBadge");
        Check(debuffBadge.rect.width>=36&&debuffBadge.GetComponentInChildren<BattleIllustration>().Kind==BattleIllustration.IllustrationKind.Debuff,"The debuff has a clear downward crest.");
        Capture("debuff");await Idle(screen);
        Check(Visible(debuff)&&screen.State.Enemies[0].Poison==4,"Poison retains the marker after its first actual damage tick.");
        await Task.Delay(800);Capture("debuff-steady");await Task.Delay(50);
        Check(debuff.alpha>=.87f,"The sustained debuff keeps strong contrast after its receipt pulse ends.");

        // Existing enemies do not apply debuffs to heroes: inject this presentation-only coexistence case.
        screen.State.Heroes[0].Poison=2;hero.ShowStatusAura(false,true);screen.Render();
        await Until(()=>Visible(Aura(hero,true)));await Task.Delay(220);
        Check(Visible(buff)&&Visible(Aura(hero,true)),"A unit can display positive and negative effects at the same time.");
        var positiveTint=buff.GetComponentsInChildren<BattleIllustration>()[0].color;
        var negativeTint=Aura(hero,true).GetComponentsInChildren<BattleIllustration>()[0].color;
        Check(Vector4.Distance(positiveTint,negativeTint)>.1f,"Positive and negative tints are distinct.");
        Capture("both");await Task.Delay(50);
        var negativeHero=Aura(hero,true);
        screen.State.Heroes[0].Power=screen.State.Heroes[0].Poison=0;screen.Render();
        Check(buff.gameObject.activeSelf&&negativeHero.gameObject.activeSelf,"Consumed effects begin a fade rather than disappearing abruptly.");
        await Until(()=>!buff.gameObject.activeSelf&&!negativeHero.gameObject.activeSelf);
        Check(!Visible(buff)&&!Visible(negativeHero),"Both channels clear after the actual statuses are removed.");

        screen.State.Heroes[0].Power=3;screen.State.Heroes[0].Poison=2;screen.Render();
        await Until(()=>Visible(buff)&&Visible(negativeHero));screen.Restart();
        Check(!buff.gameObject.activeSelf&&!negativeHero.gameObject.activeSelf,"Restart immediately clears old positive and negative markers.");
        await Idle(screen);

        Queue(screen,0,"guard",1);await Until(()=>Visible(Aura(view.Heroes[1],false)));
        await Idle(screen);await Until(()=>!Visible(Aura(view.Heroes[1],false)));
        Check(screen.State.Heroes[1].Block==0,"A shield-only buff clears after its turn expires.");

        screen.Restart();await Idle(screen);
        Queue(screen,0,"break",0);await Until(()=>Visible(Aura(enemy,true)));await Idle(screen);
        Check(Visible(Aura(enemy,true))&&screen.State.Enemies[0].Vulnerable==1,"A still-active vulnerability remains visible.");
        screen.Advance();await Idle(screen);await Until(()=>!Visible(Aura(enemy,true)));
        Check(screen.State.Enemies[0].Vulnerable==0,"A vulnerability-only debuff clears on expiry.");
        screen.Restart();await Idle(screen);
        File.WriteAllText(Output+"/summary.json","{\"assertions\":"+checks+",\"buffGroupAlpha\":"+buffAlpha.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+",\"debuffGroupAlpha\":"+debuffAlpha.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"}");
        return new{suite="Visible buff and debuff feedback",passed=checks,buffGroupAlpha=buffAlpha,debuffGroupAlpha=debuffAlpha,output=Output};
    }
}
