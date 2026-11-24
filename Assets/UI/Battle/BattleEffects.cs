using System;
using System.Collections;
using System.Collections.Generic;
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
        public bool IsTurnStartPlaying {get;private set;}
        [SerializeField] BattleIllustration projectile, impact;
        [SerializeField] TMP_Text floatingValue;
        [SerializeField] CanvasGroup floatingGroup;
        readonly Dictionary<RectTransform, Vector3> positions = new Dictionary<RectTransform, Vector3>();
        readonly Dictionary<BattleIllustration, Color> colors = new Dictionary<BattleIllustration, Color>();
        public void Configure(BattleIllustration travel, BattleIllustration hit, TMP_Text value, CanvasGroup group)
        { projectile=travel;impact=hit;floatingValue=value;floatingGroup=group;Cancel(); }
        public void ConfigureTurnStart(DrawCard[] cards,CanvasGroup banner,TMP_Text number)
        {drawCards=cards;turnBanner=banner;turnNumber=number;HideTurnStart();}
        public IEnumerator PlayTurnStart(BattleScreen.UnitView[] heroes,BattleState state)
        {
            Cancel();if(turnBanner==null||drawCards.Length<heroes.Length*BattleState.HandSize)yield break;
            IsTurnStartPlaying=true;turnNumber.text=state.Turn+"턴";turnBanner.gameObject.SetActive(true);turnBanner.alpha=0;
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
                turnBanner.alpha=elapsed<.18f?Mathf.SmoothStep(0,1,elapsed/.18f):elapsed<.65f?1:1-Mathf.SmoothStep(0,1,(elapsed-.65f)/.25f);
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
            foreach(var card in drawCards)if(card?.Root!=null){card.Group.alpha=0;card.Root.gameObject.SetActive(false);}
        }
        public IEnumerator Play(BattleAction[] actions, BattleScreen.UnitView[] heroes, BattleScreen.UnitView[] enemies, BattleState state, TMP_Text hint)
        {
            foreach(var action in actions)
            {
                var targets=action.EnemyTarget?enemies:heroes;
                if(action.TargetIndex<0||action.TargetIndex>=targets.Length) continue;
                var target=targets[action.TargetIndex];
                if(target.Illustration==null) continue;
                var actors=action.EnemyActor?enemies:heroes;
                var actor=action.ActorIndex>=0&&action.ActorIndex<actors.Length?actors[action.ActorIndex]:null;
                string actorName=actor!=null?actor.Name.text:target.Name.text;
                hint.text=actorName+" · "+action.Name;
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
            bool melee=action.Effect==BattleEffect.Slash||action.Effect==BattleEffect.Counter;
            if(source!=null)
            {
                yield return Tween(.13f,t=> { if(source!=null) source.localPosition=sourceHome+Vector3.up*(Mathf.Sin(t*Mathf.PI)*12); });
            }
            if(melee&&source!=null)
            {
                Vector3 displacement=targetPoint-startPoint;displacement.x-=Mathf.Sign(displacement.x)*100*source.lossyScale.y;
                Vector3 local=source.parent.InverseTransformVector(displacement);
                yield return Tween(.23f,t=> { if(source!=null) source.localPosition=sourceHome+local*Ease(t); });
            }
            else if(action.Effect!=BattleEffect.Poison)
            {
                projectile.Kind=action.Effect==BattleEffect.Arrow?BattleIllustration.IllustrationKind.Arrow:BattleIllustration.IllustrationKind.Orb;
                projectile.color=tint;projectile.gameObject.SetActive(true);
                projectile.rectTransform.sizeDelta=action.Effect==BattleEffect.Arrow?new Vector2(70,38):new Vector2(92,92);
                projectile.rectTransform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(targetPoint.y-startPoint.y,targetPoint.x-startPoint.x)*Mathf.Rad2Deg);
                yield return Tween(.3f,t=> { if(projectile!=null) projectile.rectTransform.position=Vector3.Lerp(startPoint,targetPoint,Ease(t))+Vector3.up*(Mathf.Sin(t*Mathf.PI)*32); });
                projectile.gameObject.SetActive(false);
            }
            impact.Kind=melee?BattleIllustration.IllustrationKind.Slash:action.Effect==BattleEffect.Shield?BattleIllustration.IllustrationKind.Shield:BattleIllustration.IllustrationKind.Burst;
            impact.color=tint;impact.rectTransform.position=targetPoint;impact.rectTransform.localRotation=Quaternion.identity;
            impact.rectTransform.sizeDelta=new Vector2(140,140);impact.gameObject.SetActive(true);
            string value=action.Damage>0?"−"+action.Damage:action.Shield>0?"보호막 +"+action.Shield:action.Absorbed>0?"방어":action.Status??"";
            if(action.Damage>0&&action.Status!=null) value+="\n<size=22>"+action.Status+"</size>";
            floatingValue.text=value;floatingValue.color=tint;floatingValue.rectTransform.position=targetPoint+Vector3.up*95;
            floatingValue.gameObject.SetActive(true);floatingGroup.alpha=1;
            target.Health.text=$"{action.HealthAfter}<size=16> / {maximum}</size>";
            float oldFill=target.HealthFill.anchorMax.x;float endFill=(float)action.HealthAfter/maximum;
            target.Status.text=action.BlockAfter>0?"보호막 "+action.BlockAfter:action.Status??"";
            yield return Tween(.24f,t=>
            {
                if(victim!=null) victim.localPosition=targetHome+(action.Damage>0?Vector3.right*Mathf.Sin(t*Mathf.PI*6)*(1-t)*10:Vector3.zero);
                if(target.Illustration!=null) target.Illustration.color=Color.Lerp(targetColor,Color.white,Mathf.Sin(t*Mathf.PI)*.8f);
                if(target.HealthFill!=null) { target.HealthFill.anchorMax=new Vector2(Mathf.Lerp(oldFill,endFill,Ease(t)),1);target.HealthFill.offsetMax=Vector2.zero; }
                if(impact!=null) { impact.rectTransform.localScale=Vector3.one*Mathf.Lerp(.7f,1.4f,t);impact.color=new Color(tint.r,tint.g,tint.b,1-t); }
                if(floatingValue!=null) floatingValue.rectTransform.position=targetPoint+Vector3.up*(95+35*t);
            });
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
        static IEnumerator Tween(float duration,Action<float> apply)
        {
            for(float elapsed=0;elapsed<duration;elapsed+=Time.unscaledDeltaTime) { apply(Mathf.Clamp01(elapsed/duration));yield return null; }
            apply(1);
        }
        public void Cancel()
        {
            HideTurnStart();
            foreach(var item in positions) if(item.Key!=null) item.Key.localPosition=item.Value;positions.Clear();
            foreach(var item in colors) if(item.Key!=null) item.Key.color=item.Value;colors.Clear();
            if(projectile!=null) projectile.gameObject.SetActive(false);
            if(impact!=null) { impact.rectTransform.localScale=Vector3.one;impact.gameObject.SetActive(false); }
            if(floatingValue!=null) floatingValue.gameObject.SetActive(false);
        }
        void OnDisable()=>Cancel();
    }
}





