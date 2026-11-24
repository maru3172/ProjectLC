using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectLC.Preparation
{
    [DisallowMultipleComponent]
    public sealed class PreparationCardInput : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler,IPointerClickHandler
    {
        PartySetupScreen screen;
        string cardId;
        int deckIndex=-1;
        bool dragging;
        public void Configure(PartySetupScreen owner,string id,int index=-1){screen=owner;cardId=id;deckIndex=index;}
        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left||screen==null||!screen.BeginDeckCardDrag(cardId,deckIndex,e.position))return;
            dragging=true;e.eligibleForClick=false;
        }
        public void OnDrag(PointerEventData e){if(dragging&&screen!=null)screen.MoveDeckCardDrag(e.position);}
        public void OnEndDrag(PointerEventData e){if(!dragging)return;dragging=false;if(screen!=null)screen.DropDeckCard(e.position,e.pressEventCamera);}
        public void OnPointerClick(PointerEventData e){if(screen!=null&&deckIndex>=0&&e.button==PointerEventData.InputButton.Right)screen.RemoveDeckCard(deckIndex);}
        void OnDisable(){if(dragging&&screen!=null)screen.CancelDeckCardDrag();dragging=false;}
    }
}
