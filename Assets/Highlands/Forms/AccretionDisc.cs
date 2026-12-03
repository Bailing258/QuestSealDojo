using UnityEngine;

namespace QuestSealDojo
{
    public sealed class AccretionDisc : MonoBehaviour
    {
        MeshRenderer disk,arc;
        MaterialPropertyBlock diskProperties;
        static readonly int ShearId=Shader.PropertyToID("_Shear");
        readonly Transform[] dust=new Transform[6];
        Camera viewer;
        float clock;
        static Material coreMaterial;

        internal static AccretionDisc Create(Transform parent)
        {
            var root=new GameObject("Accretion disk");
            root.transform.SetParent(parent,false);
            root.transform.localPosition=Vector3.up*4.6f;
            var fx=root.AddComponent<AccretionDisc>();
            var horizon=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            horizon.name="Event horizon";
            horizon.GetComponent<Collider>().enabled=false;
            horizon.transform.SetParent(root.transform,false);
            horizon.transform.localScale=Vector3.one*2.55f;
            if (!coreMaterial)
            {
                coreMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")) {hideFlags=HideFlags.DontSave};
                coreMaterial.SetColor("_BaseColor",new Color(.009f,.004f,.018f));
            }
            horizon.GetComponent<MeshRenderer>().sharedMaterial=coreMaterial;
            fx.disk=ElementalArt.Sheet(root.transform,"Plasma filaments",ElementalArt.Surface("Accretion"));
            fx.disk.transform.localScale=Vector3.one*10.8f;
            fx.diskProperties=new MaterialPropertyBlock();
            fx.arc=ElementalArt.Sheet(root.transform,"Lensed starlight",ElementalArt.Surface("PhotonArc"));
            fx.arc.transform.localScale=Vector3.one*5.22f;
            var dustTone=new MaterialPropertyBlock();
            dustTone.SetColor(ElementalArt.Tone,new Color(1f,.63f,.35f,.68f));
            dustTone.SetFloat(ElementalArt.Mix,1);
            for(int i=0;i<fx.dust.Length;i++)
            {
                var glint=ElementalArt.Sheet(root.transform,"Infall",ElementalArt.Surface("Spark"));
                glint.SetPropertyBlock(dustTone);
                fx.dust[i]=glint.transform;
            }
            fx.viewer=Camera.main;
            fx.Sample(0);
            return fx;
        }

        void LateUpdate()
        {
            clock+=Time.deltaTime;
            Sample(clock);
        }

        internal void Sample(float t)
        {
            if (!viewer) viewer=Camera.main;
            ElementalArt.Face(arc.transform,viewer);
            arc.transform.Rotate(0,0,-14,Space.Self);
            disk.transform.localRotation=Quaternion.Euler(73,0,14);
            diskProperties.SetVector(ShearId,new Vector4(t*3.2f,1,0,0));
            disk.SetPropertyBlock(diskProperties);
            for(int i=0;i<dust.Length;i++)
            {
                float phase=Mathf.Repeat(i*.17f+t*.19f,1);
                float radius=Mathf.Lerp(5.3f,1.5f,phase);
                float a=i*2.4f+phase*3.5f;
                dust[i].localPosition=Quaternion.Euler(73,0,14)*new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,.23f*Mathf.Sin(a*2));
                dust[i].localScale=Vector3.one*(.045f+.17f*Mathf.Sin(phase*Mathf.PI));
                ElementalArt.Face(dust[i],viewer);
            }
        }
    }
}
