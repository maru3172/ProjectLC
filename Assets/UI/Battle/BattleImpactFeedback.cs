using System;
using UnityEngine;

namespace ProjectLC.Battle
{
    // Small reusable vector/audio pool owned by the sequential BattleEffects player.
    // No Update, global time changes, camera/HUD shake, or per-hit GameObject allocation.
    sealed class BattleImpactFeedback : IDisposable
    {
        readonly BattleIllustration glow,core,sweep;
        readonly BattleIllustration[] streaks=new BattleIllustration[4],chips=new BattleIllustration[6];
        readonly AudioSource audio;
        readonly AudioClip[] clips=new AudioClip[9];
        readonly Transform owner;
        public BattleImpactFeedback(Transform parent,AudioSource playback)
        {
            owner=parent;glow=Make("ImpactGlow",BattleIllustration.IllustrationKind.AuraGlow);
            sweep=Make("WeaponSweep",BattleIllustration.IllustrationKind.Sweep);
            core=Make("ImpactCore",BattleIllustration.IllustrationKind.Star);
            for(int i=0;i<streaks.Length;i++)streaks[i]=Make("TravelStreak"+i,BattleIllustration.IllustrationKind.Streak);
            for(int i=0;i<chips.Length;i++)chips[i]=Make("ImpactChip"+i,BattleIllustration.IllustrationKind.Streak);
            audio=playback;audio.playOnAwake=false;audio.spatialBlend=0;
            for(int i=0;i<clips.Length;i++)clips[i]=Synthesize(i);
            Hide();
        }
        BattleIllustration Make(string name,BattleIllustration.IllustrationKind kind)
        {
            var existing=owner.Find(name);
            var go=existing!=null?existing.gameObject:new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(BattleIllustration));
            var rect=(RectTransform)go.transform;rect.SetParent(owner,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            var art=go.GetComponent<BattleIllustration>();art.raycastTarget=false;art.Kind=kind;go.SetActive(false);return art;
        }
        static Color Alpha(Color color,float a){color.a=a;return color;}
        static void Draw(BattleIllustration art,Vector3 point,Vector2 size,Color tint,float angle=0)
        {
            art.gameObject.SetActive(tint.a>.002f);art.rectTransform.position=point;art.rectTransform.sizeDelta=size;
            art.rectTransform.localScale=Vector3.one;art.rectTransform.rotation=Quaternion.Euler(0,0,angle);art.color=tint;
        }
        public void Charge(Vector3 point,Color tint,int rank,float t,bool melee,float direction)
        {
            float strength=Mathf.SmoothStep(0,1,t);
            Draw(glow,point,Vector2.one*(55+rank*13)*strength,Alpha(tint,(.14f+rank*.035f)*strength));
            if(melee)Draw(sweep,point,Vector2.one*(100+rank*12),Alpha(tint,.16f*strength),direction>0?140:40);
            else Draw(core,point,Vector2.one*(10+rank*3)*strength,Alpha(tint,.65f*strength),t*35);
        }
        public void Travel(Vector3 start,Vector3 point,Color tint,int rank,float t,bool melee)
        {
            glow.gameObject.SetActive(false);core.gameObject.SetActive(false);
            var travel=point-start;float angle=Mathf.Atan2(travel.y,travel.x)*Mathf.Rad2Deg;
            if(melee)Draw(sweep,point,Vector2.one*(140+rank*22),Alpha(tint,Mathf.Sin(t*Mathf.PI)*(.35f+rank*.08f)),angle-100+t*150);
            else sweep.gameObject.SetActive(false);
            for(int i=0;i<streaks.Length;i++)
            {
                float offset=(i-1.5f)*11;
                Vector3 normal=new Vector3(-travel.y,travel.x,0).normalized;
                Draw(streaks[i],Vector3.Lerp(start,point,.55f+i*.1f)+normal*offset, new Vector2(35+rank*12,3+i%2*2),Alpha(tint,Mathf.Sin(t*Mathf.PI)*(.18f+rank*.045f)),angle);
            }
        }
        public void Impact(Vector3 point,Color tint,int rank,float t,float scale,bool melee,bool defended,bool support,bool poison,float direction)
        {
            foreach(var streak in streaks)streak.gameObject.SetActive(false);
            float ease=1-Mathf.Pow(1-t,3),fade=1-Mathf.SmoothStep(0,1,t);
            Draw(glow,point,Vector2.one*Mathf.Lerp(110+rank*12,175+rank*20,ease)*scale,Alpha(tint,fade*(support?.23f:.32f)));
            Draw(core,point,Vector2.one*Mathf.Lerp(28+rank*5,10,ease)*scale,Alpha(Color.Lerp(tint,BattleScreen.Paper,.65f),fade*(support?.45f:.9f)),direction*20);
            if(melee&&!defended&&!support&&!poison)
                Draw(sweep,point,Vector2.one*(155+rank*24)*scale,Alpha(tint,fade*(.3f+rank*.07f)),direction*55+direction*ease*70);
            else sweep.gameObject.SetActive(false);
            int count=support||poison?3:Mathf.Min(6,2+rank);
            for(int i=0;i<chips.Length;i++)
            {
                if(i>=count){chips[i].gameObject.SetActive(false);continue;}
                if(chips[i].Kind!=BattleIllustration.IllustrationKind.Streak)chips[i].Kind=BattleIllustration.IllustrationKind.Streak;
                float angle=(support?60+i*60:direction>0?-65+i*130f/(count-1):115+i*130f/(count-1))*Mathf.Deg2Rad;
                Vector3 offset=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*Mathf.Lerp(15,48+rank*15,ease)*scale;
                if(!support&&!poison)offset.y-=t*t*22*scale;
                Draw(chips[i],point+offset,new Vector2((support?16:28+rank*4)*(1-t),support?4:5)*scale,Alpha(tint,fade*.8f),angle*Mathf.Rad2Deg);
            }
        }
        public void Sound(BattleEffect effect,int rank,float volume,bool prepare=false,bool defended=false)
        {
            int clip=prepare?(effect==BattleEffect.Slash||effect==BattleEffect.Counter||effect==BattleEffect.Arrow?6:7)
                :defended||effect==BattleEffect.Shield?3:effect==BattleEffect.Arrow?1:effect==BattleEffect.Magic?2:effect==BattleEffect.Buff||effect==BattleEffect.Energy?4:effect==BattleEffect.Poison?5:0;
            audio.pitch=prepare?1.08f+(rank-1)*.025f:Mathf.Lerp(1.12f,.82f,(rank-1)/4f);
            audio.volume=Mathf.Clamp01(volume);audio.PlayOneShot(clips[clip],prepare?.35f:.55f+(rank-1)*.09f);
        }
        public void DefeatSound(float volume)
        {audio.volume=Mathf.Clamp01(volume);audio.PlayOneShot(clips[8],.65f);}
        public void Defeat(Vector3 point,Color tint,float t,float scale)
        {
            float fade=1-Mathf.SmoothStep(0,1,t);
            Draw(glow,point,Vector2.one*Mathf.Lerp(140,45,t)*scale,Alpha(tint,fade*.18f));
            core.gameObject.SetActive(false);sweep.gameObject.SetActive(false);
            for(int i=0;i<chips.Length;i++)
            {
                if(chips[i].Kind!=BattleIllustration.IllustrationKind.Star)chips[i].Kind=BattleIllustration.IllustrationKind.Star;
                Vector3 offset=new Vector3((i-2.5f)*(10+t*14),Mathf.Sin(i*1.7f)*12+t*(40+i*9),0)*scale;
                Draw(chips[i],point+offset,Vector2.one*Mathf.Lerp(11,2,t)*scale,Alpha(tint,fade*.75f),40+i*25+t*50);
            }
        }
        // Synthesis is deterministic (fixed seeds), so the samples are computed once per session and
        // every battle only wraps them in fresh clips instead of re-synthesizing ~240 KB on the first hit.
        static readonly float[][] cachedSamples=new float[9][];
        const int SampleRate=22050;
        static AudioClip Synthesize(int kind)
        {
            var data=cachedSamples[kind]??=SynthesizeSamples(kind);
            var clip=AudioClip.Create("BattleFeel"+kind,data.Length,1,SampleRate,false);clip.SetData(data,0);return clip;
        }
        static float[] SynthesizeSamples(int kind)
        {
            const int rate=SampleRate;float length=kind==8?.34f:kind==6?.14f:kind==7?.19f:kind==3?.28f:kind==4?.3f:.23f;
            var data=new float[Mathf.RoundToInt(rate*length)];var noise=new System.Random(1709+kind);float low=0,phase=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate,n=(float)noise.NextDouble()*2-1;low=Mathf.Lerp(low,n,.12f);
                float frequency=kind==8?52:kind==3?460:kind==4?560+560*t/length:kind==7?170+520*t/length:kind==2?180:kind==5?110:70;
                phase+=2*Mathf.PI*frequency*(1-.55f*t/length)/rate;
                float envelope=Mathf.Min(1,t/.005f)*Mathf.Min(1,(length-t)/.005f)*Mathf.Exp(-t*(kind==6?18:kind==3?12:16));
                float sample=kind==6?low*1.6f:kind==7?Mathf.Sin(phase)*.28f+low*.35f:
                    kind==3?Mathf.Sin(phase)*.35f+Mathf.Sin(phase*2.73f)*.18f+n*.07f:
                    kind==4?Mathf.Sin(phase)*.35f+Mathf.Sin(phase*1.5f)*.13f:
                    kind==2?Mathf.Sin(phase)*.38f+low*.75f:
                    kind==5?low*.8f+Mathf.Sin(phase)*.15f:
                    Mathf.Sin(phase)*.55f+low*(kind==1?.75f:.6f)+n*Mathf.Exp(-t*100)*.2f;
                data[i]=Mathf.Clamp(sample*envelope*.65f,-.85f,.85f);
            }
            return data;
        }
        public void Hide()
        {glow.gameObject.SetActive(false);core.gameObject.SetActive(false);sweep.gameObject.SetActive(false);foreach(var item in streaks)item.gameObject.SetActive(false);foreach(var item in chips)item.gameObject.SetActive(false);}
        public void Cancel(){Hide();if(audio!=null)audio.Stop();}
        public void Dispose(){foreach(var clip in clips)if(clip!=null)UnityEngine.Object.Destroy(clip);}
    }
}
