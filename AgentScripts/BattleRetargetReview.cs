using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using UnityEngine;

public static class BattleRetargetReview
{
    const string Output = "Docs/WorkLogs/Evidence/2026-12-01_연계강화/contrast-02/retarget-regression";
    static int checks;
    static void Check(bool valid,string message) { if(!valid)throw new InvalidOperationException(message);checks++; }
    static void Hand(BattleState state,int hero,params string[] cards)
    {state.Hands[hero].Clear();state.Hands[hero].AddRange(cards);}
    static void SecondWave(BattleState state)
    {
        foreach(var enemy in state.Enemies)enemy.Health=1;
        Hand(state,0,"cleave");
        if(!state.Play("cleave")||!state.NextWave())throw new InvalidOperationException("Could not enter the real three-enemy encounter.");
        state.DrainActions();
    }
    static BattleState Three()
    {var state=new BattleState(739);SecondWave(state);return state;}
    static int Previous(BattleState state,int target)
    {return target>=0&&target<state.Enemies.Length&&state.Enemies[target].IsAlive?target:Array.FindIndex(state.Enemies,e=>e.IsAlive);}
    static void ChainState(BattleState state)
    {
        state.Enemies[0].Health=30;state.Enemies[1].Health=5;state.Enemies[2].Health=1;
        Hand(state,0,"slash","thrust");Hand(state,1,"shot");
    }
    static QueuedCard[] Chain()=>new[]{new QueuedCard("slash",2),new QueuedCard("thrust",2),new QueuedCard("shot",2)};

    public static object Rules()
    {
        checks=0;Directory.CreateDirectory(Output);
        // Every non-empty survivor subset when the reserved target is dead in a three-slot line.
        int[,] cases={{0,2,1},{0,4,2},{0,6,1},{1,1,0},{1,4,2},{1,5,0},{2,1,0},{2,2,1},{2,3,1}};
        int previousMismatches=0,currentMismatches=0;
        for(int row=0;row<cases.GetLength(0);row++)
        {
            var state=Three();int origin=cases[row,0],mask=cases[row,1],expected=cases[row,2];
            for(int i=0;i<3;i++)state.Enemies[i].Health=(mask&(1<<i))!=0?20:0;
            int actual=BattlePlan.ResolveTarget(state,new QueuedCard("slash",origin));
            if(Previous(state,origin)!=expected)previousMismatches++;
            if(actual!=expected)currentMismatches++;
            Check(actual==expected,"Nearest living slot or deterministic left tie must match case "+row);
        }
        var s=Three();var item=new QueuedCard("slash",2);
        Check(BattlePlan.ResolveTarget(s,item)==2,"A living reserved target is unchanged.");
        s.Enemies[0].Health=s.Enemies[1].Health=s.Enemies[2].Health=0;
        Check(BattlePlan.ResolveTarget(s,item)==-1,"No living enemy returns no fallback target.");
        s.Enemies[1].Health=10;
        Check(BattlePlan.ResolveTarget(s,new QueuedCard("slash",-1))==1&&BattlePlan.ResolveTarget(s,new QueuedCard("slash",99))==1,"Out-of-range targets keep the previous first-living fallback.");
        s.Heroes[2].Health=0;
        Check(BattlePlan.ResolveTarget(s,new QueuedCard("guard",2))==2,"Ally targets are not redirected to enemies or other allies.");
        Check(BattlePlan.ResolveTarget(s,new QueuedCard("counter",0))==0,"Self-target semantics stay unchanged.");
        Check(BattlePlan.ResolveTarget(s,new QueuedCard("cleave",2))==2,"Area attacks keep their original target semantics.");
        Check(BattlePlan.ResolveTarget(s,new QueuedCard("unknown",2))==2,"Unknown cards keep their original target for normal validation.");

        s=Three();ChainState(s);var queue=Chain();var forecast=new BattleForecast(s,queue);
        Check(forecast.Steps.Select(x=>x.Target).SequenceEqual(new[]{2,1,0})&&forecast.Steps.All(x=>x.Applied),"Preview redirects successive kills from right to middle to left.");
        Check(forecast.HealthDamage==23&&forecast.ChainLength==3,"Preview keeps three actions, their chain and twenty-three actual health damage.");
        Check(s.Enemies.Select(e=>e.Health).SequenceEqual(new[]{30,5,1})&&s.Energy==6,"Forecast does not mutate the live battle.");
        var actualTargets=new int[3];int appliedDamage=0;
        for(int i=0;i<queue.Length;i++)
        {
            int target=BattlePlan.ResolveTarget(s,queue[i]);
            Check(s.Play(queue[i].CardId,target,i+1),"A redirected queued card still executes: "+i);
            var action=s.DrainActions().Single(a=>a.EnemyTarget);
            actualTargets[i]=action.TargetIndex;appliedDamage+=action.Damage;
        }
        Check(actualTargets.SequenceEqual(new[]{2,1,0})&&appliedDamage==forecast.HealthDamage,"Actual model actions match preview targets and damage.");
        Check(s.Energy==2&&!s.Hands[0].Contains("slash")&&!s.Hands[0].Contains("thrust")&&!s.Hands[1].Contains("shot"),"Each redirected action spends its cost and card exactly once.");
        Check(queue.All(q=>q.Target==2),"Reservation anchors remain on the original target.");
        Check(s.Enemies[0].Health==13&&!s.Enemies[1].IsAlive&&!s.Enemies[2].IsAlive,"The nearest middle enemy is hit before the more distant left enemy.");

