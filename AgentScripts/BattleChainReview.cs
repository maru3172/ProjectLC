using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using TMPro;
using UnityEngine;

public static class BattleChainReview
{
    const string Root="Docs/WorkLogs/Evidence/2026-12-01_연계강화";
    static async Task Until(Func<bool> condition)
    {
        var limit=DateTime.UtcNow.AddSeconds(25);
        while(!condition()&&DateTime.UtcNow<limit)await Task.Delay(8);
        if(!condition())throw new TimeoutException("Chain review timed out.");
    }
    static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
    static void Hand(BattleState state,int hero,params string[] cards){state.Hands[hero].Clear();state.Hands[hero].AddRange(cards);}
    static async Task Prepare(BattleScreen screen)
    {
        screen.Restart();await Until(()=>!screen.IsPresenting);
        foreach(var e in screen.State.Enemies){e.Health=e.MaxHealth=150;e.Attack=0;}
        Hand(screen.State,0,"recover","guard","thrust");Hand(screen.State,1,"shot","quickshot");Hand(screen.State,2,"spark");screen.Render();
        screen.QueueCard("recover",0);screen.QueueCard("guard",0);screen.QueueCard("thrust",0);screen.QueueCard("spark",1);
        screen.SelectHero(1);await Task.Delay(450);
    }
    public static async Task<object> Baseline()
    {
        var output=Root+"/before";Directory.CreateDirectory(output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        if(screen==null||!Application.isPlaying)throw new InvalidOperationException("Run in battle Play Mode.");
        await Prepare(screen);ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/hand-next-five.png"));await Task.Delay(80);
        screen.QueueCard("shot",0);var forecast=new BattleForecast(screen.State,screen.Plan.Cards);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/queue-five.png"));await Task.Delay(80);
        var view=Field<BattleScreen.Bindings>(screen,"view");screen.Advance();
        await Until(()=>view.Effects.ChainLength==5&&view.Effects.IsComboImpact);await Task.Delay(70);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/impact-five.png"));await Until(()=>!screen.IsPresenting);
        var report=new Before{Damage=forecast.Steps.Select(x=>x.Damage).ToArray(),Shield=forecast.Steps.Select(x=>x.Shield).ToArray(),Power=forecast.Steps.Select(x=>x.Power).ToArray(),FinalEnemyHealth=screen.State.Enemies[0].Health};
        File.WriteAllText(output+"/measurements.json",JsonUtility.ToJson(report,true));
        screen.Restart();await Until(()=>!screen.IsPresenting);
        return new{suite="Chain feedback baseline",damage=report.Damage,shield=report.Shield,power=report.Power,enemyHealth=report.FinalEnemyHealth,output};
    }
    [Serializable] public sealed class Before{public int[] Damage,Shield,Power;public int FinalEnemyHealth;}
    static int checks;
    static void Check(bool value,string reason){if(!value)throw new InvalidOperationException(reason);checks++;}
    static BattleState State()
    {
        var state=new BattleState(739);foreach(var e in state.Enemies){e.Health=e.MaxHealth=1000;e.Attack=0;}return state;
    }
    public static object Rules()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        int[] damage={8,10,12,14,16},shield={12,15,18,21,24},power={3,4,5,6,6},counter={8,10,12,14,16},poison={5,7,8,9,10};
        for(int rank=1;rank<=5;rank++)
        {
            var state=State();Hand(state,0,"slash");state.Play("slash",0,rank);var action=state.DrainActions().Single(a=>a.EnemyTarget);
            Check(action.AttackDamage==damage[rank-1]&&action.ChainLength==rank&&action.ChainBonusPercent==(rank-1)*25&&state.Energy==5,"Actual damage and metadata at chain "+rank);
            state=State();Hand(state,0,"guard");state.Play("guard",0,rank);
            Check(state.Heroes[0].Block==shield[rank-1],"Actual shield at chain "+rank);
            state=State();Hand(state,2,"spark");state.Play("spark",1,rank);
            Check(state.Heroes[1].Power==power[rank-1]&&state.Heroes[1].Block==3,"Power scales while the fixed resonance passive remains three at chain "+rank);
            state=State();Hand(state,0,"counter");state.Play("counter",0,rank);
            Check(state.Heroes[0].Counter==counter[rank-1],"Counter strength at chain "+rank);
            state=State();Hand(state,1,"poison");state.Play("poison",0,rank);
            Check(state.Enemies[0].Poison==poison[rank-1],"Poison amount at chain "+rank);
        }
        Check(BattleChain.Scale(8,0)==8&&BattleChain.Scale(8,99)==16&&BattleChain.Scale(int.MaxValue,5)==int.MaxValue,"Chain bounds and integer overflow are safe.");
        var s=State();Hand(s,2,"focus");s.Play("focus",2,5);
        Check(s.Energy==8&&s.DrainActions()[0].ChainBonusPercent==0,"Resource recovery stays at its authored amount and does not claim a combat bonus.");
        s=State();Hand(s,0,"break");s.Play("break",0,5);
        Check(s.Enemies[0].Vulnerable==2,"Vulnerability duration does not grow with the damage multiplier.");
        s=State();s.Heroes[0].Power=3;s.Enemies[0].Marked=true;s.Enemies[0].Vulnerable=2;Hand(s,0,"slash");s.Play("slash",0,3);
        Check(s.Enemies[0].Health==969&&s.Heroes[0].Power==0&&s.Heroes[0].Block==3,"Chain base damage combines once with power, mark and vulnerability; vanguard remains fixed.");
        s=State();Hand(s,0,"counter");s.Play("counter",0,5);s.DrainActions();s.Enemies[0].Target=0;s.Enemies[0].Attack=1;s.Enemies[1].Health=0;s.EndTurn();
        Check(s.DrainActions().Single(a=>a.Effect==BattleEffect.Counter).Damage==16,"The empowered counter hits for sixteen without a second multiplier.");
        s=State();Hand(s,0,"recover","guard","thrust");Hand(s,1,"shot");Hand(s,2,"spark");
        var queue=new[]{new QueuedCard("recover",0),new QueuedCard("guard",0),new QueuedCard("thrust",0),new QueuedCard("spark",1),new QueuedCard("shot",0)};
        var forecast=new BattleForecast(s,queue);
        Check(forecast.Steps.Select(x=>x.ChainBonusPercent).SequenceEqual(new[]{0,25,50,75,100}),"Preview communicates all five real percentages.");
        Check(forecast.Steps[1].Shield==15&&forecast.Steps[2].Damage==9&&forecast.Steps[3].Power==6&&forecast.Steps[4].Damage==28,"Mixed preview uses shield fifteen, damage nine, power six and final damage twenty-eight.");
        int totalDamage=0;
        for(int i=0;i<queue.Length;i++)
        {
            Check(s.Play(queue[i].CardId,BattlePlan.ResolveTarget(s,queue[i]),i+1),"Actual mixed chain action succeeds: "+i);
            totalDamage+=s.DrainActions().Where(a=>a.EnemyTarget).Sum(a=>a.Damage);
        }
        Check(totalDamage==forecast.HealthDamage&&totalDamage==37&&s.Energy==1,"Actual and preview mixed damage match and costs remain unchanged.");
        Check(s.Heroes[1].Power==0&&BattleState.FindCard("slash").Damage==8,"Power is consumed once and authored card definitions are immutable.");
        s=State();Hand(s,0,"slash");forecast=new BattleForecast(s,new[]{new QueuedCard("unknown",0),new QueuedCard("slash",0)});
        Check(!forecast.Steps[0].Applied&&forecast.Steps[1].ChainLength==1&&forecast.Steps[1].Damage==8,"A failed action does not secretly add a chain step.");
        File.WriteAllText(output+"/rules.json",JsonUtility.ToJson(new RulesData{Assertions=checks,Damage=damage,Shield=shield,Power=power,Counter=counter,Poison=poison,MixedHealthDamage=37},true));
        return new{suite="Actual chain scaling",passed=checks,damage,shield,power,counter,poison,mixedHealthDamage=37,output};
    }
    [Serializable] public sealed class RulesData{public int Assertions,MixedHealthDamage;public int[] Damage,Shield,Power,Counter,Poison;}

