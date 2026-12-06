using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    internal sealed class TidalSpell
    {
        const string Folder="TidalMagic/";
        static Material stone, optics, wake;
        static Mesh plumes;
        static readonly int Event=Shader.PropertyToID("_Event"),Part=Shader.PropertyToID("_Piece");
        readonly Transform root, pivot;
        readonly List<MeshRenderer> solids=new List<MeshRenderer>();
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        readonly MeshRenderer secondary;
        readonly FireDragon dragon;
        readonly int kind;
        readonly SpellFlow.Stage stage;
        readonly float variation;
        static int serial;

        internal float Duration=>kind==13?1.69f:kind==14?1.81f:kind==15?1.67f:kind==16?2.05f:kind==17?1.52f:2.22f;
        internal static Color LightColor(int k)
        {
            switch(k){case 13:return new Color(.68f,.67f,.88f);case 14:return new Color(.48f,.72f,.76f);
                case 15:return new Color(1,.44f,.20f);case 16:return new Color(.42f,.75f,.74f);
                case 17:return new Color(.97f,.55f,.29f);default:return new Color(.62f,.83f,.90f);}
        }
        static void Prepare()
        {
            if(stone)return;
            stone=Surface("Matter");optics=Surface("Optics");wake=Surface("Wake");
            var detail=Resources.Load<Texture2D>("FieldMagic/MineralDetail");var sky=Resources.Load<Texture2D>("SpellMatter/CourtyardRadiance");
            foreach(var m in new[]{stone,optics}){m.SetTexture("_Grain",detail);m.SetTexture("_Sky",sky);}
            wake.SetTexture("_Vapor",Resources.Load<Texture2D>(Folder+"Aerosol"));
            plumes=RelicCast.SharedRibbons();
        }
        static Material Surface(string name)=>new Material(Resources.Load<Shader>(Folder+name)){hideFlags=HideFlags.DontSave};
        internal TidalSpell(Transform host,int k,SpellFlow.Stage step,Vector3 normal,float size)
        {
            kind=k;stage=step;Prepare();variation=Mathf.Repeat(++serial*.618034f,1);
            root=new GameObject("Natural spell "+k).transform;root.SetParent(host,false);
            bool hit=step==SpellFlow.Stage.Impact;
            if(hit){
                Vector3 up=Vector3.ProjectOnPlane(Vector3.up,normal);
                if(up.sqrMagnitude<.02f)up=Vector3.ProjectOnPlane(Vector3.forward,normal);
                root.rotation=Quaternion.LookRotation(normal,up.normalized);
            }
            root.localScale=Vector3.one*(hit?size*.64f:step==SpellFlow.Stage.Flight?.235f:1.63f);
            pivot=new GameObject("Spell articulation").transform;pivot.SetParent(root,false);
            switch(kind){
                case 13:if(hit){Model("Druse0");Model("Druse1");}else Model("Druse");break;
                case 14:Form("Shield lenses",TidalGeometry.Dome,optics);break;
                case 15:if(hit){for(int i=0;i<5;i++)Model("Cinder"+i);}else Model("CometStone");break;
                case 16:Model("Nautilus");Form("Folded water",TidalGeometry.Water,optics);break;
                case 17:
                    dragon=new FireDragon(pivot,hit);
                    break;
                case 18:for(int i=0;i<(hit?11:5);i++)Form("Ice crystal",TidalGeometry.Ice,optics);if(hit)Form("Rime bed",TidalGeometry.RimeBed,stone);break;
            }
            if(kind!=17)secondary=Renderer("Suspended material",plumes,wake);
            Sample(0,hit?1:0);
        }
        void Model(string name)=>Form(name,RelicCast.MeshFor(name,Folder),stone);
        void Form(string name,Mesh mesh,Material mat)=>solids.Add(Renderer(name,mesh,mat));
        MeshRenderer Renderer(string name,Mesh mesh,Material mat)
        {
            var go=new GameObject(name);go.transform.SetParent(pivot,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            if(mat==optics && (kind!=18 || solids.Count==0))go.AddComponent<SpellRefractionView>();
            return r;
        }
        void Pose(int i,Vector3 pos,Quaternion rotation,Vector3 scale,float phase=0)
        {
            var r=solids[i];r.enabled=scale.sqrMagnitude>.00004f;if(!r.enabled)return;
            r.transform.SetLocalPositionAndRotation(pos,rotation);r.transform.localScale=scale;
            props.SetVector(Part,new Vector4(i,variation,phase,0));r.SetPropertyBlock(props);
        }
        static float Ease(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        static Vector3 Unit(float v)=>Vector3.one*v;
        static float Hash(int i)=>Mathf.Repeat(Mathf.Sin(1.4f+i*41.73f)*5861.38f,1);
        internal void Sample(float t,float strength)
        {
            bool hit=stage==SpellFlow.Stage.Impact,charge=stage==SpellFlow.Stage.Charge;
            float fade=hit?1-Ease(Duration*.76f,Duration,t):Mathf.Clamp01(strength);
            if(root.gameObject.activeSelf!=(fade>.003f))root.gameObject.SetActive(fade>.003f);
            if(fade<=.003f)return;
            if(dragon!=null){
                if(hit)dragon.Impact(t,fade);
                else dragon.Held(t,fade);
                return;
            }
            float enter=hit?Ease(-.055f,kind==15?.13f:.23f,t):fade;
            pivot.localPosition=charge?new Vector3(0,.11f,1.10f):hit?new Vector3(0,0,.10f):Vector3.zero;
            pivot.localScale=Unit(Mathf.Lerp(.28f,1,enter));
            props.SetVector(Event,new Vector4(kind,(int)stage,t,fade));
            switch(kind){
            case 13:
                for(int i=0;i<solids.Count;i++){
                    float side=i==0?1:-1;float open=hit?Ease(.055f,.46f,t):0;
                    var offset=hit?new Vector3(-side*open*.33f,open*(i==0?.12f:-.15f)-.12f*t*t,.09f*open):Vector3.zero;
                    Pose(i,offset,Quaternion.Euler(12+(hit?side*open*21:0),hit?168+side*open*38:165+22*Mathf.Sin(t*.85f),hit?side*12*open:12),Unit((hit?.42f:.54f)*Mathf.Lerp(.35f,1,fade)),open);
                }break;
            case 14:
                Pose(0,Vector3.zero,Quaternion.Euler(charge?-9:3,charge?10*Mathf.Sin(t*.55f):4,charge?-13:-6),new Vector3(.88f,.93f,1.02f),enter);break;
            case 15:
                for(int i=0;i<solids.Count;i++){
                    float a=i*Mathf.PI*.4f+.80f;float split=hit?Ease(.025f+.019f*i,.34f+.037f*i,t):0;
                    var shard=i==0?new Vector3(.46f,.17f,.23f):i==1?new Vector3(-.27f,.44f,.10f):i==2?new Vector3(-.42f,-.18f,-.36f):i==3?new Vector3(.17f,-.41f,.31f):new Vector3(.06f,.14f,-.49f);
                    float distance=split*(.33f+.16f*Hash(i));
                    var pos=new Vector3(shard.x*distance*1.8f,shard.y*distance*1.8f-(hit?.32f*t*t:0),hit?.19f+distance*(.43f+shard.z):0);
                    Pose(i,pos,Quaternion.Euler(15+(hit?split*(i-2)*14:t*18),hit?split*(i-2)*17:t*46,hit?split*(2-i)*15:24),Unit((hit?.44f:.54f)*Mathf.Lerp(.17f,1,fade)),split);
                }break;
            case 16:
                float rise=hit?Ease(.02f,.47f,t):1;float drain=hit?Ease(1.07f,1.94f,t):0;
                Pose(0,new Vector3(-.09f,-.39f+(hit?.16f:0),.045f),Quaternion.Euler(13,hit?-21+18*rise:18*Mathf.Sin(t*.65f),hit?39+11*rise:36),Unit((hit?.285f:.32f)*Mathf.Lerp(.11f,1,fade)));
                float height=(.12f+.88f*rise)*(1-.91f*drain);
                Pose(1,new Vector3(0,-.26f+.63f*height,0),Quaternion.Euler(2,t*(hit?112:74),hit?-6:9),new Vector3(.89f*(1+.20f*drain),height,.89f),drain);break;
            case 18:
                int crystals=hit?solids.Count-1:solids.Count;
                for(int i=0;i<crystals;i++){
                    int tier=i==0?0:i<5?1:2;float a=2.39996f*i+.37f;
                    float grow=hit?Ease(.025f+tier*.224f+.045f*Hash(i),.28f+tier*.24f+.06f*Hash(i+8),t):1;
                    float distance=tier==0?0:tier==1?.15f:.32f;
                    var basePos=hit?new Vector3(Mathf.Cos(a)*distance,Mathf.Sin(a)*distance*.46f-.28f,-.080f):new Vector3(.12f*Mathf.Cos(a),-.29f,.11f*Mathf.Sin(a));
                    var axis=hit?new Vector3(Mathf.Cos(a)*(.18f+.24f*tier),.63f+Mathf.Sin(a)*.40f,.39f+.16f*Hash(i)).normalized:
                        new Vector3(.52f*Mathf.Cos(a),1,.51f*Mathf.Sin(a)).normalized;
                    float h=hit?(i==0?1.15f:.50f+.49f*Hash(i+1)):(i==0?1.03f:.57f+.26f*Hash(i));
                    float width=(.075f+.084f*h)*grow;
                    Pose(i,basePos,Quaternion.FromToRotation(Vector3.up,axis)*Quaternion.Euler(0,i*52,0),new Vector3(width,grow*h*fade,width*.84f),grow);
                }
                if(hit){float bed=Ease(-.05f,.26f,t)*fade;Pose(crystals,new Vector3(0,-.27f,-.09f),Quaternion.identity,new Vector3(.49f,.19f,.43f)*bed,bed);}
                break;
            }
            props.SetVector(Part,new Vector4(0,variation,0,0));if(secondary)secondary.SetPropertyBlock(props);
        }
        internal void Remove(){root.gameObject.SetActive(false);SpellForms.DestroyObject(root.gameObject);}
    }
}
