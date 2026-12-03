using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    public static class Affinities
    {
        static readonly int[] Mask={0,1,2,4,8,0,3,5,9,10,6,12};
        static readonly int[] Beats={0,2,4,1,3};
        public static readonly string[] Names={"","地","水","风","火"};
        public static int Enemy(int index,int round)=>1+((3-index+Mathf.Max(1,round)-1)%4);
        public static int Reaction(int kind,int defender)
        {
            if(defender<1||defender>4||kind<1||kind>=Mask.Length||Mask[kind]==0)return 0;
            bool resisted=true;
            for(int a=1;a<=4;a++) if((Mask[kind]&(1<<(a-1)))!=0)
            {
                if(Beats[a]==defender)return 1;
                if(defender!=a && Beats[defender]!=a)resisted=false;
            }
            return resisted?-1:0;
        }
        public static int Damage(int power,int reaction)=>Mathf.Clamp(power,1,3)*(2+reaction);
        public static bool InPillar(Vector3 center,Vector3 victim,int power)
        {
            var d=victim-center;return d.y>=-.8f && d.y<=2.8f && d.x*d.x+d.z*d.z<=Mathf.Pow(1.65f+.2f*power,2);
        }
    }

    [Serializable] public sealed class GlyphAlias {public int kind; public Vector2[] shape;}
    [Serializable] public sealed class BookPage
    {
        public int elements=62,forms=1;
        public List<GlyphAlias> aliases=new List<GlyphAlias>();
    }
    public sealed class ArcaneBook
    {
        readonly string SaveKey;
        BookPage data;
        readonly bool persist;
        public ArcaneBook(bool persistent=true,string saveKey=null)
        {
            SaveKey=saveKey??"wand.spellbook.v1";
            persist=persistent;
            if(persistent && PlayerPrefs.HasKey(SaveKey))
                try{data=JsonUtility.FromJson<BookPage>(PlayerPrefs.GetString(SaveKey));}catch(ArgumentException){}
            if(data==null)data=new BookPage();
            data.elements|=62;data.forms|=1;
            if(data.aliases==null)data.aliases=new List<GlyphAlias>();
            data.aliases.RemoveAll(x=>x==null||!Knows(x.kind)||x.shape==null||x.shape.Length!=32);
        }
        void Save(){if(persist){PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(data));PlayerPrefs.Save();}}
        public bool Knows(int kind)=>kind>=1&&kind<=11&&(data.elements&(1<<kind))!=0;
        public bool FormKnown(int form)=>form>=0&&form<=2&&(data.forms&(1<<form))!=0;
        public bool HasAlias(int kind)=>data.aliases.Exists(a=>a.kind==kind);
        public string Discover(SpellMix spell,int water,int fire)
        {
            string added="";
            if(!Knows(spell.kind)){data.elements|=1<<spell.kind;added=SpellMix.Names[spell.kind];}
            if(water>=2 && !FormKnown(2)){data.forms|=4;added+=(added.Length>0?"、":"")+"柱形";}
            if(fire>=3 && !FormKnown(1)){data.forms|=2;added+=(added.Length>0?"、":"")+"龙形";}
            if(added.Length>0)Save();
            return added;
        }
        public static Vector2[] Signature(IList<Vector3> points,Vector3 right,Vector3 up)
        {
            if(points.Count<3)return null;
            var path=new Vector2[points.Count];var cumulative=new float[path.Length];
            for(int i=0;i<path.Length;i++)
            {
                var d=points[i]-points[0];path[i]=new Vector2(Vector3.Dot(d,right),Vector3.Dot(d,up));
                if(i>0)cumulative[i]=cumulative[i-1]+Vector2.Distance(path[i-1],path[i]);
            }
            float length=cumulative[path.Length-1];if(length<.065f)return null;
            var result=new Vector2[32];Vector2 mid=Vector2.zero;int j=1;
            for(int i=0;i<result.Length;i++)
            {
                float d=length*i/(result.Length-1);
                while(j<path.Length-1&&cumulative[j]<d)j++;
                result[i]=Vector2.Lerp(path[j-1],path[j],Mathf.InverseLerp(cumulative[j-1],cumulative[j],d));mid+=result[i];
            }
            mid/=result.Length;float scale=0;
            for(int i=0;i<result.Length;i++){result[i]-=mid;scale+=result[i].sqrMagnitude;}
            scale=Mathf.Sqrt(scale/result.Length);if(scale<.016f)return null;
            for(int i=0;i<result.Length;i++)result[i]/=scale;
            return result;
        }
        static float Difference(Vector2[] a,Vector2[] b)
        {
            if(a==null||b==null)return float.MaxValue;
            float forward=0,backward=0;
            for(int i=0;i<a.Length;i++){forward+=(a[i]-b[i]).sqrMagnitude;backward+=(a[i]-b[a.Length-1-i]).sqrMagnitude;}
            return Mathf.Sqrt(Mathf.Min(forward,backward)/a.Length);
        }
        static readonly Vector2[] Snake=MakeSnake();
        static Vector2[] MakeSnake()
        {
            var list=new List<Vector3>();
            for(int i=0;i<=64;i++){float t=i/64f;list.Add(new Vector3(-.07f*Mathf.Sin(2*Mathf.PI*t),.12f*(1-2*t),0));}
            return Signature(list,Vector3.right,Vector3.up);
        }
        public static int Form(Vector2[] s)
        {
            if(s==null)return 0;
            float minX=s[0].x,maxX=minX,minY=s[0].y,maxY=minY;
            foreach(var p in s){minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);}
            float dy=maxY-minY;
            if(dy>1 && maxX-minX<.28f*dy && Mathf.Abs(s[0].y-s[s.Length-1].y)>.83f*dy)return 2;
            if(Difference(s,Snake)<.52f)return 1;
            // Accept a mirrored S as well as either stroke direction.
            if(maxX-minX>.28f*dy && maxX-minX<1.2f*dy)
            {
                var flipped=new Vector2[s.Length];for(int i=0;i<s.Length;i++)flipped[i]=new Vector2(-s[i].x,s[i].y);
                if(Difference(flipped,Snake)<.52f)return 1;
            }
            return 0;
        }
        public int Match(Vector2[] signature)
        {
            float best=.33f;int kind=0;
            foreach(var alias in data.aliases){float e=Difference(signature,alias.shape);if(e<best){best=e;kind=alias.kind;}}
            return kind;
        }
        public string Bind(int kind,Vector2[] signature,Glyph basic)
        {
            if(!Knows(kind))return "先解锁这个属性";
            if(signature==null)return "图案太小，再画一次";
            if(basic!=Glyph.Wild || Form(signature)!=0)return "这是基础符号，请换一个图案";
            int collision=Match(signature);
            if(collision!=0&&collision!=kind)return "图案与已有签名相近";
            data.aliases.RemoveAll(a=>a.kind==kind);
            data.aliases.Add(new GlyphAlias{kind=kind,shape=signature});Save();return "";
        }
        public void Unbind(int kind){if(data.aliases.RemoveAll(a=>a.kind==kind)>0)Save();}
    }
}
