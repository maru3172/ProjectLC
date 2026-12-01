using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using TMPro;
using UnityEngine;

public static class BattleRefundReview
{
    const string Output="Docs/WorkLogs/Evidence/2026-12-01_연계강화/contrast-02/refund-regression";
    static int checks;
    static void Check(bool valid,string message){if(!valid)throw new InvalidOperationException(message);checks++;}
    static void Hand(BattleState state,int hero,params string[] cards){state.Hands[hero].Clear();state.Hands[hero].AddRange(cards);}
    static BattleState Ending()
    {
        var s=new BattleState(739);foreach(var enemy in s.Enemies)enemy.Health=1;
        Hand(s,0,"cleave","guard","thrust");Hand(s,1,"shot");return s;
    }
    static BattleState Won()
    {
        var s=Ending();if(!s.Play("cleave")||s.Phase!=BattlePhase.Reward)throw new InvalidOperationException("Cannot prepare a real victory.");return s;
    }
    public static object Rules()
    {
        checks=0;Directory.CreateDirectory(Output);
        var s=Ending();var queue=new[]{new QueuedCard("cleave",0),new QueuedCard("guard",0),new QueuedCard("thrust",0)};
        var forecast=new BattleForecast(s,queue);
        Check(forecast.Steps[0].Applied&&!forecast.Steps[1].Applied&&!forecast.Steps[2].Applied&&forecast.UnusedCardCost==2,"Only the two queued but unexecuted costs contribute to the preview refund.");
        Check(s.Energy==6&&s.Hands[0].Contains("cleave")&&s.Enemies.All(e=>e.IsAlive),"Refund preview leaves the live battle untouched.");
        Check(s.Play("cleave")&&s.Energy==3&&s.Hands[0].Contains("guard")&&s.Hands[0].Contains("thrust"),"Unused costs were never charged during real execution.");
        Check(s.NextWave(forecast.UnusedCardCost)&&s.Energy==8,"Next encounter adds exactly the two unused queued costs to six.");
        Check(s.Wave==1&&s.Phase==BattlePhase.Player,"Refund keeps the normal encounter transition.");
        Check(!s.NextWave(2)&&s.Energy==8,"Repeating the transition cannot pay the refund twice.");
        s.EndTurn();Check(s.Energy==6,"A normal following turn resets the extra energy.");
        var zero=Won();Check(zero.NextWave()&&zero.Energy==6,"No unused reservation keeps the existing six-energy start.");
        int[] costs={1,2,3,4,9,int.MaxValue,-1,int.MinValue};
        int[] energies={7,8,9,9,9,9,6,6};
        for(int i=0;i<costs.Length;i++)
        {var sample=Won();Check(sample.NextWave(costs[i])&&sample.Energy==energies[i],"Clamped refund case "+i);}
        s=Ending();s.Heroes[0].Health=0;
        Check(new BattleForecast(s,new[]{new QueuedCard("guard",0)}).UnusedCardCost==0,"A regular invalid actor is not a battle-end refund.");
        s=Ending();Hand(s,2,"focus");
        forecast=new BattleForecast(s,new[]{new QueuedCard("cleave",0),new QueuedCard("focus",2),new QueuedCard("guard",0)});
        Check(forecast.UnusedCardCost==1,"Unexecuted energy generation contributes its zero cost, not its potential energy.");
        s=Won();s.NextWave();foreach(var enemy in s.Enemies)enemy.Health=1;Hand(s,0,"cleave");s.Play("cleave");s.NextWave();
        foreach(var enemy in s.Enemies)enemy.Health=1;Hand(s,0,"cleave","guard");
        forecast=new BattleForecast(s,new[]{new QueuedCard("cleave",0),new QueuedCard("guard",0)});
        Check(forecast.UnusedCardCost==0,"Final expedition victory does not advertise another-encounter refund.");
        s.Play("cleave");Check(s.Phase==BattlePhase.Victory&&!s.NextWave(3),"The last victory cannot create another encounter to collect energy.");
        var previous=Won();previous.NextWave();var after=Won();after.NextWave(2);
        var report=new Summary{Assertions=checks,UnusedQueuedCost=2,PreviousNextWaveEnergy=previous.Energy,NextWaveEnergy=after.Energy,AppliedRefund=after.Energy-6,MaximumEnergy=9};
        File.WriteAllText(Output+"/rules.json",JsonUtility.ToJson(report,true));
        return new{suite="Unused queued cost refund",passed=checks,previousNextWaveEnergy=previous.Energy,nextWaveEnergy=after.Energy,refund=after.Energy-6,output=Output};
    }
    [Serializable] public sealed class Summary{public int Assertions,UnusedQueuedCost,PreviousNextWaveEnergy,NextWaveEnergy,AppliedRefund,MaximumEnergy;}
    static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
    static async Task Until(Func<bool> condition)
    {
        var limit=DateTime.UtcNow.AddSeconds(20);
        while(!condition()&&DateTime.UtcNow<limit)await Task.Delay(8);
        if(!condition())throw new TimeoutException("Refund playback condition timed out.");
    }
    static Task Idle(BattleScreen screen)=>Until(()=>!screen.IsPresenting);
    static void SetEnding(BattleScreen screen)
    {
        foreach(var enemy in screen.State.Enemies)enemy.Health=1;
        Hand(screen.State,0,"cleave","guard","thrust");Hand(screen.State,1,"shot");screen.Render();
    }
    public static async Task<object> Playback()
    {
        checks=0;Directory.CreateDirectory(Output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in SampleScene Play Mode.");
        screen.Restart();await Idle(screen);SetEnding(screen);
        var view=Field<BattleScreen.Bindings>(screen,"view");var turn=Field<TMP_Text>(view.Effects,"turnNumber");
        screen.QueueCard("cleave");screen.QueueCard("guard",0);screen.QueueCard("thrust",0);
        Check(new BattleForecast(screen.State,screen.Plan.Cards).UnusedCardCost==2,"Actual queue predicts a two-cost refund.");
        screen.Advance();await Until(()=>screen.State.Phase==BattlePhase.Reward);
        Check(screen.State.Energy==3&&screen.State.Hands[0].Contains("guard")&&screen.State.Hands[0].Contains("thrust"),"Actual early victory only charges the executed cleave.");
        await Until(()=>screen.State.Wave==1&&view.Effects.IsTurnStartPlaying);
        Check(screen.State.Energy==8,"Actual automatic transition starts the next encounter with eight energy.");
        Check(turn.text=="2턴"&&view.Energy.text.Contains("8"),"Only the energy number changes; the turn banner has no unused-card notice.");
        await Task.Delay(300);ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/refund-two.png"));await Idle(screen);
        Check(screen.State.Energy==8&&!view.Effects.IsTurnStartPlaying,"Finishing the deal does not apply the refund again.");
        foreach(var enemy in screen.State.Enemies)enemy.Attack=0;
        screen.Advance();await Until(()=>screen.State.Turn==3&&view.Effects.IsTurnStartPlaying);
        Check(screen.State.Energy==6&&turn.text=="3턴","The next regular turn uses six with the ordinary turn number.");await Idle(screen);
        screen.Restart();await Idle(screen);SetEnding(screen);
        screen.QueueCard("cleave");screen.QueueCard("guard",0);screen.QueueCard("shot",0);
        Check(new BattleForecast(screen.State,screen.Plan.Cards).UnusedCardCost==3,"A second actual queue predicts three unused cost.");
        screen.Advance();await Until(()=>screen.State.Wave==1&&view.Effects.IsTurnStartPlaying);
        Check(screen.State.Energy==9&&turn.text=="2턴","Three unused cost reaches the normal nine-energy limit without adding a notice.");
        await Task.Delay(300);ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/refund-three.png"));await Idle(screen);
        screen.Restart();await Idle(screen);SetEnding(screen);
        screen.QueueCard("cleave");screen.QueueCard("guard",0);screen.QueueCard("thrust",0);screen.Advance();
        await Until(()=>screen.State.Phase==BattlePhase.Reward);screen.Restart();await Idle(screen);
        Check(screen.State.Wave==0&&screen.State.Energy==6,"Restart during the victory transition discards the old pending refund.");
        await Task.Delay(650);
        Check(screen.State.Wave==0&&screen.State.Energy==6,"The cancelled transition cannot pay later in the new expedition.");
        File.WriteAllText(Output+"/playback.json","{\"assertions\":"+checks+",\"nextWaveEnergy\":[8,9],\"refunds\":[2,3],\"normalTurnEnergy\":6}");
        return new{suite="Actual next-encounter refund playback",passed=checks,energies=new[]{8,9},output=Output};
    }
}
