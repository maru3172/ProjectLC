using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using ProjectLC.Preparation;
using UnityEngine;

// Ephemeral CLI review, never attached to the game or imported into a Player.
public static class BattleFeelReview
{
    const string Root="Docs/WorkLogs/Evidence/2026-12-05_전투손맛";
    static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(owner);
    static int checks;
    static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);checks++;}
    static async Task Until(Func<bool> test)
    {var limit=DateTime.UtcNow.AddSeconds(20);while(!test()&&DateTime.UtcNow<limit)await Task.Delay(8);if(!test())throw new TimeoutException("Feel review timed out.");}
    static IEnumerator Complete(IEnumerator sequence,Action done){yield return sequence;done();}
    [Serializable] public sealed class Trial
    {
        public string Effect;
        public int Rank,Repeat,Frames,ImpactFrames,Waves,Sparks,DefeatFrames;
        public float DurationMs,RecoilX,RecoilY,VictimDegrees,ActorDegrees,ActorSquash,VictimSquash,WindupBack,WeaponPose,BodyBend,ContactHoldMs,DefeatStartAfterImpactMs,DefeatFinishAfterImpactMs;
        public bool EarlyHealth,HealthAtImpact,Restored,AudioPlayed,ShieldAtImpact,ShieldTrail,DefeatComplete;
    }
    [Serializable] public sealed class Report {public string Phase;public int Checks,GraphicsBefore,GraphicsAfter,ClipsBefore,ClipsAfter,AllGraphicsBefore,AllGraphicsAfter,SourcesBefore,SourcesAfter;public Trial[] Trials;}
    static float Degrees(Transform t,Quaternion baseline)=>Quaternion.Angle(t.localRotation,baseline);
    static async Task<BattleScreen> Prepare()
    {
        var setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();if(setup!=null)setup.StartBattle();
        await Until(()=>UnityEngine.Object.FindAnyObjectByType<BattleScreen>()?.Plan!=null);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();await Until(()=>!screen.IsPresenting);
        foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=false;
        return screen;
    }
    static async Task<Trial> Play(BattleScreen screen,BattleEffect effect,int rank,int repeat,string output,bool capture,bool enemy=false,bool blocked=false,bool lethal=false,bool tick=false)
    {
        var view=Field<BattleScreen.Bindings>(screen,"view");var fx=view.Effects;
        int hero=effect==BattleEffect.Arrow?1:effect==BattleEffect.Magic||effect==BattleEffect.Buff?2:0;
        bool support=effect==BattleEffect.Shield||effect==BattleEffect.Buff;
        var target=support||enemy?view.Heroes[0]:view.Enemies[0];var victim=target.Illustration.rectTransform;
        var actor=enemy?view.Enemies[0]:view.Heroes[hero];var source=actor.Illustration.rectTransform;
        target.Illustration.SetDefeat(0);actor.Illustration.SetDefeat(0);actor.Group.alpha=1;
        Vector3 home=victim.localPosition,actorHome=source.localPosition,actorScale=source.localScale,victimScale=victim.localScale;
        Quaternion actorRotation=source.localRotation,victimRotation=victim.localRotation;
        Color actorColor=actor.Illustration.color,victimColor=target.Illustration.color;
        screen.State.Enemies[0].MaxHealth=screen.State.Enemies[0].Health=1000;
        target.SetHealth(1);target.ClearShield();target.Group.alpha=1;
        int maximum=support||enemy?screen.State.Heroes[0].MaxHealth:1000;
        int damage=support||blocked?0:lethal?maximum:8+(rank-1)*2;
        if(blocked)target.SetShield(12,maximum);
        var action=new BattleAction{ActorIndex=tick?-1:enemy?0:hero,TargetIndex=0,EnemyActor=enemy,EnemyTarget=!support&&!enemy,Effect=effect,Damage=damage,HealthAfter=maximum-damage,ChainLength=tick||enemy?0:rank,ChainBonusPercent=(rank-1)*25,Absorbed=blocked?6:0,Shield=support?12:0,BlockAfter=support?12:blocked?6:0,ChainStarter=support};
        bool complete=false;var hit=Field<BattleIllustration>(fx,"impact");fx.BeginChain();
        double begin=Time.realtimeSinceStartupAsDouble,impactAt=-1;int previous=-1;bool captured=false,windupCaptured=false,holdEnded=false,defeatCaptured=false;Vector3 contact=Vector3.zero;
        var trial=new Trial{Effect=(enemy?"Enemy":"")+(blocked?"Blocked":lethal?"Lethal":tick?"Tick":"")+effect,Rank=rank,Repeat=repeat};
        var routine=fx.StartCoroutine(Complete(fx.Play(new[]{action},view.Heroes,view.Enemies,screen.State,view.Hint),()=>complete=true));
        try
        {
            while(!complete)
            {
                if(Time.realtimeSinceStartupAsDouble-begin>8)throw new TimeoutException("Playback did not finish.");
                if(previous!=Time.frameCount)
                {
                    previous=Time.frameCount;trial.Frames++;bool impact=hit.gameObject.activeSelf;
                    if(impact)
                    {
                        if(impactAt<0){impactAt=Time.realtimeSinceStartupAsDouble;contact=victim.localPosition;}
                        if(!holdEnded&&Vector3.Distance(contact,victim.localPosition)<.001f)trial.ContactHoldMs=(float)((Time.realtimeSinceStartupAsDouble-impactAt)*1000);else holdEnded=true;
                        trial.ImpactFrames++;trial.RecoilX=Mathf.Max(trial.RecoilX,Mathf.Abs(victim.localPosition.x-home.x));trial.RecoilY=Mathf.Max(trial.RecoilY,Mathf.Abs(victim.localPosition.y-home.y));
                        trial.Waves=Mathf.Max(trial.Waves,Field<BattleIllustration[]>(fx,"comboWaves").Count(g=>g.gameObject.activeSelf));
                        trial.Sparks=Mathf.Max(trial.Sparks,Field<BattleIllustration[]>(fx,"comboSparks").Count(g=>g.gameObject.activeSelf));
                        trial.HealthAtImpact|=Mathf.Abs(target.HealthFill.anchorMax.x-(float)action.HealthAfter/maximum)<.0001f;
                        var shield=target.HealthFill.parent.Find("ShieldGauge");
                        if(shield!=null)
                        {
                            var fill=shield.Find("ShieldFill") as RectTransform;var trail=shield.Find("HealthDamageTrail");
                            trial.ShieldAtImpact|=fill!=null&&Mathf.Abs(fill.anchorMax.x-6f/maximum)<.0001f;
                            trial.ShieldTrail|=trail!=null&&trail.GetComponent<UnityEngine.UI.Image>().enabled;
                        }
                        if(capture&&!captured&&Time.realtimeSinceStartupAsDouble-impactAt>.07)
                        {ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/"+trial.Effect+"-rank"+rank+".png"));captured=true;}
                    }
                    else if(impactAt<0)
                    {
                        trial.EarlyHealth|=target.HealthFill.anchorMax.x<.9999f;
                        trial.WindupBack=Mathf.Max(trial.WindupBack,actorHome.x-source.localPosition.x);
                        if(capture&&!windupCaptured&&Time.realtimeSinceStartupAsDouble-begin>.08)
                        {ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/"+trial.Effect+"-windup"+rank+".png"));windupCaptured=true;}
                    }
                    trial.ActorDegrees=Mathf.Max(trial.ActorDegrees,Degrees(source,actorRotation));trial.VictimDegrees=Mathf.Max(trial.VictimDegrees,Degrees(victim,victimRotation));
                    trial.ActorSquash=Mathf.Max(trial.ActorSquash,Mathf.Abs(source.localScale.y/actorScale.y-1));trial.VictimSquash=Mathf.Max(trial.VictimSquash,Mathf.Abs(victim.localScale.y/victimScale.y-1));
                    trial.AudioPlayed|=fx.GetComponents<AudioSource>().Any(a=>a.isPlaying);
                    trial.WeaponPose=Mathf.Max(trial.WeaponPose,Mathf.Abs(actor.Illustration.CombatPose));
                    trial.BodyBend=Mathf.Max(trial.BodyBend,Mathf.Abs(target.Illustration.HitPose));
                    if(target.Illustration.DefeatProgress>0)
                    {
                        if(trial.DefeatFrames==0)trial.DefeatStartAfterImpactMs=(float)((Time.realtimeSinceStartupAsDouble-impactAt)*1000);
                        if(target.Illustration.DefeatProgress<1)trial.DefeatFinishAfterImpactMs=(float)((Time.realtimeSinceStartupAsDouble-impactAt)*1000);
                        trial.DefeatFrames++;
                        if(capture&&!defeatCaptured&&target.Illustration.DefeatProgress>.25f)
                        {ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/"+trial.Effect+"-collapse.png"));defeatCaptured=true;}
                    }
                }
                await Task.Delay(4);
            }
        }
        finally {if(!complete){fx.StopCoroutine(routine);fx.Cancel();}}
        trial.DurationMs=(float)((Time.realtimeSinceStartupAsDouble-begin)*1000);
        if(lethal)
        {
            using(var mesh=new UnityEngine.UI.VertexHelper())
            {
                typeof(BattleIllustration).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(UnityEngine.UI.VertexHelper)},null).Invoke(target.Illustration,new object[]{mesh});
                var vertex=new UnityEngine.UIVertex();bool invisible=mesh.currentVertCount>0;
                for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref vertex,i);invisible&=vertex.color.a==0;}
                trial.DefeatComplete=target.Illustration.DefeatProgress==1&&invisible;
            }
            if(capture){ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/"+trial.Effect+"-defeated.png"));await Task.Delay(65);}
        }
        trial.Restored=Vector3.Distance(home,victim.localPosition)<.001f&&Vector3.Distance(actorHome,source.localPosition)<.001f&&Vector3.Distance(actorScale,source.localScale)<.001f&&Vector3.Distance(victimScale,victim.localScale)<.001f&&Degrees(source,actorRotation)<.01f&&Degrees(victim,victimRotation)<.01f&&actor.Illustration.color==actorColor&&target.Illustration.color==victimColor&&actor.Illustration.CombatPose==0&&target.Illustration.HitPose==0;
        return trial;
    }
    public static async Task<object> Baseline()=>await Review("before",false);
    public static async Task<object> After()=>await Review("final-timing",true);
    public static async Task<object> MeleeVisual()=>await Review("melee-recovery",true);
    public static async Task<object> ReturnVisual()
    {
        var savedLoadout=BattleSetup.Selected;BattleSetup.Select(new BattleLoadout());
        var screen=await Prepare();screen.Restart();await Until(()=>!screen.IsPresenting);
        var view=Field<BattleScreen.Bindings>(screen,"view");var fx=view.Effects;var source=view.Heroes[0].Illustration.rectTransform;
        screen.State.Enemies[0].Health=screen.State.Enemies[0].MaxHealth=1000;view.Enemies[0].SetHealth(1);
        var action=new BattleAction{ActorIndex=0,TargetIndex=0,EnemyTarget=true,Effect=BattleEffect.Slash,Damage=16,AttackDamage=16,HealthAfter=984,ChainLength=5};
        bool done=false;fx.BeginChain();var routine=fx.StartCoroutine(Complete(fx.Play(new[]{action},view.Heroes,view.Enemies,screen.State,view.Hint),()=>done=true));
        var hit=Field<BattleIllustration>(fx,"impact");string output=Root+"/melee-tempo";
        try
        {
            await Until(()=>hit.gameObject.activeSelf);var strike=source.localPosition;
            await Until(()=>Vector3.Distance(source.localPosition,strike)>10&&hit.color.a>.01f);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/return-during-impact-kael.png"));await Task.Delay(65);await Until(()=>done);
            return new{captured="return while impact alpha is visible",output};
        }
        finally
        {
            if(!done){fx.StopCoroutine(routine);fx.Cancel();}
            BattleSetup.Select(savedLoadout);
            foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=true;
        }
    }
    public static async Task<object> Draft()=>await Review("draft",true);
    static async Task<object> Review(string phase,bool verify)
    {
        if(Directory.Exists(Root+"/"+phase))phase+="-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
        bool completed=false;var savedLoadout=BattleSetup.Selected;BattleSetup.Select(new BattleLoadout());
        try {var result=await Run(phase,verify);completed=true;return result;}
        catch(Exception error){Directory.CreateDirectory(Root+"/"+phase);File.WriteAllText(Root+"/"+phase+"/failure.txt",error.ToString());throw;}
        finally
        {
            BattleSetup.Select(savedLoadout);
            if(!completed)
            {
                var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
                if(screen!=null){screen.Restart();await Until(()=>!screen.IsPresenting);}
                foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=true;
            }
        }
    }
    static async Task<object> Run(string phase,bool verify)
    {
        checks=0;var screen=await Prepare();var view=Field<BattleScreen.Bindings>(screen,"view");var fx=view.Effects;
        string output=Root+"/"+phase;Directory.CreateDirectory(output);var trials=new List<Trial>();
        // Warm the reusable effects and sounds once before measuring pool stability.
        await Play(screen,BattleEffect.Slash,2,0,output,false);
        var report=new Report{Phase=phase,GraphicsBefore=fx.GetComponentsInChildren<BattleIllustration>(true).Length,ClipsBefore=Resources.FindObjectsOfTypeAll<AudioClip>().Count(c=>c.name.StartsWith("BattleFeel")||c.name=="CardCombo")};
        report.AllGraphicsBefore=fx.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Length;report.SourcesBefore=fx.GetComponents<AudioSource>().Length;
        for(int repeat=1;repeat<=2;repeat++)for(int rank=1;rank<=5;rank++)
            trials.Add(await Play(screen,BattleEffect.Slash,rank,repeat,output,repeat==1&&(rank==1||rank==3||rank==5)));
        foreach(var effect in new[]{BattleEffect.Arrow,BattleEffect.Magic,BattleEffect.Shield,BattleEffect.Buff,BattleEffect.Poison})trials.Add(await Play(screen,effect,4,1,output,true));
        if(verify)
        {
            trials.Add(await Play(screen,BattleEffect.Slash,1,1,output,true,enemy:true));
            trials.Add(await Play(screen,BattleEffect.Magic,1,1,output,true,enemy:true));
            trials.Add(await Play(screen,BattleEffect.Slash,1,1,output,true,enemy:true,lethal:true));
            trials.Add(await Play(screen,BattleEffect.Slash,4,1,output,true,blocked:true));
            trials.Add(await Play(screen,BattleEffect.Slash,5,1,output,true,lethal:true));
            trials.Add(await Play(screen,BattleEffect.Poison,1,1,output,true,tick:true));
        }
        report.GraphicsAfter=fx.GetComponentsInChildren<BattleIllustration>(true).Length;report.ClipsAfter=Resources.FindObjectsOfTypeAll<AudioClip>().Count(c=>c.name.StartsWith("BattleFeel")||c.name=="CardCombo");
        report.Trials=trials.ToArray();File.WriteAllText(output+"/measurements.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
        if(verify)
        {
            foreach(var t in trials){Check(!t.EarlyHealth&&t.HealthAtImpact,"HP must synchronize with impact: "+t.Effect);Check(t.Restored,"Pose/color must restore: "+t.Effect);Check(t.Waves==(t.Effect.StartsWith("Enemy")||t.Effect.StartsWith("Tick")?0:BattleChainFrame.OrbitCountFor(t.Rank)),"Role waves remain 1/1/2/2/3.");}
            var slashes=trials.Where(t=>t.Effect=="Slash"&&t.Repeat==1).ToArray();
            for(int i=1;i<slashes.Length;i++){Check(slashes[i].RecoilX>slashes[i-1].RecoilX,"Recoil increases by chain rank.");Check(slashes[i].ActorDegrees>slashes[i-1].ActorDegrees,"Windup/strike lean increases by rank.");}
            Check(report.GraphicsBefore==report.GraphicsAfter,"Effect graphics pool cannot grow after warmup.");
            Check(report.ClipsBefore==report.ClipsAfter,"Cached audio clips must be reused.");
            report.AllGraphicsAfter=fx.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Length;report.SourcesAfter=fx.GetComponents<AudioSource>().Length;
            Check(report.AllGraphicsBefore==report.AllGraphicsAfter&&report.SourcesBefore==report.SourcesAfter,"All graphic/source instance counts stay fixed.");
            Check(trials.All(t=>t.AudioPlayed),"Every explicit card type/enemy/tick has audio.");
            Check(trials.Where(t=>t.Effect.StartsWith("Enemy")).All(t=>t.ActorDegrees>3&&t.WeaponPose>.5f&&t.VictimDegrees>3&&t.BodyBend>.3f),"Enemies attack with weapon poses and heroes visibly bend on hit.");
            Check(trials.First(t=>t.Effect=="BlockedSlash").ShieldAtImpact&&trials.First(t=>t.Effect=="BlockedSlash").ShieldTrail,"Shield damage and trail begin together at contact.");
            Check(trials.Where(t=>t.Effect.Contains("Lethal")).All(t=>t.DefeatComplete&&t.DefeatFrames>1),"Both enemy and hero deaths collapse across frames and end invisible.");
            Check(trials.Where(t=>t.Effect.Contains("Lethal")).All(t=>t.DefeatStartAfterImpactMs<30),"Defeat must start on the lethal impact frame without waiting for flinch/recovery.");
            screen.Restart();await Until(()=>!screen.IsPresenting);
            Check(view.Heroes.Concat(view.Enemies).All(v=>v.Illustration.DefeatProgress==0),"Restart restores all defeat presentations.");
            fx.enabled=false;await Task.Delay(100);fx.enabled=true;
            await Play(screen,BattleEffect.Slash,2,0,output,false);
            Check(fx.GetComponentsInChildren<BattleIllustration>(true).Length==report.GraphicsBefore&&fx.GetComponents<AudioSource>().Length==report.SourcesBefore,"Re-enabling reuses existing vector/audio objects.");
            Check(Resources.FindObjectsOfTypeAll<AudioClip>().Count(c=>c.name.StartsWith("BattleFeel")||c.name=="CardCombo")==report.ClipsBefore,"Re-enabling releases old generated clips before recreating the cache.");
            await Cancellation(screen);
        }
        report.Checks=checks;report.Trials=trials.ToArray();File.WriteAllText(output+"/measurements.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
        screen.Restart();await Until(()=>!screen.IsPresenting);
        foreach(var input in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.BaseInputModule>())input.enabled=true;
        return new{phase,checks,trials=trials.Count,report.GraphicsBefore,report.GraphicsAfter,output};
    }
    static async Task Cancellation(BattleScreen screen)
    {
        var view=Field<BattleScreen.Bindings>(screen,"view");var fx=view.Effects;var art=view.Heroes[0].Illustration;var body=art.rectTransform;var target=view.Enemies[0].Illustration;
        var home=body.localPosition;var scale=body.localScale;var rotation=body.localRotation;var tint=art.color;
        var victimHome=target.rectTransform.localPosition;var victimScale=target.rectTransform.localScale;var victimRotation=target.rectTransform.localRotation;var victimTint=target.color;
        foreach(string phase in new[]{"preparation","impact","defeat"})
        {
            body.localScale=Vector3.Scale(scale,new Vector3(1.07f,.96f,1));body.localRotation=rotation*Quaternion.Euler(0,0,3);var customScale=body.localScale;var customRotation=body.localRotation;
            var action=new BattleAction{ActorIndex=0,EnemyTarget=true,TargetIndex=0,Damage=phase=="defeat"?1000:16,HealthAfter=phase=="defeat"?0:984,ChainLength=5,Effect=BattleEffect.Slash};
            bool done=false;var routine=fx.StartCoroutine(Complete(fx.Play(new[]{action},view.Heroes,view.Enemies,screen.State,view.Hint),()=>done=true));
            try
            {
                if(phase=="defeat")await Until(()=>target.DefeatProgress>.15f);
                else if(phase=="impact")await Until(()=>Field<BattleIllustration>(fx,"impact").gameObject.activeSelf);else await Task.Delay(65);
                Check(!done,"Cancel test reaches an active action.");fx.StopCoroutine(routine);fx.Cancel();
                Check(Vector3.Distance(body.localPosition,home)<.001f&&Vector3.Distance(body.localScale,customScale)<.001f&&Quaternion.Angle(body.localRotation,customRotation)<.01f&&art.color==tint&&art.CombatPose==0,"Cancel restores original non-unit actor pose.");
                Check(Vector3.Distance(target.rectTransform.localPosition,victimHome)<.001f&&Vector3.Distance(target.rectTransform.localScale,victimScale)<.001f&&Quaternion.Angle(target.rectTransform.localRotation,victimRotation)<.01f&&target.color==victimTint&&target.HitPose==0&&target.DefeatProgress==0,"Cancel restores the victim pose, including interrupted collapse.");
                Check(fx.GetComponentsInChildren<BattleIllustration>(true).All(g=>!g.gameObject.activeInHierarchy)&&fx.GetComponents<AudioSource>().All(a=>!a.isPlaying),"Cancel hides all VFX and stops audio.");
            }
            finally {fx.StopCoroutine(routine);fx.Cancel();body.localPosition=home;body.localScale=scale;body.localRotation=rotation;}
        }
    }
}
