using ProjectLC.Battle;
using ProjectLC.Preparation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ProjectLC.Editor.BattleScreenBuilder;

namespace ProjectLC.Editor
{
    public static partial class PartySetupBuilder
    {
        static void BuildDeckWindow(Transform parent,PartySetupScreen.Bindings b)
        {
            var window=Rect("CharacterDeckWindow",parent,0,0,1920,1080);window.anchorMin=window.anchorMax=window.pivot=new Vector2(.5f,.5f);window.anchoredPosition=Vector2.zero;
            b.DeckWindow=window.gameObject;var dim=Box("Dim",window,new Color(0,0,0,.78f),0,0,1920,1080);dim.raycastTarget=true;
            var panel=Box("Window",window,Panel,80,64,1760,952);panel.raycastTarget=true;
            b.DeckTitle=Label("Title",panel.transform,"카엘의 덱",32,Text,32,20,550,52,true);
            b.DeckInfo=Label("CharacterInfo",panel.transform,"검사 · 탱커 · 체력 42",18,Muted,32,78,620,34);
            b.DeckPassive=Label("PassiveInfo",panel.transform,"",14,Gold,680,76,1048,44);
            b.AssignCharacter=Button("AssignCharacter",panel.transform,"파티 편성",18,Gold,1240,30,190,48,Card);
            b.CloseDeck=Button("CloseDeck",panel.transform,"닫기 ×",18,Text,1460,30,268,48,Card);
            Box("HeaderLine",panel.transform,Border,32,128,1696,1);
            b.CommonTab=Button("CommonCards",panel.transform,"공용 카드",21,Text,32,150,300,48,Card);b.CommonAccent=Box("Accent",b.CommonTab.transform,Border,0,46,300,2);
            b.JobTab=Button("JobCards",panel.transform,"직업 카드",21,Text,352,150,300,48,Card);b.JobAccent=Box("Accent",b.JobTab.transform,Gold,0,46,300,2);
            Label("DeckLabel",panel.transform,"편성한 카드",23,Text,850,150,400,48,true);
            b.DeckCount=Label("DeckCount",panel.transform,"10 / 10",26,Gold,1518,150,210,48,true,TextAlignmentOptions.Right);
            var viewport=Box("CollectionViewport",panel.transform,new Color(0,0,0,.01f),32,222,750,650);viewport.raycastTarget=true;Get<RectMask2D>(viewport.gameObject);b.CollectionArea=viewport.rectTransform;
            var content=Rect("CollectionCards",viewport.transform,0,0,732,1064);
            b.Collection=new PartySetupScreen.CardTile[10];for(int i=0;i<10;i++)b.Collection[i]=Tile(content,"CollectionCard"+(i+1),(i%3)*244,(i/3)*266,228,250);
            var scroll=Get<ScrollRect>(viewport.gameObject);scroll.viewport=viewport.rectTransform;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.scrollSensitivity=42;scroll.movementType=ScrollRect.MovementType.Clamped;b.DeckScroll=scroll;
            var track=Box("CollectionScrollbar",panel.transform,Border,790,222,8,650);track.raycastTarget=true;var handle=Box("Handle",track.transform,BattleScreen.Hex("8A8065"),0,0,8,100);handle.raycastTarget=true;Stretch(handle.rectTransform);
            var scrollbar=Get<Scrollbar>(track.gameObject);scrollbar.handleRect=handle.rectTransform;scrollbar.targetGraphic=handle;scrollbar.direction=Scrollbar.Direction.BottomToTop;scroll.verticalScrollbar=scrollbar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;scroll.verticalNormalizedPosition=1;
            var deck=Box("EquippedCards",panel.transform,new Color(0,0,0,.08f),850,222,878,650);deck.raycastTarget=true;b.DeckArea=deck.rectTransform;
            b.Equipped=new PartySetupScreen.CardTile[10];for(int i=0;i<10;i++)
            {
                float x=(i%5)*178,y=(i/5)*318;
                Box("EmptySlot"+(i+1),deck.transform,Card,x,y,166,300);Label("SlotNumber"+(i+1),deck.transform,(i+1).ToString("00"),18,Muted,x,y+126,166,40,false,TextAlignmentOptions.Center);
                b.Equipped[i]=Tile(deck.transform,"EquippedCard"+(i+1),x,y,166,300);
            }
            b.DeckHint=Label("DeckHint",panel.transform,"",18,BattleScreen.Hex("EF9878"),850,894,878,34,false,TextAlignmentOptions.Right);

            Remove(panel.transform,"CollectionCaption");CardPreview(window,b);window.gameObject.SetActive(false);
        }
        static PartySetupScreen.CardTile Tile(Transform parent,string id,float x,float y,float w,float h)
        {
            var button=Button(id,parent,"",20,Text,x,y,w,h,Card);Remove(button.transform,"Label");
            var accent=Box("Accent",button.transform,Gold,0,0,w,3);Box("CostTile",button.transform,Panel,10,12,34,36);
            var cost=Label("Cost",button.transform,"1",24,Gold,10,10,34,40,true,TextAlignmentOptions.Center);
            bool narrow=w<200;float titleY=narrow?58:12;
            var name=Label("Name",button.transform,"가르는 검",narrow?18:20,Text,narrow?12:56,titleY,narrow?w-24:w-64,narrow?58:42,true);
            var icon=Art("Icon",button.transform,BattleIllustration.IllustrationKind.Sword,Gold,narrow?54:92,narrow?122:64,52,58);
            var category=Label("Category",button.transform,"직업 카드",14,Muted,12,narrow?180:134,w-24,26);
            var description=Label("Description",button.transform,"피해 8",16,Text,12,narrow?216:166,w-24,76);
            return new PartySetupScreen.CardTile{Select=button,Name=name,Cost=cost,Category=category,Description=description,Icon=icon,Accent=accent,Group=Get<CanvasGroup>(button.gameObject),Input=Get<PreparationCardInput>(button.gameObject)};
        }
        static void CardPreview(Transform parent,PartySetupScreen.Bindings b)
        {
            var preview=Rect("CardDragPreview",parent,0,0,180,246);preview.pivot=new Vector2(.5f,.5f);Layer(preview.gameObject,90,false);b.CardPreview=preview;
            var group=Get<CanvasGroup>(preview.gameObject);group.blocksRaycasts=false;group.interactable=false;
            Box("Background",preview,Card,0,0,180,246);Box("Accent",preview,Gold,0,0,180,3);
            b.CardPreviewCost=Label("Cost",preview,"1",26,Gold,14,10,40,42,true);
            b.CardPreviewName=Label("Name",preview,"",22,Text,14,60,152,64,true);
            b.CardPreviewIcon=Art("Icon",preview,BattleIllustration.IllustrationKind.Sword,Gold,58,142,64,76);preview.gameObject.SetActive(false);
        }
    }
}
