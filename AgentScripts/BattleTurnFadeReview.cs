using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using UnityEngine;

public static class BattleTurnFadeReview
{
    const string Output="Docs/WorkLogs/Evidence/2026-12-01_턴안내보간/run-02";
    static int checks;
    [Serializable] public sealed class Sample{public float Time,Alpha,Scale;}
    [Serializable] public sealed class Run{public string Trigger;public int Turn;public float Duration,MaxFrameGap;public Sample[] Samples;}
    [Serializable] public sealed class Report{public int Assertions;public Run[] Runs;}
    static void Check(bool value,string reason){if(!value)throw new InvalidOperationException(reason);checks++;}
    static async Task Until(Func<bool> condition)
    {
        var limit=DateTime.UtcNow.AddSeconds(25);
        while(!condition()&&DateTime.UtcNow<limit)await Task.Delay(8);
        if(!condition())throw new TimeoutException("Turn fade review timed out.");
    }
    static async Task<Run> Observe(BattleScreen screen,bool nextTurn)
    {
        await Until(()=>!screen.IsPresenting);
        var effects=UnityEngine.Object.FindAnyObjectByType<BattleEffects>();
        var banner=(CanvasGroup)typeof(BattleEffects).GetField("turnBanner",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(effects);
        var samples=new List<Sample>();double began=-1,finished=-1;int frame=-1;bool[] shots=new bool[3];
        string trigger=nextTurn?"next-turn":"restart";
        Canvas.WillRenderCanvases sample=()=>
        {
            if(frame==Time.frameCount)return;frame=Time.frameCount;
            if(effects.IsTurnStartPlaying)
            {
                if(began<0)began=Time.realtimeSinceStartupAsDouble;
                float t=(float)(Time.realtimeSinceStartupAsDouble-began);
                samples.Add(new Sample{Time=t,Alpha=banner.alpha,Scale=banner.transform.localScale.x});
                float[] at={.18f,.65f,1.23f};
                for(int i=0;i<at.Length;i++)if(!shots[i]&&t>=at[i])
                {shots[i]=true;ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/"+trigger+"-"+i+".png"));}
            }
            else if(began>=0&&finished<0)finished=Time.realtimeSinceStartupAsDouble;
        };
        Canvas.willRenderCanvases+=sample;
        try
        {
            if(nextTurn){foreach(var e in screen.State.Enemies)e.Attack=0;screen.Advance();}
            else screen.Restart();
            await Until(()=>began>=0);await Until(()=>!screen.IsPresenting);await Task.Delay(60);
        }
        finally{Canvas.willRenderCanvases-=sample;}
        var run=new Run{Trigger=trigger,Turn=screen.State.Turn,Duration=(float)(finished-began),Samples=samples.ToArray()};
        run.MaxFrameGap=samples.Zip(samples.Skip(1),(a,b)=>b.Time-a.Time).DefaultIfEmpty(0).Max();
        File.WriteAllText(Output+"/"+trigger+"-samples.json",JsonUtility.ToJson(run,true));
        File.WriteAllLines(Output+"/"+trigger+"-frames.csv",new[]{"time_seconds,alpha,scale"}.Concat(samples.Select(s=>s.Time.ToString("R",CultureInfo.InvariantCulture)+","+s.Alpha.ToString("R",CultureInfo.InvariantCulture)+","+s.Scale.ToString("R",CultureInfo.InvariantCulture))));
        Check(samples.Count>20&&shots.All(x=>x),trigger+": enough rendered frames and all three screenshots.");
        Check(samples.All(s=>s.Alpha>=0&&s.Alpha<=1),trigger+": alpha remains bounded.");
        Check(samples.Where(s=>s.Time<.16f).Any(s=>s.Alpha>.01f&&s.Alpha<.4f),trigger+": gradual early appearance.");
        Check(samples.Where(s=>s.Time>.54f&&s.Time<.85f).All(s=>s.Alpha>.99f),trigger+": readable full-opacity plateau.");
        Check(samples.Where(s=>s.Time>1.12f&&s.Time<1.35f).Any(s=>s.Alpha>.05f&&s.Alpha<.75f),trigger+": gradual disappearance.");
        Check(samples.Where(s=>s.Time>1.65f).All(s=>s.Alpha<.001f),trigger+": fully transparent before the card-deal loop finishes.");
        var fadeIn=samples.Where(s=>s.Time<.48f).ToArray();var fadeOut=samples.Where(s=>s.Time>.95f&&s.Time<1.55f).ToArray();
        Check(fadeIn.Zip(fadeIn.Skip(1),(a,b)=>b.Alpha+.001f>=a.Alpha).All(x=>x)&&fadeOut.Zip(fadeOut.Skip(1),(a,b)=>b.Alpha<=a.Alpha+.001f).All(x=>x),trigger+": no reverse movement in either fade.");
        Check(samples[0].Scale>=.969f&&samples[0].Scale<.99f&&samples.Any(s=>s.Scale>.999f),trigger+": subtle scale settles naturally.");
        var rect=(RectTransform)banner.transform;
        Check(Vector2.Distance(rect.TransformPoint(rect.rect.center),new Vector2(Screen.width*.5f,Screen.height*.5f))<2,trigger+": scaling remains centered.");
        Check(!effects.IsTurnStartPlaying&&!banner.gameObject.activeSelf&&banner.alpha==0&&banner.transform.localScale==Vector3.one,trigger+": final visibility and scale reset.");
        Check(run.Duration>=2.1f&&run.Duration<2.6f,trigger+": card deal keeps its existing duration.");
        return run;
    }
    public static async Task<object> Playback()
    {
        checks=0;Directory.CreateDirectory(Output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");
        var first=await Observe(screen,false);var second=await Observe(screen,true);
        Check(first.Turn==1&&second.Turn==2,"Both restart and normal next-turn number advance correctly.");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        File.WriteAllText(Output+"/report.json","{\"assertions\":"+checks+",\"runs\":["+JsonUtility.ToJson(first)+","+JsonUtility.ToJson(second)+"]}");
        return new{suite="Gradual turn introduction and disappearance",passed=checks,durations=new[]{first.Duration,second.Duration},frames=new[]{first.Samples.Length,second.Samples.Length},maxFrameGap=new[]{first.MaxFrameGap,second.MaxFrameGap},output=Output};
    }
}
