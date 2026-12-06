using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    internal static class ChannelMesh
    {
        static Mesh air, stone;
        internal static Mesh Get(bool onSurface)
        {
            if(onSurface){if(!stone)stone=Build(true);return stone;}
            if(!air)air=Build(false);return air;
        }
        static Mesh Build(bool flat)
        {
            var random=new System.Random(flat?7149:484);
            var points=new List<Vector3>();var uv=new List<Vector2>();var tangentWidth=new List<Vector4>();var indices=new List<int>();
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            Vector3 Scatter()=>new Vector3(Range(-1,1),flat?0:Range(-1,1),Range(-1,1));
            List<Vector3> Path(Vector3 a,Vector3 b,int levels,float rough)
            {
                var line=new List<Vector3>{a,b};
                for(int j=0;j<levels;j++)
                    for(int k=line.Count-2;k>=0;k--)
                    {
                        Vector3 span=line[k+1]-line[k];
                        Vector3 noise=Vector3.ProjectOnPlane(Scatter(),span);
                        line.Insert(k+1,(line[k]+line[k+1])*.5f+noise*span.magnitude*rough);
                    }
                return line;
            }
            void Add(List<Vector3> path,float width,float phase)
            {
                int start=points.Count;
                for(int j=0;j<path.Count;j++)
                {
                    var n=(path[Mathf.Min(j+1,path.Count-1)]-path[Mathf.Max(0,j-1)]).normalized;
                    float w=width*Mathf.Lerp(1,.11f,(float)j/(path.Count-1));
                    for(int side=-1;side<=1;side+=2){points.Add(path[j]);uv.Add(new Vector2(side,phase));tangentWidth.Add(new Vector4(n.x,n.y,n.z,w));}
                    if(j==0)continue;int i=start+(j-1)*2;
                    indices.AddRange(new[]{i,i+2,i+1,i+1,i+2,i+3});
                }
            }
            int count=flat?9:5;
            for(int k=0;k<count;k++)
            {
                float a=k*2.39996f;
                Vector3 end=flat?new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Range(.56f,1f):
                    new Vector3(Mathf.Cos(a)*Range(.18f,.62f),Range(.72f,1.5f),Mathf.Sin(a)*Range(.18f,.53f));
                var main=Path(Vector3.zero,end,5,.18f);
                float phase=(k+.14f)/count;
                float width=flat?.016f:k==0?.022f:.013f;
                Add(main,width,phase);
                for(int b=0;b<7;b++)
                {
                    int j=4+(b*4)%27;
                    var direction=((main[Mathf.Min(j+3,32)]-main[j]).normalized+Scatter()*.97f).normalized;
                    var branch=Path(main[j],main[j]+direction*Range(.12f,.43f),3,.22f);
                    Add(branch,width*.47f,phase);
                    var child=Path(branch[4],branch[4]+(direction+Scatter()).normalized*Range(.06f,.20f),2,.21f);
                    Add(child,width*.21f,phase);
                }
            }
            var m=new Mesh{name=flat?"Surface discharge":"Corona streamer tree",hideFlags=HideFlags.DontSave};
            m.SetVertices(points);m.SetUVs(0,uv);m.SetUVs(1,tangentWidth);m.SetTriangles(indices,0);
            m.RecalculateBounds();m.UploadMeshData(true);return m;
        }
    }
}

