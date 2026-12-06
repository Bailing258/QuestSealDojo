using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    public sealed class SpellFlow : MonoBehaviour
    {
        public enum Stage { Charge, Flight, Impact }
        static Mesh strips;
        static Material material;
        static readonly int FlowId=Shader.PropertyToID("_Flow");
        static readonly int InkId=Shader.PropertyToID("_Ink");
        static readonly int LightId=Shader.PropertyToID("_Light");
        MeshRenderer surface;
        MaterialPropertyBlock properties;
        Stage stage;
        SpellMedium medium;
        int family, element, field;
        bool worldEmitter;
        Light practical;
        static readonly int source=Shader.PropertyToID("_DojoFlameSource");
        public void EnableWandLighting(){worldEmitter=true;}
        public void HideWandCharge()
        {
            Extinguish();
            gameObject.SetActive(false);
        }
        void OnDisable(){Extinguish();}
        void Extinguish()
        {
            if(worldEmitter)Shader.SetGlobalVector(source,Vector4.zero);
            if(practical)practical.enabled=false;
        }
        void Illuminate(float time,float strength)
        {
            if(!worldEmitter)return;
            if((field==0 && family!=0 && !SpellMatter.Supports(element)) || strength<.012f){Extinguish();return;}
            if(!practical)
            {
                var lamp=new GameObject("Flame spill");lamp.transform.SetParent(transform,false);
                practical=lamp.AddComponent<Light>();practical.type=LightType.Point;
                practical.color=new Color(1,.61f,.32f);practical.range=1.7f;practical.shadows=LightShadows.None;
            }
            var tip=transform.position;float scale=transform.lossyScale.x;
            var pos=tip+(transform.forward*1.47f+Vector3.up*.68f)*scale;
            Color color=field!=0?FieldMagic.LightColor(field):SpellMatter.LightColor(element);
            practical.color=color;
            Shader.SetGlobalColor("_DojoMatterColor",color);
            float flicker=1+.085f*Mathf.Sin(time*11.3f)+.052f*Mathf.Sin(time*19.7f)+.028f*Mathf.Cos(time*29.1f);
            float energy=strength*(element==4?flicker:element==12?.83f+.16f*Mathf.Sin(time*18):.69f);
            var forward=transform.forward;
            Shader.SetGlobalVector("_DojoNib",new Vector4(tip.x,tip.y,tip.z,scale));
            Shader.SetGlobalVector("_DojoDraught",new Vector4(forward.x,forward.y,forward.z,time));
            practical.transform.position=pos;practical.enabled=true;practical.intensity=1.25f*energy;
            Shader.SetGlobalVector(source,new Vector4(pos.x,pos.y,pos.z,energy));
        }
        public static SpellFlow Create(Transform parent, Stage stage, int element,int field=0)
        {
            var node=new GameObject(stage+" currents");
            node.transform.SetParent(parent,false);
            var flow=node.AddComponent<SpellFlow>();
            flow.stage=stage;
            // The bolt head has a uniform scale independent of its variable-length wake.
            flow.medium=new SpellMedium(stage==Stage.Flight ? parent : node.transform,stage);
            if(!strips) strips=BuildStrips();
            if(!material)
            {
                material=new Material(Resources.Load<Shader>("ElementalVfx/SpellFlow")){hideFlags=HideFlags.DontSave};
                material.SetTexture("_Noise",Resources.Load<Texture2D>("ElementalVfx/FlowGrain"));
            }
            node.AddComponent<MeshFilter>().sharedMesh=strips;
            flow.surface=node.AddComponent<MeshRenderer>();
            flow.surface.sharedMaterial=material;
            flow.surface.shadowCastingMode=ShadowCastingMode.Off;
            flow.surface.receiveShadows=false;
            flow.surface.lightProbeUsage=LightProbeUsage.Off;
            flow.properties=new MaterialPropertyBlock();
            flow.SetElement(element,field);
            flow.Sample(0,0);
            return flow;
        }
        public void SetElement(int value,int selectedField=0)
        {
            value=Mathf.Clamp(value,1,16);
            if(value==element && field==selectedField)return;
            element=value;field=selectedField;
            medium.Set(value,field);
            switch(value)
            {
                case 4: case 8: case 9: case 11: family=0;break;
                case 2: case 6: case 15: family=1;break;
                case 3: case 7: family=2;break;
                case 12: case 14: family=3;break;
                case 1: case 10: family=4;break;
                default: family=5;break;
            }
            Color ink=SpellVfxCatalog.ElementColor(value);
            Color light=Color.Lerp(ink,Color.white,.70f);
            if(value==4 || value==9){ink=new Color(.93f,.12f,.023f);light=new Color(1,.82f,.40f);}
            if(value==2){ink=new Color(.12f,.32f,.37f);light=new Color(.73f,.89f,.90f);}
            if(value==3){ink=new Color(.19f,.34f,.33f);light=new Color(.80f,.89f,.84f);}
            if(value==12){ink=new Color(.31f,.13f,.80f);light=new Color(.78f,.91f,1);}
            properties.SetColor(InkId,ink);properties.SetColor(LightId,light);
        }
        internal static string MotionText(int element)
        {
            switch(element)
            {
                case 4: case 8: case 9: case 11: return "命中后，火舌向外翻卷，余烬沿热流升起。";
                case 2: case 6: case 15: return "流束从中心溅起，越过浪尖后回落。";
                case 3: case 7: return "气流贴地起旋，边缘的细丝随旋风升高。";
                case 12: case 14: return "电弧自上而下分批落地，每次改变分岔。";
                case 10: return "冰晶破土，霜纹从晶根向外蔓延。";
                case 1: return "裂纹沿地表放射，细碎岩屑随后扬起。";
                default: return "星屑从外圈沿弧线流入中心，光核最后熄灭。";
            }
        }
        public void Sample(float playhead,float strength,bool showCore=true)
        {
            Illuminate(playhead,strength);
            medium.Sample(playhead,showCore?Mathf.Clamp01(strength):0);
            if(field!=0){surface.enabled=false;return;}
            if(SpellMatter.Supports(element))
            {
                if(stage==Stage.Charge)strength=0;
                else strength*=stage==Stage.Flight?.15f:element==4?.14f:0f;
            }
            surface.enabled=strength>.002f && !(family==0 && stage==Stage.Charge);
            if(!surface.enabled)return;
            properties.SetVector(FlowId,new Vector4((float)stage,family,playhead,Mathf.Clamp01(strength)));
            surface.SetPropertyBlock(properties);
        }
        static Mesh BuildStrips()
        {
            const int bands=24,segments=24;
            var points=new Vector3[bands*(segments+1)*2];
            var data=new System.Collections.Generic.List<Vector4>(points.Length);
            var indices=new int[bands*segments*6];
            int index=0;
            for(int band=0;band<bands;band++)
            {
                float seed=Mathf.Repeat(.173f+band*.618034f,1);
                for(int j=0;j<=segments;j++)
                {
                    int k=data.Count;
                    float u=(float)j/segments;
                    data.Add(new Vector4(u,-1,band,seed));data.Add(new Vector4(u,1,band,seed));
                    if(j==segments)continue;
                    indices[index++]=k;indices[index++]=k+2;indices[index++]=k+1;
                    indices[index++]=k+1;indices[index++]=k+2;indices[index++]=k+3;
                }
            }
            var mesh=new Mesh{name="Element current strips",hideFlags=HideFlags.DontSave};
            mesh.vertices=points;mesh.SetUVs(0,data);mesh.triangles=indices;
            mesh.bounds=new Bounds(new Vector3(0,.15f,-.65f),new Vector3(4.4f,5.8f,7.6f));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
