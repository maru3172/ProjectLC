using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ProjectLC.Battle;
using ProjectLC.Preparation;
using UnityEngine;
using UnityEngine.Profiling;

// TEMPORARY build probe (deleted after measurement). Runs only with "-fontprobe <file>".
public sealed class FontFirstShowProbe : MonoBehaviour
{
    const int Seed=4242;
    string output,phase="prep";
    readonly StringBuilder rows=new StringBuilder("frame,phase,ms\n");
    float last;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-fontprobe");if(i<0||i+1>=args.Length)return;
        var go=new GameObject("FontFirstShowProbe");DontDestroyOnLoad(go);var probe=go.AddComponent<FontFirstShowProbe>();probe.output=args[i+1];int j=Array.IndexOf(args,"-profwindow");if(j>=0&&j+1<args.Length)probe.prof=args[j+1];probe.protectLut=Array.IndexOf(args,"-protectlut")>=0;if(Array.IndexOf(args,"-prewarmlut")>=0){var t=typeof(UnityEngine.Rendering.Universal.Renderer2DData).Assembly.GetType("UnityEngine.Rendering.Universal.Light2DLookupTexture");var sw=System.Diagnostics.Stopwatch.StartNew();t.GetMethod("GetLightLookupTexture_Rendergraph",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);double a=sw.Elapsed.TotalMilliseconds;t.GetMethod("GetFallOffLookupTexture_Rendergraph",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);probe.lutNote=$"prewarm light={a:F1}ms falloff={sw.Elapsed.TotalMilliseconds-a:F1}ms; ";}
    }
    void Awake(){last=Time.realtimeSinceStartup;}
    void LateUpdate()
    {
        float now=Time.realtimeSinceStartup;double ms=(now-last)*1000;last=now;
        rows.Append(Time.frameCount).Append(',').Append(phase).Append(',').Append(ms.ToString("F3")).Append('\n');
    }
    string prof;
    bool protectLut;string lutNote="";
    static Texture LutTexture(string field){var t=typeof(UnityEngine.Rendering.Universal.Renderer2DData).Assembly.GetType("UnityEngine.Rendering.Universal.Light2DLookupTexture");var h=t?.GetField(field,BindingFlags.NonPublic|BindingFlags.Static)?.GetValue(null) as UnityEngine.Rendering.RTHandle;return h?.externalTexture;}
    string LutState()=>$"light={(LutTexture("s_LightLookupRTHandle")!=null)} falloff={(LutTexture("s_FalloffRTHandle")!=null)}";
    void BeginProf(string tag){if(prof==null)return;Profiler.logFile=prof+"-"+tag+".raw";Profiler.enableBinaryLog=true;Profiler.maxUsedMemory=512*1024*1024;Profiler.enabled=true;}
    void EndProf(){if(prof==null)return;Profiler.enabled=false;Profiler.enableBinaryLog=false;Profiler.logFile="";}
    IEnumerator Frames(int n){for(int i=0;i<n;i++)yield return null;}
    IEnumerator Until(Func<bool> test,float seconds=30){float limit=Time.realtimeSinceStartup+seconds;while(!test()&&Time.realtimeSinceStartup<limit)yield return null;}
    static void SetField(object owner,string name,object value)=>owner.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(owner,value);
    IEnumerator Start()
    {
        yield return Frames(170);lutNote+="prep:"+LutState();if(protectLut){var a=LutTexture("s_LightLookupRTHandle");var b=LutTexture("s_FalloffRTHandle");if(a!=null)a.hideFlags|=HideFlags.DontUnloadUnusedAsset;if(b!=null)b.hideFlags|=HideFlags.DontUnloadUnusedAsset;lutNote+=" protected";}BeginProf("enter");yield return Frames(10);
        phase="battle-enter";
        var setup=FindAnyObjectByType<PartySetupScreen>();if(setup!=null)setup.StartBattle();
        yield return Until(()=>FindAnyObjectByType<BattleScreen>()?.Plan!=null);lutNote+=" | afterLoad:"+LutState();
        var screen=FindAnyObjectByType<BattleScreen>();
        if(screen!=null)
        {
            yield return Until(()=>!screen.IsPresenting);
            var state=new BattleState(Seed,BattleSetup.Selected);SetField(screen,"state",state);SetField(screen,"plan",new BattlePlan(state));
            screen.Render(syncHealth:true);yield return Frames(30);EndProf();yield return Frames(60);
            BeginProf("hand");yield return Frames(5);phase="hand";screen.SelectHero(0);yield return Frames(30);EndProf();yield return Frames(60);
            screen.HideHand();yield return Frames(60);
            var sw=System.Diagnostics.Stopwatch.StartNew();screen.enabled=false;double off=sw.Elapsed.TotalMilliseconds;screen.enabled=true;
            lutNote+=$" | reenable: OnDisable={off:F2}ms OnEnable={sw.Elapsed.TotalMilliseconds-off:F2}ms";
            sw.Restart();screen.Render();lutNote+=$" Render2nd={sw.Elapsed.TotalMilliseconds:F2}ms";
        }
        File.WriteAllText(output,rows.ToString());File.WriteAllText(output+".lut.txt",lutNote);
        Application.Quit();
    }
}
