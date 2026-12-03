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
            bolt.visual=SpellBoltVisual.Create(go.transform,element,mix.power);
            if(hasSpec) CompositeSpellVfx.SpawnFlight(spec,go.transform);
            else if(mix.form!=SpellForms.Bolt) SpellForms.Flight(go.transform,mix.form,mix,fx);
            ArcaneAudioHaptics.PlayCast(origin,hasSpec?spec.primaryElement:Mathf.Clamp(mix.kind,1,16),mix.power);
            return bolt;
        }
        public static void Burst(SealEffects fx,SpellMix spell,Vector3 at,Vector3 direction,bool hasSpec=false,SpellVfxSpec spec=default,bool showImpact=true)
        {
            if(hasSpec) CompositeSpellVfx.SpawnImpact(spec,at,direction);
            else if(spell.form!=SpellForms.Bolt || spell.power>=3) SpellForms.Impact(at,direction,spell.form,spell,fx);
            int impactElem=hasSpec?spec.primaryElement:Mathf.Clamp(spell.kind,1,16);
            if(showImpact) SpellImpactEffects.Spawn(at,direction,impactElem,spell.power,spell.power>=3);
            ArcaneAudioHaptics.PlayImpact(at,spell.power>=3);
        }

        void StopAt(Vector3 point)
        {
            visual.LeaveAfterimage(flightTime,point);
            Destroy(gameObject);
        }
        void Update()
        {
            flightTime+=Time.deltaTime;
            Vector3 from=transform.position;
            float delta=Mathf.Min(9*Time.deltaTime,reach-travelled);
            Vector3 to=from+direction*delta;
            if(!online && encounter && encounter.LocalHit(from,to,mix,out var hit))
            {Burst(fx,mix,hit,direction,hasCustomSpec,customSpec);StopAt(hit);return;}
            if(PalEcosystem.TryHit(from,to,mix,fx,out var palHit,damageMult,hasCustomSpec ? customSpec.primaryElement : mix.kind))
            {Burst(fx,mix,palHit,direction,hasCustomSpec,customSpec,false);StopAt(palHit);return;}
            travelled+=delta;transform.position=to;
            visual.Sample(flightTime,travelled);
            if(travelled>=reach-.001f) { if(!online) Burst(fx,mix,to,direction,hasCustomSpec,customSpec);StopAt(to); }
        }
    }
}