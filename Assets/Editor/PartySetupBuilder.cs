using System;
using System.IO;
using System.Linq;
using ProjectLC.Battle;
using ProjectLC.Preparation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static ProjectLC.Editor.BattleScreenBuilder;

namespace ProjectLC.Editor
{
    public static partial class PartySetupBuilder
    {
        const string ScenePath="Assets/Scenes/PartySetup.unity";
        static readonly Color Panel=BattleScreen.Hex("132226"),Card=BattleScreen.Hex("203237"),Border=BattleScreen.Hex("354446"),Gold=BattleScreen.Gold,Text=BattleScreen.Paper,Muted=BattleScreen.Muted;
        [MenuItem("ProjectLC/UI/Build Or Update Party Setup")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before building preparation.");
            var active=EditorSceneManager.GetActiveScene();if(active.isDirty)throw new InvalidOperationException("Save the current scene first.");
            var scene=active;
            if(active.path!=ScenePath)
            {
                if(File.Exists(ScenePath))scene=EditorSceneManager.OpenScene(ScenePath);
                else{scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorSceneManager.SaveScene(scene,ScenePath);}
            }
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Battle/Fonts/BattleKoreanSDF.asset");
            if(font==null)throw new InvalidOperationException("Build the battle UI font first.");UseFont(font);
            var camera=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="PreparationCamera");
            if(camera==null){camera=new GameObject("PreparationCamera",typeof(Camera),typeof(AudioListener));camera.tag="MainCamera";}
            var cam=camera.GetComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=BattleScreen.Hex("0C1519");cam.orthographic=true;camera.transform.position=new Vector3(0,0,-10);
            var root=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="PreparationCanvas");if(root==null)root=new GameObject("PreparationCanvas",typeof(RectTransform));
            Get<Canvas>(root).renderMode=RenderMode.ScreenSpaceOverlay;Get<GraphicRaycaster>(root);
            var scaler=Get<CanvasScaler>(root);scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            Stretch(Box("Backdrop",root.transform,BattleScreen.Hex("0C1519"),0,0,1920,1080).rectTransform);
            var layout=Rect("PartySetupScreen",root.transform,0,0,1920,1080);layout.anchorMin=layout.anchorMax=layout.pivot=new Vector2(.5f,.5f);layout.anchoredPosition=Vector2.zero;
            var b=new PartySetupScreen.Bindings{Interaction=Get<CanvasGroup>(layout.gameObject)};
            Art("BrandEmblem",layout,BattleIllustration.IllustrationKind.Star,Gold,48,32,40,40);
            Label("Title",layout,"원정 편성",32,Text,104,24,340,58,true);Remove(layout,"Subtitle");
            var preparing=Box("PreparingBadge",layout,Card,450,42,136,36);Label("Status",preparing.transform,"편성 중",18,Gold,0,0,136,36,true,TextAlignmentOptions.Center);
            b.Reset=Button("ResetPartyButton",layout,"기본 편성",18,Muted,1698,36,174,48,Panel);
            Box("HeaderLine",layout,Border,48,110,1824,1);
            b.RoundTitle=Label("RoundTitle",layout,"라운드 1 / 3 · 경계의 숲",24,Text,48,124,888,42,true);
            b.RoundButtons=new UnityEngine.UI.Button[BattleState.WaveNames.Length];b.RoundAccents=new UnityEngine.UI.Image[b.RoundButtons.Length];
            for(int i=0;i<b.RoundButtons.Length;i++)
            {
                var button=Button("RoundButton"+(i+1),layout,(i+1)+"  "+BattleState.WaveNames[i],17,Muted,984+i*304,128,280,38,Panel);
                b.RoundButtons[i]=button;b.RoundAccents[i]=Box("RoundAccent",button.transform,i==0?Gold:Border,0,36,280,2);
            }
            Label("PlayerLaneTitle",layout,"나의 파티",20,Gold,48,180,888,30,true);
            Label("EnemyLaneTitle",layout,"상대",20,Muted,984,180,888,30,true,TextAlignmentOptions.Right);
            b.Slots=new PartySetupScreen.PartySlot[BattleLoadout.PartySize];for(int i=0;i<b.Slots.Length;i++)b.Slots[i]=Slot(layout,i);
            var enemies=Rect("EnemyFormation",layout,984,218,888,210);b.Enemies=new PartySetupScreen.EnemyView[3];for(int i=0;i<3;i++)b.Enemies[i]=Enemy(enemies,i);
            b.PlayerInfo=Label("PlayerInfo",layout,"",17,Muted,48,438,888,38);
            b.EnemyInfo=Label("EnemyInfo",layout,"",17,Muted,984,438,888,38,false,TextAlignmentOptions.Right);
            Label("RosterTitle",layout,"캐릭터",22,Text,48,490,560,36,true);
            var roster=Rect("CharacterRoster",layout,48,538,1824,428);b.Roster=new PartySetupScreen.RosterChoice[BattleSetup.Characters.Length];for(int i=0;i<b.Roster.Length;i++)b.Roster[i]=Roster(roster,i);
            foreach(string obsolete in new[]{"DeckTitle","DeckLimit","DeckCount","DeckViewport","DeckScrollbar","DeckEditor"})Remove(layout,obsolete);
            BuildDeckWindow(root.transform,b);
            var ready=Box("ReadyPanel",layout,Panel,48,1004,1824,60);Remove(ready.transform,"ReadyTitle");
            b.Summary=Label("RoleSummary",ready.transform,"",17,Muted,20,10,820,40);
            b.Validation=Label("Validation",ready.transform,"출전 준비 완료",17,Muted,870,10,610,40,false,TextAlignmentOptions.Right);
            b.Start=Button("StartBattleButton",ready.transform,"1라운드 출전 →",22,BattleScreen.Hex("182123"),1534,6,278,48,Gold);b.StartLabel=b.Start.GetComponentInChildren<TMP_Text>();
            DragPreview(layout,b);
            var events=UnityEngine.Object.FindObjectsByType<EventSystem>();if(events.Length==0)new GameObject("PreparationEventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule)).GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            var screen=Get<PartySetupScreen>(root);screen.Configure(b);EditorUtility.SetDirty(screen);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath).ToList();scenes.Insert(0,new EditorBuildSettingsScene(ScenePath,true));
            if(!scenes.Any(s=>s.path=="Assets/Scenes/SampleScene.unity"))scenes.Add(new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity",true));EditorBuildSettings.scenes=scenes.ToArray();AssetDatabase.SaveAssets();
        }
        static PartySetupScreen.PartySlot Slot(Transform parent,int index)
        {
            var select=Button("PartySlot"+(index+1),parent,"",20,Text,48+index*304,218,280,210,Card);Remove(select.transform,"Label");
            var selection=Get<UnityEngine.UI.Outline>(select.gameObject);selection.effectColor=Gold;selection.effectDistance=new Vector2(2,2);selection.enabled=index==0;
            var accent=Box("RoleAccent",select.transform,Gold,0,0,280,3);
            Label("SlotNumber",select.transform,(index+1).ToString("00"),14,Muted,14,8,70,26);
            var portrait=Art("Portrait",select.transform,(BattleIllustration.IllustrationKind)(index+1),Gold,18,42,82,142);
            var name=Label("CharacterName",select.transform,"카엘",24,Text,116,18,152,38,true);
            var role=Label("Role",select.transform,"탱커",17,Gold,116,58,152,30);
            var details=Label("CharacterDetails",select.transform,"검사 · 체력 42",14,Muted,116,96,152,30);
            var count=Label("CharacterDeckCount",select.transform,"덱 10 / 10",17,Muted,116,130,152,30);
            var passive=Label("PassiveName",select.transform,"",12,Gold,14,174,170,28);
            var left=Button("MoveLeft",select.transform,"←",20,Text,188,172,36,32,Panel);var right=Button("MoveRight",select.transform,"→",20,Text,232,172,36,32,Panel);
            return new PartySetupScreen.PartySlot{Select=select,Left=left,Right=right,Name=name,Role=role,Details=details,DeckCount=count,Passive=passive,Portrait=portrait,Accent=accent,Selection=selection,Drag=Get<PartyCharacterDrag>(select.gameObject)};
        }
        static PartySetupScreen.EnemyView Enemy(Transform parent,int index)
        {
            var select=Button("EnemySlot"+(index+1),parent,"",20,Text,index*304,0,280,210,Panel);Remove(select.transform,"Label");
            var selection=Get<UnityEngine.UI.Outline>(select.gameObject);selection.effectColor=Gold;selection.effectDistance=new Vector2(1,1);selection.enabled=false;
            Box("EnemyAccent",select.transform,Border,0,0,280,3);
            var name=Label("EnemyName",select.transform,"안개 늑대",21,Text,20,14,240,36,true);
            var portrait=Art("EnemyPortrait",select.transform,BattleIllustration.IllustrationKind.Wolf,BattleScreen.Hex("A0B6B1"),18,62,82,122);portrait.rectTransform.pivot=new Vector2(.5f,1);portrait.rectTransform.anchoredPosition=new Vector2(59,-62);portrait.rectTransform.localScale=new Vector3(-1,1,1);
            var kind=Label("EnemyKind",select.transform,"야수",16,Muted,120,62,148,30);
            var hp=Label("EnemyHealth",select.transform,"체력 24",21,Text,120,100,148,36,true);
            var attack=Label("EnemyAttack",select.transform,"공격 7",19,Muted,120,142,148,34);
            return new PartySetupScreen.EnemyView{Select=select,Name=name,Health=hp,Attack=attack,Kind=kind,Portrait=portrait,Selection=selection};
        }
        static PartySetupScreen.RosterChoice Roster(Transform parent,int index)
        {
            var select=Button("RosterCharacter"+(index+1),parent,"",20,Text,index*304,0,280,428,Panel);Remove(select.transform,"Label");
            var accent=Box("CharacterAccent",select.transform,Gold,0,0,280,2);
            var portrait=Art("Portrait",select.transform,BattleIllustration.IllustrationKind.Knight,Gold,86,68,108,160);
            var name=Label("CharacterName",select.transform,"카엘",27,Text,22,16,236,44,true);
            var role=Label("CharacterRole",select.transform,"탱커",18,Gold,22,230,236,28);
            var details=Label("CharacterDetails",select.transform,"검사 · 42",16,Muted,22,260,236,24);
            var passive=Label("PassiveName",select.transform,"",20,Gold,22,288,236,30,true);
            var passiveDescription=Label("PassiveDescription",select.transform,"",13,Muted,22,322,236,64);
            var check=Art("EquippedCheck",select.transform,BattleIllustration.IllustrationKind.Check,Gold,22,396,16,16);
            var status=Label("RosterStatus",select.transform,"",16,Gold,48,388,210,32);
            return new PartySetupScreen.RosterChoice{Select=select,Name=name,Role=role,Details=details,Status=status,Passive=passive,PassiveDescription=passiveDescription,Portrait=portrait,Accent=accent,EquippedCheck=check.gameObject,Drag=Get<PartyCharacterDrag>(select.gameObject)};
        }
        static void DragPreview(Transform parent,PartySetupScreen.Bindings b)
        {
            var root=Rect("CharacterDragPreview",parent,0,0,220,148);root.pivot=new Vector2(.5f,.5f);Layer(root.gameObject,70,false);b.DragPreview=root;b.DragGroup=Get<CanvasGroup>(root.gameObject);b.DragGroup.blocksRaycasts=false;b.DragGroup.interactable=false;
            Box("PreviewBackdrop",root,Card,0,0,220,148);Box("PreviewAccent",root,Gold,0,0,220,3);
            b.DragPortrait=Art("PreviewPortrait",root,BattleIllustration.IllustrationKind.Knight,Gold,12,28,70,108);
            b.DragName=Label("PreviewName",root,"",23,Text,96,24,114,38,true);b.DragDetails=Label("PreviewDetails",root,"",15,Muted,96,72,114,54);
            root.gameObject.SetActive(false);
        }
    }
}
