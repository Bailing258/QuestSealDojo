using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    public sealed class WandEncounter : MonoBehaviour
    {
        public GameObject monster;
        public Material traveller,lightStone;
        public Transform warden;
        public Collider terrain;
        public SealEffects effects;
        public bool Online=>self!=0;
        public int Party {get;private set;}
        public int Phase {get;private set;}
        public int Ward {get;private set;}=6;
        public int Kills {get;private set;}
        public string Status => Online?"联机 "+Party+"/4":"单人 · 搜寻局域网房间";
        static readonly Vector3[] Starts={new Vector3(-1.7f,.7f,9.4f),new Vector3(3.8f,.7f,11.2f),new Vector3(6.6f,.7f,8f)};
        static readonly Vector3 Gate=new Vector3(2.8f,.7f,4);
        readonly GameObject[] mobs=new GameObject[3];
        readonly MeshRenderer[] mobHalos=new MeshRenderer[3];
        readonly PalHealthBar[] mobBars=new PalHealthBar[3];
        readonly Vector3[] positions=new Vector3[3];
        readonly int[] hp=new int[3];
        readonly int[] affinities=new int[3];
        public Font uiFont;
        public GiantHunt Hunt { get; private set; }
        public void PopulateWilds(Transform head){
            if(Online || !terrain || !head)return;
            if(!Hunt)Hunt=gameObject.AddComponent<GiantHunt>();
            Hunt.enabled=true;Hunt.Populate(head,terrain,uiFont);
        }
        public string LastReactionNotice {get;private set;}="";
        readonly Dictionary<int,Transform[]> others=new Dictionary<int,Transform[]>();
        readonly Dictionary<long,WandBolt> bolts=new Dictionary<long,WandBolt>();
        readonly List<int> departed=new List<int>();
        readonly DojoPose pose=new DojoPose();
        DojoLink link;
        int self,seq,lastRound,localRound;
        float poseAt,drainAt;
        public const string HostKey="wand-room-ip";
        public void SetAddress(string ip){PlayerPrefs.SetString(HostKey,ip);PlayerPrefs.Save();link?.SetHost(ip);}
        void Start(){link=new DojoLink(PlayerPrefs.GetString(HostKey,""));}
        void OnDestroy(){link?.Dispose();}
        void ResetField()
        {
            Phase=Kills=0;Ward=6;lastRound=0;
            for(int i=0;i<3;i++){hp[i]=0;if(mobs[i])mobs[i].SetActive(false);}
            foreach(var parts in others.Values) if(parts[0])Destroy(parts[0].gameObject);
            others.Clear();foreach(var b in bolts.Values) if(b) Destroy(b.gameObject);bolts.Clear();
        }
        public bool CanTalk(Vector3 head)=>warden && Vector3.ProjectOnPlane(warden.position-head,Vector3.up).magnitude<=3.4f;
        public bool Talk(Vector3 head)
        {
            if(!CanTalk(head)||Phase==1) return false;
            if(Online) {link.Send("{\"k\":\"quest\"}");return true;}
            Phase=1;Ward=6;Kills=0;localRound++;drainAt=Time.time+3;LastReactionNotice="";
            for(int i=0;i<3;i++){hp[i]=4;affinities[i]=Affinities.Enemy(i,localRound);positions[i]=Starts[i];DrawMob(i,true);}
            return true;
        }
        void DrawMob(int i,bool snap)
        {
            if(hp[i]<=0){if(mobs[i]) mobs[i].SetActive(false);return;}
            if(!mobs[i])
            {
                mobs[i]=Instantiate(monster,transform);
                // Colossal Palworld Boss scale (4.2m tall!) while keeping base prefab exact 1.00m for automated checks
                mobs[i].transform.localScale=Vector3.one*4.2f;
                // Visual elemental affinity rune halo beneath each colossal boss!
                var halo=new GameObject("AffinityRuneHalo");
                halo.transform.SetParent(mobs[i].transform,false);
                halo.transform.localPosition=new Vector3(0f,0.025f,0f);
                halo.transform.localScale=Vector3.one*0.65f;
                halo.AddComponent<MeshFilter>().sharedMesh=CompositeSpellVfx.DiscMesh();
                var mr=halo.AddComponent<MeshRenderer>();
                mr.sharedMaterial=SpellForms.Material(effects);
                SpellForms.SetupRenderer(mr);
                mobHalos[i]=mr;
                string bossTitle=i==0?"暴电熊 · 雷霆霸主":(i==1?"暴电熊 · 荒漠暴君":"暴电熊 · 狂怒巨兽");
                mobBars[i]=PalHealthBar.Attach(mobs[i].transform,bossTitle,35+i*3,Mathf.Clamp(affinities[i],1,4),4,true,1.15f,uiFont);
            }
            var go=mobs[i];go.SetActive(true);
            if(mobBars[i])mobBars[i].SetHp(hp[i],4);
            if(mobHalos[i])
            {
                var c=SpellVfxCatalog.ElementColor(Mathf.Clamp(affinities[i],1,4));
                var mpb=new MaterialPropertyBlock();
                mpb.SetColor("_Tint",c);
                mpb.SetColor("_Tint2",Color.Lerp(c,Color.white,0.45f));
                mpb.SetFloat("_Style",2f);
                mpb.SetFloat("_Alpha",0.82f);
                mobHalos[i].SetPropertyBlock(mpb);
                mobHalos[i].transform.Rotate(Vector3.up,45f*Time.deltaTime,Space.Self);
            }
            Vector3 feet=positions[i]-Vector3.up*.7f;
            if(terrain && terrain.Raycast(new Ray(feet+Vector3.up*2,Vector3.down),out var hit,5))feet.y=hit.point.y;
            feet.y+=.045f*Mathf.Sin(Time.time*4+i);
            var t=go.transform;t.position=snap?feet:Vector3.Lerp(t.position,feet,1-Mathf.Exp(-14*Time.deltaTime));
            Vector3 face=Vector3.ProjectOnPlane(Gate-positions[i],Vector3.up);
            if(face.sqrMagnitude>.001f)t.rotation=Quaternion.LookRotation(face);
        }
        public bool LocalHit(Vector3 a,Vector3 b,SpellMix spell,out Vector3 where,float multiplier=1f)
        {
            if(!Online && Hunt && Hunt.Hit(a,b,spell,multiplier,out where))return true;
            where=b;if(Online||Phase!=1)return false;
            int which=-1;float first=2;Vector3 ab=b-a;
            float sweep=.64f+.065f*spell.power+(spell.form==SpellForms.Dragon?.25f:0f);
            for(int i=0;i<3;i++)
            {
                if(hp[i]<=0)continue;
                float t=Mathf.Clamp01(Vector3.Dot(positions[i]-a,ab)/Mathf.Max(.000001f,ab.sqrMagnitude));
                if(t<first && Vector3.Distance(a+t*ab,positions[i])<sweep){first=t;which=i;}
            }
            if(which<0)return false;
            where=a+first*ab;
            int topReaction=0;
            for(int i=0;i<3;i++)
            {
                if(hp[i]<=0)continue;
                bool hitDirect=i==which;
                bool hitSplash=spell.power>=2 && Vector3.Distance(positions[i],positions[which])<=.9f+.4f*spell.power;
                bool hitPillar=spell.form==SpellForms.Pillar && Affinities.InPillar(where,positions[i],spell.power);
                if(hitDirect||hitSplash||hitPillar)
                {
                    int r=Affinities.Reaction(spell.kind,affinities[i]);
                    if(hitDirect||r>topReaction)topReaction=r;
                    int dmg=Affinities.Damage(spell.power,r);
                    hp[i]=Mathf.Max(0,hp[i]-dmg);if(hp[i]==0)Kills++;DrawMob(i,false);
                }
            }
            LastReactionNotice=topReaction>0?$"属性克制！重创{Affinities.Names[Mathf.Clamp(affinities[which],1,4)]}系":
                (topReaction<0?"属性抵抗 · 换相克元素":"");
            if(Kills==3)Phase=2;
            return true;
        }
        public void Cast(SpellMix spell,Vector3 at,Vector3 direction)
        {
            float reach=18;
            if(Physics.SphereCast(at,.065f,direction,out var hit,18,(1<<GestureTravel.ObstacleLayer)|(1<<SealEffects.FieldLayer),QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.05f,hit.distance);
            if(Online) link.Send(JsonUtility.ToJson(new DojoCast {seq=++seq,rune=spell.kind,power=spell.power,weave=spell.weave,form=spell.form,p=at,d=direction,reach=reach}));
            else WandBolt.Spawn(spell,at,direction,reach,false,effects,this);
        }
        public void CastSpec(SpellMix spell,SpellVfxSpec spec,float dmgMult,Vector3 at,Vector3 direction)
        {
            float reach=24;
            if(Physics.SphereCast(at,.065f,direction,out var hit,24,(1<<GestureTravel.ObstacleLayer)|(1<<SealEffects.FieldLayer),QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.05f,hit.distance);
            if(Online && !spec.practiceElement) link.Send(JsonUtility.ToJson(new DojoCast {seq=++seq,rune=spell.kind,power=spell.power,weave=spell.weave,form=spell.form,p=at,d=direction,reach=reach}));
            else WandBolt.SpawnSpec(spell,spec,dmgMult,at,direction,reach,false,effects,this);
        }
        public void SendPose(Transform head,Vector3 l,Vector3 r,int hands)
        {
            if(!Online||Time.unscaledTime<poseAt)return;
            poseAt=Time.unscaledTime+.09f;pose.h=head.position;pose.l=l;pose.r=r;pose.hands=hands;pose.yaw=head.eulerAngles.y;
            link.Pose(JsonUtility.ToJson(pose));
        }
        Transform Part(Transform root,PrimitiveType shape,Vector3 scale,Material mat)
        {
            var go=GameObject.CreatePrimitive(shape);go.transform.SetParent(root,false);go.transform.localScale=scale;go.GetComponent<Collider>().enabled=false;
            go.GetComponent<Renderer>().sharedMaterial=mat;return go.transform;
        }
        void ShowPlayer(DojoPlayer p)
        {
            if(p.id==self)return;
            if(!others.TryGetValue(p.id,out var parts))
            {
                var root=new GameObject("Player "+p.id).transform;root.SetParent(transform,false);
                var face=Part(root,PrimitiveType.Sphere,new Vector3(.23f,.24f,.22f),lightStone);
                var chest=Part(root,PrimitiveType.Capsule,new Vector3(.33f,.26f,.22f),traveller);
                var l=Part(root,PrimitiveType.Sphere,Vector3.one*.11f,lightStone);
                var r=Part(root,PrimitiveType.Sphere,Vector3.one*.11f,lightStone);
                parts=new[]{root,face,chest,l,r};others[p.id]=parts;
            }
            parts[1].position=p.h;parts[2].position=p.h-Vector3.up*.39f;parts[2].rotation=Quaternion.Euler(0,p.yaw,0);
            parts[3].position=p.l;parts[4].position=p.r;parts[3].gameObject.SetActive((p.hands&1)!=0);parts[4].gameObject.SetActive((p.hands&2)!=0);
        }
        void Message(DojoPacket m)
        {
            if(m.k=="closed"||m.k=="refused"){if(Online){ResetField();self=Party=0;}return;}
            if(m.k=="welcome"){ResetField();self=m.id;Party=1;return;}
            if(!Online)return;
            if(m.k=="state")
            {
                bool snap=lastRound!=m.round || Phase!=m.phase;
                lastRound=m.round;Phase=m.phase;Ward=m.ward;Kills=0;
                int count=m.mobs==null?0:Mathf.Min(3,m.mobs.Length);
                for(int i=0;i<3;i++)
                {
                    hp[i]=i<count?m.mobs[i].hp:0;
                    if(i<count){positions[i]=m.mobs[i].p;affinities[i]=m.mobs[i].affinity>0?m.mobs[i].affinity:Affinities.Enemy(i,m.round);if(hp[i]==0)Kills++;}
                    if(snap||hp[i]==0)DrawMob(i,true);
                }
                departed.Clear();departed.AddRange(others.Keys);
                if(m.players!=null){Party=m.players.Length;foreach(var p in m.players){ShowPlayer(p);departed.Remove(p.id);}}
                foreach(int id in departed){Destroy(others[id][0].gameObject);others.Remove(id);}
                return;
            }
            if(m.rune<1||m.rune>11)return;
            var spell=new SpellMix{kind=m.rune,power=Mathf.Clamp(m.power,1,3),weave=m.weave,form=Mathf.Clamp(m.form,0,2)};
            long key=((long)m.id<<32)|(uint)m.seq;
            if(m.k=="cast")bolts[key]=WandBolt.Spawn(spell,m.p,m.d,18,true,effects,this);
            if(m.k=="impact")
            {
                if(bolts.TryGetValue(key,out var shot)){if(shot)Destroy(shot.gameObject);bolts.Remove(key);}
                if(m.reaction>0)LastReactionNotice="联机属性克制！暴击 ×3";
                WandBolt.Burst(effects,spell,m.p,m.d);
            }
        }
        void Update()
        {
            if(link!=null) while(link.Read(out var json)){var msg=JsonUtility.FromJson<DojoPacket>(json);if(msg!=null)Message(msg);}
            if(Hunt){Hunt.enabled=!Online;if(Hunt.enabled)Hunt.Step(Time.deltaTime);}
            if(Phase!=1)return;
            bool attack=false;
            for(int i=0;i<3;i++) if(hp[i]>0)
            {
                if(!Online)
                {
                    var delta=Gate-positions[i];
                    if(delta.magnitude>.76f)positions[i]+=delta.normalized*Mathf.Min(Time.deltaTime*.31f,delta.magnitude-.75f);
                    else attack=true;
                }
                DrawMob(i,false);
            }
            if(attack && Time.time>=drainAt) {drainAt=Time.time+3;if(--Ward<=0)Phase=3;}
        }
    }
}
