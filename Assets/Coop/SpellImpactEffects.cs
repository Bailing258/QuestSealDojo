using UnityEngine;

namespace QuestSealDojo
{
    public sealed class SpellImpactEffects : MonoBehaviour
    {
        float age, life, diameter;
        int kind;
        SpellFlow current;
        SpellMatter contact;
        SurfaceStrike strike;
        FieldMagic namedImpact;
        public float Duration => life;
        MeshRenderer body, ripple;
        Transform crystals;
        static Mesh crystalMesh;
        static Material iceMaterial;
        Color tint;
        MaterialPropertyBlock bodyParams, ringParams;
        Camera viewer;
        Light contactLight;
        static Light lastFlash;
        static readonly int impactSource=Shader.PropertyToID("_DojoImpactLight");
        void OnDisable()
        {
            if(strike!=null)strike.Extinguish();
            if(contactLight && contactLight==lastFlash)Shader.SetGlobalVector(impactSource,Vector4.zero);
        }

        public static SpellImpactEffects Spawn(Vector3 point, Vector3 hitDir, int element, int power, bool crit,int field=0)
        {
            var node = new GameObject("Elemental impact");
            node.transform.position = point;
            var fx = node.AddComponent<SpellImpactEffects>();
            Vector3 flat=Vector3.ProjectOnPlane(hitDir,Vector3.up);
            if(flat.sqrMagnitude>.0001f) node.transform.rotation=Quaternion.LookRotation(flat);
            Vector3 normal=-hitDir.normalized;
            Collider receiver=null;
            Vector3 contactPoint=point;
            int mask=(1<<GestureTravel.ObstacleLayer)|(1<<SealEffects.FieldLayer);
            if(Physics.Raycast(point-hitDir*.20f,hitDir,out var surface,.58f,mask,QueryTriggerInteraction.Ignore))
            {
                normal=surface.normal;contactPoint=surface.point;receiver=surface.collider;
            }
            if(field!=0)
            {
                node.transform.position=contactPoint+normal*.012f;
                fx.namedImpact=new FieldMagic(node.transform,field,SpellFlow.Stage.Impact,normal,.93f+power*.065f);
                if(receiver && receiver.GetComponentInParent<FirelightCloister>())FieldTrace.Record(field,contactPoint,normal);
                fx.life=fx.namedImpact.Duration;
            }
            else if(SpellMatter.Supports(element))
            {
                fx.strike=new SurfaceStrike(node.transform,element,power,contactPoint,normal,receiver);
                fx.life=fx.strike.Duration;fx.Sample(0);
            }
            else fx.Build(Mathf.Clamp(element,1,16),Mathf.Clamp(power,1,3),crit,false,normal,receiver as BoxCollider,contactPoint-point);
            return fx;
        }

        public static SpellImpactEffects CreatePreview(Transform parent,Vector3 point,int element,int power,float scale)
        {
            var go=new GameObject("Impact playback");
            go.transform.SetParent(parent,false);
            go.transform.localPosition=point;
            go.transform.localScale=Vector3.one*scale;
            var fx=go.AddComponent<SpellImpactEffects>();
            fx.enabled=false;
            fx.Build(element,power,power>=3,true);
            return fx;
        }

