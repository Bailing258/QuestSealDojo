using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

internal static class PrairieLandscape
{
    internal static float Height(float x, float z)
    {
        float d = new Vector2(x,z).magnitude;
        float mid = Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,68,d));
        float far = Mathf.SmoothStep(0,1,Mathf.InverseLerp(62,260,d));
        float knolls = (Mathf.PerlinNoise(x*.020f+3.1f,z*.020f+7.4f)-.45f)*6.2f;
        float crest = Mathf.PerlinNoise(x*.0075f+12.1f,z*.0075f+9.4f);
        float duneWave = Mathf.Sin(x*.052f + z*.024f) * 0.85f * mid;
        return mid*knolls*0.62f + duneWave + far*(crest*crest*18f + 1.8f*Mathf.Sin(x*.024f+z*.011f));
    }

    private sealed class Geometry
    {
        internal readonly List<Vector3> vertices = new List<Vector3>();
        internal readonly List<int> indices = new List<int>();
        internal readonly List<Color> colors = new List<Color>();
        internal readonly List<Vector2> uvs = new List<Vector2>();
        internal int Add(Vector3 p, Color c, float bend, Vector2 uv)
        {
            c = c.linear;
            c.a = bend;
            vertices.Add(p); colors.Add(c); uvs.Add(uv);
            return vertices.Count-1;
        }
        internal void Tri(int a,int b,int c) { indices.Add(a);indices.Add(b);indices.Add(c); }
        internal Mesh Bake(string name)
        {
            var mesh = new Mesh {name=name};
            if (vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uvs);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size+Vector3.one*.4f);
            return mesh;
        }
    }

    private static float Trail(float x,float z)
    {
        float lateral = x - .68f*Mathf.Sin(z*.45f) - z*.065f;
        float path = Mathf.Exp(-lateral*lateral/.85f)*Mathf.Clamp01((z+3)/2f)*Mathf.Clamp01((11-z)/3f);
        return Mathf.Max(path,Mathf.Clamp01((2.0f-new Vector2(x,z).magnitude)*.8f));
    }

    internal static Mesh Ground()
    {
        var g = new Geometry();
        const int axis = 129;
        float Pos(int index) {
            float t = (index-64)/64f;
            return 36*t + 385*Mathf.Pow(Mathf.Abs(t),3.3f)*Mathf.Sign(t);
        }
        for (int j=0; j<axis; j++)
            for (int i=0; i<axis; i++)
            {
                float x=Pos(i), z=Pos(j), y=Height(x,z);
                float patch=Mathf.PerlinNoise(x*.09f+17.2f,z*.09f+2.3f);
                float bands=Mathf.PerlinNoise(x*.025f+1f,z*.052f+8.8f);
                var a = Color.Lerp(new Color(.82f,.68f,.48f), new Color(.96f,.85f,.64f),.64f*bands+.36f*patch);
                a=Color.Lerp(a,new Color(.76f,.61f,.42f),Trail(x,z)*.55f);
                float slope=(Height(x+1,z)-Height(x-1,z))*.5f;
                float contact = Mathf.Exp(-((x-.17f)*(x-.17f)/.38f+(z-5.36f)*(z-5.36f)/.92f));
                float light=(1f-.22f*contact)*Mathf.Clamp(.96f+slope*.32f+(Height(x,z-1)-Height(x,z+1))*.05f,.82f,1.12f);
                float dist=new Vector2(x,z).magnitude;
                a=Color.Lerp(a*light,new Color(.84f,.74f,.58f),Mathf.InverseLerp(65,320,dist)*.58f);
                g.Add(new Vector3(x,y,z),a,0,new Vector2(x,z)*.52f);
                if(i>0&&j>0) {int n=i+j*axis;g.Tri(n-axis-1,n-1,n);g.Tri(n-axis-1,n,n-axis);}
            }
        return g.Bake("Rolling steppe");
    }

    private static void Blade(Geometry g, Vector3 at, Vector3 side, Vector3 lean, float h, float w, Color bottom, Color top)
    {
        int a=g.Add(at-side*w,bottom,0,Vector2.zero);
        int b=g.Add(at+side*w,bottom,0,Vector2.zero);
        var joint=at+lean*.28f+Vector3.up*h*.62f;
        int c=g.Add(joint+side*w*.63f,Color.Lerp(bottom,top,.58f),.32f,Vector2.zero);
        int d=g.Add(joint-side*w*.63f,Color.Lerp(bottom,top,.58f),.32f,Vector2.zero);
        int e=g.Add(at+lean+Vector3.up*h,top,1,Vector2.zero);
        g.Tri(a,b,c);g.Tri(a,c,d);g.Tri(d,c,e);
    }

    private static void Flower(Geometry g, Vector3 at, float h, bool gold)
    {
        var head = at + new Vector3(.025f,h,0);
        Blade(g,at,Vector3.right,Vector3.right*.025f,h,.006f,new Color(.25f,.36f,.12f),new Color(.46f,.52f,.18f));
        Color col=gold ? new Color(.99f,.76f,.18f) : new Color(.98f,.95f,.82f);
        int center=g.Add(head,new Color(.93f,.65f,.12f),1,Vector2.zero);
        float radius=Random.Range(.020f,.043f);
        for(int j=0;j<5;j++)
        {
            float angle=j*2*Mathf.PI/5;
            var dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var side=Vector3.Cross(Vector3.up,dir);
            var tip=head+dir*radius+Vector3.up*radius*.38f;
            int a=g.Add(tip-side*radius*.38f,col,1,Vector2.zero);
            int b=g.Add(tip+side*radius*.38f,col,1,Vector2.zero);
            g.Tri(center,a,b);
        }
    }

    internal static Mesh Grass(int tx, int tz)
    {
        var g=new Geometry();
        Random.InitState(80392+tx*109+tz*47);
        for (int i=0;i<650;i++)
        {
            float x=(tx+Random.value)*9, z=(tz+Random.value)*9;
            float dist=new Vector2(x,z).magnitude;
            float wave=Mathf.PerlinNoise(x*.17f+11.3f,z*.18f+3.5f);
            if (Random.value < Trail(x,z)*.97f || Random.value>Mathf.Lerp(1f,.21f,Mathf.InverseLerp(9,35,dist))) continue;
            Vector3 basePoint=new Vector3(x,Height(x,z)-.012f,z);
            Color grassBase=Color.Lerp(new Color(.24f,.34f,.12f),new Color(.42f,.46f,.20f),wave);
            Color tip=Color.Lerp(new Color(.48f,.63f,.26f),new Color(.83f,.77f,.40f), Mathf.Clamp01(wave*1.35f-.22f+Random.Range(-.17f,.17f)));
            float h=Random.Range(.13f,.35f)*(.6f+wave);
            for(int j=0;j<4;j++)
            {
                float a=Random.value*Mathf.PI*2;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=Vector3.Cross(Vector3.up,dir);
                Blade(g,basePoint+dir*Random.Range(.0f,.06f),side,dir*h*Random.Range(.25f,.7f),h*Random.Range(.63f,1.23f),Random.Range(.013f,.033f),grassBase,tip);
            }
            if(wave>.5f&&Random.value<.11f&&dist<17) Flower(g,basePoint,h*1.3f,wave>.62f);
        }
        return g.Bake("Wind grass "+tx+" "+tz);
    }
}