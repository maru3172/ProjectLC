using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ProjectLC.Battle;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace ProjectLC.Preparation
{
    public sealed partial class PartySetupScreen : MonoBehaviour
    {
        [Serializable] public sealed class PartySlot
        {
            public UnityEngine.UI.Button Select,Left,Right;
            public TMP_Text Name,Role,Details,DeckCount,Passive;
            public BattleIllustration Portrait;
            public UnityEngine.UI.Image Accent;
            public UnityEngine.UI.Outline Selection;
            public PartyCharacterDrag Drag;
        }
        [Serializable] public sealed class RosterChoice
        {
            public UnityEngine.UI.Button Select;
            public TMP_Text Name,Role,Details,Status,Passive,PassiveDescription;
            public GameObject EquippedCheck;
            public PartyCharacterDrag Drag;
            public BattleIllustration Portrait;
            public UnityEngine.UI.Image Accent;
        }
        [Serializable] public sealed class EnemyView
        {
            public UnityEngine.UI.Button Select;
            public TMP_Text Name,Health,Attack,Kind;
            public BattleIllustration Portrait;
            public UnityEngine.UI.Outline Selection;
        }
        [Serializable] public sealed class CardTile
        {
            public UnityEngine.UI.Button Select;
            public TMP_Text Name,Cost,Description,Category;
            public BattleIllustration Icon;
            public UnityEngine.UI.Image Accent;
            public CanvasGroup Group;
            public PreparationCardInput Input;
        }
        [Serializable] public sealed class Bindings
        {
            public PartySlot[] Slots;
            public RosterChoice[] Roster;
            public CardTile[] Collection,Equipped;
            public GameObject DeckWindow;
            public UnityEngine.UI.Button CloseDeck,AssignCharacter,CommonTab,JobTab;
            public UnityEngine.UI.Image CommonAccent,JobAccent;
            public TMP_Text DeckInfo,DeckHint,DeckPassive;
            public RectTransform CollectionArea,DeckArea,CardPreview;
            public TMP_Text CardPreviewName,CardPreviewCost;
            public BattleIllustration CardPreviewIcon;
            public TMP_Text Summary,DeckTitle,DeckCount,Validation,StartLabel;
            public UnityEngine.UI.Button Start,Reset;
            public CanvasGroup Interaction;
            public EnemyView[] Enemies;
            public UnityEngine.UI.Button[] RoundButtons;
            public UnityEngine.UI.Image[] RoundAccents;
            public TMP_Text RoundTitle,PlayerInfo,EnemyInfo;
            public UnityEngine.UI.ScrollRect DeckScroll;
            public RectTransform DragPreview;
            public CanvasGroup DragGroup;
            public TMP_Text DragName,DragDetails;
            public BattleIllustration DragPortrait;
        }
        [SerializeField] Bindings view;
        readonly List<KeyValuePair<UnityEngine.UI.Button,UnityAction>> listeners=new List<KeyValuePair<UnityEngine.UI.Button,UnityAction>>();
        BattleLoadout draft;
        BattleCard[] cardPool=Array.Empty<BattleCard>();
        int selectedSlot;
        bool loading;
        int previewRound,selectedEnemy,hoveredSlot=-1;
        string draggingCharacter;
        BattleUnit[] previewEnemies;
        public int PreviewRound=>previewRound;
        public IReadOnlyList<BattleUnit> PreviewEnemies=>previewEnemies;
        public bool IsDragging=>draggingCharacter!=null;
        public BattleLoadout Draft=>draft;
        public int SelectedSlot=>selectedSlot;
        public void Configure(Bindings bindings)=>view=bindings;
        void OnEnable()
        {
            if(view?.Start==null)return;if(draft==null)draft=BattleSetup.Selected;
            Listen(view.Start,StartBattle);Listen(view.Reset,Reset);
            for(int i=0;i<view.Slots.Length;i++){int index=i;Listen(view.Slots[i].Select,()=>{SelectSlot(index);OpenDeck(draft.Party[index]);});Listen(view.Slots[i].Left,()=>MoveSlot(index,-1));Listen(view.Slots[i].Right,()=>MoveSlot(index,1));}
            for(int i=0;i<view.Roster.Length;i++){int index=i;Listen(view.Roster[i].Select,()=>OpenDeck(BattleSetup.Characters[index].Id));}
            Listen(view.CloseDeck,CloseDeck);Listen(view.AssignCharacter,AssignEditingCharacter);
            Listen(view.CommonTab,()=>SelectCardCategory(true));Listen(view.JobTab,()=>SelectCardCategory(false));
            for(int i=0;i<view.Collection.Length;i++){int index=i;Listen(view.Collection[i].Select,()=>AddCollectionCard(index));}
            for(int i=0;i<view.RoundButtons.Length;i++){int index=i;Listen(view.RoundButtons[i],()=>SelectRound(index));}
            for(int i=0;i<view.Enemies.Length;i++){int index=i;Listen(view.Enemies[i].Select,()=>SelectEnemy(index));}
            loading=false;editingCharacter=null;cardDragging=null;view.DeckWindow.SetActive(false);view.CardPreview.gameObject.SetActive(false);draggingCharacter=null;view.DragPreview.gameObject.SetActive(false);previewEnemies=BattleState.CreateEncounterEnemies(previewRound);view.Interaction.interactable=true;view.Interaction.blocksRaycasts=true;Render();
        }
        void OnDisable(){cardDragging=null;editingCharacter=null;if(view?.CardPreview!=null)view.CardPreview.gameObject.SetActive(false);if(view?.DragPreview!=null)view.DragPreview.gameObject.SetActive(false);draggingCharacter=null;foreach(var entry in listeners)if(entry.Key!=null)entry.Key.onClick.RemoveListener(entry.Value);listeners.Clear();}
        void Listen(UnityEngine.UI.Button button,UnityAction action){button.onClick.AddListener(action);listeners.Add(new KeyValuePair<UnityEngine.UI.Button,UnityAction>(button,action));}
        public void SelectSlot(int slot){if(loading||IsDragging||slot<0||slot>=BattleLoadout.PartySize)return;selectedSlot=slot;Render();}
        public void ChooseCharacter(int index)
        {if(loading||IsDragging||index<0||index>=BattleSetup.Characters.Length)return;draft.ReplaceMember(selectedSlot,BattleSetup.Characters[index].Id);Render();}
        public void MoveSlot(int slot,int direction)
        {if(loading||IsDragging||!draft.MoveMember(slot,slot+direction))return;selectedSlot=slot+direction;Render();}
        public void ChangeCard(int index,int delta)
        {var pool=BattleState.Cards.Where(c=>c.Archetype==BattleSetup.FindCharacter(draft.Party[selectedSlot]).Archetype).ToArray();if(loading||IsDragging||index<0||index>=pool.Length)return;draft.ChangeCard(draft.Party[selectedSlot],pool[index].Id,delta);Render();}
        public void Reset(){if(loading||IsDragging)return;draft=new BattleLoadout();selectedSlot=0;Render();}
        public void Render()
        {
            if(draft==null||view==null)return;
            int tanks=0,buffers=0,dealers=0;
            for(int i=0;i<view.Slots.Length;i++)
            {
                var character=BattleSetup.FindCharacter(draft.Party[i]);var slot=view.Slots[i];
                if(character.Role==BattleRole.Tank)tanks++;else if(character.Role==BattleRole.Buffer)buffers++;else dealers++;
                slot.Name.text=character.Name;slot.Role.text=character.RoleName;slot.Details.text=character.Job+"  ·  체력 "+character.Health;
                if(slot.Passive!=null)slot.Passive.text="패시브 · "+character.Passive.Name;
                int count=draft.DeckFor(character.Id).Count;slot.DeckCount.text=$"덱  {count} / {BattleState.DeckSize}";slot.DeckCount.color=count==BattleState.DeckSize?BattleScreen.Muted:BattleScreen.Hex("EF9878");
                slot.Accent.color=BattleScreen.Hex(character.Color);slot.Portrait.color=slot.Accent.color;slot.Portrait.Kind=PortraitFor(character);slot.Selection.enabled=i==selectedSlot;slot.Selection.effectColor=BattleScreen.Gold;slot.Drag.Configure(this,character.Id);
                slot.Left.interactable=i>0;slot.Right.interactable=i<view.Slots.Length-1;
            }
            view.Summary.text=$"탱커 {tanks}   버퍼 {buffers}   딜러 {dealers}   ·   총 체력 {draft.Party.Sum(id=>BattleSetup.FindCharacter(id).Health)}";
            for(int i=0;i<view.Roster.Length;i++)
            {
                var character=BattleSetup.Characters[i];var choice=view.Roster[i];choice.Name.text=character.Name;choice.Role.text=character.RoleName;choice.Details.text=character.Job+" · "+character.Health;
                if(choice.Passive!=null)choice.Passive.text=character.Passive.Name;
                if(choice.PassiveDescription!=null)choice.PassiveDescription.text=character.Passive.Description;
                choice.Portrait.Kind=PortraitFor(character);choice.Portrait.color=BattleScreen.Hex(character.Color);choice.Accent.color=choice.Portrait.color;
                int assigned=Array.IndexOf(draft.Party.ToArray(),character.Id);
                choice.Status.text=assigned>=0?(assigned+1)+"번 편성 중":"";choice.Status.color=BattleScreen.Gold;choice.EquippedCheck.SetActive(assigned>=0);choice.Drag.Configure(this,character.Id);
            }
            var editing=BattleSetup.FindCharacter(draggingCharacter??draft.Party[selectedSlot]);var deck=draft.DeckFor(editing.Id);
            RenderDeck();
            bool valid=draft.Validate(out var reason);view.Validation.text=reason;view.Validation.color=valid?BattleScreen.Muted:BattleScreen.Hex("EF9878");view.Start.interactable=valid&&!loading;view.StartLabel.text="1라운드 출전 →";
            view.PlayerInfo.text=$"{editing.Name}   ·   {editing.Job} / {editing.RoleName}   ·   체력 {editing.Health}   ·   덱 {deck.Count} / {BattleState.DeckSize}";
            RenderEncounter();
        }
        public void SelectRound(int round)
        {
            if(loading||IsDragging||round<0||round>=BattleState.WaveNames.Length)return;
            previewRound=round;selectedEnemy=0;previewEnemies=BattleState.CreateEncounterEnemies(round);RenderEncounter();
        }
        public void SelectEnemy(int index)
        {if(loading||IsDragging||index<0||index>=previewEnemies.Length)return;selectedEnemy=index;RenderEncounter();}
        void RenderEncounter()
        {
            if(previewEnemies==null)return;
            view.RoundTitle.text=$"라운드 {previewRound+1} / {BattleState.WaveNames.Length}   ·   {BattleState.WaveNames[previewRound]}"+(previewRound>0?"  미리보기":"");
            for(int i=0;i<view.RoundAccents.Length;i++)view.RoundAccents[i].color=i==previewRound?BattleScreen.Gold:BattleScreen.Hex("354446");
            for(int i=0;i<view.Enemies.Length;i++)
            {
                var display=view.Enemies[i];display.Select.gameObject.SetActive(i<previewEnemies.Length);if(i>=previewEnemies.Length)continue;
                var enemy=previewEnemies[i];((RectTransform)display.Select.transform).anchoredPosition=new Vector2(previewEnemies.Length==2?140+i*328:i*304,0);
                display.Name.text=enemy.Name;display.Health.text="체력  "+enemy.MaxHealth;display.Attack.text="공격  "+enemy.Attack;display.Kind.text=EnemyKind(enemy);
                display.Portrait.Kind=enemy.Role=="wolf"?BattleIllustration.IllustrationKind.Wolf:enemy.Role=="wraith"?BattleIllustration.IllustrationKind.Wraith:BattleIllustration.IllustrationKind.Sentinel;
                display.Selection.enabled=i==selectedEnemy;
            }
            var selected=previewEnemies[selectedEnemy];string action=selected.Role=="boss"?$"3턴마다 전체 공격 {Math.Ceiling(selected.Attack*.65)}":"단일 공격";
            view.EnemyInfo.text=$"{selected.Name}   ·   {EnemyKind(selected)}   ·   {action}   ·   적 {previewEnemies.Length}명";
        }
        static string EnemyKind(BattleUnit enemy)=>enemy.Role=="wolf"?"야수":enemy.Role=="wraith"?"술사":enemy.Role=="boss"?"보스":"수호병";
        public bool BeginCharacterDrag(string characterId,Vector2 position)
        {
            if(loading||IsDragging||IsDeckOpen||BattleSetup.FindCharacter(characterId)==null)return false;
            draggingCharacter=characterId;hoveredSlot=-1;var character=BattleSetup.FindCharacter(characterId);
            view.DragName.text=character.Name;view.DragDetails.text=character.RoleName+" · 체력 "+character.Health;view.DragPortrait.Kind=PortraitFor(character);view.DragPortrait.color=BattleScreen.Hex(character.Color);
            view.DragPreview.gameObject.SetActive(true);view.DragGroup.blocksRaycasts=false;Render();MoveCharacterDrag(position,null);return true;
        }
        int SlotAt(Vector2 position,Camera camera)
        {
            for(int i=0;i<view.Slots.Length;i++)if(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)view.Slots[i].Select.transform,position,camera))return i;
            return -1;
        }
        public void MoveCharacterDrag(Vector2 position,Camera camera)
        {
            if(!IsDragging)return;
            float scale=view.DragPreview.lossyScale.y;float halfWidth=view.DragPreview.rect.width*scale*.5f,halfHeight=view.DragPreview.rect.height*scale*.5f;
            view.DragPreview.position=new Vector3(Mathf.Clamp(position.x+40*scale,halfWidth+8,Screen.width-halfWidth-8),Mathf.Clamp(position.y+45*scale,halfHeight+8,Screen.height-halfHeight-8),0);
            int next=SlotAt(position,camera);if(next==hoveredSlot)return;hoveredSlot=next;
            for(int i=0;i<view.Slots.Length;i++){view.Slots[i].Selection.enabled=i==selectedSlot||i==hoveredSlot;view.Slots[i].Selection.effectColor=i==hoveredSlot?BattleScreen.Hex("8CC5AA"):BattleScreen.Gold;}
        }
        public bool DropCharacter(Vector2 position,Camera camera)
        {
            if(!IsDragging||loading)return false;int slot=SlotAt(position,camera);string id=draggingCharacter;
            draggingCharacter=null;hoveredSlot=-1;view.DragPreview.gameObject.SetActive(false);
            bool changed=slot>=0&&draft.ReplaceMember(slot,id);if(changed)selectedSlot=slot;
            Render();return changed;
        }
        public void CancelCharacterDrag()
        {if(!IsDragging)return;draggingCharacter=null;hoveredSlot=-1;if(view.DragPreview!=null)view.DragPreview.gameObject.SetActive(false);if(isActiveAndEnabled)Render();}
        public static BattleIllustration.IllustrationKind PortraitFor(BattleCharacter character)=>character.Archetype==0?BattleIllustration.IllustrationKind.Knight:character.Archetype==1?BattleIllustration.IllustrationKind.Ranger:BattleIllustration.IllustrationKind.Mage;
        public void StartBattle()
        {
            if(loading||IsDragging||IsDeckOpen||!draft.Validate(out _)||!BattleSetup.Select(draft))return;
            if(!Application.CanStreamedLevelBeLoaded(BattleSetup.BattleScene)){view.Validation.text="전투 화면을 열 수 없습니다";return;}
            loading=true;view.Interaction.interactable=false;view.StartLabel.text="출전 중";StartCoroutine(LoadBattle());
        }
        IEnumerator LoadBattle()
        {
            AsyncOperation operation=null;
            try{operation=SceneManager.LoadSceneAsync(BattleSetup.BattleScene,LoadSceneMode.Single);}
            catch(Exception exception){Debug.LogException(exception,this);}
            if(operation==null){loading=false;view.Interaction.interactable=true;view.Validation.text="전투 화면을 열 수 없습니다";yield break;}
            yield return operation;
        }
    }
}

