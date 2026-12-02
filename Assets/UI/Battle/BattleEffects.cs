using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace ProjectLC.Battle
{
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
        AudioSource comboAudio;
        AudioClip comboTone;
        public bool IsTurnStartPlaying {get;private set;}
        public void BeginChain(){ChainLength=0;ComboLevel=0;comboTonePending=false;counterFollowups=0;}
        void SetChainLength(int length){ChainLength=length;ComboLevel=length>1?Mathf.Clamp(length-1,1,5):0;}
        void PlayComboTone()
        {
            if(comboAudio==null){comboAudio=GetComponent<AudioSource>();if(comboAudio==null)comboAudio=gameObject.AddComponent<AudioSource>();comboAudio.playOnAwake=false;comboAudio.spatialBlend=0;}
            if(comboTone==null)
            {
                const int rate=22050;var samples=new float[rate/4];
                for(int i=0;i<samples.Length;i++){float time=(float)i/rate;float note=time<.08f?523.25f:time<.16f?659.25f:783.99f;float local=time<.16f?time%.08f:time-.16f;float length=time<.16f?.08f:.09f;float envelope=Mathf.Min(Mathf.Clamp01(local/.005f),Mathf.Clamp01((length-local)/.025f));samples[i]=Mathf.Sin(local*note*Mathf.PI*2)*envelope*.16f;}
                comboTone=AudioClip.Create("CardCombo",samples.Length,1,rate,false);comboTone.SetData(samples,0);
            }
            int tier=Mathf.Max(1,ComboLevel);comboAudio.pitch=1+(tier-1)*.12f;comboAudio.PlayOneShot(comboTone,comboVolume*(.65f+tier*.1f));
        }
        [SerializeField] BattleIllustration projectile, impact;
        [SerializeField] TMP_Text floatingValue;
        [SerializeField] CanvasGroup floatingGroup;
        TMP_Text chainCaption;
        float floatingFontSize;
        readonly Dictionary<RectTransform, Vector3> positions = new Dictionary<RectTransform, Vector3>();
        readonly Dictionary<BattleIllustration, Color> colors = new Dictionary<BattleIllustration, Color>();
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
            if(source!=null)
            {
                yield return Tween(.13f,t=> { if(source!=null) source.localPosition=sourceHome+Vector3.up*(Mathf.Sin(t*Mathf.PI)*12); });
            }
            if(melee&&source!=null)
            {
                Vector3 displacement=targetPoint-startPoint;displacement.x-=Mathf.Sign(displacement.x)*100*source.lossyScale.y;
                Vector3 local=source.parent.InverseTransformVector(displacement);
                yield return Tween(combo?.23f-tier*.025f:.23f,t=> { if(source!=null) source.localPosition=sourceHome+local*Ease(t); });
            }
            else if(action.Effect!=BattleEffect.Poison)
            {
                projectile.Kind=action.Effect==BattleEffect.Arrow?BattleIllustration.IllustrationKind.Arrow:BattleIllustration.IllustrationKind.Orb;
                projectile.color=tint;projectile.gameObject.SetActive(true);
                projectile.rectTransform.sizeDelta=(action.Effect==BattleEffect.Arrow?new Vector2(70,38):new Vector2(92,92))*(combo?1+tier*.2f:1);
                projectile.rectTransform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(targetPoint.y-startPoint.y,targetPoint.x-startPoint.x)*Mathf.Rad2Deg);
                yield return Tween(combo?.3f-tier*.035f:.3f,t=> { if(projectile!=null) projectile.rectTransform.position=Vector3.Lerp(startPoint,targetPoint,Ease(t))+Vector3.up*(Mathf.Sin(t*Mathf.PI)*32); });
                projectile.gameObject.SetActive(false);
            }
            bool defended=action.Absorbed>0;
            Color impactTint=defended?BattleScreen.Gold:tint;
            impact.Kind=defended||action.Effect==BattleEffect.Shield?BattleIllustration.IllustrationKind.Shield:melee?BattleIllustration.IllustrationKind.Slash:BattleIllustration.IllustrationKind.Burst;
            impact.color=impactTint;impact.rectTransform.position=targetPoint;impact.rectTransform.localRotation=Quaternion.identity;
            impact.rectTransform.sizeDelta=Vector2.one*140*(combo?1+tier*impactGrowthPerLevel:1);impact.gameObject.SetActive(true);
            string value=defended?"<size=28>방어 "+action.Absorbed+"</size>"+(action.Damage>0?"\n<color=#"+ColorUtility.ToHtmlStringRGB(tint)+">−"+action.Damage+"</color>":"")
                :action.Damage>0?"−"+action.Damage:action.AppliedPower>0?"강화 +"+action.AppliedPower:action.Shield>0?"보호막 +"+action.Shield:action.AppliedCounter>0?"반격 "+action.AppliedCounter:"";
            if(!defended&&action.AppliedPoison>0)value+="\n<size=18>독 +"+action.AppliedPoison+"</size>";
            if(action.AppliedPower>0&&action.Shield>0)value+="\n<size=18>보호막 +"+action.Shield+"</size>";
            if(action.Shield>0&&action.AppliedCounter>0)value+="\n<size=18>반격 "+action.AppliedCounter+"</size>";
            floatingValue.text=value;floatingValue.color=impactTint;floatingValue.rectTransform.position=targetPoint+Vector3.up*95;
            floatingValue.gameObject.SetActive(value.Length>0);floatingGroup.alpha=1;
            target.Health.text=$"{action.HealthAfter}<size=16> / {maximum}</size>";
            target.SetHealth((float)action.HealthAfter/maximum,true);
            if(action.HealthAfter>0)target.SetShield(action.BlockAfter,maximum,true);else target.ClearShield();
            target.SyncStatusAura(action.HealthAfter>0&&(action.BlockAfter>0||action.OtherBuffAfter),action.HealthAfter>0&&action.DebuffAfter);
            if(action.HealthAfter>0)target.ShowStatusAura(action.Shield>0||action.AppliedPower>0||action.AppliedCounter>0,
                action.AppliedMark||action.AppliedVulnerable>0||action.AppliedPoison>0);
            else target.ClearStatusAura();
            target.Status.text=action.BlockAfter>0?"보호막 "+action.BlockAfter:"";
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
            for(int i=0;i<comboWaves.Length;i++)comboWaves[i].gameObject.SetActive(i<waveCount);
            for(int i=0;i<comboSparks.Length;i++)comboSparks[i].gameObject.SetActive(i<sparkCount);
            yield return Tween(combo?Mathf.Max(action.PassiveName!=null?.58f:comboImpactDuration,.32f+tier*.035f):.24f,t=>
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
                if(victim!=null) victim.localPosition=targetHome+((action.Damage>0||defended)?Vector3.right*Mathf.Sin(t*Mathf.PI*(combo?8:6))*(1-t)*(defended&&action.Damage==0?4:combo?10+tier*4:10):Vector3.zero);
                if(target.Illustration!=null) target.Illustration.color=Color.Lerp(targetColor,defended?BattleScreen.Gold:Color.white,Mathf.Sin(t*Mathf.PI)*(defended?.45f:.8f));
                if(impact!=null) { impact.rectTransform.localScale=Vector3.one*Mathf.Lerp(defended?1:.7f,defended?1.18f:1.4f,t);impact.color=new Color(impactTint.r,impactTint.g,impactTint.b,1-t); }
                if(floatingValue!=null) floatingValue.rectTransform.position=targetPoint+Vector3.up*(95+35*t);
            });
            HideComboVfx();
            if(chainCaption!=null)chainCaption.gameObject.SetActive(false);
            if(victim!=null) victim.localPosition=targetHome;if(target.Illustration!=null) target.Illustration.color=targetColor;
            if(action.HealthAfter==0) target.Group.alpha=.35f;
            if(melee&&source!=null)
            {
                var away=source.localPosition;yield return Tween(.2f,t=> { if(source!=null) source.localPosition=Vector3.Lerp(away,sourceHome,Ease(t)); });
            }
            yield return Tween(.17f,t=> { if(floatingGroup!=null) floatingGroup.alpha=1-t; });
            impact.gameObject.SetActive(false);floatingValue.gameObject.SetActive(false);
        }
        void Remember(BattleIllustration graphic)
        {
            if(!positions.ContainsKey(graphic.rectTransform)) positions.Add(graphic.rectTransform,graphic.rectTransform.localPosition);
            if(!colors.ContainsKey(graphic)) colors.Add(graphic,graphic.color);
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
            if(projectile!=null) projectile.gameObject.SetActive(false);
            if(impact!=null) { impact.rectTransform.localScale=Vector3.one;impact.gameObject.SetActive(false); }
            if(floatingValue!=null) floatingValue.gameObject.SetActive(false);
            if(floatingValue!=null&&floatingFontSize>0)floatingValue.fontSize=floatingFontSize;
            if(chainCaption!=null)chainCaption.gameObject.SetActive(false);
        }
        void OnDisable()=>Cancel();
        void OnDestroy(){if(comboTone!=null)Destroy(comboTone);}
    }
}