        void Build(int element, int power, bool crit,bool miniature=false,Vector3 normal=default,BoxCollider struckBox=null,Vector3 contactOffset=default)
        {
            kind=element;
            string sheet;
            float lift;
            float dye;
            switch (element)
            {
                case 4: case 8: case 9: case 11:
                    sheet="PyreBloom"; life=1.32f; lift=.30f; dye=element==4 ? 0 : .27f; break;
                case 1: case 6: case 10:
                    sheet="Glacier"; life=1.25f; lift=.19f; dye=element==10 ? .28f : .92f; break;
                case 12: case 14:
                    sheet="Thunder"; life=.79f; lift=.24f; dye=element==12 ? .05f : .65f; break;
                case 3: case 7:
                    sheet="Cyclone"; life=1.06f; lift=.23f; dye=element==3 ? .13f : .86f; break;
                case 2: case 15:
                    sheet="Tide"; life=.94f; lift=.18f; dye=.79f; break;
                default:
                    sheet="Nova"; life=.90f; lift=.15f; dye=element==13 ? .3f : .92f; break;
            }
            diameter=(2.48f+.56f*power)*(crit ? 1.23f : 1f);
            if (sheet=="Thunder" || sheet=="Nova") diameter*=1.18f;
            tint=SpellVfxCatalog.ElementColor(element);
            life*=1.34f;
            if(SpellMatter.Supports(element))
                contact=new SpellMatter(transform,element,SpellFlow.Stage.Impact,normal,struckBox,contactOffset);
            current=SpellFlow.Create(transform,SpellFlow.Stage.Impact,element);
            current.transform.localScale=Vector3.one*diameter*.36f;
            body=ElementalArt.Sheet(transform,sheet,ElementalArt.Surface(sheet));
            body.enabled=contact==null || element==4;
            body.transform.localScale=Vector3.one*diameter;
            body.transform.localPosition=Vector3.up*diameter*lift;
            if(sheet=="PyreBloom")
            {
                // Offset combustion burst slightly backward along incoming cast path so vertical pillars don't Z-slice the fireball
                body.transform.localScale=Vector3.one*diameter*.74f;
                body.transform.localPosition=Vector3.up*diameter*.22f - Vector3.forward*.36f;
                current.transform.localPosition=-Vector3.forward*.28f;
            }
            if(sheet=="PyreBloom" || SpellMatter.Supports(element))
            {
                if(!miniature)
                {
                    if(lastFlash)lastFlash.enabled=false;
                    var lamp=new GameObject("Heat reflected from impact");
                    lamp.transform.SetParent(transform,false);
                    lamp.transform.localPosition=Vector3.up*.38f - Vector3.forward*.45f;
                    contactLight=lamp.AddComponent<Light>();
                    contactLight.type=LightType.Point;
                    contactLight.color=SpellMatter.LightColor(element);
                    contactLight.range=diameter*1.85f;
                    contactLight.shadows=LightShadows.None;
                    lastFlash=contactLight;
                }
            }
            if(element==2 && normal.sqrMagnitude>.5f)
            {
                current.transform.rotation=Quaternion.FromToRotation(Vector3.up,normal);
                current.transform.position+=normal*.025f;
            }
            if(element==10 && contact==null)
            {
                if(!crystalMesh) crystalMesh=Resources.Load<GameObject>("ElementalVfx/FrostBloom").GetComponentInChildren<MeshFilter>().sharedMesh;
                if(!iceMaterial)
                {
                    iceMaterial=SpellLiquid.Material;
                }
                var cluster=new GameObject("Faceted ice");
                cluster.transform.SetParent(transform,false);
                cluster.AddComponent<MeshFilter>().sharedMesh=crystalMesh;
                var facets=cluster.AddComponent<MeshRenderer>();
                facets.sharedMaterial=iceMaterial;
                var optics=new MaterialPropertyBlock();
                optics.SetVector("_State",new Vector4(2,0,1,0));
                facets.SetPropertyBlock(optics);
                cluster.AddComponent<SpellRefractionView>();
                crystals=cluster.transform;
            }
            bodyParams=new MaterialPropertyBlock();
            bodyParams.SetFloat(ElementalArt.Mix,dye);
            // Put contact light on the physical surface only when the impact is close to one.
            if (!miniature && Physics.Raycast(transform.position+Vector3.up*.2f,Vector3.down,out var hit,.85f,~0,QueryTriggerInteraction.Ignore) && hit.normal.y>.55f)
            {
                ripple=ElementalArt.Sheet(transform,"Contact footprint",ElementalArt.Surface(sheet=="PyreBloom"?"SootTrace":"Ring"));
                ripple.transform.position=hit.point+hit.normal*.025f;
                ripple.transform.rotation=Quaternion.FromToRotation(Vector3.forward,hit.normal);
                bodyParams.SetVector(ElementalArt.Contact,new Vector4(hit.normal.x,hit.normal.y,hit.normal.z,
                    -Vector3.Dot(hit.normal,hit.point+hit.normal*.035f)));
                ringParams=new MaterialPropertyBlock();
                ringParams.SetFloat(ElementalArt.Mix,1);
            }
            viewer=Camera.main;
            Sample(0);
        }

