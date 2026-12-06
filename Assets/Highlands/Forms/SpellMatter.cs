using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    // Real shapes and a cached 3D combustion field shared by the wand, projectile and contact burst.
    internal sealed class SpellMatter
    {
        const string Path = "SpellMatter/";
        const int FieldSize = 64;
        static readonly int Phase = Shader.PropertyToID("_Phase");
        static Material rock, combustion, iceAndWater, lightning, debris, dust, imprint;
        static Mesh basalt, rime, cube, fragments, quads;
        static Texture3D field;
        readonly int element;
        readonly SpellFlow.Stage stage;
        readonly Transform root;
        readonly MeshRenderer body, plume, spray, motes, ripple;
        readonly MeshFilter waterFilter;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Vector3 surfaceNormal;
        readonly float geometryScale;

        public static bool Supports(int element) => element == 4 || element == 10 || element == 12 || element == 2;
        public static Color LightColor(int element)
        {
            switch(element)
            {
                case 2: return new Color(.18f,.73f,.77f);
                case 10: return new Color(.40f,.74f,1f);
                case 12: return new Color(.57f,.51f,1f);
                default: return new Color(1f,.42f,.095f);
            }
        }
        public SpellMatter(Transform parent, int element, SpellFlow.Stage stage, Vector3 normal = default, BoxCollider struckBox = null, Vector3 contactOffset = default)
        {
            this.element = element;
            this.stage = stage;
            surfaceNormal = normal;
            root = new GameObject("Elemental matter " + element).transform;
            root.SetParent(parent, false);
            root.position+=contactOffset;
            if(struckBox)
            {
                var boxToWorld=struckBox.transform.localToWorldMatrix*Matrix4x4.Translate(struckBox.center);
                block.SetMatrix("_WorldToHitBox",boxToWorld.inverse);
                var half=struckBox.size*.5f;block.SetVector("_HitExtent",new Vector4(half.x,half.y,half.z,1));
            }
            bool impact = stage == SpellFlow.Stage.Impact;
            if(element == 4)
            {
                if(!basalt) basalt = LoadMesh("Firelight/MoltenFireballCore");
                if(!rock)
                {
                    rock = MaterialFor("Rock");
                    rock.SetTexture("_Radiance",Resources.Load<Texture2D>(Path+"CourtyardRadiance"));
                    rock.mainTexture = Resources.Load<Texture2D>("Firelight/MoltenFireball_Albedo");
                    rock.SetTexture("_Detail", Resources.Load<Texture2D>("Firelight/MoltenFireball_Normal"));
                    rock.SetTexture("_Mask", Resources.Load<Texture2D>("Firelight/MoltenFireball_MaskMap"));
                    rock.SetTexture("_Heat", Resources.Load<Texture2D>("Firelight/MoltenFireball_EmissionColor"));
                }
                if(!impact) body = Part("Basalt and molten seams",basalt,rock);
                if(!combustion)
                {
                    field = new Texture3D(FieldSize,FieldSize,FieldSize*16,TextureFormat.RG16,false);
                    field.name = "Baked flame and soot, 16 volumes";
                    field.wrapMode = TextureWrapMode.Clamp;
                    field.filterMode = FilterMode.Bilinear;
                    var data=Resources.Load<TextAsset>(Path+"PyroFields");
                    field.SetPixelData(data.bytes,0);
                    field.Apply(false,true);
                    Resources.UnloadAsset(data);
                    combustion = MaterialFor("Combustion");
                    combustion.SetTexture("_Field",field);
                    combustion.SetTexture("_Curl",Resources.Load<Texture2D>("Firelight/FlameNoise"));
                }
                if(!cube) cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                plume=Part("Hot gas volume",cube,combustion);
            }
            else if(element==12)
            {
                var channel=ChannelMesh.Get(impact);
                if(!lightning) lightning=MaterialFor("Discharge");
                body=Part("Branching streamer channels",channel,lightning);
            }
            else
            {
                if(!iceAndWater)
                {
                    iceAndWater=MaterialFor("Glass");
                    iceAndWater.SetTexture("_Radiance",Resources.Load<Texture2D>(Path+"CourtyardRadiance"));
                    iceAndWater.SetTexture("_Frost",Resources.Load<Texture2D>("ElementalVfx/LakeIceMicro"));
                }
                if(element==10 && !rime) rime=LoadMesh(Path+"RimeLance");
                {
                    body=Part(element==10?"Intergrown ice prisms":"Pinching water sheet", element==10?rime:impact?LiquidPlayback.Impact(0):LiquidPlayback.Frame(0), iceAndWater);
                    body.gameObject.AddComponent<SpellRefractionView>();
                    if(element==2)
                    {
                        waterFilter=body.GetComponent<MeshFilter>();
                        if(impact && surfaceNormal.sqrMagnitude>.5f)
                        {
                            if(!imprint)imprint=MaterialFor("Imprint");
                            ripple=Part("Traveling surface waves",Resources.GetBuiltinResource<Mesh>("Quad.fbx"),imprint);
                            ripple.transform.localRotation=Quaternion.Euler(90,0,0);
                        }
                    }
                }
            }
            if(body)
            {
                var bounds=body.GetComponent<MeshFilter>().sharedMesh.bounds;
                geometryScale=1f/Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z));
                body.transform.localScale=Vector3.one*geometryScale;
                body.transform.localPosition=-bounds.center*geometryScale;
            }
            if(!impact && (element==4 || element==10))
            {
                if(!dust)dust=MaterialFor("Motes");
                if(!quads)quads=BuildQuads();
                motes=Part("Embers and drifting ice dust",quads,dust);
            }
            if(impact && element!=12)
            {
                if(!debris)debris=MaterialFor("Ejecta");
                if(!fragments)fragments=BuildFragments();
                spray=Part("Secondary ejecta",fragments,debris);
            }
        }
        static Material MaterialFor(string name) => new Material(Resources.Load<Shader>(Path+name)){hideFlags=HideFlags.DontSave};
        static Mesh LoadMesh(string name) => Resources.Load<GameObject>(name).GetComponentInChildren<MeshFilter>().sharedMesh;
        MeshRenderer Part(string name,Mesh mesh,Material mat)
        {
            var go=new GameObject(name);
            go.transform.SetParent(root,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return r;
        }
        public void Remove()
        {
            root.gameObject.SetActive(false);
            SpellForms.DestroyObject(root.gameObject);
        }
        public void Sample(float t,float amount)
        {
            bool visible=amount>.008f;
            if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
            if(!visible)return;
            bool charge=stage==SpellFlow.Stage.Charge;
            bool impact=stage==SpellFlow.Stage.Impact;
            if(impact)
            {
                float growth=1-Mathf.Exp(-8*t);
                float decay=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.64f,1,t));
                float size=element==4?1.20f:element==12?2.30f:1.03f;
                root.localScale=Vector3.one*size*(.20f+.80f*growth);
                root.rotation=Quaternion.FromToRotation(Vector3.up,surfaceNormal.sqrMagnitude>.5f?surfaceNormal:Vector3.up);
                if(body)
                {
                    float shrink=element==10?Mathf.Max(.01f,decay):1;
                    body.transform.localScale=Vector3.one*geometryScale*shrink;
                    body.transform.localPosition=Vector3.up*(element==10?.19f*shrink:.04f);
                    if(element==12){body.transform.localScale=Vector3.one*1.06f;body.transform.localPosition=Vector3.up*.023f;}
                    if(waterFilter)
                    {
                        waterFilter.sharedMesh=LiquidPlayback.Impact(t*1.6f);
                        float spread=.24f+.94f*growth;
                        body.transform.localScale=new Vector3(spread,.44f*decay,spread);
                        body.transform.localPosition=Vector3.up*(.16f*decay);
                    }
                    if(ripple){ripple.transform.localPosition=Vector3.up*.012f;ripple.transform.localScale=Vector3.one*(1.1f+.97f*t);}
                }
                if(plume)
                {
                    plume.transform.localPosition=Vector3.up*(.16f+.26f*t)+root.InverseTransformDirection(Vector3.up)*(.26f*t);
                    plume.transform.localScale=Vector3.one*(1.53f+.67f*t);
                }
                block.SetVector(Phase,new Vector4(element==4?t*2.9f:t,amount*decay,element==4||element==10?1:0,0));
                if(spray)
                {
                    var props=new Vector4(t,amount,element,0);
                    block.SetVector(Phase,props);spray.SetPropertyBlock(block);
                    block.SetVector(Phase,new Vector4(element==4?t*2.9f:t,amount*decay,element==4||element==10?1:0,0));
                }
            }
            else
            {
                float size=charge?(element==12?3.6f:element==2?2.42f:2.25f):(element==12?.51f:element==2?.39f:.31f);
                root.localScale=Vector3.one*size*Mathf.Lerp(.40f,1,Mathf.SmoothStep(0,1,amount));
                if(charge)
                {
                    root.position=root.parent.position+(root.parent.forward*1.22f+Vector3.up*(.54f+.08f*Mathf.Sin(t*2)))*root.parent.lossyScale.x;
                    root.rotation=Quaternion.AngleAxis(13f*Mathf.Sin(t),Vector3.forward)*Quaternion.Euler(0,element==12?0:t*(element==4?14:24),element==10?-23:-11);
                }
                else root.localRotation=Quaternion.Euler(64,t*19,15);
                if(element==12 && charge)
                {
                    var direction=Vector3.Slerp(root.parent.forward,Vector3.up,.27f);
                    root.SetPositionAndRotation(root.parent.position+root.parent.forward*.002f,Quaternion.FromToRotation(Vector3.up,direction));
                    body.transform.localPosition=Vector3.zero;
                }
                if(waterFilter)
                {
                    waterFilter.sharedMesh=LiquidPlayback.Frame(t);
                    body.transform.localScale=Vector3.one;
                    body.transform.localPosition=Vector3.zero;
                }
                if(motes)
                {
                    block.SetVector(Phase,new Vector4(t,amount,element,charge?0:1));
                    motes.SetPropertyBlock(block);
                }
                if(body && element==4)body.transform.localRotation=Quaternion.Euler(t*6,24+t*20,t*7);
                if(plume){plume.transform.localScale=new Vector3(2.35f,2.69f,2.38f);plume.transform.localPosition=Vector3.up*.052f;}
                block.SetVector(Phase,new Vector4(t,amount,element==10?1:0,0));
            }
            if(ripple)ripple.SetPropertyBlock(block);
            if(body)body.SetPropertyBlock(block);
            if(plume)plume.SetPropertyBlock(block);
        }
        static Mesh BuildQuads()
        {
            const int count=57;
            var v=new Vector3[count*4];var uv=new Vector2[v.Length];var tris=new int[count*6];
            for(int i=0;i<count;i++)
            {
                int j=i*4, k=i*6;
                v[j]=new Vector3(-1,-1);v[j+1]=new Vector3(1,-1);v[j+2]=new Vector3(1,1);v[j+3]=new Vector3(-1,1);
                for(int n=0;n<4;n++)uv[j+n]=new Vector2((i+.5f)/65,Mathf.Repeat(i*.618034f+.13f,1));
                tris[k]=j;tris[k+1]=j+1;tris[k+2]=j+2;tris[k+3]=j;tris[k+4]=j+2;tris[k+5]=j+3;
            }
            var m=new Mesh{name="Suspended particulates",hideFlags=HideFlags.DontSave};
            m.vertices=v;m.uv=uv;m.triangles=tris;m.bounds=new Bounds(Vector3.zero,Vector3.one*4);
            m.UploadMeshData(true);return m;
        }
        static Mesh BuildFragments()
        {
            const int count=65;
            Vector3[] unit={Vector3.up,Vector3.right,Vector3.forward,Vector3.left,Vector3.back,Vector3.down};
            int[] faces={0,2,1,0,3,2,0,4,3,0,1,4,5,1,2,5,2,3,5,3,4,5,4,1};
            var v=new Vector3[count*6];var uv=new Vector2[v.Length];var tris=new int[count*faces.Length];
            for(int i=0;i<count;i++)
            {
                for(int j=0;j<6;j++){v[i*6+j]=unit[j];uv[i*6+j]=new Vector2((i+.5f)/count,Mathf.Repeat(i*.618034f+.13f,1));}
                for(int j=0;j<faces.Length;j++)tris[i*faces.Length+j]=i*6+faces[j];
            }
            var m=new Mesh{name="Ballistic contact fragments",hideFlags=HideFlags.DontSave};
            m.vertices=v;m.uv=uv;m.triangles=tris;m.bounds=new Bounds(Vector3.up*.4f,Vector3.one*5);m.UploadMeshData(true);return m;
        }
    }
}

