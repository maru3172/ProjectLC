using UnityEngine;
using UnityEngine.UI;

namespace ProjectLC.Battle
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleAimArrow : MaskableGraphic
    {
        Vector2 start,end;
        public void SetWorldEndpoints(Vector3 from,Vector3 to,Color tint)
        {
            var nextStart=(Vector2)rectTransform.InverseTransformPoint(from);
            var nextEnd=(Vector2)rectTransform.InverseTransformPoint(to);
            if((nextStart-start).sqrMagnitude<.2f&&(nextEnd-end).sqrMagnitude<.2f&&color==tint)return;
            start=nextStart;end=nextEnd;color=tint;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if((end-start).sqrMagnitude<64)return;
            Vector2 control=(start+end)*.5f+Vector2.up*Mathf.Min(150,Vector2.Distance(start,end)*.2f);
            const int segments=28;const float width=5;
            for(int i=0;i<=segments;i++)
            {
                float t=(float)i/segments;
                Vector2 point=(1-t)*(1-t)*start+2*(1-t)*t*control+t*t*end;
                Vector2 tangent=(2*(1-t)*(control-start)+2*t*(end-control)).normalized;
                Vector2 normal=new Vector2(-tangent.y,tangent.x)*width*.5f;
                vh.AddVert(point+normal,color,Vector2.zero);vh.AddVert(point-normal,color,Vector2.zero);
                if(i>0){int n=i*2;vh.AddTriangle(n-2,n,n-1);vh.AddTriangle(n-1,n,n+1);}
            }
            Vector2 direction=(end-control).normalized;Vector2 side=new Vector2(-direction.y,direction.x);
            int head=vh.currentVertCount;vh.AddVert(end+direction*3,color,Vector2.zero);
            vh.AddVert(end-direction*22+side*11,color,Vector2.zero);vh.AddVert(end-direction*22-side*11,color,Vector2.zero);
            vh.AddTriangle(head,head+1,head+2);
        }
    }
}
