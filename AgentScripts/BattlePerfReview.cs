using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using ProjectLC.Preparation;
using Unity.Profiling;
using UnityEngine;

// Saved with Newtonsoft: JsonUtility drops types from the dynamically compiled script assembly.
// Ephemeral CLI performance review. Never attached to the game or imported into a Player.
// Same seed, same queue, same frame counts before/after so runs are comparable.
public static class BattlePerfReview
{
    const string Root="Docs/WorkLogs/Evidence/2026-12-12_전체성능개선";
    const int Seed=4242,IdleMilliseconds=3000,Calls=300;
    static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(owner);
    static void SetField(object owner,string name,object value)=>owner.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(owner,value);
    static async Task Until(Func<bool> test,int seconds=30,int pollMs=4)
    {var limit=DateTime.UtcNow.AddSeconds(seconds);while(!test()&&DateTime.UtcNow<limit)await Task.Delay(pollMs);if(!test())throw new TimeoutException("Perf review timed out.");}
    static async Task Frames(int count){int target=Time.frameCount+count;await Until(()=>Time.frameCount>=target,120);}

    [Serializable] public sealed class Stat {public string Name;public int Samples;public double Mean,Median,P95,Max,StdDev;}
    [Serializable] public sealed class Scenario {public string Name;public int Frames;public List<Stat> Stats=new List<Stat>();public double RebuildGraphicsPerFrame,RebuildLayoutsPerFrame;public List<Spike> Spikes=new List<Spike>();}
    [Serializable] public sealed class Report {public string Phase,Unity,Time;public string[] Markers;public List<Scenario> Scenarios=new List<Scenario>();public List<Stat> Calls=new List<Stat>();}

    static Stat Summarize(string name,IList<double> values)
    {
        var sorted=values.OrderBy(v=>v).ToArray();if(sorted.Length==0)return new Stat{Name=name};
        double mean=sorted.Average();
        return new Stat{Name=name,Samples=sorted.Length,Mean=Math.Round(mean,4),Median=Math.Round(sorted[sorted.Length/2],4),
            P95=Math.Round(sorted[Math.Min(sorted.Length-1,(int)(sorted.Length*.95))],4),Max=Math.Round(sorted[sorted.Length-1],4),
            StdDev=Math.Round(Math.Sqrt(sorted.Sum(v=>(v-mean)*(v-mean))/sorted.Length),4)};
    }

    // Marker name -> (category, unit divisor). Times in ns -> ms, bytes stay bytes.
    static readonly (string name,ProfilerCategory category,double scale,string unit)[] Markers=
    {
        ("PlayerLoop",ProfilerCategory.Internal,1e6,"ms"),
        ("PostLateUpdate.PlayerUpdateCanvases",ProfilerCategory.Internal,1e6,"ms"),
        ("Canvas.BuildBatch",ProfilerCategory.Gui,1e6,"ms"),
        ("Update.ScriptRunBehaviourUpdate",ProfilerCategory.Scripts,1e6,"ms"),
        ("Update.ScriptRunDelayedDynamicFrameRate",ProfilerCategory.Scripts,1e6,"ms"),
        ("PostLateUpdate.UpdateAudio",ProfilerCategory.Audio,1e6,"ms"),
        ("UniversalRenderPipeline.RenderSingleCameraInternal: Main Camera",ProfilerCategory.Render,1e6,"ms"),
        ("Canvas.RenderOverlays",ProfilerCategory.Render,1e6,"ms"),
        ("Gfx.WaitForPresentOnGfxThread",ProfilerCategory.Render,1e6,"ms"),
        ("FontEngine.TryAddGlyphsToTexture",ProfilerCategory.Scripts,1e6,"ms"),
        ("GC.Collect",ProfilerCategory.Memory,1e6,"ms"),
        ("GC Allocated In Frame",ProfilerCategory.Memory,1,"bytes"),
    };
    [Serializable] public sealed class Spike {public int Frame;public string Breakdown;}

