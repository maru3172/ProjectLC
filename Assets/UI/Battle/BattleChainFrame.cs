using UnityEngine;

namespace ProjectLC.Battle
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleChainFrame : UnityEngine.UI.MaskableGraphic
    {
        int level = 1;
        float burst;
        Color? ownTint;
        public int Level => level;
        public int OrbitCount => OrbitCountFor(level);
        public static readonly Color StarterTint=BattleScreen.Hex("6CB881");
        public static int OrbitCountFor(int length) => (BattleChain.Length(length)+1)/2;
        public static Color TintFor(int length,Color? ownColor=null)
        {
            if(length<=0)return BattleScreen.Muted;
            float strength=(BattleChain.Length(length)-1)*.25f;
            var tint=ownColor.HasValue?Color.Lerp(ownColor.Value*.68f,Color.Lerp(ownColor.Value,BattleScreen.Paper,.32f),strength)
                :Color.Lerp(BattleScreen.Hex("97742C"),BattleScreen.Hex("FFE7A5"),strength);
            tint.a=1;return tint;
        }
        float Strength => Mathf.Max(0,level-1)*.25f;
        public float BorderOpacity => Mathf.Lerp(.18f,.78f,Strength*Strength);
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
        public void SetLevel(int length, bool active,Color? sourceTint=null)
        {
            level = BattleChain.Length(length); raycastTarget = false;ownTint=sourceTint;
            active &= level>0;
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            if (active) SetVerticesDirty();
        }
        public void Pulse() { burst = 1; SetVerticesDirty(); }
        protected override void OnDisable(){burst=0;base.OnDisable();}
        // LateUpdate runs after the hand coroutine re-enables its canvas, so a frame that becomes visible
        // is rebuilt in the same frame. Hidden frames (disabled canvas or zero alpha) skip the mesh rebuild.
        void LateUpdate()
        {
            burst = Mathf.MoveTowards(burst, 0, Time.unscaledDeltaTime * 3);
            var host = canvas;
            if (host == null || !host.isActiveAndEnabled || canvasRenderer.GetInheritedAlpha() <= 0) return;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;
            float strength=Strength,width=.8f+strength*1.5f,corner=7+strength*22+burst*5;
            var tint=TintFor(level,ownTint);
            tint.a=BorderOpacity+strength*.035f*Mathf.Sin(Time.unscaledTime*2+level)+burst*.12f;
            Quad(mesh,r.xMin,r.yMin,r.width,width,tint);Quad(mesh,r.xMin,r.yMax-width,r.width,width,tint);
            Quad(mesh,r.xMin,r.yMin,width,r.height,tint);Quad(mesh,r.xMax-width,r.yMin,width,r.height,tint);
            var glow=tint;glow.a=.018f+strength*strength*.027f+burst*.025f;
            Quad(mesh,r.xMin,r.yMin,r.width,5,glow);Quad(mesh,r.xMin,r.yMax-5,r.width,5,glow);
            Quad(mesh,r.xMin,r.yMin,5,r.height,glow);Quad(mesh,r.xMax-5,r.yMin,5,r.height,glow);
            tint.a=Mathf.Lerp(.28f,.95f,strength*strength)+burst*.05f;
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)Quad(mesh,x==0?r.xMin:r.xMax-corner,y==0?r.yMin:r.yMax-width,corner,width,tint);
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)Quad(mesh,x==0?r.xMin:r.xMax-width,y==0?r.yMin:r.yMax-corner,width,corner,tint);
            float radius=2.7f+strength*1.8f,phase=Time.unscaledTime*(.065f+strength*.09f);
            var track=new Rect(r.xMin+radius,r.yMin+radius,r.width-radius*2,r.height-radius*2);
            for(int orb=0;orb<OrbitCount;orb++)
            {
                float position=phase+(float)orb/OrbitCount;
                for(int tail=6;tail>=1;tail--)
                {
                    float fade=1-tail/7f;
                    var trailTint=tint;trailTint.a=(.12f+strength*.26f)*fade;
                    Disc(mesh,Perimeter(track,position-tail*(.0015f+strength*.0015f)),radius*fade,trailTint);
                }
                var halo=tint;halo.a=.04f+strength*.11f;
                Vector2 point=Perimeter(track,position);Disc(mesh,point,radius*1.8f,halo);
                var head=tint;head.a=.65f+strength*.3f;
                Disc(mesh,point,radius,head);
            }
        }
        static Vector2 Perimeter(Rect rect,float progress)
        {
            float distance=Mathf.Repeat(progress,1)*2*(rect.width+rect.height);
            if(distance<rect.width)return new Vector2(rect.xMin+distance,rect.yMin);
            if((distance-=rect.width)<rect.height)return new Vector2(rect.xMax,rect.yMin+distance);
            if((distance-=rect.height)<rect.width)return new Vector2(rect.xMax-distance,rect.yMax);
            return new Vector2(rect.xMin,rect.yMax-(distance-rect.width));
        }
        static void Disc(UnityEngine.UI.VertexHelper mesh,Vector2 center,float radius,Color tint)
        {
            const int segments=12;int start=mesh.currentVertCount;mesh.AddVert(center,tint,Vector2.zero);
            for(int i=0;i<segments;i++)
            {float angle=i*Mathf.PI*2/segments;mesh.AddVert(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,tint,Vector2.zero);}
            for(int i=0;i<segments;i++)mesh.AddTriangle(start,start+1+i,start+1+(i+1)%segments);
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
