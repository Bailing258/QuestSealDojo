using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    public sealed class GiantHunt : MonoBehaviour
    {
        public static GiantHunt Active {get;private set;}
        readonly List<WildGiant> residents=new List<WildGiant>(2);
        public IReadOnlyList<WildGiant> Residents=>residents;
        public bool Paused {get;set;}
        public bool ExplorerPresent {get;set;}=true;
        public bool NeedsRespawn {get;private set;}
        public bool Threatened {get;private set;}
        public string Status {get;private set;}="";
        Transform player;
        float sinceDodge=2,downTime;
        int statusTick;
        public void Populate(Transform head,Collider terrain,Font font)
        {
            if(player || !head || !terrain)return;
            player=head;Active=this;
            // These are world positions relative to the castle overlook, not to the current player.
            var castle=Quaternion.Euler(0,42,0);
            Add("Asmodeus",castle*new Vector3(16,0,34),terrain,font);
            Add("Svalt",castle*new Vector3(-17,0,40),terrain,font);
        }

        void Add(string species,Vector3 den,Collider terrain,Font font)
        {
            var def=Resources.Load<GiantBossDefinition>("GiantHunt/"+species);
            if(!def || !def.model){Debug.LogError("Missing wild giant "+species);return;}
            for(int i=0;i<33;i++){
                var sample=den+Quaternion.Euler(0,(i%8)*45,0)*Vector3.forward*(i==0?0:2.5f*(1+(i-1)/8));
                var ray=new Ray(sample+Vector3.up*100,Vector3.down);
                if(!terrain.Raycast(ray,out var hit,220)||hit.normal.y<.66f ||
                   Physics.CheckCapsule(hit.point+Vector3.up*1.5f,hit.point+Vector3.up*3,1f,1<<GestureTravel.ObstacleLayer,QueryTriggerInteraction.Ignore))continue;
                var resident=new GameObject(species+" habitat").AddComponent<WildGiant>();
                resident.transform.SetParent(transform,false);resident.Settle(def,hit.point,player,terrain,font);residents.Add(resident);return;
            }
            Debug.LogError("No walkable den for "+species+" at "+den);
        }

        public void Step(float dt)
        {
            if(!player || Paused || dt<=0)return;
            sinceDodge+=dt;
            bool alive=PlayerVitality.Hp>0 && !NeedsRespawn;
            if(!alive){downTime+=dt;if(downTime>=3)NeedsRespawn=true;}
            bool any=false;
            foreach(var giant in residents){
                giant.CanStrikePlayer=sinceDodge>.34f;
                giant.Step(dt,alive && ExplorerPresent);any|=giant.Alert;
            }
            Threatened=any;
            PlayerVitality.WildThreat(any || !alive);
            if(!alive){Status="倒下了 · 正在返回王城观景台";return;}
            if(++statusTick>=9){
                statusTick=0;Status="";
                foreach(var giant in residents)if(giant.Alert)Status+=(Status==""?"":"　·　")+giant.Title+" "+giant.BossHp+"/"+giant.MaxBossHp;
            }
        }

        public void RevivePlayer()
        {
            downTime=0;NeedsRespawn=false;Status="";sinceDodge=2;PlayerVitality.Revive();
        }
        public bool Dodge()
        {
            if(Paused || PlayerVitality.Hp<=0 || sinceDodge<1.1f)return false;
            sinceDodge=0;return true;
        }
        WildGiant Nearest(Vector3 from,Vector3 to,float padding,out Vector3 contact)
        {
            contact=to;float best=float.PositiveInfinity;WildGiant target=null;
            if(Paused || PlayerVitality.Hp<=0)return null;
            foreach(var giant in residents)if(giant.Aim(from,to,padding,out var point)){
                float d=(point-from).sqrMagnitude;if(d<best){best=d;contact=point;target=giant;}
            }
            return target;
        }
        public bool Aim(Vector3 from,Vector3 to,float padding,out Vector3 point)=>Nearest(from,to,padding,out point)!=null;
        public bool Hit(Vector3 from,Vector3 to,SpellMix spell,float multiplier,out Vector3 point)
        {
            var giant=Nearest(from,to,.08f*Mathf.Clamp(spell.power,1,3),out point);
            return giant && giant.Hit(from,to,spell,multiplier,out point);
        }
        public void AreaHit(Vector3 center,float radius,SpellMix spell,float multiplier)
        {
            if(Paused || PlayerVitality.Hp<=0)return;
            foreach(var giant in residents)giant.AreaHit(center,radius,spell,multiplier);
        }
        void OnDisable(){if(Active==this){Active=null;PlayerVitality.WildThreat(false);}foreach(var r in residents)if(r)r.gameObject.SetActive(false);}
        void OnEnable(){if(player){Active=this;foreach(var r in residents)if(r)r.gameObject.SetActive(true);}}
    }
}
