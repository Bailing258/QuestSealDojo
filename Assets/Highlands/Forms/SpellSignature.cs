using UnityEngine;

namespace QuestSealDojo
{
    internal sealed class SpellSignature
    {
        readonly int element;
        readonly float scale;
        readonly MeshRenderer[] pieces;
        readonly MaterialPropertyBlock state=new MaterialPropertyBlock();
        Camera eye;

        public static bool Supports(SpellVfxSpec spell)
        {
            if(spell.secondaryForm>=0 || spell.chainMod!=(int)SpellChainMod.Pure)return false;
            var form=(SpellFormKind)spell.primaryForm;
            return spell.primaryElement==4&&form==SpellFormKind.MeteorRain ||
                   spell.primaryElement==2&&form==SpellFormKind.Pillar ||
                   spell.primaryElement==3&&form==SpellFormKind.CrescentBlade;
        }
        public SpellSignature(Transform parent,SpellVfxSpec spell,bool flight)
        {
            element=spell.primaryElement;
            scale=spell.scale;
            // The projectile already owns the burning, refracting or mist-wrapped head.
            pieces=new MeshRenderer[flight?0:element==3?2:3];
            for(int i=0;i<pieces.Length;i++)
            {
                if(element==4)
                    pieces[i]=ElementalArt.Sheet(parent,"Rolling flame "+i,ElementalArt.Surface("FlameTongue"));
                else if(element==2)pieces[i]=SpellLiquid.Create(parent,false);
                else
                {
                    var go=new GameObject("Compressed air edge "+i);
                    go.transform.SetParent(parent,false);
                    go.AddComponent<MeshFilter>().sharedMesh=CompositeSpellVfx.CrescentBladeMesh();
                    var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=SpellLiquid.Material;
                    mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    go.AddComponent<SpellRefractionView>();pieces[i]=mr;
                }
            }
        }
        public void Sample(float seconds,float fade)
        {
            if(!eye)eye=Camera.main;
            for(int i=0;i<pieces.Length;i++)
            {
                float phase=Mathf.Clamp01((seconds-.065f*i)/(element==4?1.03f:.88f));
                float envelope=Mathf.SmoothStep(0,1,phase/.14f)*(1-Mathf.SmoothStep(0,1,(phase-.46f)/.54f))*fade;
                var piece=pieces[i];var tr=piece.transform;
                bool visible=envelope>.008f;
                if(tr.gameObject.activeSelf!=visible)tr.gameObject.SetActive(visible);
                if(!visible)continue;
                float angle=i*2.40f+.43f;
                var radial=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                if(element==4)
                {
                    float w=(i==0?.77f:.59f)*scale;
                    float h=w*(1.55f+.72f*envelope);
                    tr.localPosition=radial*(.24f+phase*.22f)*scale+Vector3.up*(h*.43f);
                    tr.localScale=new Vector3(w,h,1)*Mathf.Lerp(.62f,1,envelope);
                    ElementalArt.Face(tr,eye);
                    float frame=Mathf.Repeat(phase*47+i*19,64);
                    int first=Mathf.FloorToInt(frame);
                    state.SetVector(ElementalArt.Frame,new Vector4(first,(first+1)%64,frame-first,2));
                    state.SetColor(ElementalArt.Tone,new Color(1,1,1,envelope*.92f));
                }
                else if(element==2)
                {
                    float crest=Mathf.Sin(Mathf.PI*phase);
                    tr.localPosition=radial*((.08f+.48f*phase)*scale)+Vector3.up*(.12f+crest*(.9f-i*.16f))*scale;
                    tr.localScale=new Vector3(.14f+.09f*crest,.25f+.60f*crest,.18f)*scale;
                    tr.localRotation=Quaternion.FromToRotation(Vector3.up,(Vector3.up*(1.1f-1.8f*phase)+radial*.52f).normalized);
                    state.SetVector("_State",new Vector4(0,seconds+i*.71f,envelope,0));
                }
                else
                {
                    tr.localPosition=Vector3.up*(.22f+phase*(1.1f+i*.13f))*scale;
                    tr.localRotation=Quaternion.Euler(21f+i*35,phase*(i==0?245:-214)+i*171,18-i*37);
                    tr.localScale=Vector3.one*(.60f+phase*.37f)*scale;
                    state.SetVector("_State",new Vector4(3,seconds,envelope,0));
                }
                piece.SetPropertyBlock(state);
            }
        }
    }
}
