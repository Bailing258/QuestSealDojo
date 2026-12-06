using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace QuestSealDojo
{
    public sealed class WildGiant : MonoBehaviour
    {
        public enum Beat { Rest, Patrol, Return, Approach, Windup, Swing, Recover, Stagger, Falling, Absent }
        public Beat State { get; private set; }
        public int BossHp { get; private set; }
        public int MaxBossHp { get; private set; }
        public bool Alive => body && BossHp>0;
        public bool Alert => Alive && State>=Beat.Approach && State<=Beat.Stagger;
        public string Title => definition.title;
        public Vector3 Home {get;private set;}
        public Vector3 Position => body?body.position:Home;
        public Transform Body => body;
        public bool CanStrikePlayer {get;set;}
        public int LandedHits {get;private set;}
        public float RespawnDelay => definition.serpent?480f:720f;
        float notice,leash,patrolRadius,respawnIn,unseen,senseTimer,preyTimer,idleDuration;
        int waypoint;
        bool seesPlayer,playerAvailable;
        Vector3 roamTarget,lastSeen;
        string saveKey;
        GiantBossDefinition definition;
        Transform head, body;
        Collider terrain;
        Font font;
        GameObject visual;
        AudioSource voice;
        AudioClip warningSound, hurtSound;
        float nextVoice;
        readonly List<Transform> volumes=new List<Transform>();
        readonly List<float> radii=new List<float>();
        Renderer[] renderers;
        MaterialPropertyBlock flash;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] tracks=new AnimationClipPlayable[2];
        AnimationClip lastClip;
        int slot, attacks;
        float played, blend, age, flashTime, poise, poiseClock;
        float wind, swing, recovery, impactTime, reach, halfArc;
        bool heavy, applied;
        Vector3 facing, committed;

        public void Settle(GiantBossDefinition species,Vector3 home,Transform target,Collider floor,Font hudFont)
        {
            definition=species;head=target;terrain=floor;font=hudFont;Home=home;
            notice=species.serpent?20f:23f;leash=species.serpent?43f:52f;patrolRadius=species.serpent?6f:8f;
            waypoint=species.serpent?1:4;saveKey=species.serpent?"GiantWilds.Respawn.Asmodeus":"GiantWilds.Respawn.Svalt";
            if(Application.isPlaying && long.TryParse(PlayerPrefs.GetString(saveKey,""),out long until)){
                respawnIn=Mathf.Clamp(until-DateTimeOffset.UtcNow.ToUnixTimeSeconds(),0,RespawnDelay);
                if(respawnIn>0){State=Beat.Absent;return;}
            }
            Spawn();
        }

        void Spawn()
        {
            Vector3 point=Home;ClearBody();MaxBossHp=definition.serpent?200:270;BossHp=MaxBossHp;
            body=new GameObject(definition.title).transform;body.SetParent(transform,true);body.position=point;
            facing=definition.serpent?Vector3.right:Vector3.back;body.rotation=Quaternion.LookRotation(facing);
            visual=Instantiate(definition.model,body);visual.transform.localPosition=Vector3.up*definition.groundOffset;
            voice=body.gameObject.AddComponent<AudioSource>();voice.playOnAwake=false;voice.spatialBlend=1;voice.minDistance=4;voice.maxDistance=38;
            string soundPath="GiantVoices/"+(definition.serpent?"Asmodeus":"Svalt");
            warningSound=Resources.Load<AudioClip>(soundPath+"Warn");hurtSound=Resources.Load<AudioClip>(soundPath+"Hurt");nextVoice=0;
            visual.transform.localRotation=Quaternion.identity;visual.transform.localScale=Vector3.one*definition.scale;
            var animator=visual.GetComponent<Animator>();animator.applyRootMotion=false;
            graph=PlayableGraph.Create(definition.title);graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph,2);AnimationPlayableOutput.Create(graph,"Creature",animator).SetSourcePlayable(mixer);graph.Play();
            renderers=visual.GetComponentsInChildren<Renderer>();flash=new MaterialPropertyBlock();
            var bones=new Dictionary<string,Transform>();
            foreach(var t in visual.GetComponentsInChildren<Transform>(true))if(!bones.ContainsKey(t.name))bones.Add(t.name,t);
            void Volume(string name,float radius){if(bones.TryGetValue(name,out var t)){volumes.Add(t);radii.Add(radius);}}
            if(definition.serpent){
                foreach(string part in new[]{"Head","Neck","Spine","Spine2","Spine4","Spine6","Tail","Tail2","Tail4","Tail6"})Volume("GIANT_VIPER_ "+part,part.StartsWith("Tail")?.83f:1.18f);
            }else{
                foreach(string part in new[]{"head_M","neck_M","ChestMid_M","Spine1_M","Root_M","Hip_R","Hip_L","Knee1_L","Knee1_R","Knee2_R","Knee2_L","hand_R","hand_L"})Volume(part,part.Contains("hand")?.73f:1.1f);
            }
            attacks=0;poise=poiseClock=flashTime=0;applied=false;lastClip=null;slot=0;
            unseen=0;senseTimer=0;idleDuration=definition.serpent?2.8f:1.3f;
            Enter(Beat.Rest);Pose(definition.idle,0,0);
        }

        bool Ground(Vector3 at,out Vector3 feet)
        {
            feet=at;
            if(terrain && terrain.Raycast(new Ray(at+Vector3.up*16,Vector3.down),out var hit,38)){feet=hit.point;return hit.normal.y>.6f;}
            if(terrain)return false;
            feet.y=head.position.y-1.65f;return true;
        }

        static Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
        void Enter(Beat next){State=next;age=0;}
        void Pose(AnimationClip clip,float t,float dt)
        {
            if(!clip||!graph.IsValid())return;
            if(clip!=lastClip){
                slot=1-slot;
                if(tracks[slot].IsValid()){mixer.DisconnectInput(slot);tracks[slot].Destroy();}
                tracks[slot]=AnimationClipPlayable.Create(graph,clip);tracks[slot].SetSpeed(0);
                graph.Connect(tracks[slot],0,mixer,slot);blend=lastClip?0:1;lastClip=clip;
            }
            played=Mathf.Clamp(t,0,.9998f);
            tracks[slot].SetTime(played*clip.length);blend=Mathf.Min(1,blend+dt*9);
            mixer.SetInputWeight(slot,blend);mixer.SetInputWeight(1-slot,1-blend);graph.Evaluate(0);
        }

        void Move(Vector3 dir,float distance)
        {
            if(dir.sqrMagnitude<.001f || distance<=0)return;
            if(GiantHunt.Active)foreach(var other in GiantHunt.Active.Residents){
                if(other==this || !other.Alive)continue;
                var away=Flat(Position-other.Position);float gap=away.magnitude;
                if(gap>.02f && gap<4.8f)dir=(dir+away/gap*((4.8f-gap)/3f)).normalized;
            }
            int mask=1<<GestureTravel.ObstacleLayer;
            Vector3 origin=body.position+Vector3.up*1.3f;
            foreach(float angle in new[]{0f,40f,-40f,75f,-75f}){
                var steer=Quaternion.Euler(0,angle,0)*dir;
                if(Physics.SphereCast(origin,.72f,steer,out _,distance+.08f,mask,QueryTriggerInteraction.Ignore))continue;
                if(Ground(body.position+steer*distance,out var feet) && Mathf.Abs(feet.y-body.position.y)<1.2f){body.position=feet;return;}
            }
        }

        void BeginAttack()
        {
            heavy=(++attacks%2)==0;
            bool snake=definition.serpent;
            wind=heavy?(snake?.98f:1.32f):(snake?.64f:.82f);
            swing=heavy?.54f:.40f;recovery=heavy?1.25f:.88f;
            impactTime=swing*(heavy?.55f:.48f);reach=definition.attackReach+(heavy?.9f:0);
            halfArc=snake?(heavy?28:39):(heavy?59:73);committed=facing;applied=false;
            if(Application.isPlaying && warningSound){voice.pitch=heavy?.84f:1f;voice.PlayOneShot(warningSound,heavy?.85f:.62f);}
            Enter(Beat.Windup);
        }

        void Travel(Vector3 direction,float speed,float dt)
        {
            if(direction.sqrMagnitude<.001f)return;
            facing=Vector3.RotateTowards(facing,direction.normalized,dt*2.6f,0);body.rotation=Quaternion.LookRotation(facing);
            Move(facing,speed*dt);
            Pose(definition.approach,Mathf.Repeat(age*(speed/definition.speed)/Mathf.Max(.45f,definition.approach.length),1),dt);
        }

        public void Step(float dt,bool available)
        {
            if(!head||dt<=0)return;
            dt=Mathf.Min(dt,.1f);age+=dt;poiseClock+=dt;playerAvailable=available;
            if(State==Beat.Absent){
                respawnIn-=dt;
                if(respawnIn<=0 && Flat(head.position-Home).magnitude>notice+12f)Spawn();
                return;
            }
            nextVoice=Mathf.Max(0,nextVoice-dt);
            if(poiseClock>2)poise=0;
            if(flashTime>0){flashTime=Mathf.Max(0,flashTime-dt);if(flashTime==0)foreach(var r in renderers)r.SetPropertyBlock(null);}
            var delta=Flat(head.position-body.position);float distance=delta.magnitude;
            var dir=distance>.001f?delta/distance:facing;
            if(Alive){
                senseTimer-=dt;preyTimer-=dt;
                if(senseTimer<=0){
                    senseTimer=.25f;
                    var eye=body.position+Vector3.up*(definition.serpent?2f:3.3f);
                    seesPlayer=available && distance<(Alert?notice+9f:notice) && Mathf.Abs(head.position.y-eye.y)<11f &&
                       !Physics.Linecast(eye,head.position,1<<GestureTravel.ObstacleLayer,QueryTriggerInteraction.Ignore) &&
                       (!terrain || !terrain.Raycast(new Ray(eye,(head.position-eye).normalized),out _,Vector3.Distance(eye,head.position)-.15f));
                    if(seesPlayer)lastSeen=head.position;
                }
                unseen=seesPlayer?0:unseen+dt;
                if(preyTimer<=0){preyTimer=2;PalEcosystem.ScatterPrey(Position,Alert?11f:6f);}
                float homeDist=Flat(head.position-Home).magnitude;
                if(Alert && (!available || homeDist>leash || unseen>6f)){Enter(Beat.Return);poise=0;}
                else if(!Alert && available && seesPlayer && homeDist<leash-4 && (State!=Beat.Return || Flat(Position-Home).magnitude<leash*.6f))Enter(Beat.Approach);
            }
            switch(State){
                case Beat.Rest:
                    Pose(definition.idle,Mathf.Repeat(age/Mathf.Max(.4f,definition.idle.length),1),dt);
                    if(age>=idleDuration){
                        waypoint++;
                        var heading=Quaternion.Euler(0,waypoint*137.5f,0)*Vector3.forward;
                        roamTarget=Home+heading*patrolRadius;Enter(Beat.Patrol);
                    }break;
                case Beat.Patrol:
                case Beat.Return:
                    var to=Flat((State==Beat.Return?Home:roamTarget)-Position);
                    if(to.magnitude<1.15f || (State==Beat.Patrol && age>12)){idleDuration=2.5f+waypoint%4;Enter(Beat.Rest);}
                    else Travel(to,State==Beat.Return?definition.speed*.78f:definition.speed*.44f,dt);
                    break;
                case Beat.Approach:
                    if(!seesPlayer || distance>definition.attackReach*.86f)Travel(Flat(lastSeen-Position),definition.speed,dt);
                    else{
                        facing=Vector3.RotateTowards(facing,dir,dt*3.0f,0);body.rotation=Quaternion.LookRotation(facing);
                        if(Vector3.Dot(facing,dir)>.85f)BeginAttack();
                    }
                    break;
                case Beat.Windup:
                    if(age<wind*.40f){committed=Vector3.RotateTowards(committed,dir,dt*1.35f,0);body.rotation=Quaternion.LookRotation(committed);}
                    Pose(heavy?definition.heavy:definition.strike,.39f*Mathf.SmoothStep(0,1,age/wind),dt);
                    if(age>=wind)Enter(Beat.Swing);
                    break;
                case Beat.Swing:
                    if(heavy && age<swing*.55f)Move(committed,dt*(definition.serpent?3.2f:1.75f));
                    Pose(heavy?definition.heavy:definition.strike,Mathf.Lerp(.39f,.79f,age/swing),dt);
                    if(!applied && age>=impactTime){
                        applied=true;
                        if(distance<=reach && Vector3.Angle(committed,dir)<=halfArc && CanStrikePlayer && available &&
                            Mathf.Abs(head.position.y-body.position.y)<5 &&
                            !Physics.Linecast(body.position+Vector3.up*1.4f,head.position,1<<GestureTravel.ObstacleLayer,QueryTriggerInteraction.Ignore))
                            {LandedHits++;PlayerVitality.TakeHit(heavy?38:24,head.position+head.forward*.7f,font);}
                    }
                    if(age>=swing)Enter(Beat.Recover);
                    break;
                case Beat.Recover:
                    Pose(heavy?definition.heavy:definition.strike,Mathf.Lerp(.79f,1,age/recovery),dt);
                    if(age>=recovery)Enter(Beat.Approach);
                    break;
                case Beat.Stagger:
                    Pose(definition.hurt,age/.64f,dt);if(age>=.64f)Enter(Beat.Approach);
                    break;
                case Beat.Falling:
                    if(definition.death)Pose(definition.death,age/1.9f,dt);
                    else {Pose(definition.hurt,Mathf.Min(.86f,age/.7f),dt); body.rotation=Quaternion.LookRotation(facing)*Quaternion.Euler(0,0,Mathf.SmoothStep(0,77,age/1.55f));}
                    if(age>=8f){ClearBody();Enter(Beat.Absent);}
                    break;
            }
        }

        public bool Hit(Vector3 from,Vector3 to,SpellMix spell,float multiplier,out Vector3 point)
        {
            if(!Aim(from,to,.08f*Mathf.Clamp(spell.power,1,3),out point))return false;
            Damage(spell,multiplier,point);return true;
        }

        public bool Aim(Vector3 from,Vector3 to,float padding,out Vector3 point)
        {
            point=to;if(!Alive)return false;
            float nearest=float.PositiveInfinity;var segment=to-from;float length=segment.magnitude;
            Vector3 unit=length>.00001f?segment/length:Vector3.forward;
            for(int i=0;i<volumes.Count;i++){
                var offset=volumes[i].position-from;float along=Vector3.Dot(offset,unit);
                float radius=radii[i]+padding;
                float disc=radius*radius-(offset.sqrMagnitude-along*along);
                if(disc<0)continue;
                float h=Mathf.Sqrt(disc);float entry=Mathf.Max(0,along-h);
                if(along+h>=0 && entry<=length && entry<nearest)nearest=entry;
            }
            if(float.IsInfinity(nearest))return false;
            point=from+unit*nearest;return true;
        }

        public void AreaHit(Vector3 center,float radius,SpellMix spell,float multiplier)
        {
            if(!Alive)return;
            for(int i=0;i<volumes.Count;i++)if(Vector3.Distance(center,volumes[i].position)<=radius+radii[i]){
                Damage(spell,multiplier,volumes[i].position);return;
            }
        }

        void Damage(SpellMix spell,float multiplier,Vector3 point)
        {
            float opening=State==Beat.Recover?1.55f:1;
            int damage=Mathf.RoundToInt((8+6*Mathf.Clamp(spell.power,1,3))*Mathf.Clamp(multiplier,.5f,5)*opening);
            BossHp=Mathf.Max(0,BossHp-damage);poise+=damage;poiseClock=0;
            flash.SetColor("_BaseColor",new Color(1,.66f,.46f));foreach(var r in renderers)r.SetPropertyBlock(flash);flashTime=.12f;
            if(font)DamagePopup.Spawn(point+Vector3.up*.22f,"-"+damage,opening>1?Color.yellow:Color.white,font,opening>1);
            bool unalerted=!Alert;
            if(BossHp==0){
                Enter(Beat.Falling);respawnIn=RespawnDelay;
                if(Application.isPlaying){PlayerPrefs.SetString(saveKey,(DateTimeOffset.UtcNow.ToUnixTimeSeconds()+(long)RespawnDelay).ToString());PlayerPrefs.Save();}
            }
            else if(poise>=(definition.serpent?36:52) && State!=Beat.Swing && State!=Beat.Stagger){poise=0;Enter(Beat.Stagger);}
            else if(unalerted && playerAvailable){lastSeen=head.position;unseen=0;Enter(Beat.Approach);}
            if(Application.isPlaying && hurtSound && nextVoice<=0){voice.PlayOneShot(hurtSound,.64f);nextVoice=.75f;}
        }

        void ClearBody()
        {
            if(graph.IsValid())graph.Destroy();
            if(body){body.gameObject.SetActive(false);if(Application.isPlaying)Destroy(body.gameObject);else DestroyImmediate(body.gameObject);}
            body=null;volumes.Clear();radii.Clear();tracks=new AnimationClipPlayable[2];
        }
        void OnDestroy(){ClearBody();}
    }
}
