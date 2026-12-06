using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    internal static class TidalGeometry
    {
        static Mesh dome, water, ice,bed,jet;
        internal static Mesh Dome=>dome?dome:(dome=BuildDome());
        internal static Mesh Water=>water?water:(water=BuildWater());
        internal static Mesh Ice=>ice?ice:(ice=BuildIce());

        sealed class Surface
        {
            internal readonly List<Vector3> pos=new List<Vector3>();
            internal readonly List<Vector4> uv=new List<Vector4>();
            internal readonly List<int> triangles=new List<int>();
            internal int Add(Vector3 p,Vector4 data){pos.Add(p);uv.Add(data);return pos.Count-1;}
            internal void Tri(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
            internal void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(a,c,d);}
            internal Mesh Finish(string name)
            {
                var mesh=new Mesh{name=name,hideFlags=HideFlags.DontSave};mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
                mesh.bounds=new Bounds(Vector3.zero,Vector3.one*5);mesh.UploadMeshData(true);return mesh;
            }
        }
        static Vector3 Shell(float polar,float azimuth)
        {
            return new Vector3(Mathf.Sin(polar)*Mathf.Cos(azimuth),Mathf.Sin(polar)*Mathf.Sin(azimuth),.48f*Mathf.Cos(polar));
        }
        static Mesh BuildDome()
        {
            var m=new Surface();
            const int rings=15, sectors=72;
            for(int row=0;row<=rings;row++)for(int col=0;col<=sectors;col++){
                float theta=.006f+1.19f*row/rings;float angle=2*Mathf.PI*col/sectors;
                int n=m.Add(Shell(theta,angle),new Vector4(0,theta,0,1));
                if(row>0 && col>0)m.Quad(n-sectors-2,n-sectors-1,n,n-1);
            }
            int[] counts={5,9,15};
            for(int band=0;band<3;band++)for(int i=0;i<counts[band];i++){
                int count=counts[band];float a=(i+.41f*band)*2*Mathf.PI/count;
                const int rows=12,cols=6;
                for(int row=0;row<=rows;row++)for(int col=0;col<=cols;col++){
                    float u=(float)row/rows,v=2f*col/cols-1;
                    float theta=.055f+.281f*band+u*(.52f+.022f*Mathf.Sin(i*7));
                    float width=Mathf.Pow(Mathf.Max(.005f,Mathf.Sin(u*Mathf.PI)),.69f);
                    float az=a+.28f*u+.086f*Mathf.Sin(u*Mathf.PI)+v*width*Mathf.PI/count*1.12f;
                    Vector3 point=Shell(theta,az);point.z+=.011f+.023f*width*(1-Mathf.Abs(v));
                    int j=m.Add(point,new Vector4(Mathf.Abs(v),theta,i*.379f,0));
                    if(row>0 && col>0)m.Quad(j-cols-2,j-cols-1,j,j-1);
                }
            }
            return m.Finish("Overlapping celestial glass");
        }
        static Mesh BuildWater()
        {
            var m=new Surface();const int rows=64,cols=8;
            for(int vane=0;vane<3;vane++)
            {
                int start=m.pos.Count;
                for(int i=0;i<=rows;i++)for(int j=0;j<=cols;j++)
                {
                    float u=(float)i/rows,v=(float)j/cols;
                    float a=vane*(2*Mathf.PI/3)+u*5.54f+(v-.5f)*1.57f;
                    float r=.13f+.29f*Mathf.Sin(Mathf.PI*u*.77f)+.031f*Mathf.Sin(7*u+vane)+.052f*Mathf.Sin(v*Mathf.PI);
                    Vector3 p=new Vector3(r*Mathf.Cos(a),1.32f*u-.63f+.06f*Mathf.Sin(2*a),r*Mathf.Sin(a));
                    int last=m.Add(p,new Vector4(u,v,vane,a));
                    if(i>0 && j>0)m.Quad(last-cols-2,last-cols-1,last,last-1);
                }
            }
            const int rr=39,rrSides=48;
            for(int j=0;j<=rr;j++)for(int i=0;i<=rrSides;i++){
                float u=(float)j/rr,a=2*Mathf.PI*i/rrSides;float r=.096f+.104f*Mathf.Sin(Mathf.PI*u)+.072f*u;
                r+=.038f*Mathf.Sin(3*a-8*u)+.023f*Mathf.Sin(2*a-13*u+.4f);
                var p=new Vector3(r*Mathf.Cos(a),1.23f*u-.65f,r*Mathf.Sin(a));
                int n=m.Add(p,new Vector4(u,(float)i/rrSides,3,a));
                if(j>0 && i>0)m.Quad(n-rrSides-2,n-rrSides-1,n,n-1);
            }
            return m.Finish("Three folding sheets of water");
        }
        internal static Mesh RimeBed=>bed?bed:(bed=BuildBed());
        internal static Mesh Jet=>jet?jet:(jet=BuildJet());
        static Mesh BuildBed()
        {
            var m=new Surface();const int rows=12,sectors=70;
            for(int i=0;i<=rows;i++)for(int j=0;j<=sectors;j++){
                float u=(float)i/rows,a=2*Mathf.PI*j/sectors;
                float outer=1+.12f*Mathf.Sin(7*a+.7f)+.058f*Mathf.Cos(13*a);
                float relief=.062f*Mathf.Sin(5*a+9*u)*Mathf.Sin(7*u-9*a)+.049f*Mathf.Cos(14*a-15*u);
                float z=.24f*(1-u*u)+relief*u-.13f*Mathf.Pow(u,5);
                int n=m.Add(new Vector3(Mathf.Cos(a)*u*outer,Mathf.Sin(a)*u*outer,z),new Vector4(a,u,0,0));
                if(i>0 && j>0)m.Quad(n-sectors-2,n-sectors-1,n,n-1);
            }
            return m.Finish("Fractured anchor ice");
        }
        static Mesh BuildJet()
        {
            var m=new Surface();const int rows=39,sides=9;
            for(int part=0;part<3;part++)for(int i=0;i<=rows;i++)for(int j=0;j<=sides;j++){
                float u=(float)i/rows,a=2*Mathf.PI*j/sides;float radius=(.014f+.071f*Mathf.Sin(Mathf.PI*Mathf.Pow(u,.70f)))*(part==0?1:.53f);
                float curl=a+part*2.4f+5.6f*u;float x=radius*Mathf.Cos(curl),y=radius*Mathf.Sin(curl);
                if(part>0){x+=.108f*u*Mathf.Sin(5*u+part*2.8f);y+=.071f*u*Mathf.Cos(6*u+part*2.8f);}
                int n=m.Add(new Vector3(x,y+.065f*u*u,u*(1-.12f*part)),new Vector4(u,(float)j/sides,part,a));
                if(i>0 && j>0)m.Quad(n-sides-2,n-sides-1,n,n-1);
            }
            return m.Finish("Forked breath");
        }
        static Mesh BuildIce()
        {
            var m=new Surface();const int sides=6;
            float[] height={0,.065f,.66f,.78f,1.0f};float[] radius={.66f,1,.86f,.69f,.01f};
            for(int j=0;j<sides;j++)
            {
                int start=m.pos.Count;
                for(int row=0;row<height.Length;row++)
                    for(int edge=0;edge<2;edge++){
                        int side=(j+edge)%sides;float a=side*2*Mathf.PI/sides;float h=height[row];float r=radius[row]*(.90f+.10f*Mathf.Sin(side*2.6f));
                        var p=new Vector3(r*Mathf.Cos(a)+.31f*h*h,h+(row==3?.068f*Mathf.Sin(side*2.5f):0),r*Mathf.Sin(a)-.13f*h);
                        m.Add(p,new Vector4(edge,h,side,j));
                    }
                for(int row=1;row<height.Length;row++){int b=start+2*row;m.Quad(b-2,b-1,b+1,b);}
            }
            return m.Finish("Fractured hexagonal ice");
        }
    }
}
