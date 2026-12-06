using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    // The six named grimoire entries share render resources. Each has its own choreography.
    internal sealed class FieldMagic
    {
        const string Folder="FieldMagic/";
        internal static int FromGrimoireId(int id)
        {
            switch(id){case 0:return 1;case 2:return 2;case 7:return 3;case 14:return 4;case 17:return 5;case 22:return 6;case 6:return 7;case 11:return 8;case 18:return 9;case 19:return 10;case 23:return 11;case 21:return 12;case 4:return 13;case 5:return 14;case 8:return 15;case 12:return 16;case 13:return 17;case 20:return 18;default:return 0;}
        }
        internal static Color LightColor(int k)
        {
            if(k>=13)return TidalSpell.LightColor(k);
            if(k>=7)return RelicCast.LightColor(k);
            switch(k){case 1:return new Color(.68f,.63f,.49f);case 2:return new Color(.56f,.74f,.63f);
                case 3:return new Color(.89f,.68f,.40f);case 4:return new Color(1,.47f,.16f);
                case 5:return new Color(.66f,.87f,.82f);default:return new Color(.63f,.65f,.83f);}
        }
        static readonly Dictionary<string,Mesh> models=new Dictionary<string,Mesh>();
        static readonly Mesh[] gritMeshes=new Mesh[7];
        static Material solids,air,grit;
        static Texture3D eddies,sandVolume;
        static Mesh pod;
        readonly MeshRenderer seedHead;
        static readonly int state=Shader.PropertyToID("_Field"),part=Shader.PropertyToID("_Part");
        readonly TidalSpell tidal;
        readonly RelicCast relic;
        readonly int kind;
        readonly SpellFlow.Stage stage;
        readonly Transform root,anchor;
        readonly MeshRenderer cloud, flecks;
        readonly List<MeshRenderer> pieces=new List<MeshRenderer>();
        readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
        readonly float variation;
        static int serial;
        internal float Duration=>tidal!=null?tidal.Duration:relic!=null?relic.Duration:kind==5?2.24f:kind==4?1.84f:kind==6?1.76f:1.55f;
        internal static void Warm(int k)
        {
            if(!solids)
            {
                solids=Make("Mineral");air=Make("Atmosphere");grit=Make("Motes");
                solids.SetTexture("_Detail",Resources.Load<Texture2D>(Folder+"MineralDetail"));
                solids.SetTexture("_Stone",Resources.Load<Texture2D>("Firelight/LimestoneRelief"));
                solids.SetTexture("_Sky",Resources.Load<Texture2D>("SpellMatter/CourtyardRadiance"));
                var bytes=Resources.Load<TextAsset>(Folder+"Eddies");
                eddies=new Texture3D(64,64,64,TextureFormat.RG16,false){wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
                eddies.SetPixelData(bytes.bytes,0);eddies.Apply(false,true);Resources.UnloadAsset(bytes);
                air.SetTexture("_Eddies",eddies);
            }
            if(k==3 && !sandVolume)
            {
                var data=Resources.Load<TextAsset>(Folder+"SandColumn");
                sandVolume=new Texture3D(192,144,96,TextureFormat.RG16,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                sandVolume.SetPixelData(data.bytes,0);sandVolume.Apply(false,true);Resources.UnloadAsset(data);
                air.SetTexture("_Sand",sandVolume);
            }
            if(!gritMeshes[k])gritMeshes[k]=GritMesh(k);
            if(k!=3)Model(k==2?"samara":k==4?"iron":k==5?"lotus":"shale");
        }
        static Material Make(string name)=>new Material(Resources.Load<Shader>(Folder+name)){hideFlags=HideFlags.DontSave};
        static Mesh Model(string name)
        {
            if(models.TryGetValue(name,out var mesh) && mesh)return mesh;
            var asset=Resources.Load<TextAsset>(Folder+name);
            using(var rd=new BinaryReader(new MemoryStream(asset.bytes,false)))
            {
                int count=rd.ReadInt32(),ic=rd.ReadInt32();var v=new Vector3[count];var n=new Vector3[count];var ind=new int[ic];
                for(int i=0;i<count;i++)v[i]=new Vector3(rd.ReadInt16(),rd.ReadInt16(),rd.ReadInt16())/30000f;
                for(int i=0;i<count;i++)n[i]=new Vector3(rd.ReadSByte(),rd.ReadSByte(),rd.ReadSByte())/127f;
                for(int i=0;i<ic;i++)ind[i]=rd.ReadUInt16();
                mesh=new Mesh{name="Hunyuan "+name,hideFlags=HideFlags.DontSave};
                mesh.vertices=v;mesh.normals=n;mesh.triangles=ind;mesh.RecalculateBounds();mesh.UploadMeshData(true);
            }
            Resources.UnloadAsset(asset);return models[name]=mesh;
        }
        internal FieldMagic(Transform host,int k,SpellFlow.Stage stage,Vector3 normal=default,float size=1)
        {
            kind=k;this.stage=stage;if(k>=13){tidal=new TidalSpell(host,k,stage,normal,size);return;}if(k>=7){relic=new RelicCast(host,k,stage,normal,size);return;}Warm(k);
            root=new GameObject("Field spell "+k).transform;root.SetParent(host,false);
            bool hit=stage==SpellFlow.Stage.Impact;
            if(hit)
            {
                var up=Vector3.ProjectOnPlane(Vector3.up,normal);
                if(up.sqrMagnitude<.01f)up=Vector3.ProjectOnPlane(Vector3.forward,normal);
                root.rotation=Quaternion.LookRotation(normal,up.normalized);
            }
            variation=hit?Mathf.Repeat(++serial*.618034f,1):.32f;
            anchor=new GameObject("Cast centre").transform;anchor.SetParent(root,false);
            root.localScale=Vector3.one*(hit?size:stage==SpellFlow.Stage.Flight?.24f:1.34f);
            cloud=Part("Air and suspended matter",Resources.GetBuiltinResource<Mesh>("Cube.fbx"),air);
            if(k==2 || k==6)cloud.gameObject.AddComponent<SpellRefractionView>();
            flecks=Part("Moving grains",gritMeshes[k],grit);
            int count=k==1?(hit?5:3):k==2?(hit?7:3):k==4?(hit?3:3):k==5?1:k==6?(hit?8:4):0;
            string model=k==2?"samara":k==4?"iron":k==5?"lotus":"shale";
            for(int i=0;i<count;i++)pieces.Add(Part(model,Model(model),solids));
            if(k==5)
            {
                if(!pod)pod=SeedPod();
                seedHead=Part("Seed head",pod,solids);
                seedHead.transform.SetParent(pieces[0].transform,false);
            }
            Sample(0,hit?1:0);
        }
        MeshRenderer Part(string name,Mesh mesh,Material material)
        {
            var o=new GameObject(name);o.transform.SetParent(anchor,false);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return r;
        }
        static float Ease(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
        static float Hash(int i,int salt)=>Mathf.Repeat(Mathf.Sin(i*53.71f+salt*11.13f)*6571.49f,1f);
        internal void Remove(){if(tidal!=null){tidal.Remove();return;}if(relic!=null){relic.Remove();return;}root.gameObject.SetActive(false);SpellForms.DestroyObject(root.gameObject);}
        internal void Sample(float t,float intensity)
        {
            if(tidal!=null){tidal.Sample(t,intensity);return;}
            if(relic!=null){relic.Sample(t,intensity);return;}
            bool hit=stage==SpellFlow.Stage.Impact,charge=stage==SpellFlow.Stage.Charge;
            float env=hit?(1-Ease(Duration*.70f,Duration,t)):Mathf.Clamp01(intensity);
            bool visible=env>.004f;
            if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
            if(!visible)return;
            anchor.localPosition=charge?new Vector3(0,.12f,1.18f):Vector3.zero;
            anchor.localScale=Vector3.one*(hit?1:Mathf.Lerp(.26f,1,env));
            var values=new Vector4(kind,(int)stage,t,env);
            properties.SetVector(state,values);properties.SetVector(part,new Vector4(0,variation,0,0));
            var vol=cloud.transform;
            if(hit)
            {
                float grow=Ease(0,kind==5?.65f:.26f,t);
                vol.localPosition=kind==4?new Vector3(.02f,.03f,.16f):kind==3?new Vector3(.09f,.06f,.14f):new Vector3(0,0,.12f);
                Vector3 dim=kind==1?new Vector3(1.30f,1.04f,.63f):kind==2?new Vector3(1.64f,.82f,.65f):
                            kind==3?new Vector3(1.13f,1.19f,.82f):kind==4?new Vector3(1.50f,1.38f,.87f):
                            kind==5?new Vector3(.74f,1.48f,.74f):Vector3.one*1.27f;
                vol.localScale=dim*Mathf.Lerp(.26f,1,grow)*(kind==6?Mathf.Lerp(.42f,1,env):1);
            }
            else
            {
                vol.localPosition=Vector3.zero;
                vol.localScale=kind==3?new Vector3(1.40f,1.82f,1.38f):kind==2?new Vector3(2.15f,1.17f,1.42f):Vector3.one*(kind==6?1.70f:1.85f);
            }
            cloud.SetPropertyBlock(properties);flecks.SetPropertyBlock(properties);
            for(int i=0;i<pieces.Count;i++)
            {
                var r=pieces[i];var tr=r.transform;float a=Hash(i,3)*6.283f;
                float clip=1,unfold=1,hot=0;
                if(hit)
                {
                    if(kind==1)
                    {
                        float x=(i-2.1f)*.105f,y=(i-2.3f)*.074f+.055f*Mathf.Sin(i*2.4f);
                        float emerge=Ease(i*.033f,.17f+i*.033f,t);float flake=.063f+.096f*Hash(i,4);
                        tr.localPosition=new Vector3(x,y,(emerge-.47f)*flake*.84f);
                        tr.localRotation=Quaternion.Euler(41+i*4,19+i*47,-38+i*10);
                        tr.localScale=new Vector3(.92f,1.25f,1.83f)*flake*emerge*(.23f+.77f*env);clip=emerge;
                    }
                    else if(kind==2)
                    {
                        float age=Mathf.Max(0,t-i*.018f),s=Hash(i,9);
                        tr.localPosition=new Vector3(-.15f+.26f*s+age*(.42f+.68f*s),.035f+Mathf.Sin(a+age*9)*age*.31f-.62f*age*age,.025f+.40f*Mathf.Sin(Mathf.Min(age*2.2f,2.7f))*(.3f+.7f*s));
                        tr.localRotation=Quaternion.Euler(a*34+age*290,i*37+age*(170+150*s),i*17+age*54);
                        tr.localScale=Vector3.one*(.031f+.026f*s)*env;
                    }
                    else if(kind==4)
                    {
                        float arrival=.15f+i*.19f,dt=t-arrival;float s=i==0?.12f:.071f;
                        Vector3 spot=new Vector3((i==0?0:i==1?-.19f:.20f),i==0?0:i==1?.15f:-.12f,.025f);
                        tr.localPosition=spot+new Vector3(-.64f,1.83f,.82f)*Mathf.Max(0,-dt)*2.2f;
                        float shrink=1-Ease(0,.17f,dt);clip=(t>i*.105f?1:0)*shrink;
                        tr.localScale=Vector3.one*s*clip;tr.localRotation=Quaternion.Euler(i*36+t*120,t*145,i*66);
                        hot=1-Ease(0,.20f,dt);
                    }
                    else if(kind==5)
                    {
                        unfold=Ease(0,.89f,t);tr.localPosition=new Vector3(0,0,.018f+.065f*unfold);
                        tr.localRotation=Quaternion.Euler(57,12,-13);
                        tr.localScale=Vector3.one*(.13f+.18f*unfold)*(.55f+.45f*env);clip=env;
                    }
                    else
                    {
                        float life=.57f+.07f*i,fall=1-Ease(.08f,life,t);
                        float rad=(.34f+.19f*Hash(i,2))*fall;
                        tr.localPosition=new Vector3(Mathf.Cos(a+t*(2.6f+i*.20f))*rad,Mathf.Sin(a+t*3.2f)*rad*.77f,.04f+.08f*fall);
                        tr.localRotation=Quaternion.Euler(i*38+t*180,i*61+t*135,37*i);
                        tr.localScale=Vector3.one*(.024f+.030f*Hash(i,8))*fall;clip=fall;
                    }
                }
                else
                {
                    float ph=a+t*(kind==2?2f:.85f);float s=1;
                    if(kind==1){s=i==0?.79f:.32f;tr.localPosition=new Vector3((i-1)*.28f,.035f*Mathf.Sin(ph*2),(i-1)*.10f);tr.localRotation=Quaternion.Euler(49+i*14,t*30+i*93,-24+i*17);}
                    if(kind==2){s=.40f+.15f*Hash(i,9);tr.localPosition=new Vector3(Mathf.Cos(ph)*.52f,Mathf.Sin(ph)*.20f,Mathf.Sin(ph)*.35f);tr.localRotation=Quaternion.Euler(23+58*Mathf.Sin(ph),t*115+i*72,55+i*47);}
                    if(kind==4){s=i==0?.57f:.19f;tr.localPosition=i==0?Vector3.zero:new Vector3(Mathf.Cos(ph)*.64f,Mathf.Sin(ph)*.36f,-.25f*i);tr.localRotation=Quaternion.Euler(i*45+t*21,t*58+i*60,13*i);hot=.77f;}
                    if(kind==5){s=.75f;unfold=.35f+.18f*Mathf.Sin(t*1.35f);tr.localPosition=Vector3.zero;tr.localRotation=Quaternion.Euler(10,t*22,5);}
                    if(kind==6){s=.076f+.05f*Hash(i,3);tr.localPosition=new Vector3(Mathf.Cos(ph)*.76f,Mathf.Sin(ph)*.26f,Mathf.Sin(ph)*.52f);tr.localRotation=Quaternion.Euler(t*80,i*59+t*42,18*i);}
                    tr.localScale=(kind==1?new Vector3(.91f,.89f,1.95f):Vector3.one)*s;
                }
                r.enabled=clip>.005f;
                if(r.enabled){properties.SetVector(part,new Vector4(i,variation,unfold,hot));r.SetPropertyBlock(properties);}
            }
            if(seedHead)
            {
                float opened=hit?Ease(0,.89f,t):.45f;
                seedHead.transform.localPosition=new Vector3(0,.06f+opened*.10f,0);
                seedHead.transform.localScale=Vector3.one*(.19f+.060f*opened);
                properties.SetVector(part,new Vector4(10,variation,opened,0));seedHead.SetPropertyBlock(properties);
            }
        }
        static Mesh SeedPod()
        {
            const int rings=18,sides=42;
            var vertices=new List<Vector3>();var indices=new List<int>();
            for(int j=0;j<=rings;j++)
            {
                float t=Mathf.PI*j/rings;float y=Mathf.Cos(t);
                float radius=Mathf.Sin(t)*(.89f+.17f*y);
                for(int i=0;i<=sides;i++)
                {
                    float a=2*Mathf.PI*i/sides;var p=new Vector3(radius*Mathf.Cos(a),.62f*y,radius*Mathf.Sin(a));
                    if(y>0)for(int k=0;k<8;k++)
                    {
                        float ph=2.39996f*k,r=.72f*Mathf.Sqrt(k/8f),dx=p.x-r*Mathf.Cos(ph),dz=p.z-r*Mathf.Sin(ph);
                        p.y-=.17f*Mathf.Exp(-(dx*dx+dz*dz)*40);
                    }
                    vertices.Add(p);if(j==0 || i==0)continue;
                    int n=j*(sides+1)+i;
                    indices.AddRange(new[]{n-sides-2,n-1,n,n-sides-2,n,n-sides-1});
                }
            }
            var m=new Mesh{name="Lotus seed vessel",hideFlags=HideFlags.DontSave};m.SetVertices(vertices);m.SetTriangles(indices,0);
            m.RecalculateNormals();m.RecalculateBounds();m.UploadMeshData(true);return m;
        }
        static Mesh GritMesh(int kind)
        {
            int count=kind==3?580:kind==2?157:kind==5?105:kind==6?214:185;
            var points=new List<Vector3>();var norms=new List<Vector3>();var attributes=new List<Vector4>();var triangles=new List<int>();
            Vector3[] baseV={Vector3.up,Vector3.right,Vector3.forward,Vector3.left,Vector3.back,Vector3.down};
            int[] indices={0,2,1,0,3,2,0,4,3,0,1,4,5,1,2,5,2,3,5,3,4,5,4,1};
            for(int i=0;i<count;i++)
            {
                var attr=new Vector4(Hash(i,1),Hash(i,2),Hash(i,3),Hash(i,4));
                var rot=Quaternion.Euler(attr.x*360,attr.y*360,attr.z*360);
                for(int j=0;j<6;j++){points.Add(rot*Vector3.Scale(baseV[j],new Vector3(1,.47f,.76f)));norms.Add(rot*baseV[j]);attributes.Add(attr);}
                foreach(int index in indices)triangles.Add(i*6+index);
            }
            var mesh=new Mesh{name="Field grains "+kind,hideFlags=HideFlags.DontSave};mesh.SetVertices(points);
            mesh.SetNormals(norms);mesh.SetUVs(0,attributes);mesh.SetTriangles(triangles,0);mesh.bounds=new Bounds(Vector3.zero,Vector3.one*9);mesh.UploadMeshData(true);return mesh;
        }
    }
}

