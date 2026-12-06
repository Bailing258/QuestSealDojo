using UnityEngine;


namespace QuestSealDojo
{
    public sealed class WandBolt : MonoBehaviour
    {
        public SpellMix mix;
        public Vector3 direction;
        bool hasCustomSpec;
        SpellVfxSpec customSpec;
        float damageMult=1f;
        float travelled,reach;
        SealEffects fx;
        WandEncounter encounter;
        bool online;
        SpellBoltVisual visual;
        float flightTime;
        DragonCastPath dragonPath;
        FireDragon dragon;
        static int dragonCasts;
        bool dragonHit;
        float endDistance;
        public bool IsFireDragon => dragonPath!=null;
        public bool DragonHasHit => dragonHit;
#if UNITY_EDITOR
        public Vector3 DragonReviewCentre => dragonPath.At(Mathf.Clamp(travelled-DragonCastPath.BodyLength*.44f,0,endDistance));
#endif

        public static WandBolt Spawn(SpellMix mix,Vector3 origin,Vector3 forward,float reach,bool online,SealEffects fx,WandEncounter encounter)
        {
            return SpawnCore(mix,false,default,1f,origin,forward,reach,online,fx,encounter);
        }
        public static WandBolt SpawnSpec(SpellMix mix,SpellVfxSpec spec,float dmgMult,Vector3 origin,Vector3 forward,float reach,bool online,SealEffects fx,WandEncounter encounter)
        {
            return SpawnCore(mix,true,spec,dmgMult,origin,forward,reach,online,fx,encounter);
        }
        static WandBolt SpawnCore(SpellMix mix,bool hasSpec,SpellVfxSpec spec,float dmgMult,Vector3 origin,Vector3 forward,float reach,bool online,SealEffects fx,WandEncounter encounter)
        {
            var go = new GameObject(hasSpec ? spec.name : mix.Name);
            var bolt=go.AddComponent<WandBolt>();
            bolt.mix=mix;bolt.hasCustomSpec=hasSpec;bolt.customSpec=spec;bolt.damageMult=Mathf.Max(0.5f,dmgMult);
            bolt.fx=fx;bolt.encounter=encounter;bolt.reach=reach;bolt.online=online;
            bolt.direction=forward.normalized;go.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(bolt.direction));
            int element=hasSpec ? spec.primaryElement : Mathf.Clamp(mix.kind,1,16);
            if(hasSpec && spec.fieldMagic==17){
                bolt.dragonPath=new DragonCastPath(origin,bolt.direction,reach,(dragonCasts++ & 1)==0?1:-1);
                bolt.endDistance=bolt.dragonPath.Length;
                bolt.dragon=new FireDragon(go.transform,false);
                bolt.dragon.Flying(bolt.dragonPath,0,bolt.endDistance,0);
            }else bolt.visual=SpellBoltVisual.Create(go.transform,element,mix.power,hasSpec?spec.fieldMagic:0);
            if(hasSpec && !spec.practiceElement && spec.fieldMagic==0) CompositeSpellVfx.SpawnFlight(spec,go.transform);
            else if(!hasSpec && mix.form!=SpellForms.Bolt) SpellForms.Flight(go.transform,mix.form,mix,fx);
            ArcaneAudioHaptics.PlayCast(origin,hasSpec?spec.primaryElement:Mathf.Clamp(mix.kind,1,16),mix.power,hasSpec?spec.fieldMagic:0);
            return bolt;
        }
        public static void Burst(SealEffects fx,SpellMix spell,Vector3 at,Vector3 direction,bool hasSpec=false,SpellVfxSpec spec=default,bool showImpact=true)
        {
            if(hasSpec && !spec.practiceElement && spec.fieldMagic==0) CompositeSpellVfx.SpawnImpact(spec,at,direction);
            else if(!hasSpec && (spell.form!=SpellForms.Bolt || spell.power>=3)) SpellForms.Impact(at,direction,spell.form,spell,fx);
            int impactElem=hasSpec?spec.primaryElement:Mathf.Clamp(spell.kind,1,16);
            if(showImpact) SpellImpactEffects.Spawn(at,direction,impactElem,spell.power,spell.power>=3,hasSpec?spec.fieldMagic:0);
            ArcaneAudioHaptics.PlayImpact(at,spell.power>=3,impactElem,hasSpec?spec.fieldMagic:0);
        }

