using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectLC.Battle
{
    // Statics are parsed colors only (no Unity object references); keeping them across Play Mode sessions is intended.
    [DisallowMultipleComponent, Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BattleScreen : MonoBehaviour
    {
        [Serializable] public sealed class UnitView
        {
            public UnityEngine.UI.Button Button;
            public TMP_Text Name, Health, Status, Intent;
            public RectTransform HealthFill;
            public CanvasGroup Group;
            public UnityEngine.UI.Image Selection;
            public BattleIllustration Illustration;
            BattleHealthBar healthBar;
            BattleShieldBar shieldBar;
            BattleStatusAura statusAura;
            public void SetHealth(float value, bool animateDamage = false)
            {
                if (healthBar == null) healthBar = BattleHealthBar.Attach(HealthFill);
                if (healthBar != null) healthBar.SetValue(value, animateDamage);
            }
            public void ClearHealthTrail() { if (healthBar != null) healthBar.ClearTrail(); }
            public void SetShield(int amount,int maximum,bool animateLoss=false)
            {
                if(shieldBar==null)shieldBar=BattleShieldBar.Attach(HealthFill);
                shieldBar.SetValue(amount,maximum,animateLoss);
            }
            public void ClearShield() { if(shieldBar!=null)shieldBar.Clear(); }
            public void ShowStatusAura(bool buff,bool debuff)
            {
                if(!buff&&!debuff)return;
                if(statusAura==null)statusAura=BattleStatusAura.Attach(Illustration.rectTransform);
                statusAura.Apply(buff,debuff);
            }
            public void SyncStatusAura(BattleUnit unit)
            {
                SyncStatusAura(unit.IsAlive&&(unit.Power>0||unit.Block>0||unit.Counter>0),
                    unit.IsAlive&&(unit.Marked||unit.Vulnerable>0||unit.Poison>0));
            }
            public void SyncStatusAura(bool buff,bool debuff)
            {
                if(statusAura==null&&(buff||debuff))statusAura=BattleStatusAura.Attach(Illustration.rectTransform);
                if(statusAura!=null)statusAura.Synchronize(buff,debuff);
            }
            public void ClearStatusAura() { if(statusAura!=null)statusAura.Clear(); }
        }
        [Serializable] public sealed class CardView
        {
            public GameObject Root;
            public UnityEngine.UI.Button Play, Exchange;
            public TMP_Text Name, Cost, Type, Description, Combo;
            public UnityEngine.UI.Image Accent;
            public UnityEngine.UI.Outline Outline;
            public BattleIllustration Icon;
            public BattleCardInput Input;
            BattleChainFrame chainFrame;
            public void SetChain(int length,bool boosted,Color? ownTint=null)
            {
                if(Combo!=null)
                {
                    var rect=Combo.rectTransform;rect.sizeDelta=new Vector2(rect.sizeDelta.x,62);Combo.lineSpacing=-3;
                    var strip=Play.transform.Find("ComboStrip") as RectTransform;if(strip!=null)strip.sizeDelta=new Vector2(strip.sizeDelta.x,64);
                    Description.rectTransform.anchoredPosition=new Vector2(Description.rectTransform.anchoredPosition.x,-193);
                    Icon.rectTransform.anchoredPosition=new Vector2(Icon.rectTransform.anchoredPosition.x,-196);
                }
                if(chainFrame==null)chainFrame=BattleChainFrame.Attach((RectTransform)Play.transform);
                chainFrame.SetLevel(length,boosted,ownTint);
            }
        }
        [Serializable] public sealed class QueueView
        {
            public UnityEngine.UI.Button Button;
            public TMP_Text Name, Cost, Target, Combo, Link;
            TMP_Text chainLabel;
            BattleChainFrame chainFrame;
            public void SetChain(int length,float percent,bool boosted,bool applied,bool starter=false,Color? ownTint=null)
            {
                if(chainFrame==null)chainFrame=BattleChainFrame.Attach((RectTransform)Button.transform);
                chainFrame.SetLevel(length,applied,starter?ownTint:null);
                if(chainLabel==null)
                {
                    var child=Button.transform.Find("ChainLevelLabel");
                    var go=child!=null?child.gameObject:new GameObject("ChainLevelLabel",typeof(RectTransform),typeof(TextMeshProUGUI));
                    var rect=(RectTransform)go.transform;rect.SetParent(Button.transform,false);
                    rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(12,-68);rect.sizeDelta=new Vector2(98,64);
                    chainLabel=go.GetComponent<TextMeshProUGUI>();chainLabel.font=Name.font;chainLabel.fontSharedMaterial=Name.fontSharedMaterial;
                    chainLabel.fontSize=20;chainLabel.fontStyle=FontStyles.Bold;chainLabel.alignment=TextAlignmentOptions.Left;chainLabel.raycastTarget=false;
                    chainLabel.lineSpacing=-3;
                }
                chainLabel.gameObject.SetActive(applied);
                chainLabel.color=BattleChainFrame.TintFor(length,starter?ownTint:null);
                chainLabel.fontSize=starter&&length>1?18:20;
                chainLabel.text=!applied?"":(starter?(length<=1?"연계 시작":"시작 "+length+"연계"):(length<=1?"연계 카드":length+"연계"))+"\n<size=14>"+(percent>0?"+"+percent.ToString("0.#")+"% 강화":length==1?"1연계 · 기본":"기본 효과")+"</size>";
                if(Combo!=null)
                {
                    var rect=Combo.rectTransform;rect.anchoredPosition=new Vector2(110,-68);rect.sizeDelta=new Vector2(112,64);
                    Combo.fontSize=21;
                    Combo.lineSpacing=-4;
                }
            }
            public BattleIllustration[] ChainPips=Array.Empty<BattleIllustration>();
            public UnityEngine.UI.Image ChainRail,LinkGlow;
            public UnityEngine.UI.Image Accent;
            public UnityEngine.UI.Outline Outline;
            public CanvasGroup Group;
            public BattleCardInput Input;
        }
        [Serializable] public sealed class Bindings
        {
            public TMP_Text Wave, Turn, Energy, Hint, EndTurnLabel;
            public UnityEngine.UI.Button EndTurn, Restart, Rules, Catalog, Cancel, Background, Preparation;
            public UnitView[] Heroes, Enemies;
            public CardView[] Cards;
            public QueueView[] QueueCards;
            public RectTransform HandTray, QueueDropArea, QueueContent;
            public CanvasGroup HandGroup;
            public Canvas HandCanvas;
            public ScrollRect QueueScroll;
            public BattleEffects Effects;
            public BattleAimArrow AimArrow;
            public TMP_Text QueueCount;
            public CanvasGroup MainContent;
            public GameObject Modal;
            public TMP_Text ModalTitle, ModalBody;
            public UnityEngine.UI.Button ModalClose;
            public RectTransform ModalContent;
            public ScrollRect ModalScroll;
            public UnityEngine.UI.Button[] ModalOptions;
            public TMP_Text[] ModalOptionLabels;
            public UnityEngine.UI.Image[] RouteNodes;
        }
        // Render() asks for the same handful of hex colors every call; parse each string once.
        // Declared before the color fields below because static initializers run in source order.
        static readonly Dictionary<string,Color> hexColors=new Dictionary<string,Color>();
        public static readonly Color Gold=Hex("D7B778"),Paper=Hex("ECE6D8"),Muted=Hex("ACB8B5");
        public static readonly Color[] HeroColors={Hex("DAA07B"),Hex("8CC5AA"),Hex("B7A4DD")};
        [SerializeField] Bindings view;
        readonly List<KeyValuePair<UnityEngine.UI.Button,UnityAction>> listeners=new List<KeyValuePair<UnityEngine.UI.Button,UnityAction>>();
        readonly List<string> visibleCards=new List<string>();
        BattleState state;
        BattlePlan plan;
        int activeHero,selectedQueued=-1,focusedEnemy=-1,hoveredQueue=-1;
        string exchangeCard,pendingCard;
        bool retargeting,draggingCard;
        BattleCard[] exchangeOptions=Array.Empty<BattleCard>();
        GameObject focusBeforeModal;
        Coroutine resolution,handMotion;
        bool handVisible;
        // Last forecast Render() displayed, reused by hover-only refreshes.
        BattleForecast shownForecast;
        BattleState shownState;
        int shownQueued=-1,shownEnergy;
        bool focusOnly;
        readonly HashSet<int> related=new HashSet<int>();
        readonly Stack<int> relatedWork=new Stack<int>();
        public BattleState State=>state;
        public BattlePlan Plan=>plan;
        public int ActiveHero=>activeHero;
        public bool IsPresenting {get;private set;}
        public bool HandVisible=>handVisible;
        public string SelectedCard=>pendingCard??(plan!=null&&selectedQueued>=0&&selectedQueued<plan.Cards.Count?plan.Cards[selectedQueued].CardId:null);
        public bool ModalOpen=>view!=null&&view.Modal!=null&&view.Modal.activeSelf;
        public void Configure(Bindings bindings)=>view=bindings;
        public static Color Hex(string value)
        {
            if(value!=null&&hexColors.TryGetValue(value,out var cached))return cached;
            ColorUtility.TryParseHtmlString("#"+value,out var color);if(value!=null)hexColors[value]=color;return color;
        }
        void OnEnable()
        {
            if(view==null||view.EndTurn==null||view.HandTray==null) return;
            bool fresh=state==null;if(fresh)state=new BattleState(loadout:BattleSetup.Selected);if(plan==null)plan=new BattlePlan(state);
            Listen(view.EndTurn,Advance);Listen(view.Restart,Restart);Listen(view.Rules,ShowRules);Listen(view.Catalog,ShowCatalog);
            Listen(view.Preparation,OpenPreparation);Listen(view.Cancel,HideHand);Listen(view.Background,HideHand);Listen(view.ModalClose,CloseModal);
            for(int i=0;i<view.Cards.Length;i++) {int index=i;Listen(view.Cards[i].Play,()=>SelectCardAt(index));Listen(view.Cards[i].Exchange,()=>ShowExchange(index));}
            for(int i=0;i<view.QueueCards.Length;i++) {int index=i;Listen(view.QueueCards[i].Button,()=>SelectQueued(index));}
            for(int i=0;i<view.Heroes.Length;i++) {int index=i;Listen(view.Heroes[i].Button,()=>SelectTarget(false,index));}
            for(int i=0;i<view.Enemies.Length;i++) {int index=i;Listen(view.Enemies[i].Button,()=>SelectTarget(true,index));}
            for(int i=0;i<view.ModalOptions.Length;i++) {int index=i;Listen(view.ModalOptions[i],()=>ChooseExchange(index));}
            handVisible=false;view.HandTray.anchoredPosition=new Vector2(0,-440);view.HandGroup.alpha=0;if(view.HandCanvas!=null)view.HandCanvas.enabled=false;Render();
            if(fresh||state.Phase==BattlePhase.Reward)StartTurnSequence();
        }
        void OnDisable()
        {
            CancelResolution();if(handMotion!=null) StopCoroutine(handMotion);handMotion=null;
            foreach(var entry in listeners) if(entry.Key!=null) entry.Key.onClick.RemoveListener(entry.Value);
            listeners.Clear();selectedQueued=-1;handVisible=false;
            if(view!=null&&view.HandTray!=null) {view.HandTray.anchoredPosition=new Vector2(0,-440);view.HandGroup.alpha=0;if(view.HandCanvas!=null)view.HandCanvas.enabled=false;CloseModal();}
        }
        void Listen(UnityEngine.UI.Button button,UnityAction action) {if(button==null)return;button.onClick.AddListener(action);listeners.Add(new KeyValuePair<UnityEngine.UI.Button,UnityAction>(button,action));}
        void Update()
        {
            var keyboard=Keyboard.current;if(keyboard==null||state==null||IsPresenting)return;
            if(keyboard.escapeKey.wasPressedThisFrame) {if(ModalOpen)CloseModal();else HideHand();}
            if(ModalOpen)return;
            UpdateAim();
            if(!handVisible)return;
            if(keyboard.digit1Key.wasPressedThisFrame)SelectCardAt(0);
            else if(keyboard.digit2Key.wasPressedThisFrame)SelectCardAt(1);
            else if(keyboard.digit3Key.wasPressedThisFrame)SelectCardAt(2);
        }
        public void Restart()
        {
            CancelResolution();state=new BattleState(loadout:BattleSetup.Selected);plan=new BattlePlan(state);activeHero=0;selectedQueued=-1;focusedEnemy=-1;hoveredQueue=-1;
            CloseModal();HideHand();Render();StartTurnSequence();
        }
        public void SelectHero(int index)
        {
            if(IsPresenting||ModalOpen||index<0||index>=3||!state.Heroes[index].IsAlive)return;
            bool wasVisible=handVisible;activeHero=index;hoveredQueue=-1;selectedQueued=-1;focusedEnemy=-1;pendingCard=null;retargeting=false;handVisible=true;
            if(!wasVisible)AnimateHand(true);Render();
        }
        public void HideHand()
        {
            if(IsPresenting)return;
            bool wasVisible=handVisible;handVisible=false;hoveredQueue=-1;selectedQueued=-1;pendingCard=null;retargeting=false;draggingCard=false;
            if(view.AimArrow!=null)view.AimArrow.gameObject.SetActive(false);
            if(wasVisible)AnimateHand(false);else Render(false);
        }
        void AnimateHand(bool show)
        {
            if(view.HandTray==null)return;
            if(handMotion!=null)StopCoroutine(handMotion);
            handMotion=StartCoroutine(MoveHand(show));
        }
        IEnumerator MoveHand(bool show)
        {
            float start=view.HandTray.anchoredPosition.y,end=show?-115:-440;
            bool resetHidden=show&&start<=-350;
            foreach(var slot in view.Cards)slot.Input.BeginHandTransition(resetHidden);
            if(view.HandCanvas!=null)view.HandCanvas.enabled=true;
            view.HandGroup.alpha=1;view.HandGroup.blocksRaycasts=false;
            if(show)view.HandGroup.interactable=true;
            double began=Time.realtimeSinceStartupAsDouble;float duration=show?.3f:.36f;
            while(Time.realtimeSinceStartupAsDouble-began<duration)
            {
                float t=(float)(Time.realtimeSinceStartupAsDouble-began)/duration;
                view.HandTray.anchoredPosition=new Vector2(0,Mathf.Lerp(start,end,t*t*(3-2*t)));yield return null;
            }
            view.HandTray.anchoredPosition=new Vector2(0,end);view.HandGroup.alpha=show?1:0;
            view.HandGroup.interactable=show;view.HandGroup.blocksRaycasts=show;
            if(!show&&view.HandCanvas!=null)view.HandCanvas.enabled=false;
            foreach(var slot in view.Cards)slot.Input.EndHandTransition(show);
            handMotion=null;if(!show)Render(false);
        }        public bool CanQueue(string id)=>!IsPresenting&&!ModalOpen&&plan!=null&&plan.CanAdd(id);
        public bool IsQueueDrop(Vector2 position,Camera camera)=>!IsPresenting&&RectTransformUtility.RectangleContainsScreenPoint(view.QueueDropArea,position,camera);
        public void SelectCardAt(int index)
        {
            if(!handVisible||index<0||index>=visibleCards.Count||IsPresenting||ModalOpen)return;
            string id=visibleCards[index];if(!CanQueue(id))return;var card=state.ResolveCard(id);
            if(card.Target==CardTarget.Enemy||card.Target==CardTarget.Ally)
            {pendingCard=pendingCard==id?null:id;selectedQueued=-1;retargeting=false;Render(false);UpdateAim();}
            else QueueCard(id);
        }
        public void QueueCard(string id,int target=-1)
        {
            if(!CanQueue(id))return;var card=state.ResolveCard(id);
            if(target<0)target=card.Target==CardTarget.Enemy?Array.FindIndex(state.Enemies,e=>e.IsAlive):card.Hero;
            if(!plan.Enqueue(id,target))return;
            pendingCard=null;retargeting=false;draggingCard=false;hoveredQueue=-1;selectedQueued=plan.Cards.Count-1;
            view.AimArrow.gameObject.SetActive(false);Render();view.QueueScroll.horizontalNormalizedPosition=1;
        }
        public void SelectQueued(int index)
        {
            if(IsPresenting||ModalOpen||index<0||index>=plan.Cards.Count)return;
            selectedQueued=index;pendingCard=null;var card=state.ResolveCard(SelectedCard);
            retargeting=card.Target==CardTarget.Enemy||card.Target==CardTarget.Ally;Render(false);UpdateAim();
        }
        public void CancelQueued(int index)
        {
            if(IsPresenting||ModalOpen||!plan.Remove(index))return;
            hoveredQueue=-1;selectedQueued=-1;pendingCard=null;retargeting=false;view.AimArrow.gameObject.SetActive(false);Render();
        }
        public void SelectTarget(bool enemy,int index)
        {
            if(IsPresenting||ModalOpen)return;
            var card=state.ResolveCard(SelectedCard);
            if(card!=null&&(pendingCard!=null||retargeting)&&((enemy&&card.Target==CardTarget.Enemy)||(!enemy&&card.Target==CardTarget.Ally)))
            {
                if(pendingCard!=null)QueueCard(pendingCard,index);
                else if(plan.SetTarget(selectedQueued,index)){retargeting=false;view.AimArrow.gameObject.SetActive(false);Render(false);}
                return;
            }
            if(!enemy)SelectHero(index);else {focusedEnemy=index;HideHand();Render(false);}
        }
        public void BeginCardDrag(string id)
        {
            if(!CanQueue(id))return;
            var c=state.ResolveCard(id);pendingCard=c.Target==CardTarget.Enemy||c.Target==CardTarget.Ally?id:null;
            draggingCard=true;retargeting=false;selectedQueued=-1;UpdateAim();
        }
        public bool TryDropCard(string id,Vector2 position,Camera camera)
        {
            draggingCard=false;if(!CanQueue(id))return false;var c=state.ResolveCard(id);
            var units=c.Target==CardTarget.Enemy||c.Target==CardTarget.AllEnemies?view.Enemies:view.Heroes;
            int count=c.Target==CardTarget.Enemy||c.Target==CardTarget.AllEnemies?state.Enemies.Length:state.Heroes.Length;
            for(int i=0;i<count;i++)
            {
                if(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)units[i].Button.transform,position,camera))
                {int before=plan.Cards.Count;QueueCard(id,i);return plan.Cards.Count>before;}
            }
            if(IsQueueDrop(position,camera))
            {
                if(c.Target==CardTarget.Enemy||c.Target==CardTarget.Ally){pendingCard=id;selectedQueued=-1;Render(false);UpdateAim();}
                else QueueCard(id);
                return true;
            }
            pendingCard=null;view.AimArrow.gameObject.SetActive(false);Render(false);return false;
        }
        void UpdateAim()
        {
            if(view.AimArrow==null)return;
            bool aiming=!IsPresenting&&!ModalOpen&&(pendingCard!=null||retargeting);
            if(view.AimArrow.gameObject.activeSelf!=aiming)view.AimArrow.gameObject.SetActive(aiming);if(!aiming)return;
            var mouse=Mouse.current;if(mouse==null)return;Vector3 from;
            if(pendingCard!=null)
            {
                int slot=visibleCards.IndexOf(pendingCard);
                if(draggingCard||slot<0)from=view.Heroes[activeHero].Illustration.rectTransform.TransformPoint(view.Heroes[activeHero].Illustration.rectTransform.rect.center);
                else {var r=(RectTransform)view.Cards[slot].Root.transform;from=r.TransformPoint(new Vector3(0,r.rect.height));}
            }
            else {var r=(RectTransform)view.QueueCards[selectedQueued].Button.transform;from=r.TransformPoint(r.rect.center);}
            view.AimArrow.SetWorldEndpoints(from,mouse.position.ReadValue(),Gold);
        }
        public void Advance()
        {
            if(IsPresenting||ModalOpen)return;
            if(state.Phase==BattlePhase.Reward){StartTurnSequence();return;}
            if(state.Phase==BattlePhase.Victory||state.Phase==BattlePhase.Defeat) {Restart();return;}
            var queued=plan.Cards.ToArray();pendingCard=null;retargeting=false;view.AimArrow.gameObject.SetActive(false);handVisible=false;AnimateHand(false);selectedQueued=-1;IsPresenting=true;
            view.MainContent.blocksRaycasts=false;view.EndTurnLabel.text="행동 중";
            view.Effects.BeginChain();resolution=StartCoroutine(Resolve(queued));
        }
        IEnumerator Resolve(QueuedCard[] queued)
        {
            while(handMotion!=null)yield return null;
            view.MainContent.interactable=false;
            var forecast=new BattleForecast(state,queued);
            int i=0;
            for(;i<queued.Length&&state.Phase==BattlePhase.Player;i++)
            {
                var item=queued[i];
                if(i<view.QueueCards.Length){view.QueueCards[i].Outline.enabled=true;view.QueueCards[i].Outline.effectColor=Paper;}
                if(state.Play(item.CardId,BattlePlan.ResolveTarget(state,item)))
                {
                    var actions=state.DrainActions();
                    if(i<view.QueueCards.Length)view.QueueCards[i].Button.GetComponentInChildren<BattleChainFrame>()?.Pulse();
                    yield return view.Effects.PlayQueueLink(view.QueueCards,forecast.Steps[i],i);
                    yield return view.Effects.Play(actions,view.Heroes,view.Enemies,state,view.Hint,forecast.Steps[i]);
                }
                if(i<view.QueueCards.Length){view.QueueCards[i].Group.alpha=.3f;view.QueueCards[i].Outline.enabled=false;}
            }
            int unusedCardCost=state.Phase==BattlePhase.Reward?queued.Skip(i).Sum(item=>state.ResolveCard(item.CardId)?.Cost??0):0;
            plan.Clear();
            if(state.Phase==BattlePhase.Player) {state.EndTurn();yield return view.Effects.Play(state.DrainActions(),view.Heroes,view.Enemies,state,view.Hint,counterChain:forecast.ChainLength);}
            yield return PrepareNextPlayerTurn(unusedCardCost);
            FinishSequence();
        }
        void StartTurnSequence()
        {
            if(!isActiveAndEnabled||IsPresenting)return;IsPresenting=true;
            view.MainContent.blocksRaycasts=false;view.EndTurnLabel.text="턴 시작";resolution=StartCoroutine(TurnSequence());
        }
        IEnumerator TurnSequence()
        {
            while(handMotion!=null)yield return null;
            view.MainContent.interactable=false;yield return PrepareNextPlayerTurn();FinishSequence();
        }
        IEnumerator PrepareNextPlayerTurn(int unusedCardCost=0)
        {
            if(state.Phase==BattlePhase.Reward)
            {
                plan.Clear();state.NextWave(unusedCardCost);
            }
            Render(syncHealth:true);
            if(state.Phase==BattlePhase.Player)yield return view.Effects.PlayTurnStart(view.Heroes,state);
        }
        void FinishSequence()
        {
            IsPresenting=false;resolution=null;view.MainContent.interactable=true;view.MainContent.blocksRaycasts=true;Render();
        }
        public void OpenPreparation()
        {
            if(IsPresenting||ModalOpen)return;
            if(!Application.CanStreamedLevelBeLoaded(BattleSetup.PreparationScene)){view.Hint.text="편성 화면을 열 수 없습니다";return;}
            CancelResolution();UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(BattleSetup.PreparationScene);
        }
        void CancelResolution()
        {
            if(resolution!=null)StopCoroutine(resolution);resolution=null;IsPresenting=false;
            if(view!=null)
            {
                if(view.Heroes!=null)foreach(var unit in view.Heroes){unit?.ClearHealthTrail();unit?.ClearShield();unit?.ClearStatusAura();}
                if(view.Enemies!=null)foreach(var unit in view.Enemies){unit?.ClearHealthTrail();unit?.ClearShield();unit?.ClearStatusAura();}
            }
            if(view!=null) {if(view.Effects!=null)view.Effects.Cancel();if(view.MainContent!=null){view.MainContent.interactable=true;view.MainContent.blocksRaycasts=true;}}
            pendingCard=null;retargeting=false;draggingCard=false;
            if(view!=null&&view.AimArrow!=null)view.AimArrow.gameObject.SetActive(false);
            if(plan!=null)plan.Clear();
        }
        public void Render(bool updateHand=true,bool syncHealth=false)
        {
            if(state==null||view==null||view.EndTurn==null||view.HandTray==null)return;
            view.Wave.text=BattleState.WaveNames[state.Wave];view.Turn.text=$"TURN  {state.Turn:00}";
            view.Energy.text=$"<size=42>{Math.Max(0,plan.AvailableEnergy)}</size><size=20> / 9</size>";
            // Rules resolve ahead of playback. Only impact actions may advance unit HP while presenting.
            if(!IsPresenting||syncHealth)
            {
            for(int i=0;i<3;i++) {RenderUnit(view.Heroes[i],state.Heroes[i],false,i);view.RouteNodes[i].color=i<=state.Wave?Gold:Hex("3B4949");}
            for(int i=0;i<view.Enemies.Length;i++)
            {
                view.Enemies[i].Button.gameObject.SetActive(i<state.Enemies.Length);
                if(i>=state.Enemies.Length)continue;
                ((RectTransform)view.Enemies[i].Button.transform.parent).anchoredPosition=new Vector2(state.Enemies.Length==2?1130+i*290:1070+i*240,-70);
                RenderUnit(view.Enemies[i],state.Enemies[i],true,i);
            }
            }
            if(updateHand)
            {
            visibleCards.Clear();visibleCards.AddRange(state.Hands[activeHero].Where(id=>!plan.Contains(id)));
            for(int i=0;i<view.Cards.Length;i++)
            {
                var slot=view.Cards[i];slot.Root.SetActive(i<visibleCards.Count);if(i>=visibleCards.Count)continue;
                var card=state.ResolveCard(visibleCards[i]);slot.Name.text=card.Name;slot.Cost.text=card.Cost.ToString();slot.Type.text=CardTypeLabel(card);slot.Description.text=card.Description;
                slot.Accent.color=card.IsCommon?Gold:Hex(state.Heroes[card.Hero].ColorHex);slot.Icon.color=slot.Accent.color;slot.Icon.Kind=IconFor(card);
                slot.Play.interactable=plan.CanAdd(card.Id);slot.Exchange.interactable=plan.CanExchange(card.Id);slot.Outline.enabled=false;
                slot.Input.Configure(this,(RectTransform)slot.Root.transform,card.Id);
                float offset=i-(visibleCards.Count-1)*.5f;slot.Input.SetPose(new Vector2(offset*246,30-offset*offset*22),-offset*9);
            }
            }
            view.QueueDropArea.gameObject.SetActive(handVisible||plan.Cards.Count>0);
            // Hover only changes outline emphasis; reuse the forecast of the unchanged queue and skip hand combos.
            bool reuse=focusOnly&&shownForecast!=null&&shownState==state&&shownQueued==plan.Cards.Count&&shownEnergy==plan.AvailableEnergy;
            var forecast=reuse?shownForecast:new BattleForecast(state,plan.Cards);
            shownForecast=forecast;shownState=state;shownQueued=plan.Cards.Count;shownEnergy=plan.AvailableEnergy;
            int highest=0;float bonus=0;
            foreach(var s in forecast.Steps){highest=Math.Max(highest,s.ChainLength);bonus=Math.Max(bonus,s.ChainBonusPercent);}
            view.QueueCount.text=$"행동 큐  {plan.Cards.Count}/{BattlePlan.MaxQueuedCards}"+(highest>1?$"  ·  {highest}연계 준비"+(bonus>0?$"  ·  효과 최대 +{bonus}%":""):"");
            if(view.QueueDropArea.sizeDelta.y<180)
            {
                float grow=180-view.QueueDropArea.sizeDelta.y;
                view.QueueDropArea.anchoredPosition+=Vector2.up*grow;
                view.QueueDropArea.sizeDelta=new Vector2(view.QueueDropArea.sizeDelta.x,180);
            }
            var queueViewport=(RectTransform)view.QueueContent.parent;queueViewport.sizeDelta=new Vector2(queueViewport.sizeDelta.x,144);
            view.QueueContent.sizeDelta=new Vector2(1240,144);
            int focus=hoveredQueue>=0&&hoveredQueue<plan.Cards.Count?hoveredQueue:selectedQueued;
            related.Clear();
            if(focus>=0&&focus<forecast.Steps.Length)
            {
                relatedWork.Clear();relatedWork.Push(focus);
                while(relatedWork.Count>0)
                {
                    int next=relatedWork.Pop();if(!related.Add(next))continue;
                    foreach(int index in forecast.Steps[next].Sources)relatedWork.Push(index);
                    foreach(int index in forecast.Steps[next].Consumers)relatedWork.Push(index);
                }
            }
            if(!reuse)RenderHandCombos();
            for(int i=0;i<view.QueueCards.Length;i++)
            {
                var slot=view.QueueCards[i];slot.Button.gameObject.SetActive(true);
                ((RectTransform)slot.Button.transform).sizeDelta=new Vector2(232,140);
                slot.Input.Configure(this,(RectTransform)slot.Button.transform,null,i);
                slot.Button.targetGraphic.raycastTarget=i<plan.Cards.Count;
                if(i>=plan.Cards.Count){slot.SetChain(1,0,false,false);slot.Name.text="";slot.Target.text="";slot.Cost.text=(i+1).ToString("00");slot.Cost.color=Muted;slot.Accent.color=Hex("50696E");slot.Group.alpha=1;slot.Button.interactable=false;slot.Outline.enabled=true;slot.Outline.effectColor=Hex("354446");if(slot.Combo!=null)slot.Combo.text="";foreach(var pip in slot.ChainPips)if(pip!=null)pip.gameObject.SetActive(false);if(slot.ChainRail!=null)slot.ChainRail.enabled=false;if(slot.LinkGlow!=null)slot.LinkGlow.enabled=false;if(slot.Link!=null)slot.Link.text="";slot.Input.SetPose(new Vector2(i*248,0),0,true);continue;}
                var item=plan.Cards[i];var card=state.ResolveCard(item.CardId);
                var step=forecast.Steps[i];
                Color? ownTint=card.StartsChain?BattleChainFrame.StarterTint:(Color?)null;
                var chainTint=BattleChainFrame.TintFor(step.ChainLength,ownTint);
                slot.SetChain(step.ChainLength,step.ChainBonusPercent,step.ChainLength>1||IsBoosted(card,step),step.Visible,card.StartsChain,ownTint);
                slot.Name.text=card.Name;slot.Name.color=card.StartsChain?BattleChainFrame.StarterTint:Gold;slot.Cost.text=(i+1).ToString("00");slot.Cost.color=Muted;slot.Accent.color=chainTint;slot.Group.alpha=step.Visible?1:.5f;slot.Outline.enabled=true;
                slot.Outline.effectColor=i==focus?Color.Lerp(Hex("354446"),Paper,.35f):related.Contains(i)?Color.Lerp(Hex("354446"),Gold,.25f):Hex("354446");
                if(slot.Combo!=null){slot.Combo.text=step.Visible?StrengthPreview(card,step,true):"";slot.Combo.color=chainTint;}
                for(int pip=0;pip<slot.ChainPips.Length;pip++)
                {
                    var graphic=slot.ChainPips[pip];if(graphic==null)continue;
                    graphic.gameObject.SetActive(false);
                    graphic.color=related.Contains(i)?Paper:Gold;
                }
                if(slot.Link!=null)slot.Link.text="";
                if(slot.ChainRail!=null)slot.ChainRail.enabled=false;
                if(slot.LinkGlow!=null){slot.LinkGlow.enabled=i<forecast.Steps.Length-1&&forecast.Steps[i+1].Sources.Contains(i);var linkTint=chainTint;linkTint.a=.2f+Mathf.Max(0,step.ChainLength-1)*.1f;slot.LinkGlow.color=linkTint;}
                slot.Target.text=TargetLabel(card,step.Target);slot.Button.interactable=true;slot.Input.Configure(this,(RectTransform)slot.Button.transform,card.Id,i);
                slot.Input.SetPose(new Vector2(i*248,0),0);
            }
            view.Hint.text="";
            if(state.Phase==BattlePhase.Reward)view.Hint.text="전투 승리";
            else if(state.Phase==BattlePhase.Victory)view.Hint.text="원정 성공";
            else if(state.Phase==BattlePhase.Defeat)view.Hint.text="원정 실패";
            view.EndTurnLabel.text=state.Phase==BattlePhase.Reward?"전투 전환 중":state.Phase==BattlePhase.Victory||state.Phase==BattlePhase.Defeat?"새 원정 →":plan.Cards.Count>0?"턴 실행 →":"턴 종료 →";
        }
        public void HoverQueue(int index)
        {
            if(IsPresenting||ModalOpen)return;hoveredQueue=index;
            focusOnly=true;try{Render(false);}finally{focusOnly=false;}
        }
        void RenderHandCombos()
        {
            for(int i=0;i<visibleCards.Count&&i<view.Cards.Length;i++)
            {
                var slot=view.Cards[i];if(!slot.Root.activeSelf||slot.Combo==null)continue;
                var card=state.ResolveCard(visibleCards[i]);
                Color? ownTint=card.StartsChain?BattleChainFrame.StarterTint:(Color?)null;
                // Work out the final preview first and assign each property once. Resetting the combo text and
                // chain frame before re-applying the same values re-dirtied the text and toggled the frame object.
                BattleForecast.Step best=null;
                if(plan.CanAdd(card.Id))
                {
                    int count=card.Target==CardTarget.Enemy?state.Enemies.Length:card.Target==CardTarget.Ally?state.Heroes.Length:1;
                    for(int target=0;target<count;target++)
                    {
                        if(card.Target==CardTarget.Enemy&&!state.Enemies[target].IsAlive||card.Target==CardTarget.Ally&&!state.Heroes[target].IsAlive)continue;
                        var next=new BattleForecast(state,plan.Cards.Concat(new[]{new QueuedCard(card.Id,target)})).Steps.Last();
                        if(best==null||next.Applied&&!best.Applied||next.Applied==best.Applied&&(next.ChainLength*1000+next.BonusDamage*10+next.HealthDamage>best.ChainLength*1000+best.BonusDamage*10+best.HealthDamage))best=next;
                    }
                }
                bool preview=best!=null&&best.Visible;
                slot.Type.text=CardTypeLabel(card);slot.Type.color=ownTint??Gold;slot.Name.color=ownTint??Gold;
                slot.Outline.enabled=false;slot.Outline.effectDistance=Vector2.one*2;slot.Icon.rectTransform.localScale=Vector3.one;
                slot.Combo.text=preview?(card.StartsChain?"연계 시작":"연계 카드")+(best.ChainLength>1?$" · <b>{best.ChainLength}연계</b>"+(best.ChainBonusPercent>0?$" +{best.ChainBonusPercent:0.#}%":""):"")+"\n"+StrengthPreview(card,best,false):"";
                if(preview)slot.Combo.color=BattleChainFrame.TintFor(best.ChainLength,ownTint);
                if(preview)slot.SetChain(best.ChainLength,card.StartsChain||best.ChainLength>1,ownTint);
                else slot.SetChain(card.StartsChain?1:0,card.StartsChain,ownTint);
                slot.Combo.fontSize=17;
                slot.Accent.color=card.IsCommon?Gold:Hex(state.Heroes[card.Hero].ColorHex);
                slot.Icon.color=slot.Accent.color;
            }
        }
        static bool IsBoosted(BattleCard card,BattleForecast.Step step)=>step.BonusDamage>0||step.Power>card.Power||step.Shield>card.Block||step.Counter>card.Counter||step.Poison>card.Poison;
        public static string CardTypeLabel(BattleCard card)=>(card.IsCommon?"공용 · ":"")+card.ChainRoleLabel+" · "+card.Type;
        static string StrengthPreview(BattleCard card,BattleForecast.Step step,bool compact)
        {
            if(step.RetainedAfterVictory)
            {
                int amount=card.Poison>0?card.Poison:card.Damage>0?card.Damage:card.Block>0?card.Block:card.Power>0?card.Power:card.Counter;
                string label=card.Poison>0?"독":card.Damage>0?"피해":card.Block>0?"보호막":card.Power>0?"강화":"반격";
                return amount>0?NumberChange(label,amount,BattleChain.Scale(amount,step.ChainLength,card),compact):card.Energy>0?"행동력 +"+card.Energy:"";
            }
            if(card.Poison>0)return NumberChange("독",card.Poison,step.Poison,compact);
            if(card.Damage>0)return NumberChange(card.Target==CardTarget.AllEnemies?"총 피해":"피해",step.BaseDamage,step.Damage,compact);
            if(card.Block>0)return NumberChange("보호막",card.Block,step.Shield,compact);
            if(card.Power>0)return NumberChange("강화",card.Power,step.Power,compact);
            if(card.Counter>0)return NumberChange("반격",card.Counter,step.Counter,compact);
            if(step.Power>0)return NumberChange("강화",card.Power,step.Power,compact);
            if(step.Shield>0)return NumberChange("보호막",card.Block,step.Shield,compact);
            if(step.Counter>0)return NumberChange("반격",card.Counter,step.Counter,compact);
            return card.Energy>0?"행동력 +"+card.Energy:"";
        }
        static string NumberChange(string label,int before,int after,bool compact)
        {
            if(after<=before)return compact?$"{label} <b>{after}</b>":$"{label} {after}";
            return compact?$"{label} <b>{after}</b>\n<size=14>{before} → {after} (+{after-before})</size>":$"{label} {before} → <b>{after}</b> (+{after-before})";
        }
        string TargetLabel(BattleCard card,int target)
        {
            if(card.Target==CardTarget.AllEnemies)return "모든 적";if(card.Target==CardTarget.AllAllies)return "모든 아군";
            if(card.Target==CardTarget.Enemy&&(target<0||target>=state.Enemies.Length))return "";
            return card.Target==CardTarget.Enemy?"→ "+state.Enemies[target].Name:"→ "+state.Heroes[card.Target==CardTarget.Self?card.Hero:target].Name;
        }
        void RenderUnit(UnitView v,BattleUnit unit,bool enemy,int index)
        {
            v.Name.text=unit.Name;v.Health.text=$"{unit.Health}<size=16> / {unit.MaxHealth}</size>";
            v.SetHealth((float)unit.Health/unit.MaxHealth);
            v.SetShield(unit.IsAlive?unit.Block:0,unit.MaxHealth);
            string status=!unit.IsAlive?"전투 불능":unit.Block>0?$"보호막 {unit.Block}":enemy?"":unit.CombatRole;
            if(unit.Counter>0)status+=$"  반격 {unit.Counter}";
            if(unit.Marked)status+="  표식";if(unit.Vulnerable>0)status+=$"  취약 {unit.Vulnerable}";if(unit.Poison>0)status+=$"  독 {unit.Poison}";
            v.Status.text=status.Trim();v.Group.alpha=unit.IsAlive?1:.35f;
            v.Illustration.SetDefeat(unit.IsAlive?0:1);
            v.SyncStatusAura(unit);
            if(!enemy){v.Intent.text="";v.Illustration.Kind=unit.Archetype==0?BattleIllustration.IllustrationKind.Knight:unit.Archetype==1?BattleIllustration.IllustrationKind.Ranger:BattleIllustration.IllustrationKind.Mage;v.Illustration.color=Hex(unit.ColorHex);}
            if(enemy)
            {
                v.Intent.text=unit.IsAlive?unit.AttacksAll?$"전체 공격 {Math.Ceiling(unit.Attack*.65)}":$"공격 {unit.Attack}":"";
                v.Illustration.Kind=unit.Role=="wolf"?BattleIllustration.IllustrationKind.Wolf:unit.Role=="wraith"?BattleIllustration.IllustrationKind.Wraith:BattleIllustration.IllustrationKind.Sentinel;
            }
            var c=state.ResolveCard(SelectedCard);bool eligible=(pendingCard!=null||retargeting)&&c!=null&&unit.IsAlive&&(enemy?c.Target==CardTarget.Enemy:c.Target==CardTarget.Ally);
            v.Selection.enabled=eligible||(!enemy&&handVisible&&index==activeHero)||(enemy&&index==focusedEnemy);
            v.Selection.color=eligible?Gold:enemy?Gold:Hex(unit.ColorHex);v.Button.interactable=unit.IsAlive;
        }
        public static string PassiveLabel(BattleUnit unit)
        {
            var passive=BattlePassives.Get(unit.Passive);
            return "패시브 · "+passive.Name+(passive.OncePerTurn?(unit.PassiveUsed?" · 소진":" · 준비"):"");
        }
        public static BattleIllustration.IllustrationKind IconFor(BattleCard card)=>card.Block>0?BattleIllustration.IllustrationKind.Shield:card.Archetype==0?BattleIllustration.IllustrationKind.Sword:card.Archetype==1?BattleIllustration.IllustrationKind.Bow:BattleIllustration.IllustrationKind.Star;
        void OpenModal(string title, string body)
        {
            focusBeforeModal = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            view.ModalTitle.text = title; view.ModalBody.text = body;
            foreach (var option in view.ModalOptions) option.gameObject.SetActive(false);
            view.Modal.SetActive(true);
            if (view.MainContent != null) { view.MainContent.interactable = false; view.MainContent.blocksRaycasts = false; }
            view.ModalClose.Select();
            view.ModalScroll.verticalNormalizedPosition = 1;
        }
        public void CloseModal()
        {
            exchangeCard = null; exchangeOptions = Array.Empty<BattleCard>();
            if (view == null || view.Modal == null) return;
            view.Modal.SetActive(false);
            if (view.MainContent != null) { view.MainContent.interactable = !IsPresenting; view.MainContent.blocksRaycasts = !IsPresenting; }
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events != null && focusBeforeModal != null && focusBeforeModal.activeInHierarchy) events.SetSelectedGameObject(focusBeforeModal);
            focusBeforeModal = null;
        }
        public void ShowRules()
        {
            if (ModalOpen || IsPresenting) return;
            OpenModal("플레이 방법", "세 명의 영웅, 하나의 행동력");
            SetOption(0, "01  카드 선택\n캐릭터를 선택하면 손패가 올라옵니다. 클릭하거나 큐로 드래그합니다.");
            SetOption(1, "02  행동력\n매 턴 6 회복합니다. 큐에 예약한 카드만큼 차감해 표시합니다.");
            SetOption(2, "03  연계\n큐 순서대로1~5연계가 됩니다. 연계 카드는 단계당+25%, 시작 카드는 절반 효율로 강화됩니다. 자원 회복량은 유지됩니다.");
            SetOption(3, "04  전투 진행\n턴 실행 시 큐 순서대로 행동한 뒤 적이 행동합니다. 큐 우클릭은 취소합니다.");
            SetOption(4, "05  조작\n1–3: 카드 선택 / Esc: 선택 취소·창 닫기");
        }
        public void ShowCatalog()
        {
            if (ModalOpen || IsPresenting) return;
            OpenModal("카드 도감", "캐릭터별 덱 10장 · 손패 3장");
            for (int i = 0; i < BattleState.Cards.Length; i++)
            {
                var c = BattleState.Cards[i];
                SetOption(i, $"<color=#{ColorUtility.ToHtmlStringRGB((c.StartsChain?BattleChainFrame.StarterTint:Gold))}>{c.ChainRoleLabel}</color>  ·  {c.Name}  <size=18>행동력 {c.Cost}</size>\n<size=18>{c.Description.Replace('\n',' ')}</size>");
            }
        }
        public void ShowExchange(int slot)
        {
            if (ModalOpen || IsPresenting || slot < 0 || slot >= visibleCards.Count || !plan.CanExchange(visibleCards[slot])) return;
            string id = visibleCards[slot];
            var options = state.ExchangeOptions(id); if (options.Length == 0) return;
            OpenModal("카드 교환", state.ResolveCard(id).Name + "  →  교환할 카드 선택 · 행동력 1");
            exchangeCard = id; exchangeOptions = options;
            for (int i = 0; i < options.Length; i++) { SetOption(i, $"{options[i].Name}  ·  {options[i].ChainRoleLabel}  ·  행동력 {options[i].Cost}\n<size=18>{options[i].Description.Replace('\n',' ')}</size>", true); }
        }
        void SetOption(int index, string text, bool interactive = false)
        {
            var option = view.ModalOptions[index]; option.gameObject.SetActive(true);
            option.interactable = interactive; view.ModalOptionLabels[index].text = text;
            // One column keeps descriptions readable and makes both catalogue and exchange scroll naturally.
            view.ModalContent.sizeDelta = new Vector2(0, (index + 1) * 96);
        }
        public void ChooseExchange(int index)
        {
            if (IsPresenting || !ModalOpen || exchangeCard == null || index < 0 || index >= exchangeOptions.Length) return;
            if (state.Exchange(exchangeCard, exchangeOptions[index].Id)) { selectedQueued = -1; CloseModal(); Render(); }
        }
    }
}











