#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using QuestSealDojo;

/// <summary>
/// 编辑模式静帧预览：不进入 Play 模式，直接用 SpellForms.Showcase 摆姿并离屏渲染，
/// 输出到 work/highland-forms-shots/ 供人工核对“静帧是否可辨识”。菜单：Tools/Dojo/Form Showcase Stills。
/// </summary>
public static class SpellFormsPreview
{
    const int Width = 960, Height = 720;
    static readonly int[] Kinds = { 1, 2, 3, 4, 5 };   // 岩 / 水 / 风 / 火 / 星尘

    [MenuItem("Tools/Dojo/Form Showcase Stills")]
    public static void RenderAll()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "work", "highland-forms-shots"));
        Directory.CreateDirectory(dir);
        var camera = BuildCamera(new Color(0.055f, 0.065f, 0.10f));
        try
        {
            foreach (int kind in Kinds)
            {
                var mix = new SpellMix { kind = kind, power = 2, weave = 37 };
                Shot(camera, dir, mix, SpellForms.Dragon, "dragon-kind" + kind);
                Shot(camera, dir, mix, SpellForms.Pillar, "pillar-kind" + kind);
            }
            Debug.Log("法术形态静帧已输出到 " + dir);
        }
        finally
        {
            SpellForms.Clear();
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
        }
    }

    static void Shot(Camera camera, string dir, SpellMix mix, int form, string name)
    {
        var rootGo = new GameObject(name) { hideFlags = HideFlags.DontSave };
        rootGo.transform.position = Vector3.zero;
        rootGo.transform.rotation = Quaternion.identity;
        SpellForms.Showcase(rootGo.transform, form, mix, null, 0.55f);

        if (form == SpellForms.Dragon)
        {
            camera.transform.SetPositionAndRotation(new Vector3(1.45f, 1.05f, -1.75f), Quaternion.identity);
            camera.transform.LookAt(new Vector3(0f, 0.36f, -0.78f));
            camera.fieldOfView = 38f;
        }
        else
        {
            camera.transform.SetPositionAndRotation(new Vector3(1.95f, 1.15f, -2.55f), Quaternion.identity);
            camera.transform.LookAt(new Vector3(0f, 0.70f, 0f));
            camera.fieldOfView = 40f;
        }
        Render(camera, Path.Combine(dir, name + ".png"));

        SpellForms.Clear();
        UnityEngine.Object.DestroyImmediate(rootGo);
    }

    static Camera BuildCamera(Color background)
    {
        var go = new GameObject("SpellForms preview camera") { hideFlags = HideFlags.DontSave };
        var camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = background;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 120f;
        camera.GetUniversalAdditionalCameraData().allowXRRendering = false;
        return camera;
    }

    static void Render(Camera camera, string path)
    {
        var rt = RenderTexture.GetTemporary(Width, Height, 24);
        var previous = RenderTexture.active;
        camera.aspect = (float)Width / Height;
        camera.targetTexture = rt;
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
        else camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        UnityEngine.Object.DestroyImmediate(image);
    }
}
#endif