    static List<double>[] Collect(ProfilerRecorder[] recorders,int skip)
    {
        var result=new List<double>[recorders.Length];
        for(int i=0;i<recorders.Length;i++)
        {
            var r=recorders[i];result[i]=new List<double>();
            if(r.Valid){var samples=new List<ProfilerRecorderSample>(r.Count);r.CopyTo(samples);foreach(var s in samples.Skip(skip))result[i].Add(s.Value/Markers[i].scale);}
        }
        return result;
    }
    static void Fill(Scenario scenario,ProfilerRecorder[] recorders,int skip)
    {
        var data=Collect(recorders,skip);
        for(int i=0;i<recorders.Length;i++){scenario.Stats.Add(Summarize(Markers[i].name+" ("+Markers[i].unit+")"+(recorders[i].Valid?"":" [invalid]"),data[i]));recorders[i].Dispose();}
        // Breakdown of the slowest frames: which marker owns each spike.
        int frames=data[0].Count;
        foreach(int f in Enumerable.Range(0,frames).OrderByDescending(f=>data[0][f]).Take(6))
            scenario.Spikes.Add(new Spike{Frame=f,Breakdown=string.Join(" | ",Enumerable.Range(0,data.Length).Where(i=>f<data[i].Count&&data[i][f]>(Markers[i].unit=="ms"?.05:0)).Select(i=>Markers[i].name+"="+Math.Round(data[i][f],2)))});
    }

    static Func<int> Queue(string field)
    {
        var registry=typeof(UnityEngine.UI.CanvasUpdateRegistry).GetProperty("instance",BindingFlags.Static|BindingFlags.Public).GetValue(null);
        var set=registry.GetType().GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(registry);
        var count=set.GetType().GetProperty("Count");return ()=>(int)count.GetValue(set);
    }

    static async Task<Scenario> Record(string name,int milliseconds)
    {
        // Phase 1: count dirty graphics per frame (polling allocates, so it is not profiled).
        var graphics=Queue("m_GraphicRebuildQueue");var layouts=Queue("m_LayoutRebuildQueue");
        long graphicTotal=0,layoutTotal=0;int observed=0;
        int target=Time.frameCount+60,last=-1;
        // Continuations run after Update scripts, so the queues show what Update dirtied this frame.
        while(Time.frameCount<target)
        {
            if(Time.frameCount!=last){last=Time.frameCount;graphicTotal+=graphics();layoutTotal+=layouts();observed++;}
            await Task.Delay(1);
        }
        // Phase 2: quiet window with a single wait so the harness adds no per-frame work.
        var recorders=Markers.Select(m=>ProfilerRecorder.StartNew(m.category,m.name,8000)).ToArray();
        int start=Time.frameCount;await Task.Delay(milliseconds);int recorded=Time.frameCount-start;
        var scenario=new Scenario{Name=name,Frames=recorded,RebuildGraphicsPerFrame=Math.Round((double)graphicTotal/Math.Max(1,observed),3),RebuildLayoutsPerFrame=Math.Round((double)layoutTotal/Math.Max(1,observed),3)};
        Fill(scenario,recorders,1);
        return scenario;
    }

    // Timing per call; allocation from the frame that ran all calls minus the median idle frame.
    static async Task<Stat> Measure(string name,Action action)
    {
        for(int i=0;i<10;i++)action();
        await Frames(2);
        var alloc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",16);
        await Frames(6);
        var values=new List<double>();
        for(int i=0;i<Calls;i++){var watch=Stopwatch.StartNew();action();watch.Stop();values.Add(watch.Elapsed.TotalMilliseconds);}
        await Frames(3);
        var samples=new List<ProfilerRecorderSample>(alloc.Count);alloc.CopyTo(samples);alloc.Dispose();
        var bytes=samples.Select(s=>(double)s.Value).ToArray();double baseline=bytes.OrderBy(v=>v).ElementAt(bytes.Length/2);
        // Graphics one call leaves for the next canvas update (mesh rebuild work not in the CPU timing).
        await Frames(2);var dirty=Queue("m_GraphicRebuildQueue");action();int dirtied=dirty();
        var stat=Summarize(name+" (ms/call)",values);
        stat.Name+=$" | alloc ≈ {Math.Round((bytes.Max()-baseline)/Calls)} bytes/call | dirty graphics/call {dirtied}";
        return stat;
    }

    static async Task<BattleScreen> Prepare()
    {
        var setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();if(setup!=null)setup.StartBattle();
        await Until(()=>UnityEngine.Object.FindAnyObjectByType<BattleScreen>()?.Plan!=null);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();await Until(()=>!screen.IsPresenting);
        foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=false;
        // Deterministic state: identical hands, enemy intents and queue across runs.
        var state=new BattleState(Seed,BattleSetup.Selected);SetField(screen,"state",state);SetField(screen,"plan",new BattlePlan(state));
        screen.Render(syncHealth:true);await Frames(5);
        return screen;
    }

