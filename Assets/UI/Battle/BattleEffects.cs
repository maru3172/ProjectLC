using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace ProjectLC.Battle
{
    // The only static is deterministic synthesized tone data (no Unity object references); reuse across sessions is intended.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BattleEffects : MonoBehaviour
    {
        [Serializable] public sealed class DrawCard
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public UnityEngine.UI.Image Accent;
            public BattleIllustration Icon;
            public TMP_Text Cost;
        }
        [SerializeField] DrawCard[] drawCards=Array.Empty<DrawCard>();
        [SerializeField] CanvasGroup turnBanner;
        [SerializeField] TMP_Text turnNumber;
        [SerializeField] BattleIllustration[] comboWaves=Array.Empty<BattleIllustration>(),comboSparks=Array.Empty<BattleIllustration>();
        [SerializeField] UnityEngine.UI.Image comboFlash;
        [SerializeField] BattleAimArrow comboEnergyLink;
        [SerializeField,Range(.1f,.6f)] float impactGrowthPerLevel=.3f;
        [SerializeField,Range(.2f,.6f)] float comboImpactDuration=.36f;
        [SerializeField,Range(0,1)] float comboVolume=.65f;
        [SerializeField,Range(.5f,1.5f)] float motionWeight=1;
        [SerializeField,Range(0,1)] float combatVolume=.72f;
        [SerializeField,Range(.2f,.8f)] float turnFadeIn=.5f;
        [SerializeField,Range(.2f,1)] float turnHold=.42f;
        [SerializeField,Range(.25f,1)] float turnFadeOut=.65f;
        int counterFollowups;
        public int ChainLength {get;private set;}
        bool comboTonePending;
        public int ComboLevel {get;private set;}
        public bool IsComboImpact {get;private set;}
        public void ConfigureComboVfx(BattleIllustration[] waves,BattleIllustration[] sparks,UnityEngine.UI.Image flash,BattleAimArrow link)
        {comboWaves=waves;comboSparks=sparks;comboFlash=flash;comboEnergyLink=link;HideComboVfx();}
        void HideComboVfx()
        {
            IsComboImpact=false;
            foreach(var graphic in comboWaves.Concat(comboSparks))if(graphic!=null){graphic.gameObject.SetActive(false);graphic.rectTransform.localScale=Vector3.one;}
            if(comboFlash!=null)comboFlash.gameObject.SetActive(false);
            if(comboEnergyLink!=null)comboEnergyLink.gameObject.SetActive(false);
        }
        public IEnumerator PlayQueueLink(BattleScreen.QueueView[] queue,BattleForecast.Step step,int destination)
        {
            if(!step.Applied||comboEnergyLink==null||destination>=queue.Length)yield break;
            var target=(RectTransform)queue[destination].Button.transform;
            Vector3 end=target.TransformPoint(target.rect.center);
            foreach(int index in step.Sources)
            {
                if(index>=queue.Length)continue;
                var source=(RectTransform)queue[index].Button.transform;Vector3 start=source.TransformPoint(source.rect.center);
                comboEnergyLink.gameObject.SetActive(true);
                Color sourceTint=queue[index].Accent.color,targetTint=queue[destination].Accent.color;
                yield return Tween(.13f,t=>
                {
                    if(comboEnergyLink!=null)comboEnergyLink.SetWorldEndpoints(start,Vector3.Lerp(start,end,Ease(t)),Color.Lerp(BattleScreen.Gold,BattleScreen.Paper,Mathf.Sin(t*Mathf.PI)));
                    queue[index].Accent.color=Color.Lerp(sourceTint,BattleScreen.Paper,Mathf.Sin(t*Mathf.PI));
                    queue[destination].Accent.color=Color.Lerp(targetTint,BattleScreen.Paper,t);
                });
                queue[index].Accent.color=sourceTint;queue[destination].Accent.color=targetTint;
                comboEnergyLink.gameObject.SetActive(false);
            }
        }
        [SerializeField,HideInInspector] AudioSource comboAudio,combatAudio;
        AudioClip comboTone;
        public bool IsTurnStartPlaying {get;private set;}
        public void BeginChain(){ChainLength=0;ComboLevel=0;comboTonePending=false;counterFollowups=0;}
        void SetChainLength(int length){ChainLength=length;ComboLevel=length>1?Mathf.Clamp(length-1,1,5):0;}
        void EnsureComboAudio()
        {
            if(comboAudio==null){comboAudio=GetComponent<AudioSource>();if(comboAudio==null)comboAudio=gameObject.AddComponent<AudioSource>();comboAudio.playOnAwake=false;comboAudio.spatialBlend=0;}
        }
        static float[] comboSamples;
        void EnsureComboTone()
        {
            if(comboTone!=null)return;
            const int rate=22050;
            if(comboSamples==null)
            {
                var samples=new float[rate/4];
                for(int i=0;i<samples.Length;i++){float time=(float)i/rate;float note=time<.08f?523.25f:time<.16f?659.25f:783.99f;float local=time<.16f?time%.08f:time-.16f;float length=time<.16f?.08f:.09f;float envelope=Mathf.Min(Mathf.Clamp01(local/.005f),Mathf.Clamp01((length-local)/.025f));samples[i]=Mathf.Sin(local*note*Mathf.PI*2)*envelope*.16f;}
                comboSamples=samples;
            }
            comboTone=AudioClip.Create("CardCombo",comboSamples.Length,1,rate,false);comboTone.SetData(comboSamples,0);
        }
        void PlayComboTone()
        {
            EnsureComboAudio();EnsureComboTone();
            int tier=Mathf.Max(1,ComboLevel);comboAudio.pitch=1+(tier-1)*.12f;comboAudio.PlayOneShot(comboTone,comboVolume*(.65f+tier*.1f));
        }
        void EnsureFeedback()
        {
            EnsureComboAudio();
            if(combatAudio==null){combatAudio=gameObject.AddComponent<AudioSource>();combatAudio.outputAudioMixerGroup=comboAudio.outputAudioMixerGroup;}
            feedback??=new BattleImpactFeedback(transform,combatAudio);
        }
        // Build the audio clips, VFX pool and combo caption while the battle screen opens,
        // not on the first hit where the work showed up as a 12-15 ms hitch.
        void OnEnable()
        {
            if(!Application.isPlaying||floatingValue==null)return;
            EnsureFeedback();EnsureComboTone();EnsureChainCaption();
        }
        [SerializeField] BattleIllustration projectile, impact;
        [SerializeField] TMP_Text floatingValue;
        [SerializeField] CanvasGroup floatingGroup;
        TMP_Text chainCaption;
        float floatingFontSize;
        readonly Dictionary<RectTransform, Vector3> positions = new Dictionary<RectTransform, Vector3>();
        readonly Dictionary<BattleIllustration, Color> colors = new Dictionary<BattleIllustration, Color>();
        readonly Dictionary<RectTransform, Vector3> scales = new Dictionary<RectTransform, Vector3>();
        readonly Dictionary<RectTransform, Quaternion> rotations = new Dictionary<RectTransform, Quaternion>();
        readonly Dictionary<BattleIllustration, float> poses = new Dictionary<BattleIllustration, float>();
        readonly Dictionary<BattleIllustration, float> hitPoses = new Dictionary<BattleIllustration, float>();
        readonly Dictionary<BattleIllustration, float> defeats = new Dictionary<BattleIllustration, float>();
        BattleImpactFeedback feedback;
        public void Configure(BattleIllustration travel, BattleIllustration hit, TMP_Text value, CanvasGroup group)
        { projectile=travel;impact=hit;floatingValue=value;floatingGroup=group;Cancel(); }
        void EnsureChainCaption()
        {
            if(chainCaption!=null)return;
            var existing=transform.Find("ChainImpactCaption");
            var go=existing!=null?existing.gameObject:new GameObject("ChainImpactCaption",typeof(RectTransform),typeof(TextMeshProUGUI));
            var rect=(RectTransform)go.transform;rect.SetParent(transform,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.sizeDelta=new Vector2(460,150);rect.anchoredPosition=new Vector2(0,160);
            chainCaption=go.GetComponent<TextMeshProUGUI>();chainCaption.font=floatingValue.font;chainCaption.fontSharedMaterial=floatingValue.fontSharedMaterial;
            chainCaption.fontSize=34;chainCaption.fontStyle=FontStyles.Bold;chainCaption.alignment=TextAlignmentOptions.Center;chainCaption.raycastTarget=false;
            go.SetActive(false);
        }
        public void ConfigureTurnStart(DrawCard[] cards,CanvasGroup banner,TMP_Text number)
        {drawCards=cards;turnBanner=banner;turnNumber=number;HideTurnStart();}
        public IEnumerator PlayTurnStart(BattleScreen.UnitView[] heroes,BattleState state)
        {
            Cancel();if(turnBanner==null||drawCards.Length<heroes.Length*BattleState.HandSize)yield break;
            var bannerRect=(RectTransform)turnBanner.transform;
            bannerRect.anchoredPosition+=Vector2.Scale(Vector2.one*.5f-bannerRect.pivot,bannerRect.rect.size);
            bannerRect.pivot=Vector2.one*.5f;
            IsTurnStartPlaying=true;turnNumber.text=state.Turn+"턴";turnBanner.gameObject.SetActive(true);turnBanner.alpha=0;
            bannerRect.localScale=Vector3.one*.97f;
            var fanCenters=new Vector3[heroes.Length];var destinations=new Vector3[heroes.Length];var tints=new Color[heroes.Length];
            for(int h=0;h<heroes.Length;h++)
            {
                var art=heroes[h].Illustration;Remember(art);tints[h]=art.color;
                fanCenters[h]=art.rectTransform.TransformPoint(new Vector3(0,45));destinations[h]=art.rectTransform.TransformPoint(art.rectTransform.rect.center);
                for(int slot=0;slot<BattleState.HandSize;slot++)
                {
                    var view=drawCards[h*BattleState.HandSize+slot];bool available=state.Heroes[h].IsAlive&&slot<state.Hands[h].Count;
                    view.Root.gameObject.SetActive(available);if(!available)continue;
                    var card=state.ResolveCard(state.Hands[h][slot]);view.Accent.color=tints[h];view.Icon.color=tints[h];view.Icon.Kind=BattleScreen.IconFor(card);view.Cost.text=card.Cost.ToString();view.Group.alpha=0;
                }
            }
            double began=Time.realtimeSinceStartupAsDouble;
            while(Time.realtimeSinceStartupAsDouble-began<2.16)
            {
                float elapsed=(float)(Time.realtimeSinceStartupAsDouble-began);
                float fadeIn=Fade(elapsed/turnFadeIn),fadeOut=Fade((elapsed-turnFadeIn-turnHold)/turnFadeOut);
                turnBanner.alpha=fadeIn*(1-fadeOut);
                bannerRect.localScale=Vector3.one*Mathf.Lerp(Mathf.Lerp(.97f,1,fadeIn),.985f,fadeOut);
                for(int h=0;h<heroes.Length;h++)
                {
                    if(!state.Heroes[h].IsAlive)continue;
                    for(int slot=0;slot<BattleState.HandSize;slot++)
                    {
                        var view=drawCards[h*BattleState.HandSize+slot];if(!view.Root.gameObject.activeSelf)continue;
                        float appear=Mathf.SmoothStep(0,1,(elapsed-.25f-slot*.1f)/.72f);
                        float absorb=Mathf.SmoothStep(0,1,(elapsed-1.35f-slot*.08f)/.5f);
                        float offset=slot-(BattleState.HandSize-1)*.5f;
                        Vector3 fan=fanCenters[h]+new Vector3(offset*44,10-Mathf.Abs(offset)*12,0)*view.Root.parent.lossyScale.y;
                        view.Root.position=Vector3.Lerp(Vector3.Lerp(fanCenters[h]-Vector3.up*18,fan,appear),destinations[h],absorb);
                        view.Root.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(-offset*15,0,absorb)*appear);
                        view.Root.localScale=Vector3.one*Mathf.Lerp(Mathf.Lerp(.25f,1,appear),.06f,absorb);
                        view.Group.alpha=appear*(1-Mathf.SmoothStep(0,1,(absorb-.3f)/.7f));
                    }
                    float pulse=Mathf.Sin(Mathf.Clamp01((elapsed-1.4f)/.55f)*Mathf.PI)*.3f;
                    heroes[h].Illustration.color=Color.Lerp(tints[h],Color.white,pulse);
                }
                yield return null;
            }
            Cancel();
        }
        void HideTurnStart()
        {
            IsTurnStartPlaying=false;if(turnBanner!=null){turnBanner.alpha=0;turnBanner.gameObject.SetActive(false);}
            if(turnBanner!=null)((RectTransform)turnBanner.transform).localScale=Vector3.one;
            foreach(var card in drawCards)if(card?.Root!=null){card.Group.alpha=0;card.Root.gameObject.SetActive(false);}
        }
        public IEnumerator Play(BattleAction[] actions, BattleScreen.UnitView[] heroes, BattleScreen.UnitView[] enemies, BattleState state, TMP_Text hint, BattleForecast.Step chain=null, int counterChain=0)
        {
            int actualChain=actions.Length>0?actions[0].ChainLength:0;
            SetChainLength(actualChain>0?actualChain:chain!=null&&chain.Applied?chain.ChainLength:Mathf.Max(0,counterChain));
            comboTonePending=ChainLength>1||actions.Any(action=>action.BonusDamage>0||action.PassiveName!=null);
            foreach(var action in actions)
            {
                if(action.Effect==BattleEffect.Counter&&counterChain>0)
                {SetChainLength(counterChain>0?counterChain+(++counterFollowups):0);comboTonePending=true;}
                var targets=action.EnemyTarget?enemies:heroes;
                if(action.TargetIndex<0||action.TargetIndex>=targets.Length) continue;
                var target=targets[action.TargetIndex];
                if(target.Illustration==null) continue;
                var actors=action.EnemyActor?enemies:heroes;
                var actor=action.ActorIndex>=0&&action.ActorIndex<actors.Length?actors[action.ActorIndex]:null;
                hint.text="";
                yield return Act(action,actor,target,(action.EnemyTarget?state.Enemies:state.Heroes)[action.TargetIndex].MaxHealth);
            }
            Cancel();
        }
        IEnumerator Act(BattleAction action,BattleScreen.UnitView actor,BattleScreen.UnitView target,int maximum)
        {
            var victim=target.Illustration.rectTransform;
            var source=actor!=null?actor.Illustration.rectTransform:null;
            Remember(target.Illustration);if(actor!=null) Remember(actor.Illustration);
            Vector3 targetPoint=victim.TransformPoint(victim.rect.center);
            Vector3 startPoint=source!=null?source.TransformPoint(source.rect.center):targetPoint+Vector3.up*80;
            Vector3 sourceHome=source!=null?source.localPosition:Vector3.zero;
            Vector3 targetHome=victim.localPosition;
            Vector3 sourceScale=source!=null?source.localScale:Vector3.one,targetScale=victim.localScale;
            Quaternion sourceRotation=source!=null?source.localRotation:Quaternion.identity,targetRotation=victim.localRotation;
            Color targetColor=target.Illustration.color;
            Color tint=action.Effect==BattleEffect.Poison?BattleScreen.Hex("92D6A5")
                :action.Effect==BattleEffect.Shield||action.Effect==BattleEffect.Energy?BattleScreen.Gold
                :action.EnemyActor?BattleScreen.Hex("EF9878"):actor!=null?actor.Illustration.color:BattleScreen.Gold;
            bool combo=!action.EnemyActor&&action.ActorIndex>=0&&(ChainLength>1||action.BonusDamage>0||action.PassiveName!=null);
            int tier=combo?Mathf.Max(1,ComboLevel):0;
            int visualRank=BattleChain.Length(ChainLength);
            Color? ownTint=action.ChainStarter?BattleChainFrame.StarterTint:(Color?)null;
            bool chainVfx=!action.EnemyActor&&action.ActorIndex>=0&&ChainLength>0;
            int waveCount=chainVfx?BattleChainFrame.OrbitCountFor(visualRank):0;
            int sparkCount=chainVfx?(visualRank-1)*3:0;
            if(floatingFontSize<=0)floatingFontSize=floatingValue.fontSize;
            floatingValue.fontSize=floatingFontSize*(1+tier*.14f);
            if(chainVfx)tint=BattleChainFrame.TintFor(visualRank,ownTint);
            bool melee=action.Effect==BattleEffect.Slash||action.Effect==BattleEffect.Counter;
            bool support=action.Effect==BattleEffect.Shield||action.Effect==BattleEffect.Buff||action.Effect==BattleEffect.Energy;
            bool poisonTick=action.Effect==BattleEffect.Poison&&action.ActorIndex<0;
            bool physicalHit=action.Damage>0||action.Absorbed>0;
            int weightRank=action.EnemyActor?1:Mathf.Clamp(ChainLength,1,5),step=weightRank-1;
            float direction=source!=null?Mathf.Sign(source.parent.InverseTransformVector(targetPoint-startPoint).x):1;
            if(Mathf.Abs(direction)<.01f)direction=action.EnemyActor?-1:1;
            float worldDirection=Mathf.Sign(targetPoint.x-startPoint.x);if(worldDirection==0)worldDirection=direction;
            float preparation=.105f+step*.016f,release=.155f-step*.015f,travelDuration=.24f-step*.02f;
            EnsureFeedback();
            Vector3 back=new Vector3(-direction*(10+step*3),-5-step,0)*motionWeight;
            float windupLean=(5+step*2)*motionWeight,strikeLean=(9+step*2)*motionWeight;
            float poseStrength=.6f+step*.1f;
            float castRelease=.35f+step*.075f;
            if(source!=null)
            {
                feedback.Sound(action.Effect,weightRank,combatVolume,true);
                yield return Tween(preparation,t=>
                {
                    float p=Ease(t);
                    Pose(source,sourceHome,sourceScale,sourceRotation,back*p,direction*windupLean*p,new Vector2(1+.055f*p,1-.075f*p));
                    actor.Illustration.SetCombatPose(-direction*poseStrength*p);
                    feedback.Charge(source.TransformPoint(source.rect.center+new Vector2(source.rect.width*.2f,source.rect.height*.1f)),tint,weightRank,p,melee,worldDirection);
                });
            }
            if(melee&&source!=null)
            {
                Vector3 displacement=targetPoint-startPoint;displacement.x-=Mathf.Sign(displacement.x)*100*source.lossyScale.y;
                Vector3 local=source.parent.InverseTransformVector(displacement);
                yield return Tween(release,t=>
                {
                    float p=1-Mathf.Pow(1-t,3);
                    Pose(source,sourceHome,sourceScale,sourceRotation,Vector3.Lerp(back,local,p),Mathf.Lerp(direction*windupLean,-direction*strikeLean,p),new Vector2(1+.08f*Mathf.Sin(t*Mathf.PI),1-.04f*Mathf.Sin(t*Mathf.PI)));
                    actor.Illustration.SetCombatPose(direction*Mathf.Lerp(-poseStrength,poseStrength,p));
                    feedback.Travel(startPoint,source.TransformPoint(source.rect.center),tint,weightRank,t,true);
                });
            }
            else if(!poisonTick)
            {
                projectile.Kind=action.Effect==BattleEffect.Arrow?BattleIllustration.IllustrationKind.Arrow:BattleIllustration.IllustrationKind.Orb;
                projectile.color=tint;projectile.gameObject.SetActive(true);
                projectile.rectTransform.sizeDelta=(action.Effect==BattleEffect.Arrow?new Vector2(70,38):new Vector2(92,92))*(combo?1+tier*.2f:1);
                projectile.rectTransform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(targetPoint.y-startPoint.y,targetPoint.x-startPoint.x)*Mathf.Rad2Deg);
                yield return Tween(travelDuration,t=>
                {
                    float p=1-Mathf.Pow(1-t,2);
                    if(source!=null)
                    {
                        Pose(source,sourceHome,sourceScale,sourceRotation,back*(1-p),Mathf.Lerp(direction*windupLean,-direction*strikeLean*.45f,p),new Vector2(1,Mathf.Lerp(.925f,1,p)));
                        actor.Illustration.SetCombatPose(direction*Mathf.Lerp(-poseStrength,castRelease,p));
                    }
                    projectile.rectTransform.position=Vector3.Lerp(startPoint,targetPoint,p)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*(action.Effect==BattleEffect.Arrow?9:24));
                    feedback.Travel(startPoint,projectile.rectTransform.position,tint,weightRank,t,false);
                });
                projectile.gameObject.SetActive(false);
            }
            bool defended=action.Absorbed>0;
            Color impactTint=defended?BattleScreen.Gold:tint;
            impact.Kind=defended||action.Effect==BattleEffect.Shield?BattleIllustration.IllustrationKind.Shield:melee?BattleIllustration.IllustrationKind.Slash:BattleIllustration.IllustrationKind.Burst;
            impact.color=impactTint;impact.rectTransform.position=targetPoint;impact.rectTransform.localRotation=Quaternion.identity;
            impact.rectTransform.sizeDelta=Vector2.one*(125+step*14*impactGrowthPerLevel/.3f);impact.gameObject.SetActive(true);
            feedback.Sound(action.Effect,weightRank,combatVolume,false,defended);
            string value=defended?"<size=28>방어 "+action.Absorbed+"</size>"+(action.Damage>0?"\n<color=#"+ColorUtility.ToHtmlStringRGB(tint)+">−"+action.Damage+"</color>":"")
                :action.Damage>0?"−"+action.Damage:action.AppliedPower>0?"강화 +"+action.AppliedPower:action.Shield>0?"보호막 +"+action.Shield:action.AppliedCounter>0?"반격 "+action.AppliedCounter:"";
            if(!defended&&action.AppliedPoison>0)value+="\n<size=18>독 +"+action.AppliedPoison+"</size>";
            if(action.AppliedPower>0&&action.Shield>0)value+="\n<size=18>보호막 +"+action.Shield+"</size>";
            if(action.Shield>0&&action.AppliedCounter>0)value+="\n<size=18>반격 "+action.AppliedCounter+"</size>";
            bool defeated=action.HealthAfter==0;
            if(defeated)value+="\n<size=20>"+(action.EnemyTarget?"처치":"전투 불능")+"</size>";
            floatingValue.text=value;floatingValue.color=impactTint;floatingValue.rectTransform.position=targetPoint+Vector3.up*95;
            floatingValue.gameObject.SetActive(value.Length>0);floatingGroup.alpha=1;
            target.Health.text=$"{action.HealthAfter}<size=16> / {maximum}</size>";
            target.SetHealth((float)action.HealthAfter/maximum,true);
            if(action.HealthAfter>0)target.SetShield(action.BlockAfter,maximum,true);else target.ClearShield();
            target.SyncStatusAura(action.HealthAfter>0&&(action.BlockAfter>0||action.OtherBuffAfter),action.HealthAfter>0&&action.DebuffAfter);
            if(action.HealthAfter>0)target.ShowStatusAura(action.Shield>0||action.AppliedPower>0||action.AppliedCounter>0,
                action.AppliedMark||action.AppliedVulnerable>0||action.AppliedPoison>0);
            else target.ClearStatusAura();
            target.Status.text=action.HealthAfter==0?"전투 불능":action.BlockAfter>0?"보호막 "+action.BlockAfter:"";
            if(action.HealthAfter==0)target.Intent.text="";
            IsComboImpact=combo;
            if(combo)
            {
                EnsureChainCaption();chainCaption.gameObject.SetActive(true);
                bool passive=!string.IsNullOrEmpty(action.PassiveName);
                chainCaption.text=(passive?"패시브 + ":"")+(ChainLength>0?(action.Effect==BattleEffect.Counter?"반격 ":"")+ChainLength+"연계":"효과 강화")
                    +"\n<size=20>연계 위력"+(action.ChainBonusPercent>0?" +"+action.ChainBonusPercent.ToString("0.#")+"%":" · 기본")+"</size>"
                    +(passive?"\n<size=17>패시브 효과 · "+action.PassiveName+"\n"+action.PassiveText+"</size>":"");
                chainCaption.fontSize=30+tier*3;chainCaption.color=BattleChainFrame.TintFor(visualRank,ownTint);
                chainCaption.rectTransform.anchoredPosition=new Vector2(0,160);
                if(comboTonePending){PlayComboTone();comboTonePending=false;}
            }
            // Snap into a readable contact pose, hold it briefly, then release into directional recoil.
            // This freezes only the staged action; health trails, HUD and global time remain independent.
            float pushDirection=Mathf.Sign(victim.parent.InverseTransformVector(new Vector3(worldDirection,0,0)).x);
            float damageWeight=Mathf.Clamp01((action.Damage+action.Absorbed)/(float)Mathf.Max(1,maximum)*2);
            float recoil=(12+step*6+damageWeight*8)*motionWeight*(defended&&action.Damage==0?.35f:1)*(poisonTick?.3f:1);
            float bend=(6+step*2.5f+damageWeight*4)*motionWeight;
            bool bodyHit=physicalHit&&!poisonTick,brace=defended&&action.Damage==0;
            if(brace)bend*=.35f;
            float hitSquash=(.085f+step*.018f+damageWeight*.025f)*(brace?.45f:1);
            Vector3 contactOffset=new Vector3(pushDirection*recoil*.3f,physicalHit?-3:0,0);
            if(source!=null&&source==victim)Pose(source,sourceHome,sourceScale,sourceRotation,Vector3.zero,0,Vector2.one);
            if(bodyHit)Pose(victim,targetHome,targetScale,targetRotation,contactOffset,-pushDirection*bend*.55f,new Vector2(1+hitSquash*.77f,1-hitSquash));
            target.Illustration.SetCombatPose(bodyHit?-pushDirection*(defended?.3f:.65f):0);
            target.Illustration.SetHitPose(bodyHit?pushDirection*(defended?.2f:.55f+step*.08f):0);
            if(defeated)target.Illustration.SetDefeat(.12f,pushDirection);
            if(physicalHit)target.Illustration.color=Color.Lerp(targetColor,defended?BattleScreen.Gold:BattleScreen.Paper,defended?.28f:.62f);
            feedback.Impact(targetPoint,impactTint,weightRank,0,victim.parent.lossyScale.y,melee,defended,support,poisonTick,worldDirection);
            floatingValue.rectTransform.localScale=Vector3.one*(1.12f+step*.025f);
            for(int i=0;i<comboWaves.Length;i++)
            {
                var wave=comboWaves[i];wave.gameObject.SetActive(i<waveCount);if(i>=waveCount)continue;
                wave.rectTransform.position=targetPoint;wave.rectTransform.sizeDelta=Vector2.one*(50+visualRank*5);
                wave.color=new Color(tint.r,tint.g,tint.b,.12f+visualRank*.1f);
            }
            for(int i=0;i<comboSparks.Length;i++)
            {
                var spark=comboSparks[i];spark.gameObject.SetActive(i<sparkCount);if(i>=sparkCount)continue;
                float angle=i*Mathf.PI*2/sparkCount+.3f;
                spark.rectTransform.position=targetPoint+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*28*victim.lossyScale.y;
                spark.rectTransform.localScale=Vector3.one*(.6f+tier*.3f);spark.color=tint;
            }
            // Outcome changes the victim's pose, never the attacker's timing.
            // Applied HP loss is clamped on overkill, so it must not drive action speed either.
            float contactHold=physicalHit&&!poisonTick?.025f+step*.014f:support?.018f:0;
            yield return Tween(contactHold,t=>{});
            float reactionDuration=combo?Mathf.Max(action.PassiveName!=null?.58f:comboImpactDuration,.32f+tier*.035f):.29f;
            const float returnDuration=.16f;
            float returnTail=source==victim?returnDuration:Mathf.Clamp(travelDuration-release,0,returnDuration);
            float returnOverlap=returnDuration-returnTail;
            Vector3 away=source!=null?source.localPosition:Vector3.zero,awayScale=source!=null?source.localScale:Vector3.one;
            Quaternion awayRotation=source!=null?source.localRotation:Quaternion.identity;
            void Return(float progress)
            {
                if(source==null)return;
                float p=1-Mathf.Pow(1-Mathf.Clamp01(progress),3);
                source.localPosition=Vector3.Lerp(away,sourceHome,p);source.localRotation=Quaternion.Slerp(awayRotation,sourceRotation,p);source.localScale=Vector3.Lerp(awayScale,sourceScale,p);
                actor.Illustration.SetCombatPose(direction*poseStrength*(1-p));
            }
            bool defeatSoundPlayed=false;
            yield return Tween(reactionDuration,t=>
            {
                if(chainVfx)
                {
                    for(int i=0;i<comboWaves.Length&&i<waveCount;i++)
                    {
                        float progress=Mathf.Clamp01((t-i*.2f)/(1-i*.2f));var wave=comboWaves[i];
                        wave.rectTransform.position=targetPoint;wave.rectTransform.sizeDelta=Vector2.one*Mathf.Lerp(50+visualRank*5,85+visualRank*45,progress);
                        wave.color=new Color(tint.r,tint.g,tint.b,(1-progress)*(.12f+visualRank*.1f));
                    }
                    for(int i=0;i<comboSparks.Length&&i<sparkCount;i++)
                    {
                        float angle=i*Mathf.PI*2/sparkCount+.3f;var spark=comboSparks[i];
                        spark.rectTransform.position=targetPoint+new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*Mathf.Lerp(28,75+tier*30,Ease(t))*victim.lossyScale.y;
                        spark.rectTransform.localScale=Vector3.one*(1-t)*(.6f+tier*.3f);
                        spark.color=new Color(tint.r,tint.g,tint.b,1-t);
                    }
                    if(combo&&chainCaption!=null){var captionColor=chainCaption.color;captionColor.a=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.55f)/.45f));chainCaption.color=captionColor;chainCaption.rectTransform.anchoredPosition=new Vector2(0,160+8*t);}
                }
                float drive=t<.24f?Mathf.Lerp(.3f,1,1-Mathf.Pow(1-t/.24f,3)):Mathf.Lerp(1,0,Fade((t-.24f)/.76f));
                float settle=t>.7f?Mathf.Sin((t-.7f)/.3f*Mathf.PI)*.05f:0;
                if(bodyHit)
                {
                    float compression=Mathf.Exp(-t*11);
                    Pose(victim,targetHome,targetScale,targetRotation,new Vector3(pushDirection*recoil*(drive-settle),poisonTick?0:Mathf.Sin(t*Mathf.PI)*Mathf.Min(10,3+step*1.5f),0),-pushDirection*bend*drive,
                        new Vector2(1+hitSquash*.77f*compression,1-hitSquash*compression));
                    target.Illustration.SetCombatPose(-pushDirection*(defended?.3f:.65f)*(1-t));
                    target.Illustration.SetHitPose(pushDirection*(defended?.2f:.55f+step*.08f)*drive);
                }
                else
                {
                    float lift=Mathf.Sin(t*Mathf.PI);
                    Pose(victim,targetHome,targetScale,targetRotation,new Vector3(0,support?lift*(4+step):0,0),0,new Vector2(1-lift*.025f,1+lift*.04f));
                }
                if(defeated)
                {
                    float fall=Fade(Mathf.Clamp01(t/.92f));
                    Pose(victim,targetHome,targetScale,targetRotation,new Vector3(pushDirection*(recoil*drive+14*fall),-8*fall,0),-pushDirection*(bend*drive+25*fall),
                        new Vector2(1+.06f*fall,1-.08f*fall));
                    target.Illustration.SetDefeat(Mathf.Lerp(.12f,1,fall),pushDirection);
                    if(t>=.18f&&!defeatSoundPlayed){feedback.DefeatSound(combatVolume);defeatSoundPlayed=true;}
                }
                if(source!=null&&source!=victim&&!melee)
                {
                    Pose(source,sourceHome,sourceScale,sourceRotation,Vector3.zero,-direction*strikeLean*.45f*(1-Fade(t)),Vector2.one);
                    actor.Illustration.SetCombatPose(direction*castRelease*(1-Fade(t)));
                }
                // Preserve the full 160 ms return curve; overlap only the tail of the hit reaction.
                // Melee release + remaining return now matches projectile travel at the same rank.
                if(melee&&source!=null&&source!=victim)
                    Return((t*reactionDuration-(reactionDuration-returnOverlap))/returnDuration);
                target.Illustration.color=Color.Lerp(targetColor,defended?BattleScreen.Gold:BattleScreen.Paper,Mathf.Exp(-t*10)*(physicalHit?(defended?.28f:.62f):.18f));
                feedback.Impact(targetPoint,impactTint,weightRank,t,victim.parent.lossyScale.y,melee,defended,support,poisonTick,worldDirection);
                if(defeated&&t>.22f)feedback.Defeat(targetPoint,tint,Mathf.Clamp01((t-.22f)/.78f),victim.parent.lossyScale.y);
                if(impact!=null) { impact.rectTransform.localScale=Vector3.one*Mathf.Lerp(defended?1:.7f,defended?1.18f:1.4f,t);impact.color=new Color(impactTint.r,impactTint.g,impactTint.b,1-t); }
                if(floatingValue!=null) floatingValue.rectTransform.position=targetPoint+Vector3.up*(95+35*t);
                floatingValue.rectTransform.localScale=Vector3.one*Mathf.Lerp(1.12f+step*.025f,1,Mathf.Clamp01(t*4));
            });
            feedback.Hide();
            HideComboVfx();
            if(chainCaption!=null)chainCaption.gameObject.SetActive(false);
            Pose(victim,targetHome,targetScale,targetRotation,Vector3.zero,0,Vector2.one);target.Illustration.color=targetColor;target.Illustration.SetCombatPose(0);target.Illustration.SetHitPose(0);
            if(defeated)
            {
                // Completed defeat is persistent presentation state; cancellation of a later action must not revive its silhouette.
                target.Illustration.SetDefeat(1,pushDirection);defeats[target.Illustration]=1;target.Group.alpha=.35f;
            }
            if(melee&&source!=null)
            {
                yield return Tween(returnTail,t=>Return((returnOverlap+t*returnTail)/returnDuration));
            }
            yield return Tween(.17f,t=> { if(floatingGroup!=null) floatingGroup.alpha=1-t; });
            impact.gameObject.SetActive(false);floatingValue.gameObject.SetActive(false);
        }
        void Remember(BattleIllustration graphic)
        {
            if(!positions.ContainsKey(graphic.rectTransform)) positions.Add(graphic.rectTransform,graphic.rectTransform.localPosition);
            if(!colors.ContainsKey(graphic)) colors.Add(graphic,graphic.color);
            if(!scales.ContainsKey(graphic.rectTransform))scales.Add(graphic.rectTransform,graphic.rectTransform.localScale);
            if(!rotations.ContainsKey(graphic.rectTransform))rotations.Add(graphic.rectTransform,graphic.rectTransform.localRotation);
            if(!poses.ContainsKey(graphic))poses.Add(graphic,graphic.CombatPose);
            if(!hitPoses.ContainsKey(graphic))hitPoses.Add(graphic,graphic.HitPose);
            if(!defeats.ContainsKey(graphic))defeats.Add(graphic,graphic.DefeatProgress);
        }
        static void Pose(RectTransform body,Vector3 home,Vector3 scale,Quaternion rotation,Vector3 offset,float lean,Vector2 stretch)
        {
            // Keep feet anchored even with a top-left UI pivot or mirrored formation scale.
            Vector3 feet=new Vector3(body.rect.center.x,body.rect.yMin+body.rect.height*.08f,0);
            body.localScale=Vector3.Scale(scale,new Vector3(stretch.x,stretch.y,1));body.localRotation=rotation*Quaternion.Euler(0,0,lean);
            body.localPosition=home+offset+rotation*Vector3.Scale(feet,scale)-body.localRotation*Vector3.Scale(feet,body.localScale);
        }
        static float Ease(float t)=>t*t*(3-2*t);
        static float Fade(float t){t=Mathf.Clamp01(t);return t*t*t*(t*(t*6-15)+10);}
        static IEnumerator Tween(float duration,Action<float> apply)
        {
            for(float elapsed=0;elapsed<duration;elapsed+=Time.unscaledDeltaTime) { apply(Mathf.Clamp01(elapsed/duration));yield return null; }
            apply(1);
        }
        public void Cancel()
        {
            HideTurnStart();HideComboVfx();
            foreach(var item in positions) if(item.Key!=null) item.Key.localPosition=item.Value;positions.Clear();
            foreach(var item in colors) if(item.Key!=null) item.Key.color=item.Value;colors.Clear();
            foreach(var item in scales)if(item.Key!=null)item.Key.localScale=item.Value;scales.Clear();
            foreach(var item in rotations)if(item.Key!=null)item.Key.localRotation=item.Value;rotations.Clear();
            foreach(var item in poses)if(item.Key!=null)item.Key.SetCombatPose(item.Value);poses.Clear();
            foreach(var item in hitPoses)if(item.Key!=null)item.Key.SetHitPose(item.Value);hitPoses.Clear();
            foreach(var item in defeats)if(item.Key!=null)item.Key.SetDefeat(item.Value);defeats.Clear();
            feedback?.Cancel();
            if(comboAudio!=null)comboAudio.Stop();
            if(projectile!=null) projectile.gameObject.SetActive(false);
            if(impact!=null) { impact.rectTransform.localScale=Vector3.one;impact.gameObject.SetActive(false); }
            if(floatingValue!=null) floatingValue.gameObject.SetActive(false);
            if(floatingValue!=null&&floatingFontSize>0)floatingValue.fontSize=floatingFontSize;
            if(floatingValue!=null)floatingValue.rectTransform.localScale=Vector3.one;
            if(chainCaption!=null)chainCaption.gameObject.SetActive(false);
        }
        void OnDisable()
        {
            Cancel();feedback?.Dispose();feedback=null;
            if(comboTone!=null){Destroy(comboTone);comboTone=null;}
        }
        void OnDestroy(){feedback?.Dispose();if(comboTone!=null)Destroy(comboTone);}
    }
}





