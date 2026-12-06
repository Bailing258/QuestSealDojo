using UnityEngine;

namespace QuestSealDojo
{
    // One independently sampled material layer for a charge, projectile or impact.
    internal sealed class SpellMedium
    {
        readonly Transform host;
        readonly SpellFlow.Stage stage;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        static readonly int state=Shader.PropertyToID("_State");
        MeshRenderer layer;
        WandFlame flame;
        SpellMatter matter;
        FieldMagic field;
        int selected;
        int activeElement;
        Camera eye;
        int family=-1;
        public SpellMedium(Transform host,SpellFlow.Stage stage) {this.host=host;this.stage=stage;}
        static int Kind(int e)
        {
            switch(e)
            {
                case 4:case 8:case 9:case 11:return 0;
                case 2:case 15:return 1;
                case 3:case 7:return 2;
                case 10:return 3;
                default:return 4;
            }
        }
        public void Set(int element,int named=0)
        {
            int next=Kind(element);
            if(element==activeElement && named==selected)return;
            if(named==0 && selected==0 && next==family && !SpellMatter.Supports(element) && !SpellMatter.Supports(activeElement)){activeElement=element;return;}
            selected=named;activeElement=element;
            if(field!=null){field.Remove();field=null;}
            if(matter!=null){matter.Remove();matter=null;}
            family=next;
            if(layer){layer.gameObject.SetActive(false);SpellForms.DestroyObject(layer.gameObject);layer=null;}
            if(flame!=null){flame.Renderer.enabled=false;SpellForms.DestroyObject(flame.Renderer.gameObject);flame=null;}
            block.Clear();
            if(named!=0){field=new FieldMagic(host,named,stage);return;}
            bool impact=stage==SpellFlow.Stage.Impact;
            if(impact && SpellMatter.Supports(element))return;
            if(!impact && SpellMatter.Supports(element)){matter=new SpellMatter(host,element,stage);return;}
            if(family==0 && !impact)
            {
                flame=new WandFlame(host,stage==SpellFlow.Stage.Flight);
                return;
            }
            if(family==4 || (family==3 && impact))return;
            if(family==1 || family==3)layer=SpellLiquid.Create(host,impact);
            else
            {
                string atlas=family==0 ? (impact?"MistRoll":"PyreCore") : (impact?"MistColumn":"MistRoll");
                layer=ElementalArt.Sheet(host,atlas,ElementalArt.Surface(atlas));
            }
        }
        public void Sample(float t,float strength)
        {
            if(field!=null){field.Sample(t,strength);return;}
            if(matter!=null){matter.Sample(t,strength);return;}
            if(flame!=null){flame.Sample(t,strength);return;}
            if(!layer)return;
            bool impact=stage==SpellFlow.Stage.Impact,flight=stage==SpellFlow.Stage.Flight;
            float envelope=impact ? Mathf.SmoothStep(0,1,t/.13f)*(1-Mathf.SmoothStep(0,1,(t-.58f)/.42f)) : 1;
            float alpha=strength*envelope;
            bool active=alpha>.012f;
            if(layer.gameObject.activeSelf!=active)layer.gameObject.SetActive(active);
            if(!active)return;
            var tr=layer.transform;
            if(family==1 || family==3)
            {
                if(impact)
                {
                    float radius=Mathf.Lerp(.24f,1.20f,Mathf.SmoothStep(0,1,t/.88f));
                    float height=.08f+.76f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.85f));
                    tr.localScale=new Vector3(radius,height,radius);
                }
                else
                {
                    tr.localPosition=Vector3.forward*(flight?0:1.26f);
                    tr.localScale=Vector3.one*(flight?.24f:1.05f)*Mathf.Lerp(.48f,1,alpha);
                }
                block.SetVector(state,new Vector4(family==3?2:impact?1:0,t,alpha,0));
            }
            else
            {
                if(!eye)eye=Camera.main;
                float size=impact ? (family==0?1.55f:2.02f)*Mathf.Lerp(.68f,1.40f,t) : flight?.36f:1.60f;
                tr.localPosition=impact?Vector3.up*(family==0?.44f+.80f*t:.53f+.28f*t):Vector3.forward*(flight?0:1.26f);
                tr.localScale=new Vector3(size,impact&&family==2?size*1.23f:size,size)*Mathf.Lerp(impact?.90f:.54f,1,alpha);
                ElementalArt.Face(tr,eye);
                float phase=Mathf.Repeat(t*(impact?.84f:family==0?.62f:.41f)+.11f,1)*64;
                int first=Mathf.FloorToInt(phase);
                block.SetVector(ElementalArt.Frame,new Vector4(first,(first+1)%64,phase-first,2));
                float opacity=family==0?(impact?.52f:1f):(impact?.96f:.87f);
                block.SetColor(ElementalArt.Tone,new Color(1,1,1,opacity*alpha));
            }
            layer.SetPropertyBlock(block);
        }
    }
}
