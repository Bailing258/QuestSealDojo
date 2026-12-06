using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    internal sealed class RelicCast
    {
        const string Folder="RelicMagic/";
        static readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();
        static Material metal,glass,veil,streaks,sand;
        static Mesh ribbons;
        static int serial;
        readonly Transform root,rig;
        readonly List<MeshRenderer> pieces=new List<MeshRenderer>();
        readonly MeshRenderer wave,particles;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        readonly int kind;
        readonly SpellFlow.Stage stage;
        readonly float seed;
        static readonly int clock=Shader.PropertyToID("_Cast"),detail=Shader.PropertyToID("_Piece");
        internal float Duration=>kind==7?1.98f:kind==8?1.54f:kind==9?2.12f:kind==10?1.86f:kind==11?2.16f:1.44f;
        internal static Color LightColor(int k)
        {
            switch(k){case 7:return new Color(.50f,.55f,.39f);case 8:return new Color(1,.43f,.15f);case 9:return new Color(.79f,.64f,.40f);
                case 10:return new Color(.52f,.65f,.83f);case 11:return new Color(.78f,.59f,.37f);default:return new Color(.56f,.77f,.87f);}
        }
        static Material Surface(string key)=>new Material(Resources.Load<Shader>(Folder+key)){hideFlags=HideFlags.DontSave};
        static void Prepare()
        {
            if(metal)return;
            metal=Surface("Alloy");glass=Surface("Bottle");veil=Surface("Wavefront");streaks=Surface("Traces");
            var relief=Resources.Load<Texture2D>("FieldMagic/MineralDetail");var sky=Resources.Load<Texture2D>("SpellMatter/CourtyardRadiance");
            metal.SetTexture("_Tooling",relief);metal.SetTexture("_Sky",sky);glass.SetTexture("_Sky",sky);
            var flow=Resources.Load<TextAsset>("FieldMagic/Eddies");
            var eddies=new Texture3D(64,64,64,TextureFormat.RG16,false){wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            eddies.SetPixelData(flow.bytes,0);eddies.Apply(false,true);Resources.UnloadAsset(flow);veil.SetTexture("_Flow",eddies);
            sand=Surface("Sand");sand.SetTexture("_Tooling",relief);
            ribbons=SharedRibbons();
        }
        internal static Mesh SharedRibbons()=>ribbons?ribbons:(ribbons=BuildRibbons());
        internal static Mesh MeshFor(string key,string folder=Folder)
        {
            string path=folder+key;
            if(meshes.TryGetValue(path,out var mesh) && mesh)return mesh;
            var asset=Resources.Load<TextAsset>(path);
            using(var r=new BinaryReader(new MemoryStream(asset.bytes,false)))
            {
                int nv=r.ReadInt32(),ni=r.ReadInt32();float scale=r.ReadSingle();
                var v=new Vector3[nv];var normals=new Vector3[nv];var data=new List<Vector2>(nv);var indices=new int[ni];
                for(int i=0;i<nv;i++)v[i]=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())*scale;
                for(int i=0;i<nv;i++)normals[i]=new Vector3(r.ReadSByte(),r.ReadSByte(),r.ReadSByte())/127f;
                for(int i=0;i<nv;i++)data.Add(new Vector2(r.ReadByte(),0));
                for(int i=0;i<ni;i++)indices[i]=r.ReadUInt16();
                mesh=new Mesh{name=key,hideFlags=HideFlags.DontSave};mesh.vertices=v;mesh.normals=normals;mesh.SetUVs(0,data);mesh.triangles=indices;
                mesh.RecalculateBounds();if(key=="Chain")mesh.bounds=new Bounds(Vector3.zero,Vector3.one*4);
                mesh.UploadMeshData(true);
            }
            Resources.UnloadAsset(asset);return meshes[path]=mesh;
        }
        internal RelicCast(Transform host,int k,SpellFlow.Stage step,Vector3 normal,float size)
        {
            Prepare();kind=k;stage=step;seed=Mathf.Repeat(++serial*.381966f,1);
            root=new GameObject("Relic "+k).transform;root.SetParent(host,false);
            bool hit=step==SpellFlow.Stage.Impact;
            if(hit){var up=Vector3.ProjectOnPlane(Vector3.up,normal);if(up.sqrMagnitude<.02f)up=Vector3.ProjectOnPlane(Vector3.forward,normal);root.rotation=Quaternion.LookRotation(normal,up.normalized);}
            root.localScale=Vector3.one*(hit?size*(k==8?.53f:k==10?.56f:.60f):step==SpellFlow.Stage.Flight?.23f:1.64f);
            rig=new GameObject("Articulation").transform;rig.SetParent(root,false);
            switch(k)
            {
                case 7: for(int i=0;i<(hit?4:3);i++)Add("Chain");Add("MarshSeal");for(int i=0;i<(hit?4:3);i++)Add("Clasp");break;
                case 8:Add("Firebird");Add("PinionL");Add("PinionR");Add("Train");break;
                case 9:Add("ClockFrame");Add("ClockGlass",true);pieces.Add(Part("Settling sand",Resources.GetBuiltinResource<Mesh>("Cube.fbx"),sand,rig));break;
                case 10:Add("Meridian");Add("Ecliptic");Add("Equator");Add("Helios");for(int i=0;i<3;i++)Add("Planet");break;
                case 11:Add("Bell");Add("Clapper");if(hit)Add("BellMeteor");break;
                case 12:Add("CrescentA");Add("CrescentB");break;
            }
            wave=Part("Pressure and optical field",Resources.GetBuiltinResource<Mesh>("Cube.fbx"),veil,root);
            particles=Part("Secondary motion",ribbons,streaks,root);
            if(k==9||k==10||k==11||k==12)wave.gameObject.AddComponent<SpellRefractionView>();
            Sample(0,hit?1:0);
        }
        void Add(string name,bool optical=false){pieces.Add(Part(name,MeshFor(name),optical?glass:metal,rig));}
        static MeshRenderer Part(string name,Mesh mesh,Material material,Transform parent)
        {
            var o=new GameObject(name);o.transform.SetParent(parent,false);o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return r;
        }
        internal void Remove(){root.gameObject.SetActive(false);SpellForms.DestroyObject(root.gameObject);}
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Pose(int i,Vector3 pos,Vector3 rot,Vector3 scale,float anim=0,float visibility=1)
        {
            var r=pieces[i];r.enabled=visibility>.005f;if(!r.enabled)return;
            var tr=r.transform;tr.localPosition=pos;tr.localRotation=Quaternion.Euler(rot);tr.localScale=scale;
            block.SetVector(detail,new Vector4(i,seed,anim,visibility));r.SetPropertyBlock(block);
        }
        internal void Sample(float t,float strength)
        {
            bool hit=stage==SpellFlow.Stage.Impact,charge=stage==SpellFlow.Stage.Charge;
            float env=hit?1-Ease(Duration*.74f,Duration,t):Mathf.Clamp01(strength);
            if(root.gameObject.activeSelf!=(env>.002f))root.gameObject.SetActive(env>.002f);
            if(env<=.002f)return;
            Vector3 centre=charge?new Vector3(0,.12f,1.00f):hit?new Vector3(0,0,.09f):Vector3.zero;
            float expand=hit?Mathf.Lerp(.24f,1,Ease(0,.24f,t)):Mathf.Lerp(.24f,1,env);
            rig.localPosition=centre;rig.localRotation=Quaternion.identity;rig.localScale=Vector3.one*expand*(hit?Mathf.Lerp(.63f,1,env):1);
            block.SetVector(clock,new Vector4(kind,(int)stage,t,env));
            if(kind==7)
            {
                int links=(pieces.Count-1)/2;
                for(int i=0;i<links;i++)Pose(i,Vector3.zero,Vector3.zero,Vector3.one,1);
                for(int i=0;i<links;i++){
                    float a=hit?i*Mathf.PI*.5f+.35f+.19f*Mathf.Sin(6*t+i)*Mathf.Exp(-3*t):i*2.094f+t*(charge?.82f:4);
                    var pin=hit?new Vector3(Mathf.Cos(a)*.86f,Mathf.Sin(a)*.688f,.07f):charge?new Vector3(.36f*Mathf.Cos(a),-.42f+.12f*Mathf.Sin(a),.36f*Mathf.Sin(a)):new Vector3(.12f*Mathf.Cos(a),.12f*Mathf.Sin(a),.17f);
                    Pose(links+i+1,pin,new Vector3(65,0,a*Mathf.Rad2Deg),Vector3.one*(hit?.82f:.65f));
                }
                Pose(links,new Vector3(0,0,.10f),new Vector3(18,hit?-12:20*Mathf.Sin(t),0),Vector3.one*(hit?.23f:.37f)*(hit?Ease(.06f,.40f,t):1));
            }
            else if(kind==8)
            {
                float lift=hit?Ease(.14f,1.19f,t):0;
                rig.localPosition=centre+(hit?new Vector3(.24f*lift,.39f*lift,.25f*lift):Vector3.zero);
                rig.localRotation=Quaternion.Euler(hit?-20-38*lift:charge?-8:-13,hit?-52+33*lift:charge?22+13*Mathf.Sin(t):0,hit?17-44*lift:8*Mathf.Sin(t*2));
                float beat=hit?Mathf.Sin(7.9f*t-.47f)*Mathf.Exp(-t*.72f):Mathf.Sin(t*(charge?4.3f:8.4f));
                float flap=hit?18+beat*48:4+beat*(charge?29:44);
                Pose(0,Vector3.zero,Vector3.zero,Vector3.one);
                Pose(1,new Vector3(-.012f,0,0),new Vector3(0,-6,-flap),Vector3.one);
                Pose(2,new Vector3(.012f,0,0),new Vector3(0,6,flap),Vector3.one);
                Pose(3,new Vector3(0,-.023f,0),new Vector3(7+beat*13,4*Mathf.Sin(t*4),0),Vector3.one);
            }
            else if(kind==9)
            {
                float flip=hit?Ease(.34f,.97f,t):.10f*Mathf.Sin(t*.80f);
                rig.localRotation=Quaternion.Euler(8,hit?11:18*Mathf.Sin(t*.72f),hit?12+180*flip:10+18*flip);
                float fill=hit?.59f-.20f*Ease(0,.34f,t)+.32f*Ease(.99f,1.70f,t):.54f+.09f*Mathf.Sin(t*.65f);
                Pose(0,Vector3.zero,Vector3.zero,Vector3.one);Pose(1,Vector3.zero,Vector3.zero,Vector3.one);
                Pose(2,Vector3.zero,Vector3.zero,new Vector3(.47f,1.06f,.47f));
                Vector3 up=rig.InverseTransformDirection(Vector3.up).normalized;
                block.SetVector("_GravityFill",new Vector4(up.x,up.y,up.z,fill));pieces[2].SetPropertyBlock(block);
            }
            else if(kind==10)
            {
                float lockIn=hit?Ease(.40f,1.12f,t):0;float spin=t*(hit?125:66);
                Pose(0,Vector3.zero,new Vector3(55,28+spin,12),Vector3.one);
                Pose(1,Vector3.zero,new Vector3(12+56*Mathf.Sin(t*1.3f),-spin*1.4f,47-29*lockIn),Vector3.one);
                Pose(2,Vector3.zero,new Vector3(53-spin,spin*.65f,14),Vector3.one);
                Pose(3,Vector3.zero,new Vector3(0,spin,14),Vector3.one*(1+.25f*lockIn));
                for(int i=0;i<3;i++){float a=t*(1.4f+.61f*i)+i*2.31f;float r=.42f+.136f*i;
                    var pos=new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r*(.26f+.20f*i),Mathf.Sin(a+.3f)*r*.60f);
                    Pose(4+i,pos,new Vector3(0,spin+i*45,26+i*18),Vector3.one*(.63f+.17f*i));}
            }
            else if(kind==11)
            {
                float swing=hit?31*Mathf.Sin(8.6f*t)*Mathf.Exp(-1.85f*t):6*Mathf.Sin(t*2.1f);
                Pose(0,new Vector3(0,.044f,0),new Vector3(9,22,swing),Vector3.one);
                Pose(1,new Vector3(0,.044f,0),new Vector3(9,22,hit?-40*Mathf.Sin(8.6f*t-.45f)*Mathf.Exp(-1.9f*t):-swing*1.3f),Vector3.one);
                if(hit){
                    float descend=Ease(.56f,.94f,t);
                    var incoming=Vector3.Lerp(new Vector3(-.74f,1.24f,.32f),new Vector3(.24f,-.28f,.07f),descend);
                    float glow=Ease(.54f,.63f,t)*(1-Ease(.97f,1.28f,t));
                    Pose(2,incoming,new Vector3(31+210*descend,52+88*descend,2),new Vector3(.16f,.21f,.15f)*(.52f+.48f*glow),0,glow);
                }
            }
            else
            {
                for(int i=0;i<2;i++){float sign=i==0?1:-1;
                    float cut=hit?Ease(.035f+.155f*i,.24f+.155f*i,t):.5f+.5f*Mathf.Sin(t*2.3f+1.3f*i);
                    Vector3 pos=hit?new Vector3(sign*Mathf.Lerp(-.59f,.53f,cut),Mathf.Lerp(.41f,-.30f,cut),.07f+.16f*Mathf.Sin(cut*Mathf.PI)):
                        new Vector3(sign*.20f,.084f*Mathf.Sin(t*2+i),i*-.10f);
                    float gone=hit?1-Ease(.30f+i*.15f,.63f+i*.15f,t):1;
                    Pose(i,pos,new Vector3(10+19*Mathf.Sin(t*2+i),sign*(24-18*cut),sign*(hit?-48-36*cut:32+22*cut)),Vector3.one*(hit?.73f*Mathf.Lerp(.08f,1,gone):.86f),cut,hit?(gone>.02f?1:0):1);}
            }
            particles.transform.localPosition=centre;particles.transform.localScale=Vector3.one*expand;
            block.SetVector(detail,new Vector4(0,seed,0,1));particles.SetPropertyBlock(block);
            wave.transform.localPosition=centre+new Vector3(0,kind==8 && hit?.32f:0,0);
            wave.transform.localScale=Vector3.one*(hit?2.54f:1.90f)*expand;
            if(kind==8){wave.transform.localPosition=rig.localPosition;wave.transform.localRotation=rig.localRotation;wave.transform.localScale=rig.localScale*2.15f;}
            wave.SetPropertyBlock(block);
        }
        static Mesh BuildRibbons()
        {
            const int count=144,steps=9;var v=new List<Vector3>();var uv=new List<Vector4>();var tris=new List<int>();
            var rnd=new System.Random(89233);
            for(int i=0;i<count;i++){
                var s=new Vector4((float)rnd.NextDouble(),(float)rnd.NextDouble(),(float)rnd.NextDouble(),(float)rnd.NextDouble());
                int start=v.Count;
                for(int j=0;j<=steps;j++)for(int k=0;k<2;k++){
                    v.Add(new Vector3((float)j/steps,2*k-1,0));uv.Add(s);
                    if(j>0 && k==1){int n=start+j*2+k;tris.AddRange(new[]{n-3,n-1,n,n-3,n,n-2});}
                }
            }
            var m=new Mesh{name="Relic trails",hideFlags=HideFlags.DontSave};m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(tris,0);m.bounds=new Bounds(Vector3.zero,Vector3.one*8);m.UploadMeshData(true);return m;
        }
    }
}