    static void FillQueue(BattleScreen screen,int count)
    {
        for(int hero=0;hero<3&&screen.Plan.Cards.Count<count;hero++)
            foreach(var id in screen.State.Hands[hero].ToArray())
            {if(screen.Plan.Cards.Count>=count)break;if(screen.CanQueue(id))screen.QueueCard(id);}
    }

    // Hand open with full energy and an empty queue, so every hand card shows its chain preview.
    public static async Task<object> HandPreview(string phase)
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
        Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
        var screen=await Prepare();
        screen.SelectHero(0);await Until(()=>screen.HandVisible&&Field<Coroutine>(screen,"handMotion")==null);await Frames(10);
        int frames=0;foreach(var c in Field<BattleScreen.Bindings>(screen,"view").Cards)if(c.Root.activeSelf&&c.Combo!=null&&c.Combo.text.Length>0)frames++;
        var report=new Report{Phase=phase,Unity=Application.unityVersion,Time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")};
        report.Calls.Add(await Measure("Render(full) · hand open · previews shown="+frames,()=>screen.Render()));
        report.Calls.Add(await Measure("Render(false) · hand open · previews shown="+frames,()=>screen.Render(false)));
        Directory.CreateDirectory(Root);
        File.WriteAllText(Path.Combine(Root,$"handpreview-{phase}-{DateTime.Now:HHmmss}.json"),Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
        return report.Calls.Select(c=>c.Name+" mean "+c.Mean+" p95 "+c.P95).ToArray();
    }

    public static async Task<object> Run(string phase)
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
        Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
        var report=new Report{Phase=phase,Unity=Application.unityVersion,Time=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),Markers=Markers.Select(m=>m.name).ToArray()};
        var screen=await Prepare();

        report.Scenarios.Add(await Record("Idle · 손패 숨김 · 큐 비어 있음",IdleMilliseconds));

        screen.SelectHero(0);await Until(()=>screen.HandVisible&&Field<Coroutine>(screen,"handMotion")==null);
        FillQueue(screen,3);await Frames(10);
        report.Scenarios.Add(await Record("Idle · 손패 표시 · 큐 3장(연계 테두리)",IdleMilliseconds));

        // Persistent buff/debuff auras on every living unit.
        foreach(var h in screen.State.Heroes)h.Power=2;foreach(var e in screen.State.Enemies)e.Poison=2;
        screen.Render(syncHealth:true);await Frames(30);
        report.Scenarios.Add(await Record("Idle · 손패+큐3 · 전 유닛 버프/디버프 오라",IdleMilliseconds));

        report.Calls.Add(await Measure("BattleScreen.Render(full)",()=>screen.Render()));
        report.Calls.Add(await Measure("BattleScreen.HoverQueue(toggle)",()=>{screen.HoverQueue(0);screen.HoverQueue(-1);}));
        report.Calls.Add(await Measure("new BattleForecast(queue 3)",()=>new BattleForecast(screen.State,screen.Plan.Cards)));
        await Frames(5);

        // Full turn presentation with the same queue.
        var recorders=Markers.Select(m=>ProfilerRecorder.StartNew(m.category,m.name,4000)).ToArray();
        int startFrame=Time.frameCount;screen.Advance();
        await Until(()=>!screen.IsPresenting,60,100);
        int frames=Time.frameCount-startFrame;
        var turn=new Scenario{Name="Turn · 큐 3장 실행+적 행동+턴 시작 연출",Frames=frames};
        Fill(turn,recorders,0);
        report.Scenarios.Add(turn);

