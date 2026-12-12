using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ProjectLC.Battle;
using ProjectLC.Preparation;
using UnityEngine;

// TEMPORARY build probe (deleted after measurement). Runs only with "-handprobe <file>".
public sealed class HandOpenProbe : MonoBehaviour
{
    const int Seed=4242;
    string output,phase="prep";bool warm,warm2;
    readonly StringBuilder rows=new StringBuilder("frame,phase,ms\n");
    float last;string note="";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-handprobe");if(i<0||i+1>=args.Length)return;
        var go=new GameObject("HandOpenProbe");DontDestroyOnLoad(go);var p=go.AddComponent<HandOpenProbe>();p.output=args[i+1];p.warm=Array.IndexOf(args,"-warmhand")>=0;p.warm2=Array.IndexOf(args,"-warmhand2")>=0;
    }
    void Awake(){last=Time.realtimeSinceStartup;}
    void LateUpdate()
    {
        float now=Time.realtimeSinceStartup;double ms=(now-last)*1000;last=now;
        rows.Append(Time.frameCount).Append(',').Append(phase).Append(',').Append(ms.ToString("F3")).Append('\n');
    }
    IEnumerator Frames(int n){for(int i=0;i<n;i++)yield return null;}
    IEnumerator Until(Func<bool> test,float seconds=30){float limit=Time.realtimeSinceStartup+seconds;while(!test()&&Time.realtimeSinceStartup<limit)yield return null;}
    static object Field(object o,string n)=>o.GetType().GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
    static void SetField(object o,string n,object v)=>o.GetType().GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(o,v);
    IEnumerator Start()
    {
        yield return Frames(180);
        phase="battle-enter";
        var setup=FindAnyObjectByType<PartySetupScreen>();if(setup!=null)setup.StartBattle();
        yield return Until(()=>FindAnyObjectByType<BattleScreen>()?.Plan!=null);
        var screen=FindAnyObjectByType<BattleScreen>();
        yield return Until(()=>!screen.IsPresenting);
        var state=new BattleState(Seed,BattleSetup.Selected);SetField(screen,"state",state);SetField(screen,"plan",new BattlePlan(state));
        screen.Render(syncHealth:true);yield return Frames(30);
        if(warm)
        {
            var view=Field(screen,"view");var canvas=(Canvas)view.GetType().GetField("HandCanvas").GetValue(view);
            var sw=System.Diagnostics.Stopwatch.StartNew();canvas.enabled=true;Canvas.ForceUpdateCanvases();canvas.enabled=false;
            note+=$"warm={sw.Elapsed.TotalMilliseconds:F2}ms; ";phase="warm";
        }
        if(warm2)
        {
            var view=Field(screen,"view");var canvas=(Canvas)view.GetType().GetField("HandCanvas").GetValue(view);var group=(CanvasGroup)view.GetType().GetField("HandGroup").GetValue(view);
            note+="alpha="+group.alpha+" ";phase="warm";canvas.enabled=true;yield return Frames(2);canvas.enabled=false;
        }
        yield return Frames(60);
        for(int k=1;k<=3;k++)
        {
            phase="open"+k;screen.SelectHero(0);yield return Frames(60);
            phase="hide"+k;screen.HideHand();yield return Frames(60);
        }
        File.WriteAllText(output,rows.ToString());File.WriteAllText(output+".note.txt",note);
        Application.Quit();
    }
}
