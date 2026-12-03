using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    internal static class SpellLiquid
    {
        static Mesh drop,crown;
        static Material glass;
        internal static Material Material
        {
            get
            {
                if(!glass)
                {
                    glass=new Material(Resources.Load<Shader>("ElementalVfx/OpticalMatter")) {hideFlags=HideFlags.DontSave};
                    glass.SetTexture("_Ice",Resources.Load<Texture2D>("ElementalVfx/LakeIceMicro"));
                }
                return glass;
            }
        }
        internal static MeshRenderer Create(Transform parent,bool splash)
        {
            var go=new GameObject(splash?"Liquid crown and droplets":"Liquid lens");
            go.transform.SetParent(parent,false);
            if(splash && !crown)crown=Build(true);
            if(!splash && !drop)drop=Build(false);
            go.AddComponent<MeshFilter>().sharedMesh=splash?crown:drop;
            var mr=go.AddComponent<MeshRenderer>();
            mr.sharedMaterial=Material;
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
            go.AddComponent<SpellRefractionView>();
            return mr;
        }
        static Mesh Build(bool splash)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();
            var uv=new List<Vector2>();var indices=new List<int>();
            var movement=new List<Vector2>();
            float droplet=-1;
            void grid(int cols,int rows,System.Func<float,float,Vector3> point,System.Func<float,float,Vector3> normal)
            {
                int first=vertices.Count;
                for(int y=0;y<=rows;y++)for(int x=0;x<=cols;x++)
                {
                    float u=x/(float)cols,v=y/(float)rows;
                    vertices.Add(point(u,v));normals.Add(normal(u,v));uv.Add(new Vector2(u,v));
                    movement.Add(new Vector2(droplet,0));
                    if(x==cols || y==rows)continue;
                    int i=first+y*(cols+1)+x;
                    indices.Add(i);indices.Add(i+cols+1);indices.Add(i+1);
                    indices.Add(i+1);indices.Add(i+cols+1);indices.Add(i+cols+2);
                }
            }
            Vector3 Sphere(float u,float v)
            {
                float lon=Mathf.PI*2*u,lat=(v-.5f)*Mathf.PI;
                return new Vector3(Mathf.Sin(lon)*Mathf.Cos(lat),Mathf.Sin(lat),Mathf.Cos(lon)*Mathf.Cos(lat));
            }
            if(!splash)grid(40,24,(u,v)=>Sphere(u,v)*.5f,Sphere);
            else
            {
                Vector3 Rim(float u,float v)
                {
                    float a=u*Mathf.PI*2,tip=Mathf.Pow(.5f+.5f*Mathf.Sin(7*a+1.3f*Mathf.Sin(3*a)+.74f*Mathf.Cos(2*a)),2.2f);
                    float radius=.12f+(.74f+.11f*Mathf.Cos(2*a))*v+.13f*tip*v*v+.055f*Mathf.Sin(a*5+v*6);
                    return new Vector3(Mathf.Sin(a)*radius,.035f+v*v*(.16f+.37f*tip+.085f*Mathf.Sin(4*a+.6f)),Mathf.Cos(a)*radius);
                }
                grid(112,9,Rim,(u,v)=>Vector3.Cross(Rim(u+.001f,v)-Rim(u-.001f,v),Rim(u,v+.001f)-Rim(u,v-.001f)).normalized);
                for(int k=0;k<22;k++)
                {
                    droplet=k;
                    float a=k*2.39996f,r=1+.29f*Mathf.Sin(k*3.11f+.73f);
                    var center=new Vector3(Mathf.Sin(a)*r,.40f+.56f*Mathf.Abs(Mathf.Sin(k*2.43f)),Mathf.Cos(a)*r);
                    float size=.014f+.028f*Mathf.Abs(Mathf.Cos(k*4.04f));
                    grid(8,6,(u,v)=>center+Vector3.Scale(Sphere(u,v),new Vector3(size,size*1.85f,size)),Sphere);
                }
            }
            var mesh=new Mesh{name=splash?"Water impact surface":"Disturbable sphere",hideFlags=HideFlags.DontSave};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetUVs(1,movement);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
            if(splash)mesh.bounds=new Bounds(Vector3.up*.4f,Vector3.one*4.4f);
            mesh.UploadMeshData(true);return mesh;
        }
    }
}
