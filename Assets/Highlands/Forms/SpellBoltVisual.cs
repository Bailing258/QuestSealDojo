using UnityEngine;

namespace QuestSealDojo
{
    public sealed class SpellBoltVisual : MonoBehaviour
    {
        SpellFlow wake;
        MeshRenderer spark;
        Camera eye;
        int power;
        bool hasMatter;
        float timeAtHit,tailAge;
        bool released;
        public static SpellBoltVisual Create(Transform host,int element,int power,int field=0)
        {
            var node=new GameObject("Traveling spell");
            node.transform.SetParent(host,false);
            var bolt=node.AddComponent<SpellBoltVisual>();
            bolt.power=power;bolt.hasMatter=field!=0 || SpellMatter.Supports(element);
            bolt.eye=Camera.main;
            bolt.wake=SpellFlow.Create(node.transform,SpellFlow.Stage.Flight,element,field);
            bolt.spark=ElementalArt.Sheet(node.transform,"Hot tip",ElementalArt.Surface("Spark"));
            var block=new MaterialPropertyBlock();
            var hot=SpellVfxCatalog.ElementColor(element);
            if(element==4 || element==8 || element==9 || element==11 || element==2 || element==15 || element==3 || element==7 || element==10)hot.a=.13f;
            block.SetColor(ElementalArt.Tone,hot);
            block.SetFloat(ElementalArt.Mix,.73f);
            bolt.spark.SetPropertyBlock(block);
            bolt.Sample(0,0);
            return bolt;
        }
        public void Sample(float secs,float distance,float alpha=1)
        {
            float radius=.17f+.035f*power;
            wake.transform.localScale=new Vector3(radius,radius,Mathf.Clamp(distance*.25f,.012f,.49f));
            wake.Sample(secs,alpha,!released);
            spark.enabled=!released && !hasMatter;
            spark.transform.localScale=Vector3.one*(radius*(1.13f+.12f*Mathf.Sin(secs*17)));
            if(!eye)eye=Camera.main;
            ElementalArt.Face(spark.transform,eye);
        }
        public void LeaveAfterimage(float secs,Vector3 point)
        {
            if(hasMatter){gameObject.SetActive(false);return;}
            transform.SetParent(null,true);
            transform.position=point;
            timeAtHit=secs;released=true;
            spark.enabled=false;
        }
        void LateUpdate()
        {
            if(!released)return;
            tailAge+=Time.deltaTime;
            float remaining=1-Mathf.Clamp01(tailAge/.19f);
            Sample(timeAtHit+tailAge,1.7f*remaining,remaining);
            if(remaining<=0)Destroy(gameObject);
        }
    }
}
