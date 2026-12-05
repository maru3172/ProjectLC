using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using TMPro;
using UnityEngine;

// Run both outcomes on the same frames in an invisible Canvas: frame jitter affects both equally.
public static class BattleKillTimingReview
{
    const string Output="Docs/WorkLogs/Evidence/2026-12-05_전투손맛/kill-tempo";
    static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(owner);
    static async Task Until(Func<bool> test){var limit=DateTime.UtcNow.AddSeconds(15);while(!test()&&DateTime.UtcNow<limit)await Task.Delay(4);if(!test())throw new TimeoutException("Timing pair timed out.");}
    static IEnumerator Finish(IEnumerator action,Action done){yield return action;done();}
    [Serializable] public sealed class Pair
    {
        public string Effect,ComparedEffect;public int Rank,Repeat;public bool Enemy,Clamped;
        public int ImpactAlive=-1,ImpactKilled=-1,DoneAlive=-1,DoneKilled=-1,DeathStart=-1,FrameSamples,ReturnStart=-1;
        public float DoneAliveMs,DoneKilledMs,ReturnStartMs;
        public float ActorPositionError,ActorRotationError,ActorScaleError,ActorWeaponError,AudioPitchError;
    }
    static GameObject Child(string name,Transform parent,params Type[] components)
    {var go=new GameObject(name,components);go.transform.SetParent(parent,false);return go;}
    static BattleScreen.UnitView Unit(Transform parent,TMP_Text style,float x)
    {
        var root=Child("ProbeUnit",parent,typeof(RectTransform),typeof(CanvasGroup));var r=(RectTransform)root.transform;r.anchoredPosition=new Vector2(x,400);
        var art=Child("Body",r,typeof(RectTransform),typeof(BattleIllustration)).GetComponent<BattleIllustration>();art.rectTransform.sizeDelta=new Vector2(160,260);art.Kind=BattleIllustration.IllustrationKind.Knight;art.color=BattleScreen.Gold;art.raycastTarget=false;
        var track=Child("Track",r,typeof(RectTransform),typeof(UnityEngine.UI.Image));track.GetComponent<UnityEngine.UI.Image>().color=BattleScreen.Gold;
        var fill=(RectTransform)Child("Fill",track.transform,typeof(RectTransform),typeof(UnityEngine.UI.Image)).transform;fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;
        TMP_Text Text(string name){var t=Child(name,r,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();t.font=style.font;t.fontSharedMaterial=style.fontSharedMaterial;t.raycastTarget=false;return t;}
        return new BattleScreen.UnitView{Illustration=art,HealthFill=fill,Group=root.GetComponent<CanvasGroup>(),Health=Text("Health"),Status=Text("Status"),Intent=Text("Intent"),Name=Text("Name")};
    }
    public static async Task<object> Before()=>await Run(false);
    public static async Task<object> After()=>await Run(true);
    public static async Task<object> Clamped()=>await Run(true,true);
    public static async Task<object> CadenceBefore()=>await Run(false,false,true);
    public static async Task<object> CadenceAfter()=>await Run(true,false,true);
    static async Task<object> Run(bool verify,bool clampedOnly=false,bool cadence=false)
    {
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();if(screen==null||!Application.isPlaying)throw new InvalidOperationException("Open battle Play Mode.");
        await Until(()=>!screen.IsPresenting);var view=Field<BattleScreen.Bindings>(screen,"view");
        var root=new GameObject("KillTimingProbe",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));root.GetComponent<Canvas>().enabled=false;root.GetComponent<CanvasGroup>().alpha=0;root.GetComponent<CanvasGroup>().blocksRaycasts=false;
        var alive=UnityEngine.Object.Instantiate(view.Effects.gameObject,root.transform,false).GetComponent<BattleEffects>();
        var killed=UnityEngine.Object.Instantiate(view.Effects.gameObject,root.transform,false).GetComponent<BattleEffects>();
        var rows=new List<Pair>();int checks=0;
        var path=(cadence?"Docs/WorkLogs/Evidence/2026-12-05_전투손맛/melee-tempo":Output)+"/"+(clampedOnly?"after-clamped":verify?"after":"before");if(Directory.Exists(path))path+="-"+DateTime.Now.ToString("HHmmss");Directory.CreateDirectory(path);
        try
        {
            if(cadence)
            {
                for(int repeat=1;repeat<=2;repeat++)for(int rank=1;rank<=5;rank++)
                    foreach(var other in new[]{BattleEffect.Arrow,BattleEffect.Magic})rows.Add(await Measure(BattleEffect.Slash,rank,repeat,false,false,other));
            }
            else if(!clampedOnly)
            {
            for(int repeat=1;repeat<=2;repeat++)for(int rank=1;rank<=5;rank++)
                rows.Add(await Measure(BattleEffect.Slash,rank,repeat,false));
            foreach(var effect in new[]{BattleEffect.Arrow,BattleEffect.Magic,BattleEffect.Counter})rows.Add(await Measure(effect,5,1,false));
            rows.Add(await Measure(BattleEffect.Slash,1,1,true));rows.Add(await Measure(BattleEffect.Magic,1,1,true));
            }
            else
            {rows.Add(await Measure(BattleEffect.Slash,1,1,false,true));rows.Add(await Measure(BattleEffect.Slash,5,1,false,true));rows.Add(await Measure(BattleEffect.Slash,1,1,true,true));}
            File.WriteAllText(path+"/pairs.json",Newtonsoft.Json.JsonConvert.SerializeObject(rows,Newtonsoft.Json.Formatting.Indented));
            if(verify)foreach(var row in rows)
            {
                if(cadence)
                {Check(Math.Abs(row.DoneAlive-row.DoneKilled)<=2,"Melee and ranged completion should differ by no more than two boundary frames.");Check(row.ReturnStart>row.ImpactAlive&&row.ReturnStart<row.DoneAlive,"Melee returns after contact before the action finishes.");continue;}
                Check(row.ImpactAlive==row.ImpactKilled,"Impact must occur on the same frame.");
                Check(row.DoneAlive==row.DoneKilled,"Whole action duration must match, including return and number fade.");
                Check(row.ActorPositionError<.001f&&row.ActorRotationError<.01f&&row.ActorScaleError<.001f&&row.ActorWeaponError<.0001f,"Attacker trajectory and swing/return timing must match at every frame.");
                Check(row.DeathStart==row.ImpactKilled,"Defeat must still begin on the lethal contact frame.");
                Check(row.AudioPitchError<.0001f,"Death sound must not change the shared impact playback speed.");
            }
            return new{phase=verify?"after":"before",pairs=rows.Count,checks,path};
        }
        finally {alive.StopAllCoroutines();killed.StopAllCoroutines();alive.Cancel();killed.Cancel();UnityEngine.Object.Destroy(root);}
        void Check(bool value,string reason){if(!value)throw new InvalidOperationException(reason);checks++;}
        async Task<Pair> Measure(BattleEffect effect,int rank,int repeat,bool enemy,bool clamped=false,BattleEffect? compared=null)
        {
            var trialRoot=Child("Pair",root.transform,typeof(RectTransform));
            try
            {
                var stateA=new BattleState(739);var stateB=new BattleState(739);stateA.Enemies[0].MaxHealth=stateB.Enemies[0].MaxHealth=1000;stateA.Heroes[0].MaxHealth=stateB.Heroes[0].MaxHealth=1000;
                var actorA=Unit(trialRoot.transform,view.Heroes[0].Name,200);var actorB=Unit(trialRoot.transform,view.Heroes[0].Name,200);
                var other=compared??effect;
                actorA.Illustration.Kind=effect==BattleEffect.Arrow?BattleIllustration.IllustrationKind.Ranger:effect==BattleEffect.Magic?BattleIllustration.IllustrationKind.Mage:BattleIllustration.IllustrationKind.Knight;
                actorB.Illustration.Kind=other==BattleEffect.Arrow?BattleIllustration.IllustrationKind.Ranger:other==BattleEffect.Magic?BattleIllustration.IllustrationKind.Mage:BattleIllustration.IllustrationKind.Knight;
                var targetA=Unit(trialRoot.transform,view.Heroes[0].Name,1200);var targetB=Unit(trialRoot.transform,view.Heroes[0].Name,1200);
                targetA.SetHealth(1);targetB.SetHealth(compared.HasValue?1:clamped?.001f:.008f);
                var a=new BattleAction{Effect=effect,ActorIndex=0,TargetIndex=0,EnemyActor=enemy,EnemyTarget=!enemy,AttackDamage=8,Damage=8,HealthAfter=992,ChainLength=rank};
                var b=new BattleAction{Effect=other,ActorIndex=0,TargetIndex=0,EnemyActor=enemy,EnemyTarget=!enemy,AttackDamage=8,Damage=clamped?1:8,HealthAfter=compared.HasValue?992:0,ChainLength=rank};
                var ha=new[]{enemy?targetA:actorA};var ea=new[]{enemy?actorA:targetA};var hb=new[]{enemy?targetB:actorB};var eb=new[]{enemy?actorB:targetB};
                bool doneA=false,doneB=false;var row=new Pair{Effect=effect.ToString(),ComparedEffect=compared?.ToString(),Rank=rank,Repeat=repeat,Enemy=enemy,Clamped=clamped};
                int begin=Time.frameCount,last=-1;double began=Time.realtimeSinceStartupAsDouble;Vector3 contact=Vector3.zero;
                alive.BeginChain();killed.BeginChain();
                alive.StartCoroutine(Finish(alive.Play(new[]{a},ha,ea,stateA,actorA.Status),()=>{doneA=true;row.DoneAlive=Time.frameCount-begin;row.DoneAliveMs=(float)((Time.realtimeSinceStartupAsDouble-began)*1000);}));
                killed.StartCoroutine(Finish(killed.Play(new[]{b},hb,eb,stateB,actorB.Status),()=>{doneB=true;row.DoneKilled=Time.frameCount-begin;row.DoneKilledMs=(float)((Time.realtimeSinceStartupAsDouble-began)*1000);}));
                foreach(var sound in alive.GetComponents<AudioSource>())sound.mute=true;
                foreach(var sound in killed.GetComponents<AudioSource>())sound.mute=true;
                var end=DateTime.UtcNow.AddSeconds(8);
                while(!doneA||!doneB)
                {
                    if(DateTime.UtcNow>end)throw new TimeoutException("Paired action did not finish.");
                    if(last!=Time.frameCount)
                    {
                        last=Time.frameCount;row.FrameSamples++;
                        if(row.ImpactAlive<0&&Field<BattleIllustration>(alive,"impact").gameObject.activeSelf){row.ImpactAlive=last-begin;contact=actorA.Illustration.rectTransform.localPosition;}
                        if(row.ImpactKilled<0&&Field<BattleIllustration>(killed,"impact").gameObject.activeSelf)row.ImpactKilled=last-begin;
                        if(row.DeathStart<0&&targetB.Illustration.DefeatProgress>0)row.DeathStart=last-begin;
                        var ar=actorA.Illustration.rectTransform;var br=actorB.Illustration.rectTransform;
                        if(row.ReturnStart<0&&row.ImpactAlive>=0&&Vector3.Distance(contact,ar.localPosition)>1)
                        {row.ReturnStart=last-begin;row.ReturnStartMs=(float)((Time.realtimeSinceStartupAsDouble-began)*1000);}
                        row.ActorPositionError=Mathf.Max(row.ActorPositionError,Vector3.Distance(ar.localPosition,br.localPosition));
                        row.ActorRotationError=Mathf.Max(row.ActorRotationError,ar.localRotation==br.localRotation?0:Quaternion.Angle(ar.localRotation,br.localRotation));
                        row.ActorScaleError=Mathf.Max(row.ActorScaleError,Vector3.Distance(ar.localScale,br.localScale));
                        row.ActorWeaponError=Mathf.Max(row.ActorWeaponError,Mathf.Abs(actorA.Illustration.CombatPose-actorB.Illustration.CombatPose));
                        var audioA=Field<AudioSource>(alive,"combatAudio");var audioB=Field<AudioSource>(killed,"combatAudio");
                        if(audioA!=null&&audioB!=null)row.AudioPitchError=Mathf.Max(row.AudioPitchError,Mathf.Abs(audioA.pitch-audioB.pitch));
                    }
                    await Task.Delay(4);
                }
                return row;
            }
            finally {UnityEngine.Object.Destroy(trialRoot);}
        }
    }
}
