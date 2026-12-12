using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using ProjectLC.Battle;
using ProjectLC.Preparation;
using UnityEngine;

// TEMPORARY build probe (deleted after verification). Runs only with "-flowprobe <dir>".
public sealed class FlowProbe : MonoBehaviour
{
    string dir;readonly StringBuilder log=new StringBuilder();int errors,exceptions;float last;
    readonly StringBuilder frames=new StringBuilder("frame,phase,ms\n");string phase="prep";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-flowprobe");if(i<0||i+1>=args.Length)return;
        var go=new GameObject("FlowProbe");DontDestroyOnLoad(go);var p=go.AddComponent<FlowProbe>();p.dir=args[i+1];Directory.CreateDirectory(p.dir);
        Application.logMessageReceived+=p.OnLog;
    }
    void OnLog(string message,string stack,LogType type){if(type==LogType.Exception){exceptions++;log.Append("EXC ").Append(message).Append('\n');}else if(type==LogType.Error||type==LogType.Assert){errors++;log.Append("ERR ").Append(message).Append('\n');}}
    void Awake(){last=Time.realtimeSinceStartup;}
    void LateUpdate(){float now=Time.realtimeSinceStartup;frames.Append(Time.frameCount).Append(',').Append(phase).Append(',').Append(((now-last)*1000).ToString("F3")).Append('\n');last=now;}
    IEnumerator Frames(int n){for(int i=0;i<n;i++)yield return null;}
    IEnumerator Until(Func<bool> test,float seconds=60){float limit=Time.realtimeSinceStartup+seconds;while(!test()&&Time.realtimeSinceStartup<limit)yield return null;}
    void Flush(){File.WriteAllText(Path.Combine(dir,"flow.txt"),log.ToString());}
    IEnumerator Shot(string name){ScreenCapture.CaptureScreenshot(Path.Combine(dir,name+".png"));yield return Frames(3);log.Append("shot ").Append(name).Append(" t=").Append(Time.realtimeSinceStartup.ToString("F1")).Append('\n');Flush();}
    static string Lut()
    {
        var getters=ProjectLC.Light2DWarmup.Getters;bool found=true;foreach(var g in getters)found&=ProjectLC.Light2DWarmup.Getter(g)!=null;
        var t=typeof(UnityEngine.Rendering.Universal.Renderer2DData).Assembly.GetType(ProjectLC.Light2DWarmup.TypeName);
        var h=t?.GetField("s_FalloffRTHandle",BindingFlags.NonPublic|BindingFlags.Static)?.GetValue(null) as UnityEngine.Rendering.RTHandle;
        return $"gettersFound={found} type={(t!=null)} falloffCreated={(h?.externalTexture!=null)}";
    }
    IEnumerator Enter(string tag)
    {
        phase="enter-"+tag;var setup=FindAnyObjectByType<PartySetupScreen>();setup.StartBattle();
        yield return Until(()=>FindAnyObjectByType<BattleScreen>()?.Plan!=null);var screen=FindAnyObjectByType<BattleScreen>();
        yield return Until(()=>!screen.IsPresenting);phase="battle-"+tag;
    }
    IEnumerator Start()
    {
        log.Append("unity=").Append(Application.unityVersion).Append(" backend=").Append(Application.platform).Append(" il2cpp=")
#if ENABLE_IL2CPP
            .Append(true)
#else
            .Append(false)
#endif
            .Append('\n');
        yield return Frames(10);log.Append("prep LUT: ").Append(Lut()).Append('\n');
        yield return Frames(50);yield return Shot("01-prep");
        yield return Enter("1");var screen=FindAnyObjectByType<BattleScreen>();yield return Shot("02-battle");
        int turns=0;bool rewardShot=false;string end="timeout";float limit=Time.realtimeSinceStartup+150;
        while(Time.realtimeSinceStartup<limit&&turns<80)
        {
            var p=screen.State.Phase;
            if(p==BattlePhase.Victory||p==BattlePhase.Defeat){end=p.ToString();break;}
            if(p==BattlePhase.Reward){if(!rewardShot){yield return Shot("03-reward");rewardShot=true;}log.Append("reward at turn ").Append(turns).Append(" round->next\n");screen.Advance();yield return Frames(2);yield return Until(()=>!screen.IsPresenting);continue;}
            if(p==BattlePhase.Player)
            {
                for(int hero=0;hero<3;hero++)foreach(var id in screen.State.Hands[hero].ToArray())if(screen.CanQueue(id))screen.QueueCard(id);
                if(turns==0){screen.SelectHero(0);yield return Frames(30);yield return Shot("02b-hand");screen.HideHand();yield return Frames(30);}
                screen.Advance();turns++;float t0=Time.realtimeSinceStartup;yield return Frames(2);yield return Until(()=>!screen.IsPresenting);log.Append("turn ").Append(turns).Append(" phase=").Append(screen.State.Phase).Append(" took=").Append((Time.realtimeSinceStartup-t0).ToString("F1")).Append(" presenting=").Append(screen.IsPresenting).AppendLine();Flush();
            }
            else yield return null;
        }
        log.Append("end=").Append(end).Append(" turns=").Append(turns).Append(" round=").Append(screen.State.GetType().GetProperty("Round")?.GetValue(screen.State)).Append('\n');
        yield return Frames(30);yield return Shot("04-end");
        phase="to-prep";screen.OpenPreparation();yield return Until(()=>FindAnyObjectByType<PartySetupScreen>()!=null&&FindAnyObjectByType<BattleScreen>()==null);
        yield return Frames(30);yield return Shot("05-prep-again");
        yield return Enter("2");yield return Frames(30);yield return Shot("06-battle-again");
        log.Append("final LUT: ").Append(Lut()).Append('\n').Append("errors=").Append(errors).Append(" exceptions=").Append(exceptions).Append('\n');
        File.WriteAllText(Path.Combine(dir,"flow.txt"),log.ToString());File.WriteAllText(Path.Combine(dir,"frames.csv"),frames.ToString());
        Application.Quit();
    }
}