        void StopAt(Vector3 point)
        {
            visual.LeaveAfterimage(flightTime,point);
            Destroy(gameObject);
        }
        void OnDisable(){dragon?.ClearSpill();}
        void AdvanceDragon(float dt)
        {
            float progress=Mathf.Clamp01(travelled/Mathf.Max(.001f,endDistance));
            float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.23f,progress));
            float dive=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.57f,.89f,progress));
            float tempo=.55f+.24f*release+.52f*dive;
            float next=travelled+DragonCastPath.Speed*tempo*dt;
            if(!dragonHit){
                next=Mathf.Min(next,endDistance);
                while(travelled<next){
                    float step=Mathf.Min(next,travelled+.14f);
                    var from=dragonPath.At(travelled);
                    var to=dragonPath.At(step);
                    var tangent=to-from;
                    direction=tangent.normalized;
                    bool wall=Physics.SphereCast(from,.034f,direction,out var stone,tangent.magnitude,
                        (1<<GestureTravel.ObstacleLayer)|(1<<SealEffects.FieldLayer),QueryTriggerInteraction.Ignore);
                    var limit=wall?from+direction*stone.distance:to;
                    Vector3 contact=limit;
                    bool foe=!online && encounter && encounter.LocalHit(from,limit,mix,out contact,damageMult);
                    bool pal=false;
                    if(!foe)pal=PalEcosystem.TryHit(from,limit,mix,fx,out contact,damageMult,customSpec.primaryElement,customSpec.fieldMagic);
                    if(!foe && !pal)contact=wall?stone.point:to;
                    if(wall || foe || pal || step>=endDistance){
                        var onPath=foe||pal?contact:limit;
                        travelled+=Mathf.Clamp01(Vector3.Dot(onPath-from,tangent)/Mathf.Max(.0000001f,tangent.sqrMagnitude))*(step-travelled);
                        endDistance=travelled;dragonHit=true;transform.position=onPath;
                        Burst(fx,mix,contact,direction,true,customSpec,!pal);
                        break;
                    }
                    travelled=step;transform.position=to;
                }
            }else travelled=next;
            dragon.Flying(dragonPath,travelled,endDistance,flightTime);
            if(dragonHit && travelled>endDistance+DragonCastPath.BodyLength*1.09f)Destroy(gameObject);
        }
        void Update()
        {
            flightTime+=Time.deltaTime;
            if(IsFireDragon){AdvanceDragon(Time.deltaTime);return;}
            Vector3 from=transform.position;
            float delta=Mathf.Min(9*Time.deltaTime,reach-travelled);
            Vector3 to=from+direction*delta;
            if(!online && encounter && encounter.LocalHit(from,to,mix,out var hit,damageMult))
            {Burst(fx,mix,hit,direction,hasCustomSpec,customSpec);StopAt(hit);return;}
            if(PalEcosystem.TryHit(from,to,mix,fx,out var palHit,damageMult,hasCustomSpec ? customSpec.primaryElement : mix.kind,hasCustomSpec?customSpec.fieldMagic:0))
            {Burst(fx,mix,palHit,direction,hasCustomSpec,customSpec,false);StopAt(palHit);return;}
            travelled+=delta;transform.position=to;
            visual.Sample(flightTime,travelled);
            if(travelled>=reach-.001f) { if(!online) Burst(fx,mix,to,direction,hasCustomSpec,customSpec);StopAt(to); }
        }
    }
}
