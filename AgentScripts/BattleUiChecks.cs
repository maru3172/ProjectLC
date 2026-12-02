using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using ProjectLC.Preparation;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

// Run via: unity command script run --file AgentScripts/BattleUiChecks.cs --entry BattleUiChecks.Rules
public static class BattleUiChecks
{
    static int assertions;
    static void Check(bool value,string description) { if(!value) throw new InvalidOperationException(description);assertions++; }
    static void Hand(BattleState s,int hero,params string[] cards) { s.Hands[hero].Clear();s.Hands[hero].AddRange(cards); }
    static Vector2 Center(Component component){var rect=(RectTransform)component.transform;return rect.TransformPoint(rect.rect.center);}
    static T PrepRef<T>(PartySetupScreen setup,string name) where T:UnityEngine.Object =>(T)new SerializedObject(setup).FindProperty("view."+name).objectReferenceValue;
    static void DragUi(UnityEngine.UI.Button source,Vector2 target)
    {
        var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=Center(source)};
        ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.beginDragHandler);e.position=target;ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.dragHandler);ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.endDragHandler);
    }
    public static object DeckLayouts()
    {
        assertions=0;var setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();
        foreach(var character in BattleSetup.Characters)
        {
            setup.OpenDeck(character.Id);
            foreach(bool common in new[]{false,true})
            {
                setup.SelectCardCategory(common);Canvas.ForceUpdateCanvases();
                foreach(var label in setup.GetComponentsInChildren<TMP_Text>().Where(t=>!string.IsNullOrEmpty(t.text)))
                {label.ForceMeshUpdate();Check(!label.isTextOverflowing,character.Name+" "+label.transform.parent.name+" "+label.text+" overflows.");}
                var viewport=PrepRef<RectTransform>(setup,"CollectionArea");var corners=new Vector3[4];viewport.GetWorldCorners(corners);
                Check(corners.All(c=>c.x>=0&&c.x<=UnityEngine.Screen.width&&c.y>=0&&c.y<=UnityEngine.Screen.height),"The collection remains inside the display.");
            }
        }
        setup.CloseDeck();setup.Reset();return new{suite="All character deck layouts",passed=assertions,resolution=new[]{UnityEngine.Screen.width,UnityEngine.Screen.height}};
    }
    public static async Task<object> CommonBattleUi()
    {
        assertions=0;var saved=BattleSetup.Selected;var draft=new BattleLoadout();var deck=draft.DeckFor("kael");deck[0]="brace";deck[1]="assist";deck[2]="encourage";
        try
        {
            Check(BattleSetup.Select(draft),"A mixed common and job deck can be committed.");var screen=Screen();screen.Restart();await Idle(screen);
            var state=screen.State;var pool=state.Hands[0].Select(state.ResolveCard).Concat(state.ExchangeOptions(state.Hands[0][0])).ToArray();
            var common=pool.Where(c=>c.IsCommon).ToArray();Check(common.Length==3,"The battle receives the three equipped common cards.");
            Hand(state,0,common.Select(c=>c.Id).ToArray());screen.SelectHero(0);screen.Render();await Task.Delay(340);
            var data=new SerializedObject(screen);var cards=data.FindProperty("view.Cards");
            for(int i=0;i<3;i++)
            {
                var type=(TMP_Text)cards.GetArrayElementAtIndex(i).FindPropertyRelative("Type").objectReferenceValue;type.ForceMeshUpdate();
                Check(type.text.StartsWith("공용 카드")&&!type.isTextOverflowing,"Hand cards show a readable common-card category.");
            }
            int brace=Array.FindIndex(common,c=>c.DefinitionId=="brace");BoundArrayButton(screen,"Cards",brace,"Play").onClick.Invoke();
            Check(screen.Plan.Cards.Count==1&&state.ResolveCard(screen.Plan.Cards[0].CardId).DefinitionId=="brace","A common self-shield queues through its real button.");
            screen.Advance();await Idle(screen);Check(state.Turn==2,"Common cards resolve with effects before the next turn.");
            screen.ShowCatalog();Check(screen.ModalOpen&&data.FindProperty("view.ModalOptions").arraySize==34,"The full catalogue includes common and job cards.");screen.CloseModal();
        }
        finally{BattleSetup.Select(saved);}
        return new{suite="Common cards in battle UI",passed=assertions};
    }
    public static object CommonCards()
    {
        assertions=0;Check(BattleState.Cards.Count(c=>c.IsCommon)==4,"Four common cards have unique shared definitions.");
        foreach(var character in BattleSetup.Characters)
        {
            var draft=new BattleLoadout();draft.ReplaceMember(0,character.Id);var deck=draft.DeckFor(character.Id);deck.RemoveAt(0);
            Check(draft.ChangeCard(character.Id,"brace",1)&&draft.Validate(out _),"Every character accepts common cards.");
            var forbidden=BattleState.Cards.First(c=>!c.IsCommon&&c.Archetype!=character.Archetype);
            deck.RemoveAt(0);Check(!draft.ChangeCard(character.Id,forbidden.Id,1),"Foreign job cards are rejected.");draft.ChangeCard(character.Id,"brace",1);
            var state=new BattleState(8,draft);var owned=state.Hands[0].Select(state.ResolveCard).Concat(state.ExchangeOptions(state.Hands[0][0])).Where(c=>c.DefinitionId=="brace").ToArray();
            Check(owned.Length==2&&owned.All(c=>c.Hero==0&&c.IsCommon)&&owned.Select(c=>c.Id).Distinct().Count()==2,"Shared copies retain the correct owner and independent IDs.");
            Hand(state,0,owned.Select(c=>c.Id).ToArray());var plan=new BattlePlan(state);
            Check(plan.Enqueue(owned[0].Id,0)&&plan.Enqueue(owned[1].Id,0),"Common copies can queue independently.");
            Check(state.Play(owned[0].Id)&&state.Play(owned[1].Id)&&state.Heroes[0].Block==12&&state.Energy==4,"Common cards consume costs and apply effects to their owner.");
        }
        var defaultState=new BattleState(2);Check(!defaultState.CanPlay("brace")&&!defaultState.Exchange("brace","slash")&&!new BattlePlan(defaultState).CanAdd("brace"),"Unowned common definitions are rejected safely.");
        return new{suite="Common and job card ownership",passed=assertions};
    }
    public static async Task<object> DeckGestures()
    {
        assertions=0;var setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();setup.CloseDeck();setup.Reset();
        Check(!setup.IsDeckOpen&&!PrepRef<GameObject>(setup,"DeckWindow").activeSelf,"The deck editor starts closed.");
        PreparationButton(setup,"Roster",3).onClick.Invoke();
        Check(setup.IsDeckOpen&&setup.EditingCharacter=="bram"&&setup.Draft.Party[0]=="kael","Roster click opens the chosen deck without silently replacing a member.");
        Check(!PrepRef<CanvasGroup>(setup,"Interaction").interactable&&!PrepRef<CanvasGroup>(setup,"Interaction").blocksRaycasts,"The modal blocks formation interactions.");
        PrepRef<UnityEngine.UI.Button>(setup,"AssignCharacter").onClick.Invoke();Check(setup.Draft.Party[0]=="bram","The inspected character can be assigned explicitly.");
        var deck=setup.Draft.DeckFor("bram");string removed=deck[1];var expected=deck.ToArray().Where((_,i)=>i!=1).ToArray();
        ExecuteEvents.Execute(PreparationButton(setup,"Equipped",1).gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Right},ExecuteEvents.pointerClickHandler);
        Check(deck.SequenceEqual(expected),"Right click removes the exact chosen deck card.");
        PrepRef<UnityEngine.UI.Button>(setup,"CommonTab").onClick.Invoke();var first=PreparationButton(setup,"Collection",0);
        Check(((TMP_Text)new SerializedObject(setup).FindProperty("view.Collection").GetArrayElementAtIndex(0).FindPropertyRelative("Category").objectReferenceValue).text=="공용 카드","The shared tab displays common cards.");
        first.onClick.Invoke();Check(deck.Count==10&&deck.Last()=="brace","Clicking a collection card appends one physical copy.");
        var before=deck.ToArray();first.onClick.Invoke();Check(deck.SequenceEqual(before),"A full deck is not overfilled by clicking.");
        var second=PreparationButton(setup,"Collection",1);DragUi(second,Center(PreparationButton(setup,"Equipped",0)));
        Check(deck[0]=="assist"&&deck.Count==10,"Dropping onto a full deck card replaces that exact card atomically.");
        var last=deck.Last();DragUi(PreparationButton(setup,"Equipped",9),Center(PreparationButton(setup,"Equipped",2)));
        Check(deck[2]==last&&deck.Count==10,"Dragging within the deck changes individual card order.");
        var collection=PrepRef<RectTransform>(setup,"CollectionArea");DragUi(PreparationButton(setup,"Equipped",2),Center(collection));
        Check(deck.Count==9&&!deck.Contains("brace"),"Dragging a card back to the collection removes it.");
        DragUi(first,Center(PreparationButton(setup,"Equipped",9)));Check(deck.Count==10&&deck.Last()=="brace","Dragging into an empty slot adds one copy.");
        before=deck.ToArray();DragUi(PreparationButton(setup,"Equipped",0),new Vector2(-100,-100));Check(deck.SequenceEqual(before)&&!setup.IsCardDragging,"An invalid drop cancels without losing cards.");
        DragUi(first,Center(PreparationButton(setup,"Equipped",0)));before=deck.ToArray();DragUi(first,Center(PreparationButton(setup,"Equipped",1)));
        Check(deck.SequenceEqual(before)&&deck.Count(c=>c=="brace")==2,"A third copy cannot replace another card.");
        var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=Center(first)};ExecuteEvents.Execute(first.gameObject,e,ExecuteEvents.beginDragHandler);first.GetComponent<PreparationCardInput>().enabled=false;
        Check(!setup.IsCardDragging&&!PrepRef<RectTransform>(setup,"CardPreview").gameObject.activeSelf,"Disabling a drag source safely restores the preview.");first.GetComponent<PreparationCardInput>().enabled=true;
        PrepRef<UnityEngine.UI.Button>(setup,"JobTab").onClick.Invoke();var scroll=PrepRef<UnityEngine.UI.ScrollRect>(setup,"DeckScroll");Canvas.ForceUpdateCanvases();
        ExecuteEvents.Execute(scroll.gameObject,new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-4)},ExecuteEvents.scrollHandler);await Task.Delay(80);Check(scroll.verticalNormalizedPosition<.99f,"Job cards remain accessible through scrolling.");
        setup.CloseDeck();Check(!setup.IsDeckOpen&&PrepRef<CanvasGroup>(setup,"Interaction").interactable,"Closing restores the formation UI.");
        PreparationButton(setup,"Slots",0).onClick.Invoke();Check(setup.IsDeckOpen&&setup.EditingCharacter=="bram"&&setup.Draft.DeckFor("bram").SequenceEqual(before),"Party character click reopens its retained deck.");
        setup.CloseDeck();setup.Reset();return new{suite="Physical deck card gestures",passed=assertions};
    }
    public static object Rules()
    {
        assertions=0;var s=new BattleState(19);
        Check(s.Heroes.Length==3&&s.Hands.All(h=>h.Count==3),"Three heroes receive three cards each.");
        Check(BattleState.Cards.Length==34&&BattleState.Cards.Select(c=>c.Id).Distinct().Count()==34,"Thirty-four unique card IDs exist.");
        Check(s.Hands.SelectMany(h=>h).SequenceEqual(new BattleState(19).Hands.SelectMany(h=>h)),"Seeded hands are reproducible.");
        Hand(s,0,"slash");int hp=s.Enemies[0].Health;
        Check(!s.Play("slash",-1)&&s.Energy==6&&s.Enemies[0].Health==hp,"Invalid targets consume no resources.");
        Check(s.Play("slash",0)&&s.Enemies[0].Health==hp-8&&s.Energy==5,"Card targets and costs apply atomically.");
        Check(!s.Play("slash",0)&&s.Energy==5,"A used card cannot be replayed.");
        s=new BattleState(19);Hand(s,1,"mark");Hand(s,0,"slash");
        s.Play("mark",0);hp=s.Enemies[0].Health;s.Play("slash",0);
        Check(s.Enemies[0].Health==hp-16,"Mark opens the chain; second-chain sword deals ten plus six mark damage.");
        s=new BattleState(19);Hand(s,0,"break");Hand(s,2,"spark");s.Play("break",0);hp=s.Enemies[0].Health;s.Play("spark",0);
        Check(s.Enemies[0].Vulnerable==2&&s.Heroes[0].Power==4,"A second-stage setup grants four power at half efficiency without dealing ally damage.");
        s=new BattleState(19);Hand(s,0,"guard");s.Play("guard",1);
        Check(s.Heroes[1].Block==12&&s.Heroes[0].Block==0,"Ally targeting changes only the selected ally.");
        s=new BattleState(19);Hand(s,2,"heal");s.Heroes[1].Health=31;s.Play("heal",1);
        Check(s.Heroes[1].Health==31&&s.Heroes[1].Block==14,"Support grants a shield without recovering health.");
        s=new BattleState(19);Hand(s,2,"heal");s.Heroes[1].Health=0;
        Check(!s.Play("heal",1)&&s.Energy==6,"Support cannot target a defeated ally.");
        s=new BattleState(19);Hand(s,0,"slash");s.Heroes[0].Health=0;
        Check(!s.CanPlay("slash")&&!s.Exchange("slash","guard"),"Defeated heroes cannot act or exchange cards.");
        s=new BattleState(19);Hand(s,0,"guard","counter","cleave");
        Check(!s.Play("cleave",0)||s.Energy==3,"An affordable area attack consumes exactly its cost.");
        Hand(s,0,"cleave","counter");s.Play("cleave");
        Check(!s.Play("counter")&&s.Energy==0,"Insufficient energy blocks an action.");
        s=new BattleState(19);Hand(s,1,"mark","shot","poison");
        Check(!s.Exchange("mark","shot")&&s.Energy==6,"An existing hand card is not a legal exchange.");
        Check(s.Exchange("mark","volley")&&s.Energy==5&&s.Hands[1].Contains("volley"),"Exchange replaces one card for one energy.");
        s=new BattleState(19);Hand(s,2,"focus");s.Play("focus");Hand(s,2,"focus");s.Play("focus");
        Check(s.Energy==9,"Energy recovery is capped at nine.");
        s=new BattleState(19);s.Enemies[0].Health=1;s.Enemies[0].Poison=5;s.Enemies[1].Health=1;s.Enemies[1].Poison=5;
        int totalHealth=s.Heroes.Sum(h=>h.Health);s.EndTurn();
        Check(s.Phase==BattlePhase.Reward&&s.Heroes.Sum(h=>h.Health)==totalHealth,"Poison victory prevents enemy retaliation.");
        s.Heroes[0].Health=0;s.NextWave();
        Check(s.Wave==1&&s.Heroes[0].Health==0&&s.Energy==6&&s.Enemies.Length==3,"Next encounter preserves health and spawns three enemies.");
        for(int wave=1;wave<=2;wave++)
        {
            foreach(var e in s.Enemies) e.Health=1;
            Hand(s,1,"volley");s.Play("volley");
            if(wave==1) Check(s.NextWave()&&s.Wave==2,"Second encounter advances to the boss.");
        }
        Check(s.Phase==BattlePhase.Victory&&!s.EndTurn()&&!s.NextWave(),"Boss victory closes further combat actions.");
        s=new BattleState(19);foreach(var h in s.Heroes) h.Health=1;s.EndTurn();s.EndTurn();
        Check(s.Phase==BattlePhase.Defeat&&!s.CanPlay("slash"),"Defeat blocks all further card use.");
        Check(BattleState.Cards.Where(c=>!c.IsCommon).GroupBy(c=>c.Hero).All(g=>g.Count()==10),"Each character is a ten-card deck.");
        Check(s.DrainActions().Length>0&&s.DrainActions().Length==0,"Combat events are consumed exactly once.");
        return new {suite="Battle rules",passed=assertions};
    }
    static BattleScreen Screen()
    {
        if(!EditorApplication.isPlaying) throw new InvalidOperationException("Run the UI checks in Play Mode.");
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        if(screen==null) throw new InvalidOperationException("BattleScreen is missing.");return screen;
    }
    static UnityEngine.UI.Button Button(BattleScreen screen,string name) => screen.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b=>b.name==name);
    static void Click(BattleScreen screen,string name) { var button=Button(screen,name);Check(button.IsInteractable(),name+" must be interactable.");button.onClick.Invoke(); }
    static UnityEngine.UI.Button BoundButton(BattleScreen screen,string path)=> (UnityEngine.UI.Button)new SerializedObject(screen).FindProperty(path).objectReferenceValue;
    static UnityEngine.UI.Button BoundArrayButton(BattleScreen screen,string field,int index,string property="Button")=>
        (UnityEngine.UI.Button)new SerializedObject(screen).FindProperty("view."+field).GetArrayElementAtIndex(index).FindPropertyRelative(property).objectReferenceValue;
    static async Task Idle(BattleScreen screen)
    {
        var deadline=DateTime.UtcNow.AddSeconds(25);
        while(screen.IsPresenting&&DateTime.UtcNow<deadline)await Task.Delay(40);
        Check(!screen.IsPresenting,"Combat playback completes before the timeout.");
    }
    public static object Reservations()
    {
        assertions=0;var s=new BattleState(19);var plan=new BattlePlan(s);Hand(s,0,"slash","break","cleave");
        Check(plan.Enqueue("slash",0)&&plan.AvailableEnergy==5&&s.Energy==6,"Queue reserves energy without spending it.");
        Check(!plan.Enqueue("slash",0)&&plan.Cards.Count==1,"A card cannot be queued twice.");
        Check(plan.SetTarget(0,1)&&plan.Cards[0].Target==1,"A queued card target can be changed.");
        Check(!plan.SetTarget(0,-1),"Invalid queue targets are rejected.");
        Check(plan.Remove(0)&&plan.AvailableEnergy==6&&s.Hands[0].Contains("slash"),"Cancellation restores the hand and reservation.");
        plan.Enqueue("cleave",0);plan.Enqueue("break",0);plan.Enqueue("slash",0);
        Check(plan.AvailableEnergy==0&&!plan.CanExchange("guard"),"Reservations cannot overspend the shared pool.");
        s=new BattleState(19);plan=new BattlePlan(s);Hand(s,2,"focus","nova","barrier");Hand(s,0,"cleave");
        Check(plan.Enqueue("focus",2)&&plan.Enqueue("nova",0)&&plan.Enqueue("barrier",2)&&plan.Enqueue("cleave",0),"Energy generation funds later queued actions in order.");
        plan.Remove(0);Check(plan.Cards.Count==2&&plan.AvailableEnergy==1,"Cancelling energy generation also returns unaffordable dependent cards.");
        s=new BattleState(19);plan=new BattlePlan(s);Hand(s,0,"guard");s.Heroes[1].Health=0;
        Check(!plan.Enqueue("guard",1),"A defeated ally is not a legal queued target.");
        s=new BattleState(19);plan=new BattlePlan(s);Hand(s,0,"slash","guard","thrust");Hand(s,1,"mark","poison");Hand(s,2,"focus");
        plan.Enqueue("focus",2);plan.Enqueue("slash",0);plan.Enqueue("guard",0);plan.Enqueue("thrust",0);plan.Enqueue("mark",0);
        Check(plan.Cards.Count==5&&!plan.Enqueue("poison",0),"The queue is capped at five even when energy remains.");
        return new{suite="Queue reservations",passed=assertions};
    }
    public static async Task<object> Interactions()
    {
        assertions=0;var screen=Screen();screen.Restart();await Idle(screen);await Task.Delay(330);
        Check(!screen.HandVisible,"The hand starts lowered.");
        Hand(screen.State,0,"slash","guard","counter");
        var hero=BoundArrayButton(screen,"Heroes",0);hero.onClick.Invoke();await Task.Delay(330);
        Check(screen.HandVisible&&screen.ActiveHero==0,"Clicking a character raises that character's hand.");
        var serialized=new SerializedObject(screen);var hand=(RectTransform)serialized.FindProperty("view.HandTray").objectReferenceValue;
        Check(Mathf.Abs(hand.anchoredPosition.y+80)<1,"The hand finishes its upward transition.");
        var card=BoundArrayButton(screen,"Cards",0,"Play");card.onClick.Invoke();
        Check(screen.Plan.Cards.Count==0&&screen.SelectedCard=="slash","Clicking a targeted card enters aiming without spending energy.");
        int health=screen.State.Enemies[1].Health;screen.SelectTarget(true,1);
        Check(screen.Plan.Cards.Count==1&&screen.Plan.Cards[0].Target==1&&screen.Plan.AvailableEnergy==5&&screen.State.Enemies[1].Health==health,"Selecting the target queues the card and reserves its cost without premature damage.");
        var queued=BoundArrayButton(screen,"QueueCards",0);
        ExecuteEvents.Execute(queued.gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Right},ExecuteEvents.pointerClickHandler);
        Check(screen.Plan.Cards.Count==0&&screen.Plan.AvailableEnergy==6,"Right click removes a queued card and returns its cost.");
        card=BoundArrayButton(screen,"Cards",0,"Play");var drag=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=card.transform.position};
        ExecuteEvents.Execute(card.gameObject,drag,ExecuteEvents.beginDragHandler);
        var drop=(RectTransform)new SerializedObject(screen).FindProperty("view.QueueDropArea").objectReferenceValue;
        var targetButton=BoundArrayButton(screen,"Enemies",1);drag.position=((RectTransform)targetButton.transform).TransformPoint(((RectTransform)targetButton.transform).rect.center);ExecuteEvents.Execute(card.gameObject,drag,ExecuteEvents.dragHandler);ExecuteEvents.Execute(card.gameObject,drag,ExecuteEvents.endDragHandler);
        Check(screen.Plan.Cards.Count==1&&screen.Plan.Cards[0].Target==1,"Dragging a hand card onto a target queues that exact target.");
        var source=screen.GetComponentsInChildren<BattleIllustration>().First(a=>a.transform.parent.parent.name=="Player카엘");var original=source.transform.localPosition;
        BoundButton(screen,"view.EndTurn").onClick.Invoke();Check(screen.IsPresenting,"Execution starts a visible playback phase.");
        int queuedCount=screen.Plan.Cards.Count;screen.Advance();screen.CancelQueued(0);Check(screen.Plan.Cards.Count==queuedCount,"Playback rejects duplicate execution and cancellation.");
        await Task.Delay(610);Check(source.transform.localPosition!=original,"The attacker visibly moves during its attack.");
        await Idle(screen);Check(screen.State.Turn==2&&screen.Plan.Cards.Count==0,"The queue resolves before the next player turn.");
        Check(screen.State.Heroes.Sum(h=>h.Health)<104,"Enemies take visible retaliatory actions.");
        Check(Vector3.Distance(source.transform.localPosition,original)<.01f,"Attacker position is restored after playback.");
        Check(!screen.HandVisible,"The hand lowers again during combat.");
        screen.ShowCatalog();Canvas.ForceUpdateCanvases();var scroll=screen.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
        var options=new SerializedObject(screen).FindProperty("view.ModalOptions");Check(options.arraySize==34,"The catalogue contains all thirty-four cards.");
        Check(!screen.GetComponentsInChildren<CanvasGroup>().First(g=>g.name=="BattleContent").interactable,"A modal blocks content input.");
        screen.CloseModal();screen.ShowRules();Check(screen.ModalOpen,"Rules remain accessible.");screen.CloseModal();
        screen.SelectHero(0);await Task.Delay(330);screen.enabled=false;screen.enabled=true;screen.SelectHero(0);await Task.Delay(330);
        Hand(screen.State,0,"slash","guard","counter");screen.Render();BoundArrayButton(screen,"Cards",0,"Play").onClick.Invoke();screen.SelectTarget(true,0);Check(screen.Plan.Cards.Count==1,"Re-enabling does not duplicate listeners.");
        screen.Advance();await Task.Delay(180);screen.enabled=false;int sum=screen.State.Heroes.Sum(h=>h.Health);await Task.Delay(400);
        Check(!screen.IsPresenting&&screen.State.Heroes.Sum(h=>h.Health)==sum,"Disabling cancels pending playback and future actions.");
        screen.enabled=true;screen.Restart();await Idle(screen);
        Check(UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude).Length==1&&EventSystem.current.GetComponent<InputSystemUIInputModule>()!=null,"A single Input System EventSystem handles input.");
        return new{suite="Hand, queue and combat UI",passed=assertions};
    }
    public static object Layout()
    {
        assertions=0;var screen=Screen();Canvas.ForceUpdateCanvases();
        foreach(var name in new[]{"Battlefield","EndTurnButton"})
        {
            var rect=screen.GetComponentsInChildren<RectTransform>().First(r=>r.name==name);var corners=new Vector3[4];rect.GetWorldCorners(corners);
            Check(rect.rect.width>0&&rect.rect.height>0,name+" has a nonzero area.");
            Check(corners.All(v=>v.x>=-1&&v.y>=-1&&v.x<=UnityEngine.Screen.width+1&&v.y<=UnityEngine.Screen.height+1),name+" stays inside the frame.");
        }
        var field=screen.GetComponentsInChildren<RectTransform>().First(r=>r.name=="Battlefield");Check(field.rect.height>=800,"The battlefield occupies most of the screen.");
        foreach(var label in screen.GetComponentsInChildren<TMP_Text>().Where(t=>!string.IsNullOrWhiteSpace(t.text)))
        {
            if(label.GetComponentsInParent<CanvasGroup>().Any(g=>g.alpha<.01f))continue;
            label.ForceMeshUpdate();Check(!label.isTextOverflowing,label.name+" overflows its area.");Check(label.textInfo.characterCount>0,label.name+" generated text geometry.");
        }
        foreach(var art in screen.GetComponentsInChildren<BattleIllustration>())
        {
            if(art.GetComponentsInParent<CanvasGroup>().Any(g=>g.alpha<.01f))continue;
            var renderer=art.GetComponent<CanvasRenderer>();Check(renderer!=null&&renderer.GetMesh()!=null&&renderer.GetMesh().vertexCount>0,art.name+" renders vector geometry.");
        }
        var hero=BoundArrayButton(screen,"Heroes",0);var enemy=BoundArrayButton(screen,"Enemies",0);
        Check(hero.transform.position.x<UnityEngine.Screen.width*.5f&&enemy.transform.position.x>UnityEngine.Screen.width*.5f,"Players are left and enemies are right.");
        return new{suite="Battle screen layout",passed=assertions,resolution=new[]{UnityEngine.Screen.width,UnityEngine.Screen.height}};
    }
    public static async Task<object> Targeting()
    {
        assertions=0;var screen=Screen();screen.Restart();await Idle(screen);Hand(screen.State,0,"slash","guard","counter");screen.SelectHero(0);await Task.Delay(330);
        BoundArrayButton(screen,"Cards",0,"Play").onClick.Invoke();await Task.Delay(40);
        var arrow=(BattleAimArrow)new SerializedObject(screen).FindProperty("view.AimArrow").objectReferenceValue;
        Check(arrow.gameObject.activeSelf&&!arrow.raycastTarget&&arrow.GetComponent<CanvasRenderer>().GetMesh().vertexCount>0,"A visible aiming arrow does not block target clicks.");
        Check(screen.Plan.Cards.Count==0&&screen.State.Energy==6,"Choosing an attack waits for an explicit target.");
        screen.SelectTarget(true,1);Check(screen.Plan.Cards.Count==1&&screen.Plan.Cards[0].Target==1&&!arrow.gameObject.activeSelf,"Clicking a target registers the chosen target and closes the arrow.");
        BoundArrayButton(screen,"QueueCards",0).onClick.Invoke();await Task.Delay(30);Check(arrow.gameObject.activeSelf,"A queued card can enter retargeting mode.");
        screen.SelectTarget(true,0);Check(screen.Plan.Cards[0].Target==0&&!arrow.gameObject.activeSelf,"Retargeting updates the existing queue entry.");screen.CancelQueued(0);
        BoundArrayButton(screen,"Cards",1,"Play").onClick.Invoke();screen.SelectTarget(false,2);Check(screen.Plan.Cards.Count==1&&screen.Plan.Cards[0].Target==2,"A support card can target another ally.");screen.CancelQueued(0);
        var card=BoundArrayButton(screen,"Cards",0,"Play");var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=card.transform.position};
        ExecuteEvents.Execute(card.gameObject,e,ExecuteEvents.beginDragHandler);var drop=(RectTransform)new SerializedObject(screen).FindProperty("view.QueueDropArea").objectReferenceValue;e.position=drop.TransformPoint(drop.rect.center);
        ExecuteEvents.Execute(card.gameObject,e,ExecuteEvents.dragHandler);ExecuteEvents.Execute(card.gameObject,e,ExecuteEvents.endDragHandler);
        Check(screen.Plan.Cards.Count==0&&screen.SelectedCard=="slash","Dropping a targeted card in the queue requests its target.");screen.SelectTarget(true,1);
        Check(screen.Plan.Cards.Count==1&&screen.Plan.Cards[0].Target==1,"A queue drop completes after explicit target selection.");
        screen.CancelQueued(0);screen.BeginCardDrag("slash");Check(!screen.TryDropCard("slash",new Vector2(-500,-500),null)&&screen.Plan.Cards.Count==0,"An invalid drop returns the card without reserving energy.");
        screen.Restart();await Idle(screen);return new{suite="Click, arrow and drag targeting",passed=assertions};
    }
    public static async Task<object> ReviewState(string state)
    {
        var screen=Screen();screen.Restart();await Idle(screen);
        Hand(screen.State,0,"slash","guard","counter");screen.SelectHero(0);await Task.Delay(340);
        if(state=="queue") {screen.QueueCard("slash");screen.QueueCard("guard",1);await Task.Delay(160);}
        else if(state=="aim") {screen.SelectCardAt(0);await Task.Delay(80);}
        else if(state=="attack") {screen.QueueCard("slash");screen.Advance();await Task.Delay(390);EditorApplication.isPaused=true;}
        return new{state,playing=screen.IsPresenting,hand=screen.HandVisible};
    }
    public static async Task<object> HitTesting()
    {
        assertions=0;var screen=Screen();screen.Restart();await Idle(screen);Hand(screen.State,0,"slash","guard","counter");screen.SelectHero(0);await Task.Delay(340);Canvas.ForceUpdateCanvases();
        var button=BoundArrayButton(screen,"Cards",1,"Play");var rect=(RectTransform)button.transform;var point=rect.TransformPoint(rect.rect.center);
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
        Check(hits.Count>0&&hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>()==button,"The raised hand is not covered by the queue or another panel.");
        screen.QueueCard("slash");await Task.Delay(80);Canvas.ForceUpdateCanvases();var queued=BoundArrayButton(screen,"QueueCards",0);rect=(RectTransform)queued.transform;point=rect.TransformPoint(rect.rect.center);hits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
        Check(hits.Count>0&&hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>()==queued,"The queued card receives pointer clicks.");
        screen.Restart();await Idle(screen);return new{suite="Pointer hit testing",passed=assertions};
    }
    public static object SupportWithoutHealing()
    {
        assertions=0;
        var support=BattleState.Cards.Where(c=>c.Archetype==2).ToArray();
        Check(support.All(c=>c.Damage==0&&c.Poison==0),"Buffer cards never directly attack.");
        foreach(var card in support)
        {
            var s=new BattleState(19);s.Heroes[0].Health=10;s.Heroes[1].Health=8;s.Heroes[2].Health=6;
            var health=s.Heroes.Select(h=>h.Health).ToArray();int enemies=s.Enemies.Sum(e=>e.Health);Hand(s,2,card.Id);
            Check(s.Play(card.Id,0)&&s.Heroes.Select(h=>h.Health).SequenceEqual(health)&&s.Enemies.Sum(e=>e.Health)==enemies,card.Name+" supports without healing or direct damage.");
        }
        var state=new BattleState(19);Hand(state,2,"spark");Hand(state,0,"slash");state.Play("spark",0);state.Enemies[0].Health=60;state.Enemies[0].MaxHealth=60;state.Enemies[0].Marked=true;state.Enemies[0].Vulnerable=2;
        Check(state.Heroes[0].Power==3&&state.Play("slash",0)&&state.Enemies[0].Health==32&&state.Heroes[0].Power==0,"Second-stage attack, power, mark and vulnerability combine once.");
        state=new BattleState(19);state.Heroes[0].Health=10;state.Heroes[1].Health=0;foreach(var enemy in state.Enemies){enemy.Health=1;enemy.Poison=5;}
        var before=state.Heroes.Select(h=>h.Health).ToArray();state.EndTurn();state.NextWave();
        Check(state.Heroes.Select(h=>h.Health).SequenceEqual(before),"Changing encounters never heals or revives the party.");
        return new{suite="Buffs and shields without healing",passed=assertions};
    }
    static UnityEngine.UI.Button PreparationButton(PartySetupScreen setup,string field,int index,string member="Select")
    {
        var item=new SerializedObject(setup).FindProperty("view."+field).GetArrayElementAtIndex(index);
        return (UnityEngine.UI.Button)(member==null?item:item.FindPropertyRelative(member)).objectReferenceValue;
    }
    public static object PreparationLayout()
    {
        assertions=0;var setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();if(setup==null)throw new InvalidOperationException("Open preparation in Play Mode.");Canvas.ForceUpdateCanvases();
        Check(PreparationButton(setup,"Slots",0).transform.position.x<UnityEngine.Screen.width*.5f&&PreparationButton(setup,"Enemies",0).transform.position.x>UnityEngine.Screen.width*.5f,"The ally lane is left and the enemy lane is right.");
        foreach(var label in setup.GetComponentsInChildren<TMP_Text>().Where(t=>!string.IsNullOrEmpty(t.text)))
        {label.ForceMeshUpdate();Check(!label.isTextOverflowing,label.name+" overflows in preparation.");}
        var scroll=(UnityEngine.UI.ScrollRect)new SerializedObject(setup).FindProperty("view.DeckScroll").objectReferenceValue;
        Check(scroll.content.rect.height>scroll.viewport.rect.height&&scroll.vertical&&scroll.verticalScrollbar!=null,"The deck retains all ten rows through a visible vertical scroll view.");
        return new{suite="Formation comparison layout",passed=assertions,resolution=new[]{UnityEngine.Screen.width,UnityEngine.Screen.height}};
    }
    public static async Task<object> PreparationPreviewAndDrag()
    {
        assertions=0;var setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();if(setup==null)throw new InvalidOperationException("Open preparation in Play Mode.");setup.Reset();
        var original=setup.Draft.Party.ToArray();
        for(int round=0;round<BattleState.WaveNames.Length;round++)
        {
            PreparationButton(setup,"RoundButtons",round,null).onClick.Invoke();var expected=BattleState.CreateEncounterEnemies(round);
            Check(setup.PreviewRound==round&&setup.PreviewEnemies.Select(e=>e.Name+e.Health+e.Attack).SequenceEqual(expected.Select(e=>e.Name+e.Health+e.Attack)),"Round preview matches actual encounter data.");
        }
        Check(setup.Draft.Party.SequenceEqual(original),"Inspecting future rounds never changes the formation.");setup.SelectRound(0);
        var source=PreparationButton(setup,"Roster",4);var target=PreparationButton(setup,"Slots",1);
        var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=source.transform.position};ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.beginDragHandler);
        var serialized=new SerializedObject(setup);var preview=(RectTransform)serialized.FindProperty("view.DragPreview").objectReferenceValue;
        Check(setup.IsDragging&&preview.gameObject.activeSelf&&((TMP_Text)serialized.FindProperty("view.PlayerInfo").objectReferenceValue).text.Contains("노아"),"Dragging a roster character displays their information and preview.");
        e.position=((RectTransform)target.transform).TransformPoint(((RectTransform)target.transform).rect.center);ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.dragHandler);
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(e,hits);Check(hits.Count>0&&hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>()==target,"The drag preview does not block the destination slot.");
        ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.endDragHandler);Check(!setup.IsDragging&&!preview.gameObject.activeSelf&&setup.Draft.Party[1]=="noa","Dropping into a slot commits the selected character.");
        serialized=new SerializedObject(setup);var roster=serialized.FindProperty("view.Roster");
        Check(((GameObject)roster.GetArrayElementAtIndex(4).FindPropertyRelative("EquippedCheck").objectReferenceValue).activeSelf&&!((GameObject)roster.GetArrayElementAtIndex(1).FindPropertyRelative("EquippedCheck").objectReferenceValue).activeSelf,"Equipped checkmarks update when a character is replaced.");
        source=PreparationButton(setup,"Slots",0);target=PreparationButton(setup,"Slots",2);e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=source.transform.position};
        ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.beginDragHandler);e.position=((RectTransform)target.transform).TransformPoint(((RectTransform)target.transform).rect.center);ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.dragHandler);ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.endDragHandler);
        Check(setup.Draft.Party.SequenceEqual(new[]{"sera","noa","kael"})&&setup.Draft.Party.Distinct().Count()==3,"Dragging an equipped character swaps slots without duplication.");
        var before=setup.Draft.Party.ToArray();source=PreparationButton(setup,"Roster",3);e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=source.transform.position};ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.beginDragHandler);e.position=new Vector2(-300,-300);ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.endDragHandler);
        Check(setup.Draft.Party.SequenceEqual(before)&&!setup.IsDragging,"An invalid drop leaves the formation unchanged.");
        e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=source.transform.position};ExecuteEvents.Execute(source.gameObject,e,ExecuteEvents.beginDragHandler);source.GetComponent<PartyCharacterDrag>().enabled=false;
        Check(!setup.IsDragging&&!preview.gameObject.activeSelf,"Disabling a drag source cancels its preview safely.");source.GetComponent<PartyCharacterDrag>().enabled=true;
        setup.OpenDeck(setup.Draft.Party[0]);var scroll=(UnityEngine.UI.ScrollRect)new SerializedObject(setup).FindProperty("view.DeckScroll").objectReferenceValue;scroll.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();
        ExecuteEvents.Execute(scroll.gameObject,new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-4)},ExecuteEvents.scrollHandler);await Task.Delay(60);
        Check(scroll.verticalNormalizedPosition<.99f,"The complete deck can be scrolled with the pointer wheel.");scroll.verticalNormalizedPosition=1;setup.CloseDeck();setup.Reset();setup.SelectRound(0);
        return new{suite="Round information and drag formation",passed=assertions};
    }
    public static object Loadouts()
    {
        assertions=0;Check(BattleSetup.Characters.Length==6&&BattleSetup.Characters.GroupBy(c=>c.Role).All(g=>g.Count()==2),"Two characters exist for each role.");
        var setup=new BattleLoadout();Check(setup.Validate(out _),"The default formation is valid.");
        setup.ReplaceMember(1,"bram");Check(setup.Party[1]=="bram"&&setup.Party.Distinct().Count()==3,"A new tank can be selected independently of slot.");
        Check(setup.ChangeCard("bram","recover",-1)&&setup.ChangeCard("bram","slash",1),"Deck editing replaces a card with a second copy.");
        Check(!setup.ChangeCard("bram","slash",1)&&setup.Validate(out _),"A third copy is rejected.");
        var state=new BattleState(19,setup);Check(state.Heroes[1].CharacterId=="bram"&&state.Heroes[1].MaxHealth==48,"The formation reaches the battle model.");
        var cards=state.Hands[1].Select(state.ResolveCard).Concat(state.ExchangeOptions(state.Hands[1][0])).Where(c=>c.DefinitionId=="slash").ToArray();
        Check(cards.Length==2&&cards[0].Id!=cards[1].Id&&cards.All(c=>c.Hero==1&&c.Archetype==0),"Duplicate copies retain distinct IDs and the correct owner.");
        Hand(state,1,cards.Select(c=>c.Id).ToArray());var plan=new BattlePlan(state);
        Check(plan.Enqueue(cards[0].Id,0)&&plan.Enqueue(cards[1].Id,0),"Both copies can be queued separately.");
        plan.Remove(0);Check(plan.Cards.Count==1&&plan.Cards[0].CardId==cards[1].Id,"Cancelling one copy preserves the other.");
        int hp=state.Enemies[0].Health;Check(state.Play(cards[0].Id,0)&&state.Play(cards[1].Id,0)&&state.Enemies[0].Health==hp-18,"Each copy is paid once and actual sequential plays advance eight to ten damage.");
        var actions=state.DrainActions();Check(actions.Length==1&&actions[0].ActorIndex==1&&actions[0].Effect==BattleEffect.Slash,"A tank in a different slot keeps its attack style.");
        var clone=setup.Clone();clone.ChangeCard("bram","slash",-1);Check(setup.DeckFor("bram").Count==10&&clone.DeckFor("bram").Count==9,"Draft and committed deck data are independent.");
        Check(!clone.Validate(out _),"An incomplete deck cannot enter battle.");
        return new{suite="Roles, party and duplicate decks",passed=assertions};
    }
    public static async Task<object> PreparationFlow()
    {
        assertions=0;var setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();if(setup==null)throw new InvalidOperationException("Start in PartySetup Play Mode.");
        setup.Reset();setup.SelectSlot(0);setup.ChooseCharacter(3);setup.SelectSlot(1);setup.ChooseCharacter(4);setup.SelectSlot(2);setup.ChooseCharacter(5);setup.MoveSlot(2,-1);
        Check(setup.Draft.Party.SequenceEqual(new[]{"bram","iris","noa"}),"Roster selection and formation order work.");
        setup.ChangeCard(1,-1);var serialized=new SerializedObject(setup);var start=(UnityEngine.UI.Button)serialized.FindProperty("view.Start").objectReferenceValue;
        Check(!start.IsInteractable(),"A nine-card draft disables battle entry.");setup.ChangeCard(0,1);
        Check(start.IsInteractable()&&setup.Draft.DeckFor("iris").Count(id=>id=="mark")==2,"A valid edited ten-card deck enables entry.");
        foreach(var label in setup.GetComponentsInChildren<TMP_Text>()){label.ForceMeshUpdate();Check(!label.isTextOverflowing,label.name+" overflows in preparation.");}
        start.onClick.Invoke();await Unity.Pipeline.Scripting.Wait.Until(()=>SceneManager.GetActiveScene().name==BattleSetup.BattleScene&&UnityEngine.Object.FindAnyObjectByType<BattleScreen>()?.Plan!=null,timeoutMs:10000);
        var battle=Screen();await Idle(battle);Check(battle.State.Wave==0&&battle.State.Heroes.Select(h=>h.CharacterId).SequenceEqual(new[]{"bram","iris","noa"}),"The selected party crosses the scene boundary.");
        var pool=battle.State.Hands[1].Select(battle.State.ResolveCard).Concat(battle.State.ExchangeOptions(battle.State.Hands[1][0])).ToArray();
        Check(pool.Count(c=>c.DefinitionId=="mark")==2&&!pool.Any(c=>c.DefinitionId=="shot"),"The edited deck crosses the scene boundary.");
        battle.OpenPreparation();await Unity.Pipeline.Scripting.Wait.Until(()=>UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>()?.Draft!=null,timeoutMs:10000);
        setup=UnityEngine.Object.FindAnyObjectByType<PartySetupScreen>();Check(setup.Draft.Party[1]=="iris"&&setup.Draft.DeckFor("iris").Count(id=>id=="mark")==2,"Returning to preparation retains the committed formation.");
        setup.Reset();setup.StartBattle();await Unity.Pipeline.Scripting.Wait.Until(()=>UnityEngine.Object.FindAnyObjectByType<BattleScreen>()?.Plan!=null,timeoutMs:10000);await Idle(Screen());
        return new{suite="Preparation scene and battle entry",passed=assertions};
    }
    public static async Task<object> TurnStartAndAdvance()
    {
        assertions=0;var screen=Screen();screen.Restart();
        await Unity.Pipeline.Scripting.Wait.Until(()=>UnityEngine.Object.FindAnyObjectByType<BattleEffects>().IsTurnStartPlaying,timeoutMs:4000);
        var effects=UnityEngine.Object.FindAnyObjectByType<BattleEffects>();await Task.Delay(280);var serialized=new SerializedObject(effects);
        var number=(TMP_Text)serialized.FindProperty("turnNumber").objectReferenceValue;var banner=(CanvasGroup)serialized.FindProperty("turnBanner").objectReferenceValue;
        Vector3 center=number.rectTransform.TransformPoint(number.rectTransform.rect.center);
        Check(number.text=="1턴"&&banner.alpha>.5f&&Vector2.Distance(center,new Vector2(UnityEngine.Screen.width*.5f,UnityEngine.Screen.height*.5f))<2,"The turn number appears in the center.");
        await Task.Delay(800);var cards=serialized.FindProperty("drawCards");Check(cards.arraySize==9,"Three mini cards are pooled for each character.");
        int visible=0;for(int i=0;i<cards.arraySize;i++){var root=(RectTransform)cards.GetArrayElementAtIndex(i).FindPropertyRelative("Root").objectReferenceValue;var group=(CanvasGroup)cards.GetArrayElementAtIndex(i).FindPropertyRelative("Group").objectReferenceValue;if(root.gameObject.activeSelf&&group.alpha>.3f)visible++;}
        Check(visible==9,"All living characters receive a visible three-card fan.");await Idle(screen);Check(!effects.IsTurnStartPlaying&&!banner.gameObject.activeSelf,"The turn introduction disappears after completion.");
        foreach(var enemy in screen.State.Enemies)enemy.Health=1;Hand(screen.State,0,"cleave","slash","guard");screen.SelectHero(0);await Task.Delay(360);screen.QueueCard("cleave");screen.Advance();await Idle(screen);
        Check(screen.State.Wave==1&&screen.State.Turn==2&&screen.State.Enemies.Length==3&&screen.State.Phase==BattlePhase.Player,"Victory automatically advances to the next encounter and player turn.");
        Check(!screen.HandVisible&&!effects.IsTurnStartPlaying,"The hand remains lowered after the next-turn deal.");
        screen.Restart();await Idle(screen);return new{suite="Turn banner, card deal and automatic progression",passed=assertions};
    }
    public static async Task<object> SetResolution(int width,int height)
    {
        var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");var window=EditorWindow.GetWindow(type);
        var sizesType=type.Assembly.GetType("UnityEditor.GameViewSizes");var sizes=sizesType.GetProperty("instance",BindingFlags.Static|BindingFlags.Public|BindingFlags.FlattenHierarchy).GetValue(null);
        var group=sizesType.GetProperty("currentGroup",flags).GetValue(sizes);var groupType=group.GetType();
        var get=groupType.GetMethod("GetGameViewSize",flags);int count=(int)groupType.GetMethod("GetTotalCount",flags).Invoke(group,null);
        var selected=type.GetProperty("selectedSizeIndex",flags);
        if(SessionState.GetBool("ProjectLC.BattleViewSizeSaved",false))
        {
            var free=get.Invoke(group,new object[]{0});var ft=free.GetType();
            ft.GetProperty("width",flags).SetValue(free,SessionState.GetInt("ProjectLC.BattleViewWidth",0));
            ft.GetProperty("height",flags).SetValue(free,SessionState.GetInt("ProjectLC.BattleViewHeight",0));
            var kind=ft.GetProperty("sizeType",flags);kind.SetValue(free,Enum.Parse(kind.PropertyType,SessionState.GetString("ProjectLC.BattleViewSizeType","AspectRatio")));
            SessionState.EraseBool("ProjectLC.BattleViewSizeSaved");
        }
        for(int i=1;i<count;i++)
        {
            var size=get.Invoke(group,new object[]{i});var st=size.GetType();
            if((int)st.GetProperty("width",flags).GetValue(size)!=width||(int)st.GetProperty("height",flags).GetValue(size)!=height||st.GetProperty("sizeType",flags).GetValue(size).ToString()!="FixedResolution")continue;
            selected.SetValue(window,i);window.Repaint();EditorApplication.QueuePlayerLoopUpdate();await Task.Delay(180);
            return new{preset=st.GetProperty("displayText",flags).GetValue(size),requested=new[]{width,height},rendered=new[]{UnityEngine.Screen.width,UnityEngine.Screen.height}};
        }
        throw new InvalidOperationException("No existing fixed-resolution preset matches the requested size.");
    }
    public static async Task<object> HandTiming()
    {
        assertions=0;var screen=Screen();screen.Restart();await Idle(screen);screen.SelectHero(0);await Task.Delay(380);
        var button=BoundArrayButton(screen,"Cards",1,"Play");ExecuteEvents.Execute(button.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerEnterHandler);await Task.Delay(170);
        var serialized=new SerializedObject(screen);var tray=(RectTransform)serialized.FindProperty("view.HandTray").objectReferenceValue;var group=(CanvasGroup)serialized.FindProperty("view.HandGroup").objectReferenceValue;
        var card=(RectTransform)((GameObject)serialized.FindProperty("view.Cards").GetArrayElementAtIndex(1).FindPropertyRelative("Root").objectReferenceValue).transform;
        var frozen=card.anchoredPosition;var samples=new List<float>();int last=-1,poseChanges=0,reverseSteps=0;float previous=tray.anchoredPosition.y;
        Canvas.WillRenderCanvases frame=()=>
        {
            if(Time.frameCount==last)return;last=Time.frameCount;samples.Add(Time.unscaledDeltaTime*1000);
            if(tray.anchoredPosition.y>previous+.02f)reverseSteps++;previous=tray.anchoredPosition.y;
            if(group.alpha>.5f&&(card.anchoredPosition-frozen).sqrMagnitude>.04f)poseChanges++;
        };
        Canvas.willRenderCanvases+=frame;try{screen.HideHand();await Task.Delay(440);}finally{Canvas.willRenderCanvases-=frame;}
        Check(reverseSteps==0,"The descending tray never reverses direction.");Check(poseChanges==0,"Hover geometry stays frozen throughout the visible descent.");
        Check(tray.anchoredPosition.y==-440&&group.alpha==0,"The hand finishes completely below the frame.");
        return new{suite="Hovered hand descent",passed=assertions,frames=samples.Count,averageMs=samples.Count>0?samples.Average():0,maximumMs=samples.Count>0?samples.Max():0};
    }
    public static async Task<object> ReviewTurnStart(int milliseconds)
    {
        var screen=Screen();screen.Restart();await Unity.Pipeline.Scripting.Wait.Until(()=>UnityEngine.Object.FindAnyObjectByType<BattleEffects>().IsTurnStartPlaying,timeoutMs:4000);
        await Task.Delay(milliseconds);EditorApplication.isPaused=true;return new{turn=screen.State.Turn,milliseconds};
    }
}