        Directory.CreateDirectory(Root);
        File.WriteAllText(Path.Combine(Root,$"perf-{phase}-{DateTime.Now:HHmmss}.json"),Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
        return report;
    }
}
public static class BattlePerfReviewBaseline
{
    // Same quiet window on the preparation screen (no battle scripts) to isolate Editor/Play Mode overhead.
    public static async System.Threading.Tasks.Task<object> PreparationIdle()
    {
        var alloc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame",8000);
        var loop=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"PlayerLoop",8000);
        await System.Threading.Tasks.Task.Delay(3000);
        var a=new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorderSample>(alloc.Count);alloc.CopyTo(a);
        var l=new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorderSample>(loop.Count);loop.CopyTo(l);alloc.Dispose();loop.Dispose();
        return new{scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,frames=a.Count,allocMean=System.Linq.Enumerable.Average(a,s=>(double)s.Value),loopMeanMs=System.Linq.Enumerable.Average(l,s=>s.Value/1e6)};
    }
}
public static class BattlePerfReviewInput
{
    // Toggle the UI input modules and repeat the quiet window, to attribute per-frame allocation.
    public static async System.Threading.Tasks.Task<object> Compare()
    {
        var modules=UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>();
        var names=string.Join(",",System.Linq.Enumerable.Select(modules,m=>m.GetType().Name+"@"+m.gameObject.name));
        var on=await BattlePerfReviewBaseline.PreparationIdle();
        foreach(var m in modules)m.enabled=false;
        var off=await BattlePerfReviewBaseline.PreparationIdle();
        foreach(var m in modules)m.enabled=true;
        var events=UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>();
        foreach(var e in events)e.enabled=false;
        var noEvents=await BattlePerfReviewBaseline.PreparationIdle();
        foreach(var e in events)e.enabled=true;
        return new{modules=names,on,off,noEvents};
    }
}
// Frame pacing review: the same three seeded turns with the Editor's default (uncapped) pacing or capped to the display.
public static class BattlePerfReviewStutter
{
    const string Root="Docs/WorkLogs/Evidence/2026-12-12_전체성능개선";
    static readonly (string name,Unity.Profiling.ProfilerCategory category,double scale)[] Counters=
    {
        ("CPU Main Thread Frame Time",Unity.Profiling.ProfilerCategory.Render,1e6),
        ("PlayerLoop",Unity.Profiling.ProfilerCategory.Internal,1e6),
        ("GC.Collect",Unity.Profiling.ProfilerCategory.Memory,1e6),
        ("WaitForTargetFPS",new Unity.Profiling.ProfilerCategory("VSync"),1e6),
        ("GC Allocated In Frame",Unity.Profiling.ProfilerCategory.Memory,1),
    };
    [System.Serializable] public sealed class Result
    {
        public string Phase,Pacing,Time;public int TargetFrameRate,Frames,Over16ms,Over2xMedian,GcCollections;
        public double FrameMedianMs,FrameP99Ms,FrameMaxMs,PlayerLoopMaxMs,GcMaxMs,GcTotalMs,AllocPerFrame,AllocPerSecond,Seconds;public string SlowFrames;
    }
    static async System.Threading.Tasks.Task Until(System.Func<bool> test,int seconds=60)
    {var limit=System.DateTime.UtcNow.AddSeconds(seconds);while(!test()&&System.DateTime.UtcNow<limit)await System.Threading.Tasks.Task.Delay(100);if(!test())throw new System.TimeoutException("Stutter review timed out.");}
    public static async System.Threading.Tasks.Task<object> Run(string phase,bool capped,bool uncapped=false)
    {
        if(!UnityEngine.Application.isPlaying)throw new System.InvalidOperationException("Enter Play Mode first.");
        var setup=UnityEngine.Object.FindAnyObjectByType<ProjectLC.Preparation.PartySetupScreen>();if(setup!=null)setup.StartBattle();
        await Until(()=>UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>()?.Plan!=null);
        var screen=UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>();await Until(()=>!screen.IsPresenting);
        foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=false;
        var state=new ProjectLC.Battle.BattleState(4242,ProjectLC.Battle.BattleSetup.Selected);
        typeof(ProjectLC.Battle.BattleScreen).GetField("state",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(screen,state);
        typeof(ProjectLC.Battle.BattleScreen).GetField("plan",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(screen,new ProjectLC.Battle.BattlePlan(state));
        screen.Render(syncHealth:true);
        int before=UnityEngine.Application.targetFrameRate;
        if(capped)UnityEngine.Application.targetFrameRate=(int)System.Math.Round(UnityEngine.Screen.currentResolution.refreshRateRatio.value);
        if(uncapped)UnityEngine.Application.targetFrameRate=-1; // reproduces the pre-change Editor pacing
        await System.Threading.Tasks.Task.Delay(1500);
        var recorders=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(Counters,c=>Unity.Profiling.ProfilerRecorder.StartNew(c.category,c.name,20000)));
        double began=UnityEngine.Time.realtimeSinceStartupAsDouble;
        for(int turn=0;turn<3;turn++)
        {
            screen.SelectHero(0);await System.Threading.Tasks.Task.Delay(600);
            for(int hero=0;hero<3&&screen.Plan.Cards.Count<3;hero++)
                foreach(var id in screen.State.Hands[hero].ToArray()){if(screen.Plan.Cards.Count>=3)break;if(screen.CanQueue(id))screen.QueueCard(id);}
            await System.Threading.Tasks.Task.Delay(400);
            screen.Advance();await Until(()=>!screen.IsPresenting);
        }
        double seconds=UnityEngine.Time.realtimeSinceStartupAsDouble-began;
        var data=new System.Collections.Generic.List<double>[recorders.Length];
        for(int i=0;i<recorders.Length;i++)
        {
            data[i]=new System.Collections.Generic.List<double>();var r=recorders[i];
            if(r.Valid){var s=new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorderSample>(r.Count);r.CopyTo(s);foreach(var x in s)data[i].Add(x.Value/Counters[i].scale);}
            r.Dispose();
        }
        UnityEngine.Application.targetFrameRate=before;
        var frame=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(data[0],v=>v));double median=frame[frame.Length/2];
        var result=new Result{Phase=phase,Pacing=capped?"capped":uncapped?"uncapped(pre-change)":"project-default",Time=System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            TargetFrameRate=capped?(int)System.Math.Round(UnityEngine.Screen.currentResolution.refreshRateRatio.value):before,Frames=frame.Length,
            FrameMedianMs=System.Math.Round(median,3),FrameP99Ms=System.Math.Round(frame[(int)(frame.Length*.99)],3),FrameMaxMs=System.Math.Round(frame[frame.Length-1],3),
            Over16ms=System.Linq.Enumerable.Count(frame,v=>v>16.7),Over2xMedian=System.Linq.Enumerable.Count(frame,v=>v>2*median),
            PlayerLoopMaxMs=System.Math.Round(System.Linq.Enumerable.Max(data[1]),3),
            GcCollections=System.Linq.Enumerable.Count(data[2],v=>v>0),GcMaxMs=System.Math.Round(System.Linq.Enumerable.DefaultIfEmpty(data[2]).Max(),3),GcTotalMs=System.Math.Round(System.Linq.Enumerable.Sum(data[2]),3),
            AllocPerFrame=System.Math.Round(System.Linq.Enumerable.Average(data[4])),Seconds=System.Math.Round(seconds,2)};
        result.AllocPerSecond=System.Math.Round(System.Linq.Enumerable.Sum(data[4])/seconds);
        // Breakdown of the three slowest frames (counters are sampled per frame, so indices line up).
        result.SlowFrames=string.Join(" || ",System.Linq.Enumerable.Select(System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(System.Linq.Enumerable.Range(0,data[0].Count),f=>data[0][f]),3),f=>$"#{f} frame={System.Math.Round(data[0][f],2)} loop={(f<data[1].Count?System.Math.Round(data[1][f],2):-1)} gc={(f<data[2].Count?System.Math.Round(data[2][f],2):-1)} wait={(f<data[3].Count?System.Math.Round(data[3][f],2):-1)} alloc={(f<data[4].Count?data[4][f]:-1)}"));
        System.IO.Directory.CreateDirectory(Root);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Root,$"stutter-{phase}-{result.Pacing}-{System.DateTime.Now:HHmmss}.json"),UnityEngine.JsonUtility.ToJson(result,true));
        return result;
    }
}
// First vs repeated hand opening: per-frame allocation and loop time around SelectHero and queueing.
public static class BattlePerfReviewHandOpen
{
    static async System.Threading.Tasks.Task<string> Window(string label,System.Action action,int ms)
    {
        var alloc=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame",2000);
        var loop=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"PlayerLoop",2000);
        var canv=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal,"PostLateUpdate.PlayerUpdateCanvases",2000);
        await System.Threading.Tasks.Task.Delay(100);action();await System.Threading.Tasks.Task.Delay(ms);
        System.Collections.Generic.List<double> Read(Unity.Profiling.ProfilerRecorder r){var s=new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorderSample>(r.Count);r.CopyTo(s);r.Dispose();return System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(s,x=>(double)x.Value));}
        var a=Read(alloc);var l=Read(loop);var c=Read(canv);int f=a.IndexOf(System.Linq.Enumerable.Max(a));
        return $"{label}: maxAlloc={a[f]} at#{f} loop={System.Math.Round(l[f]/1e6,2)}ms canvases={System.Math.Round(c[f]/1e6,2)}ms | sumAlloc={System.Linq.Enumerable.Sum(a)} maxLoop={System.Math.Round(System.Linq.Enumerable.Max(l)/1e6,2)}ms";
    }
    public static async System.Threading.Tasks.Task<object> Run()
    {
        var setup=UnityEngine.Object.FindAnyObjectByType<ProjectLC.Preparation.PartySetupScreen>();if(setup!=null)setup.StartBattle();
        var limit=System.DateTime.UtcNow.AddSeconds(30);
        while((UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>()?.Plan==null||UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>().IsPresenting)&&System.DateTime.UtcNow<limit)await System.Threading.Tasks.Task.Delay(50);
        var screen=UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>();
        foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=false;
        await System.Threading.Tasks.Task.Delay(500);
        var lines=new System.Collections.Generic.List<string>();
        lines.Add(await Window("first SelectHero(0)",()=>screen.SelectHero(0),700));
        lines.Add(await Window("first queue card",()=>{foreach(var id in screen.State.Hands[0].ToArray())if(screen.CanQueue(id)){screen.QueueCard(id);break;}},400));
        lines.Add(await Window("HideHand",()=>screen.HideHand(),700));
        lines.Add(await Window("second SelectHero(1)",()=>screen.SelectHero(1),700));
        lines.Add(await Window("second queue card",()=>{foreach(var id in screen.State.Hands[1].ToArray())if(screen.CanQueue(id)){screen.QueueCard(id);break;}},400));
        return lines;
    }
}
// Allocation per step: synchronous parts from heap growth, the rest of the frame from the frame counter.
public static class BattlePerfReviewAllocSplit
{
    static long Used()=>System.GC.GetTotalMemory(false);
    public static async System.Threading.Tasks.Task<object> Run()
    {
        var setup=UnityEngine.Object.FindAnyObjectByType<ProjectLC.Preparation.PartySetupScreen>();if(setup!=null)setup.StartBattle();
        var limit=System.DateTime.UtcNow.AddSeconds(30);
        while((UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>()?.Plan==null||UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>().IsPresenting)&&System.DateTime.UtcNow<limit)await System.Threading.Tasks.Task.Delay(50);
        var screen=UnityEngine.Object.FindAnyObjectByType<ProjectLC.Battle.BattleScreen>();
        foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=false;
        var combos=typeof(ProjectLC.Battle.BattleScreen).GetMethod("RenderHandCombos",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        await System.Threading.Tasks.Task.Delay(500);
        var lines=new System.Collections.Generic.List<string>();
        for(int round=0;round<2;round++)
        for(int hero=0;hero<3;hero++)
        {
            var rec=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame",64);
            int f0=UnityEngine.Time.frameCount;while(UnityEngine.Time.frameCount==f0)await System.Threading.Tasks.Task.Yield();
            int actionFrame=UnityEngine.Time.frameCount;
            long a=Used();screen.SelectHero(hero);long b=Used();
            combos.Invoke(screen,null);long c=Used();
            var forecast=new ProjectLC.Battle.BattleForecast(screen.State,screen.Plan.Cards);long d=Used();
            while(UnityEngine.Time.frameCount<actionFrame+3)await System.Threading.Tasks.Task.Yield();
            var samples=new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorderSample>(rec.Count);rec.CopyTo(samples);rec.Dispose();
            var vals=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(samples,x=>x.Value));long frameMax=System.Linq.Enumerable.Max(vals);
            lines.Add($"round{round} SelectHero({hero}): sync={b-a}B (handCombos re-run={c-b}B, one queue forecast={d-c}B) | action frame total={frameMax}B -> canvas/text/other≈{frameMax-(d-a)-8800}B | frames={string.Join(",",vals)}");
            screen.HideHand();await System.Threading.Tasks.Task.Delay(600);
        }
        return lines;
    }
}