    public static async Task<object> After()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");await Prepare(screen);
        var view=Field<BattleScreen.Bindings>(screen,"view");
        var candidate=view.Cards.First(c=>c.Root.activeSelf&&c.Name.text=="관통 사격");
        Check(candidate.Combo.text.Contains("5연계")&&candidate.Combo.text.Contains("100%")&&candidate.Combo.text.Contains("28"),"The next hand card explicitly previews fifth-chain amplification and final damage.");
        candidate.Combo.ForceMeshUpdate();Check(!candidate.Combo.isTextOverflowing,"The enlarged hand preview fits its real text box.");
        Check(candidate.Play.GetComponentInChildren<BattleChainFrame>().Level==5,"The next hand card has a fifth-tier visible frame.");
        Check(view.QueueCards[3].Combo.text.StartsWith("강화")&&view.QueueCards[3].Combo.text.Contains("6"),"The support card shows its main power increase instead of the incidental shield.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/hand-next-five.png"));await Task.Delay(80);
        screen.QueueCard("shot",0);var forecast=new BattleForecast(screen.State,screen.Plan.Cards);Canvas.ForceUpdateCanvases();
        var fifth=view.QueueCards[4];var label=fifth.Button.transform.Find("ChainLevelLabel").GetComponent<TMP_Text>();
        label.ForceMeshUpdate();fifth.Combo.ForceMeshUpdate();
        Check(label.text.Contains("5연계")&&label.text.Contains("100%")&&fifth.Combo.text.Contains("28"),"The queue pairs a clear rank and percent with its real boosted value.");
        Check(label.fontSize>=20&&fifth.Combo.fontSize>=21&&!label.isTextOverflowing&&!fifth.Combo.isTextOverflowing,"Queue rank and value remain readable and fit their actual boxes.");
        Check(!label.raycastTarget&&!fifth.Button.GetComponentInChildren<BattleChainFrame>().raycastTarget,"New chain UI does not steal clicks or dragging.");
        int frames=screen.GetComponentsInChildren<BattleChainFrame>(true).Length;
        for(int i=0;i<10;i++)screen.Render(false);
        Check(screen.GetComponentsInChildren<BattleChainFrame>(true).Length==frames,"Repeated renders reuse card frames instead of duplicating them.");
        Check(forecast.Steps[4].Damage==28&&screen.State.Enemies[0].Health==150,"The preview is strong without mutating live HP.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/queue-five.png"));await Task.Delay(80);
        int effectGraphics=view.Effects.GetComponentsInChildren<BattleIllustration>(true).Length;
        var floating=Field<TMP_Text>(view.Effects,"floatingValue");float baseFont=floating.fontSize;
        screen.Advance();await Until(()=>view.Effects.ChainLength==2&&view.Effects.IsComboImpact);await Task.Delay(60);
        var caption=view.Effects.transform.Find("ChainImpactCaption").GetComponent<TMP_Text>();
        Check(caption.gameObject.activeSelf&&caption.text.Contains("2연계")&&caption.text.Contains("25%"),"The actual second impact announces its real amplification.");
        Check(screen.State.Heroes[0].Block==20&&floating.text.Contains("15"),"Second-chain shield is actually fifteen, on top of the initial five.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/impact-two.png"));
        await Until(()=>view.Effects.ChainLength==4&&view.Effects.IsComboImpact&&screen.State.Heroes[1].Power==6);
        Check(floating.text.Contains("강화 +6"),"The fourth support impact shows the actual enhanced power, not only the passive shield.");
        await Until(()=>view.Effects.ChainLength==5&&view.Effects.IsComboImpact);await Task.Delay(70);
        Check(caption.text.Contains("5연계")&&caption.text.Contains("100%")&&floating.text.Contains("28")&&floating.fontSize>baseFont*1.4f,"Fifth-chain caption and large actual damage are distinct from the baseline.");
        Check(view.Effects.GetComponentsInChildren<BattleIllustration>().Count(g=>g.name.StartsWith("ComboWave"))==3,"Fifth chain uses three pooled waves for a clear one/one/two/two/three progression.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/impact-five.png"));await Until(()=>!screen.IsPresenting);
        Check(screen.State.Enemies[0].Health==113&&!caption.gameObject.activeSelf&&Mathf.Abs(floating.fontSize-baseFont)<.1f,"Actual total damage is thirty-seven and temporary caption/font size reset.");
        await Prepare(screen);screen.QueueCard("shot",0);screen.Advance();await Until(()=>!screen.IsPresenting);
        Check(view.Effects.GetComponentsInChildren<BattleIllustration>(true).Length==effectGraphics&&view.Effects.transform.Cast<Transform>().Count(t=>t.name=="ChainImpactCaption")==1,"Ten card events reuse the effect pool and one caption.");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        Check(!caption.gameObject.activeSelf&&view.QueueCards.All(c=>!c.Button.transform.Find("ChainLevelLabel").gameObject.activeSelf),"Restart clears old queued chain levels and impact text.");
        File.WriteAllText(output+"/playback.json","{\"assertions\":"+checks+",\"finalEnemyHealth\":113,\"finalShotDamage\":28,\"frameCount\":"+frames+",\"effectGraphics\":"+effectGraphics+"}");
        return new{suite="Chain cards and actual impact feedback",passed=checks,finalShotDamage=28,finalEnemyHealth=113,frames,effectGraphics,output};
    }
    public static async Task<object> Stages()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        Hand(screen.State,0,"slash","guard","thrust");screen.SelectHero(0);await Task.Delay(450);
        var view=Field<BattleScreen.Bindings>(screen,"view");
        Check(view.Cards.Where(c=>c.Root.activeSelf).All(c=>!c.Outline.enabled&&c.Play.GetComponentInChildren<BattleChainFrame>().Level==1),"First-chain hand cards do not receive a duplicate bright outline.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/hand-one.png"));await Task.Delay(80);
        await Prepare(screen);screen.QueueCard("shot",0);Canvas.ForceUpdateCanvases();
        int[] expected={1,1,2,2,3};var opacity=new List<float>();
        for(int i=0;i<5;i++)
        {
            var frame=view.QueueCards[i].Button.GetComponentInChildren<BattleChainFrame>();
            Check(frame.Level==i+1&&frame.OrbitCount==expected[i]&&!frame.raycastTarget,"Queued stage "+(i+1)+" shows the requested nonblocking orbit count.");
            opacity.Add(frame.BorderOpacity);
        }
        Check(opacity[0]<=.15f&&opacity[4]>=.75f&&opacity.Zip(opacity.Skip(1),(a,b)=>b>a).All(x=>x),"Base border is quiet and all five stages have increasing contrast.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/all-stages.png"));await Task.Delay(80);
        await Task.Delay(350);ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/all-stages-motion.png"));await Task.Delay(80);
        var waveCounts=new List<int>();var sparkCounts=new List<int>();
        var flash=Field<UnityEngine.UI.Image>(view.Effects,"comboFlash");
        var impact=Field<BattleIllustration>(view.Effects,"impact");
        screen.Advance();
        for(int rank=1;rank<=5;rank++)
        {
            int current=rank;
            await Until(()=>view.Effects.ChainLength==current&&impact.gameObject.activeSelf&&view.Effects.GetComponentsInChildren<BattleIllustration>().Any(g=>g.name.StartsWith("ComboWave")));
            int waves=view.Effects.GetComponentsInChildren<BattleIllustration>().Count(g=>g.name.StartsWith("ComboWave"));
            int sparks=view.Effects.GetComponentsInChildren<BattleIllustration>().Count(g=>g.name.StartsWith("ComboSpark"));
            Check(waves==expected[rank-1]&&sparks==(rank-1)*3,"Actual stage "+rank+" uses the requested waves and staged local sparks.");
            Check(!flash.gameObject.activeSelf,"Stage "+rank+" does not wash the whole scene with a flash.");
            waveCounts.Add(waves);sparkCounts.Add(sparks);
            await Task.Delay(45);ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/stage-"+rank+"-impact.png"));
        }
        await Until(()=>!screen.IsPresenting);
        Check(screen.State.Enemies[0].Health==113,"Visual contrast changes preserve the verified thirty-seven total damage.");
        File.WriteAllText(output+"/stages.json","{\"assertions\":"+checks+",\"cardOrbits\":[1,1,2,2,3],\"actualWaves\":["+string.Join(",",waveCounts)+"],\"actualSparks\":["+string.Join(",",sparkCounts)+"],\"borderAlpha\":["+string.Join(",",opacity.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)))+"],\"finalEnemyHealth\":113}");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        return new{suite="Distinct chain contrast and orbit stages",passed=checks,waveCounts,sparkCounts,opacity,output};
    }
    public static async Task<object> RetainedQueue()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        var state=State();foreach(var enemy in state.Enemies)enemy.Health=1;
        Hand(state,0,"cleave","guard","recover");Hand(state,1,"quickshot");Hand(state,2,"spark");
        var cards=new[]{new QueuedCard("cleave",0),new QueuedCard("guard",0),new QueuedCard("recover",0),new QueuedCard("spark",1),new QueuedCard("quickshot",0)};
        var forecast=new BattleForecast(state,cards);
        Check(forecast.Steps.Count(s=>s.Applied)==1&&forecast.Steps.All(s=>s.IsLinked),"A lethal preview retains all five visual queue steps while only one really applies.");
        Check(forecast.Steps.Select(s=>s.ChainLength).SequenceEqual(new[]{1,2,3,4,5}),"Planned chain stages continue through the predicted victory.");
        Check(forecast.Steps.Skip(1).All(s=>s.RetainedAfterVictory&&s.HealthDamage==0&&s.Damage==0),"Retained stages cannot invent actual damage.");
        Check(forecast.ChainLength==1&&forecast.HealthDamage==state.Enemies.Length&&forecast.UnusedCardCost==3,"Actual totals and refund only include their intended actions.");
        Check(forecast.Steps[4].Sources.Contains(3)&&forecast.Steps[3].Consumers.Contains(4)&&forecast.Steps[4].Target==0,"Retained links and the original enemy target survive.");
        Check(state.Phase==BattlePhase.Player&&state.Energy==6&&state.Enemies.All(e=>e.Health==1),"Retaining the visual plan does not mutate live battle state.");
        var invalid=State();invalid.Heroes[0].Health=0;Hand(invalid,0,"guard");
        Check(!new BattleForecast(invalid,new[]{new QueuedCard("guard",0)}).Steps[0].IsLinked,"Ordinary invalid actions are not disguised as retained victory cards.");
        var final=State();
        for(int wave=0;wave<2;wave++){foreach(var enemy in final.Enemies)enemy.Health=1;Hand(final,0,"cleave");final.Play("cleave");final.DrainActions();final.NextWave();}
        foreach(var enemy in final.Enemies)enemy.Health=1;Hand(final,0,"cleave","guard");
        var last=new BattleForecast(final,new[]{new QueuedCard("cleave",0),new QueuedCard("guard",0)});
        Check(last.Steps[1].RetainedAfterVictory&&last.Steps[1].ChainLength==2&&last.UnusedCardCost==0,"The final expedition victory retains the visual link without inventing another-encounter refund.");
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");screen.Restart();await Until(()=>!screen.IsPresenting);
        foreach(var enemy in screen.State.Enemies){enemy.Health=1;enemy.Attack=0;}
        Hand(screen.State,0,"cleave","guard","recover");Hand(screen.State,1,"quickshot");Hand(screen.State,2,"spark");screen.Render();
        var view=Field<BattleScreen.Bindings>(screen,"view");screen.SelectHero(0);await Task.Delay(400);screen.QueueCard("cleave",0);
        var hand=view.Cards.First(c=>c.Root.activeSelf&&c.Name.text==BattleState.FindCard("guard").Name);
        Check(hand.Combo.text.Contains("2연계")&&hand.Play.GetComponentInChildren<BattleChainFrame>().Level==2,"The next hand preview stays visible after the first card predicts victory.");
        screen.QueueCard("guard",0);screen.QueueCard("recover",0);screen.QueueCard("spark",1);screen.QueueCard("quickshot",0);Canvas.ForceUpdateCanvases();
        Check(screen.Plan.Cards.Count==5&&view.QueueCount.text.Contains("5연계"),"All five cards remain reserved in the live queue.");
        for(int i=0;i<5;i++)
        {
            var slot=view.QueueCards[i];var label=slot.Button.transform.Find("ChainLevelLabel").GetComponent<TMP_Text>();label.ForceMeshUpdate();slot.Combo.ForceMeshUpdate();
            Check(slot.Group.alpha==1&&label.gameObject.activeSelf&&slot.Combo.text.Length>0&&!label.isTextOverflowing&&!slot.Combo.isTextOverflowing,"Retained queue card "+(i+1)+" keeps readable rank, value and full visibility.");
        }
        var first=view.QueueCards[0].Button.transform.Find("ChainLevelLabel").GetComponent<TMP_Text>();
        Check(first.text.Contains("연계 시작")&&first.color==BattleScreen.Paper&&view.QueueCards[0].Button.GetComponentInChildren<BattleChainFrame>().OrbitCount==1,"The first card is recognizable by its start label and one subtle orbit.");
        Check(view.QueueCards[4].Target.text.Contains(screen.State.Enemies[0].Name),"The reserved enemy label remains instead of disappearing after a predicted kill.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/retained-queue.png"));await Task.Delay(80);
        screen.Advance();await Until(()=>screen.State.Phase==BattlePhase.Reward);
        Check(screen.Plan.Cards.Count==5&&screen.State.Energy==3&&screen.State.Hands[0].Contains("guard")&&screen.State.Hands[1].Contains("quickshot"),"During the winning impact the queued visuals remain and skipped cards have not been charged or consumed.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/retained-winning-impact.png"));
        await Until(()=>screen.State.Wave==1&&view.Effects.IsTurnStartPlaying);
        Check(screen.Plan.Cards.Count==0&&screen.State.Energy==9,"Actual victory clears skipped reservations and refunds once up to nine.");
        await Until(()=>!screen.IsPresenting);await Task.Delay(150);
        Check(screen.State.Energy==9&&!screen.Plan.Cards.Any(),"The transition cannot preserve old reservations or pay twice.");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        File.WriteAllText(output+"/retained-queue.json","{\"assertions\":"+checks+",\"plannedChain\":[1,2,3,4,5],\"actualApplied\":1,\"skippedCost\":3,\"nextWaveEnergy\":9,\"fakeDamage\":0}");
        return new{suite="Retained victory preview chain and queue",passed=checks,actualApplied=1,plannedChain=new[]{1,2,3,4,5},nextWaveEnergy=9,output};
    }
}