        void LateUpdate()
        {
            age+=Time.deltaTime;
            Sample(age);
            if(age>=life)Destroy(gameObject);
        }

        public void Sample(float seconds)
        {
            if(namedImpact!=null){namedImpact.Sample(seconds,1);return;}
            if(strike!=null){strike.Sample(seconds);return;}
            float t=Mathf.Clamp01(seconds/life);
            if(contact!=null)contact.Sample(t,1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.88f,1,t)));
            if(contactLight && contactLight==lastFlash)
            {
                Shader.SetGlobalColor("_DojoImpactColor",contactLight.color);
                contactLight.intensity=9.6f*Mathf.Exp(-4.6f*t)*Mathf.Clamp01(t*36f);
                contactLight.enabled=contactLight.intensity>.08f;
                var pos=contactLight.transform.position;
                Shader.SetGlobalVector(impactSource,new Vector4(pos.x,pos.y,pos.z,contactLight.enabled?contactLight.intensity:0));
            }
            current.Sample(t,1-Mathf.SmoothStep(0,1,(t-.78f)/.22f));
            if(crystals)
            {
                float growth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.42f,t));
                float melt=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.77f,1,t));
                crystals.localScale=Vector3.one*(diameter*.36f*Mathf.Max(.001f,growth*melt)/crystalMesh.bounds.size.y);
            }
            if (!viewer) viewer=Camera.main;
            ElementalArt.Face(body.transform,viewer);
            if(viewer && ripple) bodyParams.SetVector(ElementalArt.Viewer,viewer.transform.position);
            bool combustion=kind==4 || kind==8 || kind==9 || kind==11;
            if(combustion)
            {
                float bloomExpand=Mathf.Lerp(.42f,1.08f,Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.14f)));
                body.transform.localScale=Vector3.one*diameter*.74f*bloomExpand;
            }
            float frame=combustion
                ? 4.2f + Mathf.Clamp01(1-Mathf.Pow(1-t,1.35f))*26.8f
                : Mathf.Clamp01(t*1.20f)*31f;
            float first=Mathf.Floor(frame);
            bodyParams.SetVector(ElementalArt.Frame,new Vector4(first,Mathf.Min(31,first+1),frame-first,1));
            var color=tint;
            float opacity=combustion?.94f:(kind==2 || kind==15 || kind==3 || kind==7 || kind==10)?.19f:.63f;
            float fadeIn=combustion?Mathf.SmoothStep(0,1,t/.045f):1f;
            if(contact!=null)opacity*=kind==4?.19f:0f;
            color.a=opacity*fadeIn*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.94f,t)));
            bodyParams.SetColor(ElementalArt.Tone,color);
            body.SetPropertyBlock(bodyParams);
            if (ripple)
            {
                float extent=1-Mathf.Pow(1-t,3);
                ripple.transform.localScale=Vector3.one*diameter*Mathf.Lerp(.18f,.91f,extent);
                color.a=.46f*(1-t)*(1-t);
                if(combustion)
                {
                    ripple.transform.localScale=Vector3.one*diameter*Mathf.Lerp(.38f,.82f,Mathf.Clamp01(t*6));
                    color.a=.93f*Mathf.SmoothStep(0,1,t/.09f)*(1-Mathf.SmoothStep(0,1,(t-.66f)/.34f));
                    ringParams.SetFloat("_Cinders",Mathf.Exp(-3.8f*t));
                }
                ringParams.SetColor(ElementalArt.Tone,color);
                ripple.SetPropertyBlock(ringParams);
            }

        }
    }
}
