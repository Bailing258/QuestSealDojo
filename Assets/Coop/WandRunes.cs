using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    public enum Glyph { Earth, Water, Wind, Fire, Wild }

    public struct SpellMix
    {
        public int kind, power, weave, form;
        public static readonly string[] Names={"","岩锥","水珠","风刃","火星","星尘","泥沼","砂暴","陨石","熔岩","霜旋","焰风"};
        static readonly string[] Elements={"","岩","水","风","火","星尘","泥沼","砂暴","陨石","熔岩","霜","焰风"};
        public static readonly Color[] Colors={Color.white,new Color(.76f,.55f,.22f),new Color(.12f,.64f,1),new Color(.46f,1,.74f),
            new Color(1,.26f,.06f),new Color(.77f,.43f,1),new Color(.50f,.61f,.25f),new Color(.95f,.78f,.33f),
            new Color(1,.52f,.19f),new Color(1,.13f,.035f),new Color(.40f,.91f,1),new Color(1,.41f,.55f)};
        public Color Tint => Colors[kind];
        public string Name => form==0 ? Names[kind] : Elements[kind]+(form==1 ? "龙" : "柱");
        public bool Synergy => kind==6 || kind==8 || kind==10 || kind==11;
    }

    public sealed class WandRecipe
    {
        readonly int[] counts=new int[5];
        static readonly int[,] Pair={{1,6,7,8},{6,2,10,9},{7,10,3,11},{8,9,11,4}};
        public int Count {get;private set;}
        public void Add(Glyph glyph) {counts[(int)glyph]++;Count++;}
        public int ElementCount(Glyph glyph) => counts[(int)glyph];
        public void AddKind(int kind)
        {
            if(kind>=1 && kind<=5){Add((Glyph)(kind-1));return;}
            for(int a=0;a<4;a++)
                for(int b=a+1;b<4;b++)
                    if(Pair[a,b]==kind){counts[a]++;counts[b]++;Count++;return;}
        }
        public void Clear() {System.Array.Clear(counts,0,5);Count=0;}
        public SpellMix Mix()
        {
            int primary=-1,secondary=-1,hash=17;
            for(int i=0;i<5;i++)
            {
                hash=unchecked(hash*31+counts[i]);
                if(i==4 || counts[i]==0) continue;
                if(primary<0 || counts[i]>counts[primary]) {secondary=primary;primary=i;}
                else if(secondary<0 || counts[i]>counts[secondary]) secondary=i;
            }
            var spell=new SpellMix { kind=primary<0?5:Pair[primary,secondary<0?primary:secondary],weave=hash&255 };
            spell.power=Mathf.Clamp(Count+(spell.Synergy?1:0),1,3);
            return spell;
        }
    }

    public static class WandRunes
    {
        const int Samples=48;
        static readonly Vector2[] triangle=Polygon(3),circle=Polygon(48),square=Polygon(4);
        static readonly Vector2[] bolt=Sample(new List<Vector2>{new Vector2(.72f,1),new Vector2(.13f,.43f),new Vector2(.84f,.55f),new Vector2(.24f,0)},false);

        static Vector2[] Polygon(int sides)
        {
            var p=new List<Vector2>();
            for(int i=0;i<sides;i++){float a=2*Mathf.PI*i/sides;p.Add(new Vector2(Mathf.Cos(a),Mathf.Sin(a)));}
            return Sample(p,true);
        }
        static Vector2[] Sample(List<Vector2> p,bool closed)
        {
            if(closed) p.Add(p[0]);
            float total=0;
            var distances=new float[p.Count];
            for(int i=1;i<p.Count;i++){total+=Vector2.Distance(p[i-1],p[i]);distances[i]=total;}
            var result=new Vector2[Samples];Vector2 center=Vector2.zero;int seg=1;
            for(int i=0;i<Samples;i++)
            {
                float t=total*i/(closed?Samples:Samples-1f);
                while(seg<p.Count-1 && distances[seg]<t) seg++;
                result[i]=Vector2.Lerp(p[seg-1],p[seg],Mathf.InverseLerp(distances[seg-1],distances[seg],t));
                center+=result[i];
            }
            center/=Samples;float rms=0;
            for(int i=0;i<Samples;i++){result[i]-=center;rms+=result[i].sqrMagnitude;}
            rms=Mathf.Sqrt(rms/Samples);
            if(rms>.00001f) for(int i=0;i<Samples;i++)result[i]/=rms;
            return result;
        }

        static float Error(Vector2[] input,Vector2[] template,bool closed)
        {
            float best=float.MaxValue;
            for(int shift=0;shift<(closed?Samples:1);shift++)
                for(int direction=-1;direction<=1;direction+=2)
                {
                    float dot=0,cross=0,mirrorDot=0,mirrorCross=0;
                    for(int i=0;i<Samples;i++)
                    {
                        int index=direction==1?(shift+i)%Samples:(shift+Samples-1-i+Samples)%Samples;
                        Vector2 a=input[i],b=template[index];
                        dot+=Vector2.Dot(a,b);cross+=a.x*b.y-a.y*b.x;
                        mirrorDot+=a.x*b.x-a.y*b.y;mirrorCross+=-a.x*b.y-a.y*b.x;
                    }
                    float correlation=Mathf.Sqrt(Mathf.Max(dot*dot+cross*cross,mirrorDot*mirrorDot+mirrorCross*mirrorCross))/Samples;
                    best=Mathf.Min(best,Mathf.Sqrt(Mathf.Max(0,2-2*correlation)));
                }
            return best;
        }

        public static Glyph Read(IList<Vector3> stroke)
        {
            if(stroke.Count<3) return Glyph.Wild;
            Vector3 origin=stroke[0],longAxis=Vector3.zero;
            foreach(var point in stroke) if((point-origin).sqrMagnitude>longAxis.sqrMagnitude) longAxis=point-origin;
            float span=longAxis.magnitude;
            if(span<.035f) return Glyph.Wild;
            longAxis/=span;Vector3 side=Vector3.zero;
            foreach(var point in stroke)
            {
                var v=Vector3.ProjectOnPlane(point-origin,longAxis);
                if(v.sqrMagnitude>side.sqrMagnitude)side=v;
            }
            if(side.magnitude<span*.09f)return Glyph.Wild;
            side.Normalize();var normal=Vector3.Cross(longAxis,side);
            var p=new List<Vector2>(stroke.Count+1);
            foreach(var point in stroke)
            {
                var v=point-origin;
                if(Mathf.Abs(Vector3.Dot(v,normal))>span*.45f) return Glyph.Wild;
                p.Add(new Vector2(Vector3.Dot(v,longAxis),Vector3.Dot(v,side)));
            }
            bool closed=Vector2.Distance(p[0],p[p.Count-1])<span*.32f;
            var input=Sample(p,closed);
            if(!closed) return Error(input,bolt,false)<.28f ? Glyph.Fire : Glyph.Wild;
            float a=Error(input,triangle,true),b=Error(input,circle,true),c=Error(input,square,true);
            float best=Mathf.Min(a,Mathf.Min(b,c));
            if(best>.24f) return Glyph.Wild;
            return best==a?Glyph.Earth:(best==b?Glyph.Water:Glyph.Wind);
        }
    }
}
