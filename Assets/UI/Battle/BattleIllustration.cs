using UnityEngine;
using UnityEngine.UI;

namespace ProjectLC.Battle
{
    // Small, resolution-independent paper-cut illustrations. No textures or frame polling.
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("ProjectLC/Battle/Battle Illustration")]
    public sealed class BattleIllustration : MaskableGraphic
    {
        public enum IllustrationKind { Forest, Knight, Ranger, Mage, Wolf, Sentinel, Wraith, Sword, Bow, Star, Shield, Slash, Burst, Orb, Arrow, Check, Ring, Buff, Debuff, AuraGlow, Sweep, Streak }
        [SerializeField] IllustrationKind kind;
        // Render() reassigns every portrait and icon; an unchanged kind must not rebuild the mesh.
        public IllustrationKind Kind { get => kind; set { if (kind == value) return; kind = value; SetVerticesDirty(); } }
        VertexHelper mesh;
        Rect bounds;
        float combatPose,hitPose,defeatProgress,defeatDirection=1;
        bool posingWeapon;
        // Only battlefield portraits receive poses; card illustrations keep their original mesh.
        public void SetCombatPose(float value)
        {value=Mathf.Clamp(value,-1,1);if(combatPose==value||value!=0&&Mathf.Abs(combatPose-value)<.0001f)return;combatPose=value;SetVerticesDirty();}
        public float CombatPose=>combatPose;
        public float HitPose=>hitPose;
        public void SetHitPose(float value)
        {value=Mathf.Clamp(value,-1,1);if(hitPose==value||value!=0&&Mathf.Abs(hitPose-value)<.0001f)return;hitPose=value;SetVerticesDirty();}
        public float DefeatProgress=>defeatProgress;
        public void SetDefeat(float value,float direction=0)
        {
            value=Mathf.Clamp01(value);
            if(direction!=0)defeatDirection=Mathf.Sign(direction);
            if(value==0)defeatDirection=1;
            if(defeatProgress==value)return;defeatProgress=value;SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh = vh; bounds = rectTransform.rect;posingWeapon=false;
            if(kind==IllustrationKind.Sweep)
            {
                for(int i=0;i<24;i++)
                {
                    float t=i/24f,a=Mathf.Lerp(-120,100,t)*Mathf.Deg2Rad,b=Mathf.Lerp(-120,100,(i+1)/24f)*Mathf.Deg2Rad;
                    var tint=color;tint.a*=Mathf.Sin(t*Mathf.PI);
                    Line(.5f+Mathf.Cos(a)*.43f,.5f+Mathf.Sin(a)*.43f,.5f+Mathf.Cos(b)*.43f,.5f+Mathf.Sin(b)*.43f,.012f+.065f*Mathf.Sin(t*Mathf.PI),tint);
                }
                return;
            }
            if(kind==IllustrationKind.Streak){Poly(color,.02f,.48f,.79f,.38f,.99f,.5f,.79f,.62f);return;}
            if (kind == IllustrationKind.AuraGlow) { AuraGlow(); return; }
            if (kind == IllustrationKind.Buff || kind == IllustrationKind.Debuff)
            {
                bool up = kind == IllustrationKind.Buff;
                for (int i = 0; i < 2; i++)
                {
                    float edge = .23f + i * .28f, tip = edge + .25f;
                    if (!up) { edge = 1 - edge; tip = 1 - tip; }
                    Line(.22f, edge, .5f, tip, .09f, color);
                    Line(.5f, tip, .78f, edge, .09f, color);
                }
                return;
            }
            if (kind == IllustrationKind.Ring)
            {
                for(int i=0;i<40;i++){float a=i*Mathf.PI/20,b=(i+1)*Mathf.PI/20;Line(.5f+Mathf.Cos(a)*.46f,.5f+Mathf.Sin(a)*.46f,.5f+Mathf.Cos(b)*.46f,.5f+Mathf.Sin(b)*.46f,.012f,color);}return;
            }
            if (kind == IllustrationKind.Check) { Line(.12f,.5f,.38f,.22f,.12f,color);Line(.38f,.22f,.91f,.84f,.12f,color);return; }
            if (kind == IllustrationKind.Arrow) { Line(.08f,.5f,.88f,.5f,.045f,color);Poly(color,.75f,.28f,.98f,.5f,.75f,.72f);return; }
            if (kind == IllustrationKind.Slash)
            {
                Poly(color,.05f,.08f,.92f,.96f,.63f,.58f);
                Poly(color,.22f,.04f,.96f,.78f,.7f,.45f);
                return;
            }
            if (kind == IllustrationKind.Burst)
            {
                for(int i=0;i<8;i++) { float a=i*Mathf.PI*.25f; Line(.5f+Mathf.Cos(a)*.24f,.5f+Mathf.Sin(a)*.24f,.5f+Mathf.Cos(a)*.46f,.5f+Mathf.Sin(a)*.46f,.028f,color); }
                Star(.5f,.5f,.22f,color);return;
            }
            if (kind == IllustrationKind.Orb) { Ellipse(.5f,.5f,.25f,.25f,new Color(color.r,color.g,color.b,color.a*.25f));Ellipse(.5f,.5f,.13f,.13f,color);return; }
            if (kind == IllustrationKind.Forest) { Forest(); return; }
            if (kind == IllustrationKind.Sword) { Sword(.5f, .12f, .8f); return; }
            if (kind == IllustrationKind.Bow) { Bow(); return; }
            if (kind == IllustrationKind.Star) { Star(.5f, .5f, .36f, color); return; }
            if (kind == IllustrationKind.Shield) { Poly(color, .18f,.82f, .5f,.96f, .82f,.82f, .76f,.32f, .5f,.08f, .24f,.32f); return; }
            Ellipse(.5f,.08f,.44f,.055f,new Color(0,0,0,.25f));
            if (kind == IllustrationKind.Wolf) { Wolf(); return; }
            bool mage = kind == IllustrationKind.Mage || kind == IllustrationKind.Wraith;
            Color dark = Color.Lerp(color, new Color(.06f,.1f,.12f), .48f);
            // Cloaks and split boots point in the same direction as the team's formation.
            Poly(dark, .34f,.7f, .66f,.7f, .8f,.15f, .23f,.16f);
            Poly(color, .4f,.7f, .62f,.7f, .67f,.34f, .38f,.32f);
            Poly(dark, .4f,.34f, .49f,.33f, .46f,.08f, .32f,.08f);
            Poly(dark, .55f,.33f, .64f,.34f, .72f,.08f, .57f,.08f);
            Ellipse(.51f,.81f,.105f,.105f,Color.Lerp(color,Color.white,.55f));
            Poly(dark,.38f,.85f,.49f,.96f,.63f,.86f,.63f,.77f,.38f,.79f);
            if (mage)
            {
                Poly(color,.32f,.84f,.52f,1f,.68f,.84f);
                Poly(dark,.18f,.05f,.81f,.05f,.6f,.59f,.4f,.59f);
                posingWeapon=true;
                Quad(.62f,.47f,.18f,.05f,color);Quad(.79f,.14f,.025f,.75f,color); Star(.8f,.87f,.095f,Color.Lerp(color,Color.white,.4f));
                posingWeapon=false;
            }
            else if (kind == IllustrationKind.Ranger)
            {
                Poly(dark,.3f,.76f,.54f,.98f,.7f,.75f,.49f,.81f);
                posingWeapon=true;
                Quad(.63f,.47f,.2f,.05f,color); Poly(color,.81f,.8f,.95f,.61f,.95f,.34f,.81f,.2f,.87f,.49f);
                float draw=Mathf.Max(0,-combatPose)*.19f;
                Line(.83f,.78f,.83f-draw,.49f,.008f,Color.Lerp(color,Color.white,.65f));
                Line(.83f-draw,.49f,.83f,.21f,.008f,Color.Lerp(color,Color.white,.65f));
                Line(.65f-draw,.48f,.83f-draw,.49f,.025f,color);
                posingWeapon=false;
            }
            else
            {
                Poly(Color.Lerp(color,Color.white,.3f),.32f,.71f,.63f,.71f,.68f,.46f,.34f,.43f);
                posingWeapon=true;Quad(.61f,.48f,.19f,.055f,color);Sword(.82f,.22f,.65f);posingWeapon=false;
                Poly(dark,.15f,.58f,.35f,.63f,.44f,.55f,.39f,.27f,.29f,.16f,.15f,.29f);
                Line(.27f,.55f,.27f,.27f,.015f,color);
            }
        }
        void AuraGlow()
        {
            const int segments = 32, bands = 8;
            int start = mesh.currentVertCount;
            Vertex(.5f, .5f, color);
            for (int band = 1; band <= bands; band++)
            {
                float radius = (float)band / bands;
                var tint = color; tint.a *= (1 - radius) * (1 - radius);
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2 / segments;
                    Vertex(.5f + Mathf.Cos(angle) * radius * .48f, .5f + Mathf.Sin(angle) * radius * .48f, tint);
                }
            }
            for (int i = 0; i < segments; i++) mesh.AddTriangle(start, start + i + 1, start + i + 2);
            for (int band = 1; band < bands; band++)
            {
                int inner = start + 1 + (band - 1) * (segments + 1), outer = inner + segments + 1;
                for (int i = 0; i < segments; i++)
                {
                    mesh.AddTriangle(inner + i, outer + i, outer + i + 1);
                    mesh.AddTriangle(inner + i, outer + i + 1, inner + i + 1);
                }
            }
        }
        void Forest()
        {
            Quad(0,0,1,1,new Color(.065f,.115f,.125f));
            Ellipse(.52f,.7f,.047f,.047f*bounds.width/bounds.height,new Color(.55f,.64f,.52f,.07f));
            Ellipse(.52f,.7f,.034f,.034f*bounds.width/bounds.height,new Color(.79f,.82f,.64f,.24f));
            Poly(new Color(.09f,.16f,.17f),0,.25f,.15f,.72f,.3f,.35f,.45f,.61f,.64f,.29f,.8f,.68f,1,.3f,1,0,0,0);
            for(int i=0;i<24;i++)
            {
                float x=(i*0.137f)%1f; float h=.33f+(i%5)*.075f;
                Color tree=i%2==0?new Color(.055f,.1f,.11f):new Color(.065f,.125f,.13f);
                Quad(x,.15f,.009f,h,tree);
                Poly(tree,x-.028f,.22f,x+.004f,h+.2f,x+.04f,.22f);
            }
            Quad(0,0,1,.22f,new Color(.045f,.085f,.095f));
            for(int i=0;i<22;i++) Ellipse((i*.193f)%1,.2f+(i%7)*.07f,.001f,.003f,new Color(.78f,.68f,.4f,.45f));
        }
        void Wolf()
        {
            Color dark=Color.Lerp(color,Color.black,.3f);
            Poly(dark,.12f,.3f,.24f,.57f,.65f,.55f,.84f,.37f,.71f,.27f,.3f,.26f);
            posingWeapon=true;Poly(color,.63f,.53f,.7f,.76f,.77f,.64f,.92f,.6f,1f,.47f,.84f,.43f);
            if(Mathf.Abs(combatPose)>.05f)Poly(dark,.87f,.5f,1f,.47f,.87f,.46f-Mathf.Abs(combatPose)*.08f);
            Ellipse(.83f,.57f,.017f,.014f,new Color(.98f,.62f,.3f));posingWeapon=false;
            float stride=combatPose*.1f;
            Poly(dark,.23f,.36f,.32f,.3f,.25f-stride,.08f,.14f-stride,.08f);
            Poly(dark,.65f,.33f,.76f,.3f,.85f+stride,.08f,.71f+stride,.08f);
            Poly(color,.2f,.49f,.03f,.7f,.08f,.4f,.21f,.3f);
        }
        void Sword(float x,float y,float height)
        {
            Poly(color,x-.025f,y+.18f*height,x-.025f,y+.83f*height,x,y+height,x+.025f,y+.83f*height,x+.025f,y+.18f*height);
            Quad(x-.13f,y+.18f*height,.26f,.04f*height,color); Quad(x-.018f,y,.036f,.18f*height,color);
        }
        void Bow()
        {
            Poly(color,.22f,.08f,.68f,.31f,.8f,.5f,.68f,.69f,.22f,.92f,.58f,.65f,.64f,.5f,.58f,.35f);
            Line(.24f,.12f,.24f,.88f,.015f,color); Line(.1f,.5f,.9f,.5f,.018f,color);
            Poly(color,.85f,.55f,.98f,.5f,.85f,.45f);
        }
        void Star(float x,float y,float radius,Color tint)
        {
            int start=mesh.currentVertCount;Vertex(x,y,tint);
            for(int i=0;i<=8;i++)
            {
                float angle=Mathf.PI*.5f+i*Mathf.PI*.25f;
                float r=i%2==0?radius:radius*.2f;
                Vertex(x+Mathf.Cos(angle)*r,y+Mathf.Sin(angle)*r,tint);
            }
            for(int i=0;i<8;i++) mesh.AddTriangle(start,start+i+1,start+i+2);
        }
        void Quad(float x,float y,float w,float h,Color tint) => Poly(tint,x,y,x+w,y,x+w,y+h,x,y+h);
        void Line(float x,float y,float endX,float endY,float width,Color tint)
        {
            Vector2 a=new Vector2(x,y), b=new Vector2(endX,endY), n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;
            Poly(tint,a.x+n.x,a.y+n.y,b.x+n.x,b.y+n.y,b.x-n.x,b.y-n.y,a.x-n.x,a.y-n.y);
        }
        void Ellipse(float x,float y,float rx,float ry,Color tint)
        {
            int start=mesh.currentVertCount; Vertex(x,y,tint);
            for(int i=0;i<=32;i++) { float angle=i*Mathf.PI/16; Vertex(x+Mathf.Cos(angle)*rx,y+Mathf.Sin(angle)*ry,tint); }
            for(int i=0;i<32;i++) mesh.AddTriangle(start,start+i+1,start+i+2);
        }
        void Poly(Color tint,params float[] points)
        {
            int start=mesh.currentVertCount;
            for(int i=0;i<points.Length;i+=2) Vertex(points[i],points[i+1],tint);
            for(int i=1;i<points.Length/2-1;i++) mesh.AddTriangle(start,start+i,start+i+1);
        }
        void Vertex(float x,float y,Color tint)
        {
            if(posingWeapon&&Mathf.Abs(combatPose)>.0001f)
            {
                float degrees=kind==IllustrationKind.Ranger?12:kind==IllustrationKind.Mage||kind==IllustrationKind.Wraith||kind==IllustrationKind.Wolf?25:58;
                float a=-combatPose*degrees*Mathf.Deg2Rad,dx=(x-.66f)*bounds.width,dy=(y-.49f)*bounds.height;
                x=.66f+(dx*Mathf.Cos(a)-dy*Mathf.Sin(a))/Mathf.Max(.01f,bounds.width);
                y=.49f+(dx*Mathf.Sin(a)+dy*Mathf.Cos(a))/Mathf.Max(.01f,bounds.height);
            }
            if(Mathf.Abs(hitPose)>.0001f)
            {
                float upper=Mathf.SmoothStep(0,1,(y-.2f)/.65f);
                x+=hitPose*.12f*upper*upper;y-=Mathf.Abs(hitPose)*.075f*upper;
            }
            if(defeatProgress>0)
            {
                float fall=Mathf.SmoothStep(0,1,Mathf.Clamp01((defeatProgress-.1f)/.75f));
                x+=defeatDirection*(y-.08f)*fall*.28f;y=.08f+(y-.08f)*(1-fall*.82f);
                tint.a*=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((defeatProgress-.25f)/.75f));
            }
            mesh.AddVert(new Vector3(bounds.x+x*bounds.width,bounds.y+y*bounds.height),tint,Vector2.zero);
        }
    }
}






