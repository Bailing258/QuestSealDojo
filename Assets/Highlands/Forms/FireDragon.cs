using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    internal sealed class FireDragon
    {
        const int Sections = 28;
        readonly Transform root;
        readonly MeshRenderer body;
        readonly MeshRenderer flame;
        readonly DragonArmature rig;
        readonly Vector4[] emberRoots = new Vector4[Sections];
        static readonly int JointsId=Shader.PropertyToID("_Joints");
        static readonly int SnoutId = Shader.PropertyToID("_Snout"), RootsId = Shader.PropertyToID("_EmberRoots");
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Vector4[] spine = new Vector4[Sections];
        static readonly int SpineId = Shader.PropertyToID("_Spine");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int FXId = Shader.PropertyToID("_DragonFX");
        static readonly int SpillA = Shader.PropertyToID("_WyrmSpillA");
        static readonly int SpillB = Shader.PropertyToID("_WyrmSpillB");
        static FireDragon litDragon;
        internal void ClearSpill()
        {
            if(litDragon!=this)return;
            litDragon=null;
            Shader.SetGlobalVector(SpillA,Vector4.zero);
        }
        internal FireDragon(Transform parent, bool impact)
        {
            root = new GameObject(impact ? "Cinders at dragon contact" : "Living fire dragon").transform;
            root.SetParent(parent,false);
            if(!impact){
                var node=new GameObject("Articulated ember scales");node.transform.SetParent(root,false);
                node.AddComponent<MeshFilter>().sharedMesh=ShenlongForm.Body;
                body=node.AddComponent<MeshRenderer>();rig=new DragonArmature(node.transform);
                body.sharedMaterial=ShenlongForm.Skin;body.shadowCastingMode=ShadowCastingMode.Off;body.receiveShadows=false;
                body.localBounds=new Bounds(Vector3.zero,Vector3.one*13f);
            }
            flame=Part(impact?"Ash and surface flame":"Burning mane and wake",DragonBreath.Cards,DragonBreath.Material);
        }
        MeshRenderer Part(string name, Mesh mesh, Material mat)
        {
            var node = new GameObject(name); node.transform.SetParent(root,false);
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=node.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.localBounds=new Bounds(Vector3.zero,Vector3.one*13f);return r;
        }
        void Apply(int stage,float t,float width,float strength,float consumed,float formed)
        {
            block.SetVectorArray(SpineId,spine);
            block.SetVector(ShapeId,new Vector4(stage,t,width,strength));
            block.SetVector(FXId,new Vector4(consumed,formed,0,0));
            if(body){
                block.SetMatrixArray(JointsId,rig.SkinMatrices);
                block.SetVector(SnoutId,rig.Snout);
                for(int i=0;i<Sections;i++){
                    var v=rig.Crest(i,out float x);emberRoots[i]=new Vector4(v.x,v.y,v.z,x);
                }
                block.SetVectorArray(RootsId,emberRoots);
                body.SetPropertyBlock(block);
            }
            flame.SetPropertyBlock(block);
        }
        internal void Held(float t, float strength)
        {
            if(root.gameObject.activeSelf!=(strength>.005f))root.gameObject.SetActive(strength>.005f);
            if(strength<=.005f)return;
            for(int i=0;i<Sections;i++){
                float u=i/(float)(Sections-1);
                float beat=t*3.14f,delay=beat-u*4.9f;
                float tighten=.5f+.5f*Mathf.Sin(beat-.55f);
                float a=.50f+.55f*Mathf.Sin(.72f*t)-u*(4.0f+.86f*tighten)+.18f*Mathf.Sin(delay);
                float r=.71f+.17f*Mathf.Sin(Mathf.PI*u)+.10f*Mathf.Cos(delay);
                spine[i]=new Vector4(r*Mathf.Cos(a),.25f+(1-u)*(.78f+.19f*tighten)+.28f*Mathf.Sin(a)+.14f*Mathf.Cos(delay),
                    1.42f+r*Mathf.Sin(a),.32f*Mathf.Sin(delay+.33f));
            }
            rig.Pose(true,t,0);
            Apply(0,t,.88f*Mathf.Lerp(.45f,1,strength),strength,-.12f,Mathf.Lerp(.08f,1.12f,strength));
        }
        internal void Flying(DragonCastPath path,float d,float stop,float t)
        {
            float bodyLength=DragonCastPath.BodyLength;
            var head=path.At(Mathf.Min(d,stop));
            root.position=head;
            root.rotation=Quaternion.identity;
            // Continue the spline through the contact plane. The material consumes it nose first.
            for(int i=0;i<Sections;i++){
                float at=d-bodyLength*i/(Sections-1);
                float u=i/(float)(Sections-1);
                var tangent=(path.At(at+.025f)-path.At(at-.025f)).normalized;
                var side=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.985f?Vector3.forward:Vector3.up).normalized;
                var up=Vector3.Cross(side,tangent);
                float phase=t*8.4f-u*6.78f;
                float gain=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.82f,u));
                float tailBeat=Mathf.Exp(-Mathf.Pow((d-stop+.83f-u*.57f)*2.5f,2));
                float free=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.62f,stop-at));
                float lateral=free*gain*((.067f+.125f*u)*Mathf.Sin(phase)+.12f*tailBeat);
                float lift=free*gain*((.044f+.072f*u)*Mathf.Cos(phase-.62f)+.13f*tailBeat*u);
                var centre=path.At(at)-head+side*lateral+up*lift;
                float bank=free*(.20f+.19f*u)*Mathf.Sin(phase+.65f);
                spine[i]=new Vector4(centre.x,centre.y,centre.z,bank);
            }
            rig.Pose(false,t,stop-d);
            float consumed=(d-stop)/bodyLength;
            float formed=Mathf.Min(1.12f,.09f+d/bodyLength);
            float available=Mathf.Clamp01((d+.15f)/bodyLength)*(1-Mathf.Clamp01(consumed));
            var fore=path.At(Mathf.Clamp(d-bodyLength*.10f,0,stop));
            var aft=path.At(Mathf.Clamp(d-bodyLength*.74f,0,stop));
            float energy=available*(.90f+.08f*Mathf.Sin(21*t));
            Shader.SetGlobalVector(SpillA,new Vector4(fore.x,fore.y,fore.z,energy));
            Shader.SetGlobalVector(SpillB,new Vector4(aft.x,aft.y,aft.z,0));
            litDragon=this;
            Apply(1,t,Mathf.Lerp(.30f,.89f,Mathf.SmoothStep(0,1,d/1.3f)),1,Mathf.Max(-.12f,consumed),formed);
        }
        internal void Impact(float t, float strength)
        {
            Apply(2,t,1,strength,0,1);
        }
        internal void Remove()=>SpellForms.DestroyObject(root.gameObject);
    }
}
