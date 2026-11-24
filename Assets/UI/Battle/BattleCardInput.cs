using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectLC.Battle
{
    [DisallowMultipleComponent]
    public sealed class BattleCardInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        BattleScreen screen;
        RectTransform card;
        CanvasGroup group;
        string cardId;
        int queueIndex = -1;
        Vector2 home;
        float angle;
        int sibling;
        Vector3 dragOffset;
        bool dragging,poseInitialized,transitioning;
        Coroutine motion;

        public void Configure(BattleScreen owner, RectTransform root, string id, int index = -1)
        {
            screen = owner; card = root; cardId = id; queueIndex = index;
            group = root.GetComponent<CanvasGroup>();
        }
        public void SetPose(Vector2 position, float rotation,bool immediate=false)
        {
            if(!immediate&&poseInitialized&&(home-position).sqrMagnitude<.01f&&Mathf.Abs(angle-rotation)<.01f)return;
            home=position;angle=rotation;
            if(dragging||card==null)return;
            if(immediate&&motion!=null){StopCoroutine(motion);motion=null;}
            if(!immediate&&poseInitialized&&screen!=null&&screen.HandVisible)MoveTo(home,angle,1);
            else {card.anchoredPosition=home;card.localRotation=Quaternion.Euler(0,0,angle);card.localScale=Vector3.one;}
            poseInitialized=true;
        }
        public void OnPointerEnter(PointerEventData e)
        {
            if (screen == null || screen.IsPresenting || transitioning || dragging || card == null) return;
            if(queueIndex>=0){if(screen.Plan!=null&&queueIndex<screen.Plan.Cards.Count)screen.HoverQueue(queueIndex);return;}
            sibling = card.GetSiblingIndex(); card.SetAsLastSibling(); MoveTo(home + Vector2.up * (queueIndex < 0 ? 42 : 8), 0, queueIndex < 0 ? 1.06f : 1);
        }
        public void OnPointerExit(PointerEventData e)
        {
            if (dragging || transitioning || card == null) return;
            if(queueIndex>=0){if(screen!=null)screen.HoverQueue(-1);return;}
            MoveTo(home, angle, 1); card.SetSiblingIndex(sibling);
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || screen == null || screen.IsPresenting || queueIndex >= 0 || !screen.CanQueue(cardId)) return;
            if (motion != null) { StopCoroutine(motion); motion = null; }
            screen.BeginCardDrag(cardId);
            dragging = true; sibling = card.GetSiblingIndex(); card.SetAsLastSibling();
            dragOffset = card.position - (Vector3)e.position; card.localRotation = Quaternion.identity;
            if (group != null) group.blocksRaycasts = false;
            e.eligibleForClick = false;
        }
        public void OnDrag(PointerEventData e) { if (dragging && card != null) card.position = (Vector3)e.position + dragOffset; }
        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false; if (group != null) group.blocksRaycasts = true;
            if (card != null) { card.SetSiblingIndex(sibling); card.anchoredPosition = home; card.localRotation = Quaternion.Euler(0,0,angle); }
            if (screen != null) screen.TryDropCard(cardId,e.position,e.pressEventCamera);
        }
        public void OnPointerClick(PointerEventData e)
        {
            if (screen != null && queueIndex >= 0 && e.button == PointerEventData.InputButton.Right) screen.CancelQueued(queueIndex);
        }
        void MoveTo(Vector2 destination, float rotation, float scale)
        {
            if (!isActiveAndEnabled) return;
            if (motion != null) StopCoroutine(motion);
            motion = StartCoroutine(Move(destination,rotation,scale));
        }
        IEnumerator Move(Vector2 destination, float rotation, float scale)
        {
            var start = card.anchoredPosition;var startRotation=card.localRotation;var startScale=card.localScale;
            for(float t=0;t<1;t+=Time.unscaledDeltaTime/.14f)
            {
                if(card==null) yield break;float ease=1-Mathf.Pow(1-t,3);
                card.anchoredPosition=Vector2.Lerp(start,destination,ease);card.localRotation=Quaternion.Lerp(startRotation,Quaternion.Euler(0,0,rotation),ease);
                card.localScale=Vector3.Lerp(startScale,Vector3.one*scale,ease);yield return null;
            }
            if(card!=null) { card.anchoredPosition=destination;card.localRotation=Quaternion.Euler(0,0,rotation);card.localScale=Vector3.one*scale; }
            motion=null;
        }
        public void BeginHandTransition(bool resetHiddenPose)
        {
            transitioning=true;if(motion!=null)StopCoroutine(motion);motion=null;
            if(resetHiddenPose&&card!=null){card.anchoredPosition=home;card.localRotation=Quaternion.Euler(0,0,angle);card.localScale=Vector3.one;}
        }
        public void EndHandTransition(bool shown)
        {
            transitioning=false;
            if(shown&&card!=null&&((card.anchoredPosition-home).sqrMagnitude>.01f||Mathf.Abs(card.localScale.x-1)>.01f))MoveTo(home,angle,1);
            if(!shown&&card!=null){card.anchoredPosition=home;card.localRotation=Quaternion.Euler(0,0,angle);card.localScale=Vector3.one;}
        }
        void OnDisable()
        {
            if(motion!=null) StopCoroutine(motion);motion=null;dragging=false;poseInitialized=false;transitioning=false;
            if(group!=null) group.blocksRaycasts=true;
            if(card!=null) { card.anchoredPosition=home;card.localRotation=Quaternion.Euler(0,0,angle);card.localScale=Vector3.one; }
        }
    }
}




