using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using ProjectLC.Battle;

namespace ProjectLC.Editor
{
    // Preserve the existing static data across Play Mode sessions without domain reload.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class BattleScreenBuilder
    {
        const string ScenePath="Assets/Scenes/SampleScene.unity";
        const string FontPath="Assets/UI/Battle/Fonts/BattleKoreanSDF.asset";
        static TMP_FontAsset font;
        static readonly Color Panel=BattleScreen.Hex("132226"),Border=BattleScreen.Hex("354446"),Gold=BattleScreen.Gold,Text=BattleScreen.Paper,Muted=BattleScreen.Muted;
        [MenuItem("ProjectLC/UI/Build Or Update Battle Screen")]
        public static void Build()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(scene.path!=ScenePath||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Open SampleScene outside Play Mode.");
            if(scene.isDirty)throw new InvalidOperationException("Save existing scene changes before updating the battle screen.");
            font=GetFont();
            var root=scene.GetRootGameObjects().FirstOrDefault(go=>go.name=="BattleCanvas");
            if(root==null){root=new GameObject("BattleCanvas",typeof(RectTransform));Undo.RegisterCreatedObjectUndo(root,"Build Battle UI");}
            var canvas=Get<Canvas>(root);canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=Get<CanvasScaler>(root);scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            Get<GraphicRaycaster>(root);
            Stretch(Box("Backdrop",root.transform,BattleScreen.Hex("0C1519"),0,0,1920,1080).rectTransform);
            var layout=Rect("BattleScreen",root.transform,0,0,1920,1080);layout.anchorMin=layout.anchorMax=layout.pivot=new Vector2(.5f,.5f);layout.anchoredPosition=Vector2.zero;
            var main=Rect("BattleContent",layout,0,0,1920,1080);var b=new BattleScreen.Bindings{MainContent=Get<CanvasGroup>(main.gameObject)};
            Remove(main,"CommandBackdrop","CommandTopEdge","BattleRecordCaption","BattleRecord","KeyboardHint");
            Header(main,b);Field(main,b);Hand(main,b);Queue(main,b);
            b.EndTurn=Button("EndTurnButton",main,"턴 종료 →",23,BattleScreen.Hex("182123"),1650,960,222,74,Gold);
            b.EndTurnLabel=b.EndTurn.GetComponentInChildren<TMP_Text>();
            Effects(layout,b);Modal(layout,b);
            var events=UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            if(events.Length==0)
            {
                var go=new GameObject("BattleEventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));Undo.RegisterCreatedObjectUndo(go,"Create Battle Input");
                go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            else if(events.Length!=1||events[0].GetComponent<InputSystemUIInputModule>()==null)throw new InvalidOperationException("Expected one Input System EventSystem.");
            var screen=Get<BattleScreen>(root);screen.Configure(b);EditorUtility.SetDirty(screen);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
        static TMP_FontAsset GetFont()
        {
            var asset=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if(asset==null)
            {
                var source=AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Battle/Fonts/NotoSansCJKkr-Regular.otf");
                if(source==null)throw new InvalidOperationException("Korean font import is incomplete.");
                asset=TMP_FontAsset.CreateFontAsset(source,48,6,GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,true);
                asset.name="BattleKoreanSDF";asset.atlasTextures[0].name="BattleKoreanAtlas";asset.material.name="BattleKoreanMaterial";
                AssetDatabase.CreateAsset(asset,FontPath);AssetDatabase.AddObjectToAsset(asset.material,asset);AssetDatabase.AddObjectToAsset(asset.atlasTextures[0],asset);
            }
            string[] paths={"Assets/UI/Battle/BattleScreen.cs","Assets/Scripts/Battle/BattleState.cs","Assets/Scripts/Battle/BattleForecast.cs","Assets/Scripts/Battle/BattlePassives.cs","Assets/UI/Battle/BattleEffects.cs","Assets/Editor/BattleScreenBuilder.cs","Assets/Scripts/Battle/BattleSetup.cs","Assets/UI/Preparation/PartySetupScreen.cs","Assets/Editor/PartySetupBuilder.cs","Assets/UI/Preparation/PartyDeckEditor.cs","Assets/Editor/PartyDeckBuilder.cs"};
            string characters=new string((string.Concat(paths.Where(File.Exists).Select(File.ReadAllText))+"…−").Where(c=>!char.IsControl(c)).Distinct().ToArray());
            asset.TryAddCharacters(characters,out string missing);EditorUtility.SetDirty(asset);
            foreach(var texture in asset.atlasTextures)EditorUtility.SetDirty(texture);
            return asset;
        }
        static void Header(RectTransform main,BattleScreen.Bindings b)
        {
            Art("BrandEmblem",main,BattleIllustration.IllustrationKind.Star,Gold,48,32,40,40);
            Label("GameTitle",main,"연계의 패",28,Text,100,27,280,46,true);
            Label("GameSubtitle",main,"T H E   H A N D S   B E T W E E N",13,Muted,101,70,330,24);
            b.Preparation=Button("PreparationButton",main,"편성",19,Muted,1300,36,120,48);
            b.Rules=Button("RulesButton",main,"플레이 방법",19,Muted,1438,36,142,48);
            b.Catalog=Button("CatalogButton",main,"카드 도감",19,Muted,1594,36,130,48);
            b.Restart=Button("RestartButton",main,"새 원정",19,Text,1738,36,134,48,Panel);
            Box("HeaderDivider",main,Border,48,110,1824,1);
            Label("EncounterIndex",main,"조우 /",16,Muted,48,130,80,28);
            b.Wave=Label("EncounterTitle",main,"경계의 숲",26,Text,128,119,370,49,true);
            b.RouteNodes=new UnityEngine.UI.Image[3];
            for(int i=0;i<3;i++){b.RouteNodes[i]=Box("RouteNode"+(i+1),main,i==0?Gold:Border,816+i*96,140,10,10);b.RouteNodes[i].rectTransform.localRotation=Quaternion.Euler(0,0,45);if(i<2)Box("RouteLink"+(i+1),main,Border,836+i*96,144,65,1);}
            b.Turn=Label("TurnLabel",main,"TURN 01",20,Gold,1702,125,170,40,true,TextAlignmentOptions.Right);
        }
        static void Field(RectTransform main,BattleScreen.Bindings b)
        {
            var field=Rect("Battlefield",main,48,180,1824,854);
            var backdrop=Art("ForestBackdrop",field,BattleIllustration.IllustrationKind.Forest,Color.white,0,0,1824,854);backdrop.raycastTarget=true;
            b.Background=Get<UnityEngine.UI.Button>(backdrop.gameObject);b.Background.targetGraphic=backdrop;b.Background.transition=Selectable.Transition.None;
            Box("FieldTopEdge",field,Border,0,0,1824,1);
            Label("PlayerLaneLabel",field,"아군",16,Muted,30,18,300,30);
            Label("EnemyLaneLabel",field,"적",16,Muted,1470,18,324,30,false,TextAlignmentOptions.Right);
            Remove(field,"CenterDivider");
            b.Heroes=new BattleScreen.UnitView[3];b.Enemies=new BattleScreen.UnitView[3];
            for(int i=0;i<3;i++)b.Heroes[i]=Unit("Player"+BattleState.HeroNames[i],field,74+i*240,70,BattleState.HeroNames[i],BattleScreen.HeroColors[i],(BattleIllustration.IllustrationKind)(i+1),false);
            for(int i=0;i<3;i++)b.Enemies[i]=Unit("EnemySlot"+(i+1),field,1130+i*290,70,i==0?"안개 늑대":"숲의 파수꾼",BattleScreen.Hex(i==0?"9EB4B0":"849E93"),i==0?BattleIllustration.IllustrationKind.Wolf:BattleIllustration.IllustrationKind.Sentinel,true);
            b.Enemies[2].Button.gameObject.SetActive(false);
            b.Hint=Label("TargetHint",field,"",20,Gold,240,50,1344,42,false,TextAlignmentOptions.Center);
        }
        static BattleScreen.UnitView Unit(string name,Transform parent,float x,float y,string title,Color accent,BattleIllustration.IllustrationKind kind,bool enemy)
        {
            var root=Rect(name,parent,x,y,210,448);var group=Get<CanvasGroup>(root.gameObject);
            var hit=Box("TargetSurface",root,new Color(.15f,.22f,.23f,.015f),0,0,210,448);hit.raycastTarget=true;
            var button=Get<UnityEngine.UI.Button>(hit.gameObject);button.targetGraphic=hit;SetColors(button);var colors=button.colors;colors.disabledColor=Color.white;button.colors=colors;
            var old=hit.GetComponent<UnityEngine.UI.Outline>();if(old!=null)Undo.DestroyObjectImmediate(old);
            var selection=Box("SelectionLine",hit.transform,Gold,15,433,180,2);selection.enabled=false;
            var intent=Label("IntentLabel",hit.transform,enemy?"공격 7":"",17,BattleScreen.Hex("D5AD92"),-12,0,234,36,false,TextAlignmentOptions.Center);
            var illustration=Art("CharacterIllustration",hit.transform,kind,accent,0,44,200,294);illustration.rectTransform.pivot=new Vector2(.5f,1);illustration.rectTransform.anchoredPosition=new Vector2(105,-44);illustration.rectTransform.localScale=new Vector3(enemy?-1:1,1,1);
            var label=Label("UnitName",hit.transform,title,23,Text,0,341,210,38,true,TextAlignmentOptions.Center);
            var track=Box("HealthTrack",hit.transform,BattleScreen.Hex("293B3D"),15,386,180,4);
            var fill=Box("HealthFill",track.transform,accent,0,0,180,4).rectTransform;Stretch(fill);
            BattleHealthBar.Attach(fill);
            BattleShieldBar.Attach(fill);
            var hp=Label("HealthValue",hit.transform,"42<size=16> / 42</size>",21,Text,15,393,180,40,false,TextAlignmentOptions.Center);
            var status=Label("StatusLabel",hit.transform,"",15,Gold,-8,433,226,30,false,TextAlignmentOptions.Center);
            return new BattleScreen.UnitView{Button=button,Name=label,Health=hp,Status=status,Intent=intent,HealthFill=fill,Group=group,Selection=selection,Illustration=illustration};
        }
        static void Hand(RectTransform main,BattleScreen.Bindings b)
        {
            var old=main.Find("CommandArea");if(main.Find("HandTray")==null&&old!=null)old.name="HandTray";
            var hand=Rect("HandTray",main,0,0,1400,350);hand.anchorMin=hand.anchorMax=hand.pivot=new Vector2(.5f,0);hand.anchoredPosition=new Vector2(0,-440);
            Layer(hand.gameObject,20,true);
            b.HandCanvas=Get<Canvas>(hand.gameObject);b.HandTray=hand;b.HandGroup=Get<CanvasGroup>(hand.gameObject);b.HandGroup.alpha=0;b.HandGroup.interactable=false;b.HandGroup.blocksRaycasts=false;
            Remove(hand,"HeroTab1","HeroTab2","HeroTab3","HandCount","SelectionDetail","EndTurnCaption");
            var oldTurn=hand.Find("EndTurnButton");if(oldTurn!=null)oldTurn.SetParent(main,false);
            Label("EnergyCaption",hand,"전체 행동력",17,Muted,12,68,180,30);
            b.Energy=Label("EnergyValue",hand,"<size=42>6</size><size=20> / 9</size>",26,Gold,12,98,180,80,true);
            b.Cancel=Button("HandCloseButton",hand,"×",28,Muted,1250,50,50,50,Panel);
            b.Cards=new BattleScreen.CardView[BattleState.HandSize];
            for(int i=0;i<b.Cards.Length;i++)b.Cards[i]=Card(hand,i);
        }
        static BattleScreen.CardView Card(Transform parent,int index)
        {
            var root=Rect("HandCard"+(index+1),parent,0,0,306,310);root.anchorMin=root.anchorMax=new Vector2(.5f,0);root.pivot=new Vector2(.5f,0);root.anchoredPosition=new Vector2((index-1)*246,30-Mathf.Abs(index-1)*22);root.localRotation=Quaternion.Euler(0,0,(1-index)*9);
            Get<CanvasGroup>(root.gameObject);
            Box("CardShadow",root,new Color(0,0,0,.3f),5,7,306,310);
            var face=Box("CardFace",root,BattleScreen.Hex("203237"),0,0,306,272);face.raycastTarget=true;
            var button=Get<UnityEngine.UI.Button>(face.gameObject);button.targetGraphic=face;SetColors(button);
            var input=Get<BattleCardInput>(face.gameObject);
            var outline=Get<UnityEngine.UI.Outline>(face.gameObject);outline.effectDistance=new Vector2(2,2);outline.effectColor=Gold;outline.enabled=false;
            var accent=Box("CardAccent",face.transform,BattleScreen.HeroColors[0],0,0,306,3);
            Box("CostTile",face.transform,BattleScreen.Hex("314448"),18,20,44,44);
            var cost=Label("Cost",face.transform,"1",27,Text,18,18,44,44,true,TextAlignmentOptions.Center);
            var type=Label("CardType",face.transform,"연계 공격",14,Gold,14,94,278,26,false,TextAlignmentOptions.Center);
            var title=Label("CardName",face.transform,"가르는 검",23,Text,80,46,212,44,true);
            var icon=Art("CardIcon",face.transform,BattleIllustration.IllustrationKind.Sword,BattleScreen.HeroColors[0],20,196,32,38);
            var description=Label("CardDescription",face.transform,"피해 8\n표식 대상에게 추가 피해 6",16,Text,62,193,224,48,false,TextAlignmentOptions.Center);
            Box("ComboStrip",face.transform,BattleScreen.Hex("17282D"),10,122,286,64);
            var combo=Label("ComboPreview",face.transform,"",17,Gold,14,123,278,62,true,TextAlignmentOptions.Center);
            var exchange=Button("ExchangeButton",root,"교환 · 1",16,Muted,0,274,306,36,BattleScreen.Hex("18292E"));
            Remove(face.transform,"CardShortcut");
            return new BattleScreen.CardView{Root=root.gameObject,Play=button,Exchange=exchange,Name=title,Cost=cost,Type=type,Description=description,Accent=accent,Outline=outline,Icon=icon,Input=input,Combo=combo};
        }
        static void Queue(RectTransform main,BattleScreen.Bindings b)
        {
            var zone=Rect("ActionQueue",main,340,678,1240,180);b.QueueDropArea=zone;Layer(zone.gameObject,10,true);
            b.QueueCount=Label("QueueCaption",zone,"행동 큐   0 / 5",18,Gold,0,0,1240,30,true,TextAlignmentOptions.Center);
            var viewport=Box("QueueViewport",zone,BattleScreen.Hex("172A30"),0,34,1240,144);viewport.raycastTarget=true;Get<RectMask2D>(viewport.gameObject);
            var content=Rect("QueueContent",viewport.transform,0,0,1240,144);b.QueueContent=content;
            var scroll=Get<ScrollRect>(viewport.gameObject);scroll.viewport=viewport.rectTransform;scroll.content=content;scroll.horizontal=true;scroll.vertical=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=40;b.QueueScroll=scroll;
            b.QueueCards=new BattleScreen.QueueView[BattlePlan.MaxQueuedCards];
            for(int i=0;i<b.QueueCards.Length;i++)
            {
                var button=Button("QueuedCard"+(i+1),content,"",16,Text,i*248,0,232,140,BattleScreen.Hex("294249"));
                button.transition=Selectable.Transition.None;
                var redundant=button.transform.Find("Label");if(redundant!=null)Undo.DestroyObjectImmediate(redundant.gameObject);
                var cost=Label("QueueCost",button.transform,"01",20,Gold,8,4,44,36,true);
                var name=Label("QueueCardName",button.transform,"가르는 검",19,Text,56,6,168,32,true);
                var target=Label("QueueTarget",button.transform,"→ 안개 늑대",16,Muted,12,37,212,24);
                var accent=Box("QueueAccent",button.transform,Gold,0,0,232,3);
                Box("ComboDivider",button.transform,Border,12,64,208,1);
                var combo=Label("QueueCombo",button.transform,"",21,Gold,110,68,112,64,true,TextAlignmentOptions.Right);
                var rail=Box("ChainRail",button.transform,Gold,23,84,88,2);rail.enabled=false;
                var pips=new BattleIllustration[BattlePlan.MaxQueuedCards];
                for(int pip=0;pip<pips.Length;pip++){pips[pip]=Art("ChainPip"+pip,button.transform,BattleIllustration.IllustrationKind.Star,Gold,14+pip*22,76,18,18);pips[pip].gameObject.SetActive(false);}
                var bridge=Box("ChainBridge"+(i+1),content,Gold,i*248+232,47,16,3);bridge.enabled=false;
                var link=Label("ChainLink"+(i+1),content,"",20,Gold,i*248+232,36,16,32,true,TextAlignmentOptions.Center);
                var outline=Get<UnityEngine.UI.Outline>(button.gameObject);outline.effectColor=Gold;outline.effectDistance=new Vector2(1,1);outline.enabled=false;
                b.QueueCards[i]=new BattleScreen.QueueView{Button=button,Name=name,Cost=cost,Target=target,Accent=accent,Outline=outline,Group=Get<CanvasGroup>(button.gameObject),Input=Get<BattleCardInput>(button.gameObject),Combo=combo,Link=link,ChainPips=pips,ChainRail=rail,LinkGlow=bridge};
                button.gameObject.SetActive(false);
            }
            for(int i=BattlePlan.MaxQueuedCards;i<BattleState.HandSize*3;i++)Remove(content,"QueuedCard"+(i+1));
            zone.gameObject.SetActive(false);
        }
        static void Effects(RectTransform layout,BattleScreen.Bindings b)
        {
            var layer=Rect("BattleEffects",layout,0,0,1920,1080);Layer(layer.gameObject,30,false);b.Effects=Get<BattleEffects>(layer.gameObject);
            var travel=Art("ProjectileEffect",layer,BattleIllustration.IllustrationKind.Orb,Gold,0,0,90,90);
            var hit=Art("ImpactEffect",layer,BattleIllustration.IllustrationKind.Burst,Gold,0,0,140,140);
            foreach(var rect in new[]{travel.rectTransform,hit.rectTransform})rect.pivot=new Vector2(.5f,.5f);
            var number=Label("FloatingCombatValue",layer,"",36,Text,0,0,340,120,true,TextAlignmentOptions.Center);number.rectTransform.pivot=new Vector2(.5f,.5f);
            b.Effects.Configure(travel,hit,number,Get<CanvasGroup>(number.gameObject));
            Remove(layer,"ComboBanner");
            var waves=new BattleIllustration[5];var sparks=new BattleIllustration[20];
            for(int i=0;i<waves.Length;i++){waves[i]=Art("ComboWave"+i,layer,BattleIllustration.IllustrationKind.Ring,Gold,0,0,200,200);waves[i].rectTransform.pivot=new Vector2(.5f,.5f);waves[i].gameObject.SetActive(false);}
            for(int i=0;i<sparks.Length;i++){sparks[i]=Art("ComboSpark"+i,layer,BattleIllustration.IllustrationKind.Star,Gold,0,0,22,22);sparks[i].rectTransform.pivot=new Vector2(.5f,.5f);sparks[i].gameObject.SetActive(false);}
            var flash=Box("ComboFlash",layer,new Color(Gold.r,Gold.g,Gold.b,0),48,180,1824,510);flash.gameObject.SetActive(false);flash.transform.SetAsFirstSibling();
            var linkRect=Rect("ComboEnergyLink",layer,0,0,1920,1080);var energyLink=Get<BattleAimArrow>(linkRect.gameObject);energyLink.raycastTarget=false;energyLink.gameObject.SetActive(false);
            b.Effects.ConfigureComboVfx(waves,sparks,flash,energyLink);
            var draw=new BattleEffects.DrawCard[3*BattleState.HandSize];
            for(int i=0;i<draw.Length;i++)
            {
                var root=Rect("DrawCard"+(i+1),layer,0,0,64,88);root.pivot=new Vector2(.5f,.5f);
                Box("CardFace",root,BattleScreen.Hex("203237"),0,0,64,88);
                var accent=Box("CardAccent",root,Gold,0,0,64,3);
                var icon=Art("CardSymbol",root,BattleIllustration.IllustrationKind.Star,Gold,16,32,32,40);
                var cost=Label("CardCost",root,"1",16,Text,8,5,48,26,true);
                draw[i]=new BattleEffects.DrawCard{Root=root,Group=Get<CanvasGroup>(root.gameObject),Accent=accent,Icon=icon,Cost=cost};root.gameObject.SetActive(false);
            }
            var banner=Box("TurnBanner",layer,new Color(.04f,.08f,.09f,.94f),780,460,360,160);
            Box("BannerTopEdge",banner.transform,Gold,0,0,360,2);Box("BannerBottomEdge",banner.transform,Gold,0,158,360,2);
            var turn=Label("TurnNumber",banner.transform,"1턴",50,Gold,0,0,360,160,true,TextAlignmentOptions.Center);
            b.Effects.ConfigureTurnStart(draw,Get<CanvasGroup>(banner.gameObject),turn);
            var arrow=Rect("TargetingArrow",layer,0,0,1920,1080);b.AimArrow=Get<BattleAimArrow>(arrow.gameObject);b.AimArrow.raycastTarget=false;arrow.gameObject.SetActive(false);
        }
        static void Modal(RectTransform layout,BattleScreen.Bindings b)
        {
            var veil=Box("BattleModal",layout,new Color(.015f,.03f,.04f,.88f),0,0,1920,1080);veil.raycastTarget=true;b.Modal=veil.gameObject;Layer(veil.gameObject,40,true);
            var panel=Box("ModalPanel",veil.transform,Panel,430,180,1060,720);Box("ModalAccent",panel.transform,Gold,0,0,1060,3);
            b.ModalTitle=Label("ModalTitle",panel.transform,"카드 도감",32,Text,40,30,850,52,true);
            b.ModalBody=Label("ModalSubtitle",panel.transform,"캐릭터별 덱 10장 · 손패 3장",18,Muted,40,88,950,40);
            b.ModalClose=Button("CloseModalButton",panel.transform,"닫기",18,Text,914,32,106,44,Border);
            var viewport=Box("ModalViewport",panel.transform,Panel,40,150,980,530);Get<RectMask2D>(viewport.gameObject);viewport.raycastTarget=true;
            var content=Rect("ModalContent",viewport.transform,0,0,980,2880);content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;content.sizeDelta=new Vector2(0,2880);b.ModalContent=content;
            var scroll=Get<ScrollRect>(viewport.gameObject);scroll.viewport=viewport.rectTransform;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=36;b.ModalScroll=scroll;
            b.ModalOptions=new UnityEngine.UI.Button[BattleState.Cards.Length];b.ModalOptionLabels=new TMP_Text[BattleState.Cards.Length];
            for(int i=0;i<b.ModalOptions.Length;i++)
            {
                var option=Button("ModalOption"+(i+1),content,"",21,Text,0,i*96,976,84,BattleScreen.Hex("203135"));var label=option.GetComponentInChildren<TMP_Text>();label.alignment=TextAlignmentOptions.MidlineLeft;label.margin=new Vector4(22,10,22,10);
                var colors=option.colors;colors.disabledColor=Color.white;option.colors=colors;b.ModalOptions[i]=option;b.ModalOptionLabels[i]=label;option.gameObject.SetActive(false);
            }
            veil.gameObject.SetActive(false);veil.transform.SetAsLastSibling();
        }
        internal static void UseFont(TMP_FontAsset value)=>font=value;
        internal static void Layer(GameObject go,int order,bool input) {var canvas=Get<Canvas>(go);canvas.overrideSorting=true;canvas.sortingOrder=order;if(input)Get<GraphicRaycaster>(go);}
        internal static T Get<T>(GameObject go)where T:Component { var component=go.GetComponent<T>();return component!=null?component:go.AddComponent<T>(); }
        internal static void Remove(Transform parent,params string[] names){foreach(var name in names){var child=parent.Find(name);if(child!=null)Undo.DestroyObjectImmediate(child.gameObject);}}
        internal static RectTransform Rect(string name,Transform parent,float x,float y,float width,float height)
        {
            var found=parent.Find(name);var go=found!=null?found.gameObject:new GameObject(name,typeof(RectTransform));go.layer=5;
            var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);return rect;
        }
        internal static void Stretch(RectTransform rect){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;}
        internal static UnityEngine.UI.Image Box(string name,Transform parent,Color tint,float x,float y,float width,float height)
        {var rect=Rect(name,parent,x,y,width,height);var image=Get<UnityEngine.UI.Image>(rect.gameObject);image.color=tint;image.raycastTarget=false;return image;}
        internal static TMP_Text Label(string name,Transform parent,string text,float size,Color tint,float x,float y,float width,float height,bool bold=false,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft)
        {
            var rect=Rect(name,parent,x,y,width,height);var label=Get<TextMeshProUGUI>(rect.gameObject);label.font=font;label.text=text;label.fontSize=size;label.color=tint;label.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;label.alignment=alignment;label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Truncate;label.raycastTarget=false;return label;
        }
        internal static UnityEngine.UI.Button Button(string name,Transform parent,string text,float size,Color tint,float x,float y,float width,float height,Color? fill=null)
        {
            var image=Box(name,parent,fill??new Color(0,0,0,.01f),x,y,width,height);image.raycastTarget=true;var button=Get<UnityEngine.UI.Button>(image.gameObject);button.targetGraphic=image;SetColors(button);
            Stretch(Label("Label",image.transform,text,size,tint,0,0,width,height,false,TextAlignmentOptions.Center).rectTransform);return button;
        }
        static void SetColors(UnityEngine.UI.Button button)
        {var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1.17f,1.17f,1.12f,1);colors.selectedColor=new Color(1.2f,1.16f,1.05f,1);colors.pressedColor=new Color(.78f,.8f,.8f,1);colors.disabledColor=new Color(.5f,.55f,.55f,.7f);colors.fadeDuration=.12f;button.colors=colors;}
        internal static BattleIllustration Art(string name,Transform parent,BattleIllustration.IllustrationKind kind,Color tint,float x,float y,float width,float height)
        {var rect=Rect(name,parent,x,y,width,height);Get<CanvasRenderer>(rect.gameObject);var art=Get<BattleIllustration>(rect.gameObject);art.Kind=kind;art.color=tint;art.raycastTarget=false;return art;}
    }
}






