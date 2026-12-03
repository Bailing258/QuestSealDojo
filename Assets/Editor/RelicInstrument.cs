using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// All surfaces are baked together. The dial remains readable from either side in room scale.
public static class RelicInstrument
{
    const string Folder="Assets/Highlands/Instrument/";
    enum Surface { Bronze, Brass, Jade, Iron, Dial }
    sealed class Sculpture
    {
        readonly List<Vector3> verts=new List<Vector3>();
        readonly List<Vector3> normals=new List<Vector3>();
        readonly List<Vector2> uvs=new List<Vector2>();
        readonly List<int>[] faces=Enumerable.Range(0,5).Select(x=>new List<int>()).ToArray();
        int Vertex(Vector3 p,Vector3 normal,Vector2 uv)
        {int i=verts.Count;verts.Add(p);normals.Add(normal.normalized);uvs.Add(uv);return i;}
        void Tri(int a,int b,int c,Surface s)
        {
            if(Vector3.Dot(Vector3.Cross(verts[b]-verts[a],verts[c]-verts[a]),normals[a]+normals[b]+normals[c])<0)
            {int tmp=b;b=c;c=tmp;}
            faces[(int)s].Add(a);faces[(int)s].Add(b);faces[(int)s].Add(c);
        }
        public void Tube(IList<Vector3> path,IList<float> radii,Surface s,int cross=12)
        {
            int first=verts.Count;Vector3 side=Vector3.zero;
            for(int j=0;j<path.Count;j++)
            {
                Vector3 tangent=(path[Mathf.Min(j+1,path.Count-1)]-path[Mathf.Max(0,j-1)]).normalized;
                if(j==0)side=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.85f?Vector3.forward:Vector3.up).normalized;
                else side=Vector3.ProjectOnPlane(side,tangent).normalized;
                var up=Vector3.Cross(tangent,side).normalized;
                for(int k=0;k<=cross;k++)
                {
                    float t=k*Mathf.PI*2/cross;
                    Vector3 normal=side*Mathf.Cos(t)+up*Mathf.Sin(t);
                    int n=Vertex(path[j]+normal*radii[j],normal,new Vector2(k/(float)cross,j/(float)(path.Count-1)));
                    if(j>0&&k>0){Tri(n-cross-2,n-1,n,s);Tri(n,n-cross-1,n-cross-2,s);}
                }
            }
            for(int end=0;end<2;end++)
            {
                int j=end==0?0:path.Count-1, edge=first+j*(cross+1);
                var outward=end==0?path[0]-path[1]:path[j]-path[j-1];
                int mid=Vertex(path[j],outward,Vector2.one*.5f);
                for(int k=0;k<cross;k++)Tri(mid,edge+k,edge+k+1,s);
            }
        }
        public void Band(Vector3 center,float radius,float thickness,Surface s,Quaternion rotation,int segments=72)
        {
            var p=new Vector3[segments+1];var r=new float[p.Length];
            for(int i=0;i<p.Length;i++)
            {
                float a=i*2*Mathf.PI/segments;
                p[i]=center+rotation*new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*radius;r[i]=thickness;
            }
            Tube(p,r,s,8);
        }
        public void Disc(Vector3 center,float r,Vector3 normal)
        {
            int mid=Vertex(center,normal,Vector2.one*.5f),start=verts.Count;
            for(int i=0;i<=96;i++)
            {
                float a=i*2*Mathf.PI/96;var d=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                int next=Vertex(center+r*d,normal,new Vector2(.5f+d.x*.5f,.5f+d.y*.5f));
                if(i>0)Tri(mid,next-1,next,Surface.Dial);
            }
        }
        public void Turned(Vector3 origin,Vector3 axis,float[] h,float[] radii,Surface s,int n=32) =>
            Tube(h.Select(t=>origin+axis*t).ToArray(),radii,s,n);
        public Mesh Bake()
        {
            var m=new Mesh{name="Celestial field astrolabe"};if(verts.Count>65535)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(verts);m.SetNormals(normals);m.SetUVs(0,uvs);m.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)m.SetTriangles(faces[i],i);
            m.RecalculateBounds();m.RecalculateTangents();return m;
        }
    }
    static T Save<T>(T a,string name) where T:Object
    {
        string path=Folder+name;var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old){AssetDatabase.CreateAsset(a,path);return a;}
        EditorUtility.CopySerialized(a,old);Object.DestroyImmediate(a);EditorUtility.SetDirty(old);return old;
    }
    static Material Finish(string name,Color c,float metal,float polish,Texture texture=null)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,enableInstancing=true};
        m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",polish);
        if(texture)m.SetTexture("_BaseMap",texture);return Save(m,name+".mat");
    }
    public static void Apply(Transform prairie)
    {
        foreach(Transform old in prairie.Cast<Transform>().Where(t=>t.name=="Practice target"||t.name.StartsWith("Straw target ring")).ToArray())
            Object.DestroyImmediate(old.gameObject);
        var face=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"CelestialDial.jpg");if(!face)throw new System.IO.FileNotFoundException("Astrolabe engraving");
        var m=new Sculpture();
        var center=new Vector3(0,1.35f,0);var forward=Vector3.back;
        for(int i=0;i<3;i++)
        {
            float a=2*Mathf.PI*i/3+.15f;var d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            m.Tube(new[]{d*.46f+Vector3.up*.018f,d*.44f+Vector3.up*.07f,d*.38f+Vector3.up*.11f,d*.26f+Vector3.up*.28f,d*.11f+Vector3.up*.50f,Vector3.up*.59f},
                new[]{.045f,.057f,.046f,.035f,.051f,.07f},Surface.Bronze,16);
            m.Band(d*.43f+Vector3.up*.065f,.052f,.008f,Surface.Brass,Quaternion.Euler(90,0,0),28);
        }
        m.Turned(Vector3.zero,Vector3.up,new[]{.10f,.13f,.17f,.22f,.29f,.32f,.35f,.58f,.62f,.68f,.77f,.84f,.89f},
            new[]{.13f,.16f,.145f,.10f,.085f,.106f,.082f,.058f,.105f,.109f,.069f,.073f,.093f},Surface.Bronze,56);
        foreach(float h in new[]{.16f,.315f,.605f,.64f,.69f,.835f})
            m.Band(Vector3.up*h,h<.2f?.151f:h<.7f?.104f:.080f,.009f,Surface.Brass,Quaternion.Euler(90,0,0),48);
        for(int side=-1;side<=1;side+=2)
        {
            float s=side;
            m.Tube(new[]{new Vector3(0,.645f,.04f),new Vector3(s*.19f,.69f,.045f),new Vector3(s*.37f,.79f,.04f),new Vector3(s*.53f,.97f,.04f),new Vector3(s*.60f,1.21f,.04f),new Vector3(s*.61f,1.35f,0)},
                new[]{.065f,.052f,.04f,.036f,.031f,.042f},Surface.Bronze,14);
            m.Turned(center+Vector3.right*(s*.48f),Vector3.right*s,new[]{0f,.045f,.07f,.095f,.13f,.15f},
                new[]{.028f,.039f,.069f,.063f,.046f,.028f},Surface.Brass);
        }
        m.Turned(center,Vector3.forward,new[]{-.071f,-.062f,-.049f,.045f,.062f},new[]{.448f,.474f,.489f,.485f,.448f},Surface.Bronze,96);
        m.Disc(center+forward*.073f,.457f,forward);m.Disc(center-forward*.065f,.448f,-forward);
        foreach(float z in new[]{-.071f,-.051f,.051f})
            m.Band(center+Vector3.forward*z,.473f,.012f,Surface.Brass,Quaternion.identity);
        m.Band(center,.544f,.013f,Surface.Brass,Quaternion.Euler(9,-17,3));
        m.Band(center,.552f,.010f,Surface.Bronze,Quaternion.Euler(-13,19,-8));
        for(int j=0;j<36;j++)
        {
            float a=j*Mathf.PI/18;var d=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
            if(j%3==0)m.Turned(center+d*.475f+forward*.018f,d,new[]{0f,.016f,.029f,.042f},new[]{.011f,.017f,.012f,.008f},Surface.Brass,12);
            m.Turned(center+d*.443f+forward*.074f,forward,new[]{0f,.004f,.008f},new[]{.006f,.009f,.005f},Surface.Brass,10);
        }
        var pointer=new Vector3(.50f,.866f,0);var hub=center+forward*.085f;
        m.Turned(hub,pointer,new[]{-.32f,-.26f,-.04f,.055f,.24f,.39f},new[]{.003f,.022f,.017f,.022f,.013f,.001f},Surface.Brass,6);
        m.Turned(hub,forward,new[]{0f,.012f,.020f,.035f,.054f},new[]{.049f,.05f,.038f,.032f,.014f},Surface.Jade,20);
        var peak=center+Vector3.up*.54f;
        m.Turned(peak,Vector3.up,new[]{0f,.027f,.035f,.060f,.090f},new[]{.023f,.037f,.03f,.014f,.012f},Surface.Brass);
        m.Band(peak+Vector3.up*.121f,.044f,.009f,Surface.Brass,Quaternion.identity,40);
        var obj=new GameObject("Observatory astrolabe");obj.transform.SetParent(prairie,false);obj.transform.localPosition=new Vector3(-3.35f,0,-1.45f);
        obj.AddComponent<MeshFilter>().sharedMesh=Save(m.Bake(),"Observatory astrolabe.asset");
        obj.AddComponent<MeshRenderer>().sharedMaterials=new[]{
            Finish("Oxidized bronze",new Color(.37f,.25f,.155f),.62f,.42f), Finish("Chased brass",new Color(.84f,.62f,.32f),.73f,.59f),
            Finish("Verdigris enamel",new Color(.08f,.59f,.56f),.30f,.76f), Finish("Black iron",new Color(.15f,.16f,.17f),.60f,.4f),
            Finish("Engraved dial",Color.white,.30f,.44f,face)};
    }
}