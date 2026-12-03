using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    internal static class ElementalArt
    {
        internal static readonly int Frame = Shader.PropertyToID("_Frame");
        internal static readonly int Tone = Shader.PropertyToID("_Tone");
        internal static readonly int Mix = Shader.PropertyToID("_Mix");
        internal static readonly int Contact = Shader.PropertyToID("_Contact");
        internal static readonly int Viewer = Shader.PropertyToID("_Viewer");
        const string Folder = "ElementalVfx/";
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static Mesh quad;

        internal static Material Surface(string texture)
        {
            if (materials.TryGetValue(texture, out var existing) && existing) return existing;
            var mat = new Material(Resources.Load<Shader>(Folder+"ElementalSurface"));
            mat.name = texture;
            mat.hideFlags = HideFlags.DontSave;
            mat.mainTexture = Resources.Load<Texture2D>(Folder+texture);
            materials[texture] = mat;
            return mat;
        }

        internal static MeshRenderer Sheet(Transform parent, string name, Material material)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent,false);
            if (!quad)
            {
                quad = new Mesh { name="Elemental sheet", hideFlags=HideFlags.DontSave };
                // Rows let the lower part of a grounded blast follow the floor in perspective.
                const int rows=16;
                var vertices=new Vector3[(rows+1)*2];
                var uv=new Vector2[vertices.Length];
                var colors=new Color[vertices.Length];
                var triangles=new int[rows*6];
                for(int row=0;row<=rows;row++)
                {
                    float y=(float)row/rows;
                    int j=row*2;
                    vertices[j]=new Vector3(-.5f,y-.5f);vertices[j+1]=new Vector3(.5f,y-.5f);
                    uv[j]=new Vector2(0,y);uv[j+1]=new Vector2(1,y);
                    colors[j]=colors[j+1]=Color.white;
                    if(row==rows) break;
                    int t=row*6;
                    triangles[t]=j;triangles[t+1]=j+2;triangles[t+2]=j+1;
                    triangles[t+3]=j+1;triangles[t+4]=j+2;triangles[t+5]=j+3;
                }
                quad.vertices=vertices;quad.uv=uv;quad.colors=colors;quad.triangles=triangles;
                quad.RecalculateBounds();
            }
            child.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        internal static void Face(Transform sheet, Camera viewer)
        {
            if (!viewer) return;
            var dir = sheet.position-viewer.transform.position;
            if (dir.sqrMagnitude > .0001f)
                sheet.rotation = Quaternion.LookRotation(dir, viewer.transform.up);
        }

        internal static void AttachTrail(Transform bolt, int element, int power)
        {
            var go=new GameObject("Element ribbon");
            go.transform.SetParent(bolt,false);
            var trail=go.AddComponent<TrailRenderer>();
            bool filament=element==12 || element==5 || element==16;
            trail.sharedMaterial=Surface(filament ? "Filament" : element==2 || element==3 || element==10 ? "Silk" : "Smoke");
            trail.time=filament ? .16f : .23f;
            trail.minVertexDistance=.065f;
            trail.alignment=LineAlignment.View;
            trail.textureMode=LineTextureMode.Stretch;
            trail.widthMultiplier=.15f+.035f*power;
            trail.widthCurve=new AnimationCurve(new Keyframe(0,.48f),new Keyframe(.18f,1),new Keyframe(1,.015f));
            Color color=SpellVfxCatalog.ElementColor(element);
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.Lerp(color,Color.white,.75f),0),new GradientColorKey(color,.5f)},
                new[]{new GradientAlphaKey(.96f,0),new GradientAlphaKey(.72f,.45f),new GradientAlphaKey(0,1)});
            trail.colorGradient=g;
            trail.shadowCastingMode=ShadowCastingMode.Off;
            trail.receiveShadows=false;
        }
    }
}
