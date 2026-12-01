using UnityEngine;

namespace ProjectLC.Battle
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleChainFrame : UnityEngine.UI.MaskableGraphic
    {
        int level = 1;
        float burst;
        public int Level => level;
        public static BattleChainFrame Attach(RectTransform card)
        {
            var child = card.Find("ChainFrame");
            if (child != null) return child.GetComponent<BattleChainFrame>();
            var go = new GameObject("ChainFrame", typeof(RectTransform), typeof(BattleChainFrame));
            var rect = (RectTransform)go.transform; rect.SetParent(card, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * 2; rect.offsetMax = Vector2.one * -2;
            var frame = go.GetComponent<BattleChainFrame>(); frame.raycastTarget = false;
            go.SetActive(false); return frame;
        }
        public void SetLevel(int length, bool active)
        {
            level = BattleChain.Length(length); raycastTarget = false;
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            if (active) SetVerticesDirty();
        }
        public void Pulse() { burst = 1; SetVerticesDirty(); }
        void Update() { burst = Mathf.MoveTowards(burst, 0, Time.unscaledDeltaTime * 3); SetVerticesDirty(); }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;
            float width=1.5f+level*.55f,corner=12+level*3+burst*8;
            var tint=Color.Lerp(BattleScreen.Gold,BattleScreen.Paper,(level-1)*.12f);
            tint.a=.58f+.18f*Mathf.Sin(Time.unscaledTime*2.4f+level)+burst*.24f;
            Quad(mesh,r.xMin,r.yMin,r.width,width,tint);Quad(mesh,r.xMin,r.yMax-width,r.width,width,tint);
            Quad(mesh,r.xMin,r.yMin,width,r.height,tint);Quad(mesh,r.xMax-width,r.yMin,width,r.height,tint);
            var glow=tint;glow.a=.07f+level*.015f+burst*.06f;
            Quad(mesh,r.xMin,r.yMin,r.width,10,glow);Quad(mesh,r.xMin,r.yMax-10,r.width,10,glow);
            Quad(mesh,r.xMin,r.yMin,10,r.height,glow);Quad(mesh,r.xMax-10,r.yMin,10,r.height,glow);
            tint.a=1;
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)Quad(mesh,x==0?r.xMin:r.xMax-corner,y==0?r.yMin:r.yMax-width,corner,width,tint);
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)Quad(mesh,x==0?r.xMin:r.xMax-width,y==0?r.yMin:r.yMax-corner,width,corner,tint);
            float distance=Mathf.Repeat(Time.unscaledTime*(.11f+level*.025f)+level*.13f,1)*2*(r.width+r.height);
            Vector2 point;
            if(distance<r.width)point=new Vector2(r.xMin+distance,r.yMin+width*.5f);
            else if((distance-=r.width)<r.height)point=new Vector2(r.xMax-width*.5f,r.yMin+distance);
            else if((distance-=r.height)<r.width)point=new Vector2(r.xMax-distance,r.yMax-width*.5f);
            else point=new Vector2(r.xMin+width*.5f,r.yMax-(distance-r.width));
            float size=3+level*.5f;Quad(mesh,point.x-size*.5f,point.y-size*.5f,size,size,tint);
        }
        static void Quad(UnityEngine.UI.VertexHelper mesh,float x,float y,float width,float height,Color tint)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(new Vector3(x,y),tint,Vector2.zero);mesh.AddVert(new Vector3(x,y+height),tint,Vector2.zero);
            mesh.AddVert(new Vector3(x+width,y+height),tint,Vector2.zero);mesh.AddVert(new Vector3(x+width,y),tint,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
        }
    }
}
