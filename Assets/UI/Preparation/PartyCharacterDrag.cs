using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectLC.Preparation
{
    [DisallowMultipleComponent]
    public sealed class PartyCharacterDrag : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        PartySetupScreen screen;
        string characterId;
        bool dragging;
        public void Configure(PartySetupScreen owner,string id){screen=owner;characterId=id;}
        public void OnBeginDrag(PointerEventData eventData)
        {
            if(eventData.button!=PointerEventData.InputButton.Left||screen==null||!screen.BeginCharacterDrag(characterId,eventData.position))return;
            dragging=true;eventData.eligibleForClick=false;
        }
        public void OnDrag(PointerEventData eventData)
        {if(dragging&&screen!=null)screen.MoveCharacterDrag(eventData.position,eventData.pressEventCamera);}
        public void OnEndDrag(PointerEventData eventData)
        {
            if(!dragging)return;dragging=false;
            if(screen!=null)screen.DropCharacter(eventData.position,eventData.pressEventCamera);
        }
        void OnDisable(){if(dragging&&screen!=null)screen.CancelCharacterDrag();dragging=false;}
    }
}
