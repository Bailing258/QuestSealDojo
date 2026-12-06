using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace QuestSealDojo
{
    // The masonry samples the last four contacts in world space. The airborne pieces use their own velocity and lifetime.
    internal sealed class SurfaceStrike
    {
        const int Slots=4;
        static readonly Vector4[] points=new Vector4[Slots], axes=new Vector4[Slots], normals=new Vector4[Slots];
        static int next,count,serial;
        static Texture2D atlas,sky;
        static Texture3D gas;
        static readonly Mesh[] fragments=new Mesh[4];
        static Material fractureMaterial,vapourMaterial;
        readonly Transform root;
        readonly MeshRenderer ejecta,vapour,liquid;
        readonly MeshFilter liquidFilter;
        static Material waterMaterial;
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        readonly int kind;
        readonly float seed, floor, scale;
        readonly Vector3 normal;
        readonly Light flash;
        static Light currentFlash;
        static readonly int flashId=Shader.PropertyToID("_DojoImpactLight");
        public float Duration => kind==1?1.20f:kind==2?.88f:kind==3?.48f:1.12f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState(){next=count=serial=0;currentFlash=null;Shader.SetGlobalInt("_StrikeCount",0);}
        internal SurfaceStrike(Transform parent,int element,int power,Vector3 at,Vector3 outward,Collider receiver)
        {
            kind=element==4?1:element==10?2:element==12?3:4;
            normal=outward.sqrMagnitude>.5f?outward.normalized:Vector3.up;
            Vector3 up=Vector3.ProjectOnPlane(Vector3.up,normal);
            if(up.sqrMagnitude<.02f)up=Vector3.ProjectOnPlane(Vector3.forward,normal);
            up.Normalize();
            root=new GameObject("Material recoil").transform;
            root.SetParent(parent,false);
            root.SetPositionAndRotation(at+normal*.008f,Quaternion.LookRotation(normal,up));
            seed=Mathf.Repeat(++serial*.618034f+.13f,1);
            scale=.88f+.11f*Mathf.Clamp(power,1,3);
            if(receiver && receiver.GetComponentInParent<FirelightCloister>())Record(at,root.right);
            var mask=(1<<GestureTravel.ObstacleLayer)|(1<<SealEffects.FieldLayer);
            floor=Physics.Raycast(at+normal*.09f+Vector3.up*.08f,Vector3.down,out var ground,4.5f,mask,QueryTriggerInteraction.Ignore)
                && ground.normal.y>.55f?ground.point.y:at.y-10;
            if(!fractureMaterial)
                fractureMaterial=new Material(Resources.Load<Shader>("SpellMatter/StrikeFragments")){hideFlags=HideFlags.DontSave};
            if(!fragments[kind-1])fragments[kind-1]=BuildFragments(kind);
            ejecta=Part("Contact fragments",fragments[kind-1],fractureMaterial);
            if(kind==2 || kind==4)ejecta.gameObject.AddComponent<SpellRefractionView>();
            if(kind==4)
            {
                if(!waterMaterial)
                {
                    waterMaterial=new Material(Resources.Load<Shader>("SpellMatter/WallLiquid")){hideFlags=HideFlags.DontSave};
                    waterMaterial.SetTexture("_Radiance",Resources.Load<Texture2D>("SpellMatter/CourtyardRadiance"));
                }
                liquid=Part("Water hitting the stone",LiquidPlayback.Wall(0),waterMaterial);
                liquid.transform.localScale=Vector3.one*(scale*.66f);
                liquidFilter=liquid.GetComponent<MeshFilter>();
            }
            if(kind==1)
            {
                if(!vapourMaterial)
                {
                    vapourMaterial=new Material(Resources.Load<Shader>("SpellMatter/StrikeVapour")){hideFlags=HideFlags.DontSave};
                    var sequence=Resources.Load<TextAsset>("SpellMatter/WallPlume");
                    gas=new Texture3D(144,192,160,TextureFormat.RG16,false){name="Wall fire and soot",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                    gas.SetPixelData(sequence.bytes,0);gas.Apply(false,true);Resources.UnloadAsset(sequence);
                    vapourMaterial.SetTexture("_Gas",gas);
                }
                vapour=Part("Soot and hot gas",Resources.GetBuiltinResource<Mesh>("Cube.fbx"),vapourMaterial);
                var lateral=Vector3.ProjectOnPlane(normal,Vector3.up);
                if(lateral.sqrMagnitude<.02f)lateral=Vector3.ProjectOnPlane(root.up,Vector3.up);
                lateral.Normalize();
                var tr=vapour.transform;tr.rotation=Quaternion.LookRotation(lateral,Vector3.up);
                tr.position=root.position+(Vector3.up*.475f+lateral*.315f)*scale;
                tr.localScale=new Vector3(1.14f,1.35f,.89f)*scale;
            }
            if(kind==1 || kind==3)
            {
                var lamp=new GameObject("Contact light");
                lamp.transform.SetParent(root,false);lamp.transform.localPosition=Vector3.forward*.105f;
                flash=lamp.AddComponent<Light>();flash.type=LightType.Point;flash.range=kind==1?2.30f:1.65f;
                flash.color=kind==1?new Color(1,.51f,.21f):new Color(.79f,.84f,1);
                flash.shadows=LightShadows.None;
                if(currentFlash)currentFlash.enabled=false;
                currentFlash=flash;
            }
        }
        void Record(Vector3 at,Vector3 right)
        {
            if(!atlas)atlas=Resources.Load<Texture2D>("SpellMatter/StrikeResidue");
            if(!sky)sky=Resources.Load<Texture2D>("SpellMatter/CourtyardRadiance");
            Shader.SetGlobalTexture("_StrikeSky",sky);
            float radius=kind==1?.50f:kind==2?.55f:kind==3?.74f:.59f;
            if(kind!=4)right=Quaternion.AngleAxis((seed-.5f)*27,normal)*right;
            points[next]=new Vector4(at.x,at.y,at.z,kind);
            axes[next]=new Vector4(right.x,right.y,right.z,Time.time);
            normals[next]=new Vector4(normal.x,normal.y,normal.z,radius*scale);
            count=Mathf.Min(Slots,count+1);next=(next+1)%Slots;
            Shader.SetGlobalTexture("_StrikeAtlas",atlas);Shader.SetGlobalVectorArray("_StrikePoint",points);
            Shader.SetGlobalVectorArray("_StrikeAxis",axes);Shader.SetGlobalVectorArray("_StrikeNormal",normals);
            Shader.SetGlobalInt("_StrikeCount",count);
        }
        MeshRenderer Part(string label,Mesh mesh,Material material)
        {
            var g=new GameObject(label);g.transform.SetParent(root,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return r;
        }
        internal void Sample(float seconds)
        {
            props.SetVector("_Contact",new Vector4(seconds,kind,seed,scale));props.SetFloat("_FloorY",floor);
            ejecta.SetPropertyBlock(props);
            if(liquid)
            {
                liquid.enabled=seconds<.43f;
                if(liquid.enabled){liquidFilter.sharedMesh=LiquidPlayback.Wall(seconds);liquid.SetPropertyBlock(props);}
            }
            if(vapour)
            {
                vapour.SetPropertyBlock(props);
            }
            if(flash && flash==currentFlash)
            {
                float energy=kind==1?3.25f*Mathf.Exp(-seconds*8.6f):3.6f*Mathf.Exp(-seconds*39f)+1.0f*Mathf.Exp(-Mathf.Abs(seconds-.118f)*50);
                flash.intensity=energy;flash.enabled=energy>.009f;
                var w=flash.transform.position;
                Shader.SetGlobalVector(flashId,new Vector4(w.x,w.y,w.z,flash.enabled?energy:0));
                Shader.SetGlobalColor("_DojoImpactColor",flash.color);
            }
        }
        internal void Extinguish()
        {
            if(flash && flash==currentFlash){Shader.SetGlobalVector(flashId,Vector4.zero);currentFlash=null;}
        }

        static Mesh BuildFragments(int kind)
        {
            var random=new System.Random(5743+kind*97);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            var v=new List<Vector3>();var normals=new List<Vector3>();var motion=new List<Vector4>();
            var info=new List<Vector4>();var tri=new List<int>();
            int count=kind==1?96:kind==2?72:kind==3?27:150;
            for(int j=0;j<count;j++)
            {
                float s=Range(0,1),angle=Range(0,Mathf.PI*2);
                bool fine=j>(kind==4?32:kind==2?11:8);
                float vel=Range(.43f,1.86f)*(fine?1.23f:1);
                float bias=kind==2?.43f:kind==1?.25f:.10f;
                Vector3 direction=new Vector3(Mathf.Cos(angle)+bias,Mathf.Sin(angle)*.8f+.18f,Range(.17f,.95f)).normalized;
                if(kind==3)direction=new Vector3(direction.x*.54f,Range(-.3f,.48f),Range(.4f,.85f)).normalized;
                var velocity=direction*vel;
                float size=kind==2?Range(.012f,.037f):kind==1?Range(.009f,.022f):Range(.004f,.017f);
                if(fine)size*=Range(.13f,.48f);
                int sides=kind==4?9:kind==2?4:5;
                int rings=kind==4?5:3;
                var spin=Quaternion.Euler(Range(0,360),Range(0,360),Range(0,360));
                float width=kind==2?Range(.36f,.74f):Range(.56f,.92f);
                float height=kind==2?Range(1.05f,2.15f):kind==4?Range(1,1.42f):1.15f;
                if(kind==1 && fine)height=Range(1.5f,3.5f);
                Vector3[] pts=new Vector3[(rings+1)*sides];
                for(int r=0;r<=rings;r++)
                {
                    float theta=Mathf.PI*r/rings;
                    for(int n=0;n<sides;n++)
                    {
                        float a=2*Mathf.PI*n/sides;
                        float distort=kind==4?1:Range(.74f,1.16f);
                        var q=new Vector3(Mathf.Sin(theta)*Mathf.Cos(a)*width,Mathf.Cos(theta)*height,
                                          Mathf.Sin(theta)*Mathf.Sin(a)*(kind==2?.38f:.83f))*distort;
                        pts[r*sides+n]=spin*q*size;
                    }
                }
                float life=kind==3?Range(.11f,.34f):kind==4?Range(.26f,.71f):Range(.24f,.81f);
                float lag=Range(0,kind==1?.077f:.038f);
                var m=new Vector4(velocity.x,velocity.y,velocity.z,lag);
                var att=new Vector4(s,life,fine?1:0,kind==4?1:0);
                void Face(int a,int b,int c)
                {
                    var face=Vector3.Cross(pts[b]-pts[a],pts[c]-pts[a]).normalized;
                    if(face.sqrMagnitude<.15f)return;
                    if(Vector3.Dot(face,pts[a]+pts[b]+pts[c])<0)face=-face;
                    int ix=v.Count;foreach(int i in new[]{a,b,c})
                    {v.Add(pts[i]);normals.Add(kind==4?pts[i].normalized:face);motion.Add(m);info.Add(att);}
                    tri.Add(ix);tri.Add(ix+1);tri.Add(ix+2);
                }
                for(int r=0;r<rings;r++)for(int n=0;n<sides;n++)
                {
                    int a=r*sides+n,b=r*sides+(n+1)%sides;
                    Face(a,b,a+sides);Face(b,b+sides,a+sides);
                }
            }
            var mesh=new Mesh{name="Fracture and spray "+kind,hideFlags=HideFlags.DontSave};
            mesh.SetVertices(v);mesh.SetNormals(normals);mesh.SetUVs(0,motion);mesh.SetUVs(1,info);
            mesh.SetTriangles(tri,0);mesh.bounds=new Bounds(Vector3.zero,Vector3.one*8);
            mesh.UploadMeshData(true);return mesh;
        }
    }
}