        s=Three();s.Enemies[0].Health=s.Enemies[1].Health=0;s.Enemies[2].Health=1;
        Hand(s,0,"slash","thrust");var ending=new[]{new QueuedCard("slash",2),new QueuedCard("thrust",2)};
        forecast=new BattleForecast(s,ending);
        Check(forecast.Steps[0].Applied&&!forecast.Steps[1].Applied&&forecast.Steps[1].RetainedAfterVictory&&forecast.Steps[1].Target==2&&forecast.Steps[1].ChainLength==2,"Actual preview stops after the last kill while the reserved target and visual chain remain.");
        Check(s.Play("slash",2)&&s.Phase==BattlePhase.Reward,"The actual last kill still ends the encounter.");
        int energy=s.Energy;
        Check(!s.Play("thrust",BattlePlan.ResolveTarget(s,ending[1]))&&s.Energy==energy&&s.Hands[0].Contains("thrust"),"No enemies means the unexecuted card is not consumed.");
        var summary=new RulesSummary{Assertions=checks,Cases=9,PreviousNonNearest=previousMismatches,CurrentNonNearest=currentMismatches,RightSlotPreviousDistance=2,RightSlotCurrentDistance=1};
        File.WriteAllText(Output+"/rules.json",JsonUtility.ToJson(summary,true));
        return new{suite="Nearest living enemy redirect",passed=checks,cases=9,previousNonNearest=previousMismatches,currentNonNearest=currentMismatches,actualTargets,output=Output};
    }
    [Serializable] public sealed class RulesSummary { public int Assertions,Cases,PreviousNonNearest,CurrentNonNearest,RightSlotPreviousDistance,RightSlotCurrentDistance; }

    static async Task Until(Func<bool> condition)
    {
        var limit=DateTime.UtcNow.AddSeconds(20);
        while(!condition()&&DateTime.UtcNow<limit)await Task.Delay(8);
        if(!condition())throw new TimeoutException("Retarget playback condition timed out.");
    }
    static Task Idle(BattleScreen screen)=>Until(()=>!screen.IsPresenting);
    static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
    public static async Task<object> Playback()
    {
        checks=0;Directory.CreateDirectory(Output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in SampleScene Play Mode.");
        screen.Restart();await Idle(screen);SecondWave(screen.State);ChainState(screen.State);screen.Render();
        var view=Field<BattleScreen.Bindings>(screen,"view");
        var impact=Field<BattleIllustration>(view.Effects,"impact");
        screen.QueueCard("slash",2);screen.QueueCard("thrust",2);screen.QueueCard("shot",2);
        Check(screen.Plan.Cards.Count==3,"The real queue accepts three actions reserved on the right enemy.");
        var reservations=screen.Plan.Cards.ToArray();var forecast=new BattleForecast(screen.State,reservations);
        Check(forecast.Steps.Select(s=>s.Target).SequenceEqual(new[]{2,1,0}),"The actual queue preview predicts all redirects.");
        var state=screen.State;screen.Advance();
        await Until(()=>view.Enemies[2].Health.text.StartsWith("0<"));
        Check(impact.gameObject.activeSelf&&Vector3.Distance(impact.rectTransform.position,view.Enemies[2].Illustration.rectTransform.TransformPoint(view.Enemies[2].Illustration.rectTransform.rect.center))<30,"First queued impact kills the right enemy.");
        await Until(()=>state.Enemies[1].Health==0);screen.Render(false);
        Check(view.Enemies[1].Health.text.StartsWith("5<"),"The redirected middle target does not lose HP before its impact.");
        await Until(()=>view.Enemies[1].Health.text.StartsWith("0<"));
        Check(state.Enemies[0].Health==30&&impact.gameObject.activeSelf&&Vector3.Distance(impact.rectTransform.position,view.Enemies[1].Illustration.rectTransform.TransformPoint(view.Enemies[1].Illustration.rectTransform.rect.center))<30,"The second real impact hits the nearer middle slot while the distant left slot is untouched.");
        await Task.Delay(70);ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/redirect-middle.png"));
        await Until(()=>state.Enemies[0].Health==13);screen.Render(false);
        Check(view.Enemies[0].Health.text.StartsWith("30<")&&state.Energy==2,"The next redirect spends the shot once and still waits for the left impact.");
        await Until(()=>view.Enemies[0].Health.text.StartsWith("13<"));
        Check(impact.gameObject.activeSelf&&Vector3.Distance(impact.rectTransform.position,view.Enemies[0].Illustration.rectTransform.TransformPoint(view.Enemies[0].Illustration.rectTransform.rect.center))<30,"The third real impact reaches the last living left enemy.");
        Check(reservations.All(q=>q.Target==2),"Playback preserves the queue's original reservation anchors.");
        await Task.Delay(70);ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/redirect-left.png"));await Idle(screen);
        Check(state.Enemies[0].Health==13&&state.Turn>=3&&!screen.IsPresenting,"Playback finishes the turn normally without dropping a card.");
        screen.Restart();await Idle(screen);
        File.WriteAllText(Output+"/playback.json","{\"assertions\":"+checks+",\"actualTargets\":[2,1,0],\"totalHealthDamage\":23}");
        return new{suite="Actual queued redirect playback",passed=checks,actualTargets=new[]{2,1,0},output=Output};
    }
}
