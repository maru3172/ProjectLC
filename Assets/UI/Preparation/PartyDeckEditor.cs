using System.Collections.Generic;
using System.Linq;
using ProjectLC.Battle;
using UnityEngine;

namespace ProjectLC.Preparation
{
    public sealed partial class PartySetupScreen
    {
        string editingCharacter,cardDragging;
        int draggedDeckIndex=-1;
        bool commonCategory;
        public bool IsDeckOpen=>editingCharacter!=null;
        public bool IsCardDragging=>cardDragging!=null;
        public string EditingCharacter=>editingCharacter;
        public void OpenDeck(string characterId)
        {
            if(loading||IsDragging||IsCardDragging||BattleSetup.FindCharacter(characterId)==null)return;
            editingCharacter=characterId;commonCategory=false;view.DeckHint.text="";
            view.Interaction.interactable=false;view.Interaction.blocksRaycasts=false;
            view.DeckWindow.SetActive(true);view.DeckScroll.verticalNormalizedPosition=1;RenderDeck();
        }
        public void CloseDeck()
        {
            if(!IsDeckOpen)return;CancelDeckCardDrag();editingCharacter=null;view.DeckWindow.SetActive(false);
            view.Interaction.interactable=true;view.Interaction.blocksRaycasts=true;Render();
        }
        void AssignEditingCharacter()
        {
            if(!IsDeckOpen||IsCardDragging)return;draft.ReplaceMember(selectedSlot,editingCharacter);Render();
        }
        public void SelectCardCategory(bool common)
        {
            if(!IsDeckOpen||IsCardDragging)return;commonCategory=common;view.DeckHint.text="";view.DeckScroll.verticalNormalizedPosition=1;RenderDeck();
        }
        void RenderDeck()
        {
            if(!IsDeckOpen)return;
            var character=BattleSetup.FindCharacter(editingCharacter);var deck=draft.DeckFor(editingCharacter);
            view.DeckTitle.text=character.Name+"의 덱";view.DeckCount.text=$"{deck.Count} / {BattleState.DeckSize}";
            view.DeckCount.color=deck.Count==BattleState.DeckSize?BattleScreen.Gold:BattleScreen.Hex("EF9878");
            view.DeckInfo.text=character.Job+" · "+character.RoleName+" · 체력 "+character.Health;
            if(view.DeckPassive!=null)view.DeckPassive.text="패시브 · "+character.Passive.Name+"  /  "+character.Passive.Description;
            view.AssignCharacter.GetComponentInChildren<TMPro.TMP_Text>().text=draft.Party.Contains(editingCharacter)?"편성 중":"파티 편성";
            view.AssignCharacter.interactable=!draft.Party.Contains(editingCharacter)&&!IsCardDragging;
            view.CommonAccent.color=commonCategory?BattleScreen.Gold:BattleScreen.Hex("354446");
            view.JobAccent.color=!commonCategory?BattleScreen.Gold:BattleScreen.Hex("354446");
            cardPool=BattleState.Cards.Where(c=>commonCategory?c.IsCommon:c.Archetype==character.Archetype).ToArray();
            for(int i=0;i<view.Collection.Length;i++)
            {
                var tile=view.Collection[i];tile.Select.gameObject.SetActive(i<cardPool.Length);
                if(i<cardPool.Length)FillTile(tile,cardPool[i],character,-1);
            }
            ((RectTransform)view.DeckScroll.content).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(650,Mathf.CeilToInt(cardPool.Length/3f)*266));
            for(int i=0;i<view.Equipped.Length;i++)
            {
                var tile=view.Equipped[i];bool exists=i<deck.Count;tile.Select.gameObject.SetActive(exists);
                if(exists)FillTile(tile,BattleState.FindCard(deck[i]),character,i);
            }
        }
        void FillTile(CardTile tile,BattleCard card,BattleCharacter character,int index)
        {
            tile.Name.text=card.Name;tile.Cost.text=card.Cost.ToString();tile.Description.text=card.Description.Replace('\n',' ');
            tile.Category.text=(card.IsCommon?"공용 · ":"")+card.ChainRoleLabel;tile.Category.color=tile.Name.color=card.StartsChain?BattleChainFrame.StarterTint:BattleScreen.Gold;tile.Accent.color=card.IsCommon?BattleScreen.Gold:BattleScreen.Hex(character.Color);
            tile.Icon.Kind=BattleScreen.IconFor(card);tile.Icon.color=tile.Accent.color;tile.Group.alpha=index>=0&&index==draggedDeckIndex&&IsCardDragging?.35f:1;
            tile.Input.Configure(this,card.Id,index);
        }
        public bool AddCollectionCard(int index)
        {
            if(!IsDeckOpen||IsCardDragging||index<0||index>=cardPool.Length)return false;
            return InsertCard(cardPool[index].Id,-1);
        }
        bool InsertCard(string id,int target)
        {
            var deck=draft.DeckFor(editingCharacter);var card=BattleState.FindCard(id);var character=BattleSetup.FindCharacter(editingCharacter);
            if(card==null||(!card.IsCommon&&card.Archetype!=character.Archetype))return false;
            bool replace=target>=0&&target<deck.Count;
            if(!replace&&deck.Count>=BattleState.DeckSize){view.DeckHint.text="덱이 가득 찼습니다";return false;}
            if(deck.Count(c=>c==id)-(replace&&deck[target]==id?1:0)>=BattleLoadout.MaxCopies){view.DeckHint.text="같은 카드는 최대 2장입니다";return false;}
            if(replace)deck[target]=id;else deck.Add(id);view.DeckHint.text="";Render();return true;
        }
        public bool RemoveDeckCard(int index)
        {
            if(!IsDeckOpen||IsCardDragging)return false;var deck=draft.DeckFor(editingCharacter);if(index<0||index>=deck.Count)return false;
            deck.RemoveAt(index);view.DeckHint.text="";Render();return true;
        }
        public bool BeginDeckCardDrag(string id,int index,Vector2 position)
        {
            if(!IsDeckOpen||IsDragging||IsCardDragging)return false;var card=BattleState.FindCard(id);var deck=draft.DeckFor(editingCharacter);
            var character=BattleSetup.FindCharacter(editingCharacter);
            if(card==null||(!card.IsCommon&&card.Archetype!=character.Archetype)||index< -1||index>=deck.Count||(index>=0&&deck[index]!=id))return false;
            cardDragging=id;draggedDeckIndex=index;view.CardPreviewName.text=card.Name;view.CardPreviewCost.text=card.Cost.ToString();
            view.CardPreviewIcon.Kind=BattleScreen.IconFor(card);view.CardPreviewIcon.color=card.IsCommon?BattleScreen.Gold:BattleScreen.Hex(character.Color);
            view.CardPreview.gameObject.SetActive(true);RenderDeck();MoveDeckCardDrag(position);return true;
        }
        public void MoveDeckCardDrag(Vector2 position)
        {
            if(!IsCardDragging)return;float scale=view.CardPreview.lossyScale.y;
            view.CardPreview.position=new Vector3(Mathf.Clamp(position.x+35*scale,95*scale,Screen.width-95*scale),Mathf.Clamp(position.y+35*scale,125*scale,Screen.height-125*scale),0);
        }
        public bool DropDeckCard(Vector2 position,Camera camera)
        {
            if(!IsCardDragging)return false;string id=cardDragging;int source=draggedDeckIndex;
            cardDragging=null;draggedDeckIndex=-1;view.CardPreview.gameObject.SetActive(false);
            bool deckArea=RectTransformUtility.RectangleContainsScreenPoint(view.DeckArea,position,camera);
            bool collectionArea=RectTransformUtility.RectangleContainsScreenPoint(view.CollectionArea,position,camera);
            var deck=draft.DeckFor(editingCharacter);bool changed=false;
            if(deckArea)
            {
                int target=-1;
                for(int i=0;i<view.Equipped.Length;i++)if(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)view.Equipped[i].Select.transform,position,camera)){target=i;break;}
                if(source<0)changed=InsertCard(id,target);
                else if(target>=0&&target<deck.Count&&target!=source){deck.RemoveAt(source);deck.Insert(target,id);changed=true;}
            }
            else if(collectionArea&&source>=0){deck.RemoveAt(source);changed=true;}
            Render();return changed;
        }
        public void CancelDeckCardDrag()
        {
            if(!IsCardDragging)return;cardDragging=null;draggedDeckIndex=-1;
            if(view?.CardPreview!=null)view.CardPreview.gameObject.SetActive(false);if(isActiveAndEnabled)RenderDeck();
        }
    }
}
