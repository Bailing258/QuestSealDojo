using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuestSealDojo;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

[Serializable]
internal sealed class CuratedMatEntry
{
    public string name;
    public string albedo;
    public string normal;
    public string metallicSmoothness;
    public string ao;
    public string emission;
    public bool alphaClip;
    public float[] baseColor;
    public float metallic;
    public float roughness;
}

[Serializable]
internal sealed class CuratedAssetEntry
{
    public string asset;
    public string fbx;
    public int tris;
    public CuratedMatEntry[] materials;
}

[Serializable]
internal sealed class CuratedManifest
{
    public CuratedAssetEntry[] assets;
}

internal static class HighlandAssets
{
    public const string CuratedRoot = "Assets/Highlands/Curated/";
    public const string MatDir = CuratedRoot + "Materials/";
    public const string MeshDir = CuratedRoot + "Meshes/";
    public const string PrefabDir = CuratedRoot + "Prefabs/";
    public const string SharedPbr = CuratedRoot + "Textures/SharedPBR/";
    public const string PropsRoot = "Assets/Highlands/Props/";

    static Dictionary<string, CuratedAssetEntry> cache;
    static bool texturesConfigured;

    static void EnsureDir(string assetDir)
    {
        string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetDir));
        Directory.CreateDirectory(full);
    }

    public static void PrepareImports()
    {
        if (texturesConfigured) return;
        texturesConfigured = true;
        EnsureDir(MatDir);
        EnsureDir(MeshDir);
        EnsureDir(PrefabDir);
        AssetDatabase.Refresh();

        string[] roots = { CuratedRoot + "Textures", PropsRoot + "Textures" };
        bool changed = false;
        foreach (string root in roots)
        {
            string absRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", root));
            if (!Directory.Exists(absRoot)) continue;
            foreach (string file in Directory.GetFiles(absRoot, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                string rel = "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(rel) as TextureImporter;
                if (!imp) continue;

                string lower = Path.GetFileName(file).ToLowerInvariant();
                bool dirty = false;

                if (lower.Contains("_normal") || lower.Contains("_nor_gl") || lower.Contains("normal."))
                {
                    if (imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; dirty = true; }
                    if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
                }
                else if (lower.Contains("_urp_ms") || lower.Contains("_urp_ao") || lower.Contains("_arm") || lower.Contains("_rough") || lower.Contains("_ao") || lower.Contains("metallic"))
                {
                    if (imp.sRGBTexture) { imp.sRGBTexture = false; dirty = true; }
                    if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
                }
                else if (lower.Contains("alpsfieldsky") || lower.Contains("desertsky"))
                {
                    if (imp.maxTextureSize != 4096) { imp.maxTextureSize = 4096; dirty = true; }
                    if (imp.wrapModeU != TextureWrapMode.Repeat || imp.wrapModeV != TextureWrapMode.Clamp)
                    { imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp; dirty = true; }
                }
                else
                {
                    if (lower.Contains("_rgba") || lower.Contains("alpha"))
                    {
                        if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                    }
                    if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
                }

                if (dirty)
                {
                    imp.SaveAndReimport();
                    changed = true;
                }
            }
        }
        if (changed) AssetDatabase.Refresh();

        // Ensure runtime VFX textures, shaders & 8,192-entry mythic spell catalog are configured & packaged in Resources/
        EnsureDir("Assets/Highlands/Forms/Resources");
        EnsureDir("Assets/Resources");
        AssetDatabase.Refresh();
        void ConfigVfxTex(string relPath, bool clamp, bool alpha)
        {
            var ti = AssetImporter.GetAtPath(relPath) as TextureImporter;
            if (!ti) return;
            ti.alphaIsTransparency = alpha;
            ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        ConfigVfxTex("Assets/Highlands/Forms/Resources/ArcaneMandala_1024.png", true, true);
        ConfigVfxTex("Assets/Highlands/Forms/Resources/SoftBokehSpark_256.png", true, true);
        ConfigVfxTex("Assets/Highlands/Forms/Resources/WispyPlasmaNoise_512.png", false, false);

        var mandalaTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Highlands/Forms/Resources/ArcaneMandala_1024.png");
        var noiseTex   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Highlands/Forms/Resources/WispyPlasmaNoise_512.png");
        var sparkTex   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Highlands/Forms/Resources/SoftBokehSpark_256.png");

        var formShader = Shader.Find("Dojo/Form");
        if (formShader)
        {
            var fm = new Material(formShader) { name = "SpellForm", enableInstancing = true };
            if (mandalaTex) fm.SetTexture("_MandalaTex", mandalaTex);
            if (noiseTex)   fm.SetTexture("_NoiseTex", noiseTex);
            if (sparkTex)   fm.SetTexture("_SparkTex", sparkTex);
            SaveAsset(fm, "Assets/Highlands/Forms/Resources/SpellForm.mat");
        }
        var dragonShader = Shader.Find("Dojo/DragonCore");
        if (dragonShader)
        {
            var dm = new Material(dragonShader) { name = "DragonCore", enableInstancing = true };
            SaveAsset(dm, "Assets/Highlands/Forms/Resources/DragonCore.mat");
        }
        string catalogPath = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources/SpellVfxCatalog.json"));
        var catalog = QuestSealDojo.SpellVfxCatalog.GeneratePresets(QuestSealDojo.SpellVfxCatalog.ExportedCount);
        File.WriteAllText(catalogPath, JsonUtility.ToJson(catalog, false));
        AssetDatabase.Refresh();
    }

    public static Dictionary<string, CuratedAssetEntry> Manifest()
    {
        if (cache != null) return cache;
        cache = new Dictionary<string, CuratedAssetEntry>(StringComparer.OrdinalIgnoreCase);
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", CuratedRoot + "unity_manifest.json"));
        if (!File.Exists(path)) throw new BuildFailedException("Missing unity_manifest.json at " + path);
        var m = JsonUtility.FromJson<CuratedManifest>(File.ReadAllText(path));
        if (m != null && m.assets != null)
            foreach (var a in m.assets) cache[a.asset] = a;
        return cache;
    }

    public static T SaveAsset<T>(T obj, string assetPath) where T : Object
    {
        EnsureDir(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
        var old = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (!old)
        {
            AssetDatabase.CreateAsset(obj, assetPath);
            return obj;
        }
        EditorUtility.CopySerialized(obj, old);
        Object.DestroyImmediate(obj);
        EditorUtility.SetDirty(old);
        if (old is Mesh m) m.UploadMeshData(false);
        AssetDatabase.SaveAssets();
        return old;
    }

    static string SafeName(string s)
    {
        var chars = s.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray();
        return new string(chars);
    }

    public static Material BuildMaterial(string assetName, CuratedMatEntry entry)
    {
        string matPath = MatDir + SafeName(assetName + "_" + entry.name) + ".mat";
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = assetName + "_" + entry.name, enableInstancing = true };

        Color baseCol = Color.white;
        if (string.IsNullOrEmpty(entry.albedo) && entry.baseColor != null && entry.baseColor.Length >= 3)
            baseCol = new Color(entry.baseColor[0], entry.baseColor[1], entry.baseColor[2], 1f);

        mat.SetColor("_BaseColor", baseCol);
        mat.SetFloat("_Metallic", entry.metallic);
        mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - entry.roughness));

        if (!string.IsNullOrEmpty(entry.albedo))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(entry.albedo);
            if (tex) mat.SetTexture("_BaseMap", tex);
        }
        if (!string.IsNullOrEmpty(entry.normal))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(entry.normal);
            if (tex)
            {
                mat.SetTexture("_BumpMap", tex);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
        }
        if (!string.IsNullOrEmpty(entry.metallicSmoothness))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(entry.metallicSmoothness);
            if (tex)
            {
                mat.SetTexture("_MetallicGlossMap", tex);
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", entry.alphaClip ? 0.45f : 0.88f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
        }
        if (!string.IsNullOrEmpty(entry.ao))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(entry.ao);
            if (tex)
            {
                mat.SetTexture("_OcclusionMap", tex);
                mat.SetFloat("_OcclusionStrength", 0.85f);
            }
        }
        if (!string.IsNullOrEmpty(entry.emission))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(entry.emission);
            if (tex)
            {
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", Color.white * 1.5f);
                mat.EnableKeyword("_EMISSION");
            }
        }

        // Alpha-clipped double-sided foliage (trees, ferns, shrubs, flowers)
        string lname = (assetName + "_" + entry.name).ToLowerInvariant();
        bool isFoliage = entry.alphaClip || lname.Contains("leaf") || lname.Contains("leaves") || lname.Contains("twig") || lname.Contains("fern") || lname.Contains("shrub") || lname.Contains("dandelion");
        if (isFoliage)
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.36f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); // Double-sided
            mat.SetFloat("_Smoothness", 0.16f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }

        // Special curated hero material overrides for Genshin Sumeru Desert Sanctuary aesthetic
        if (lname.Contains("desertcliff") || lname.Contains("desertboulder") || lname.Contains("fort") || lname.Contains("sandrock"))
        {
            // Warm luminous Sumeru apricot-ivory sandstone grading (softens harsh dark photogrammetry rock grime!)
            mat.SetColor("_BaseColor", new Color(1.08f, 0.92f, 0.74f));
            mat.SetFloat("_BumpScale", 0.45f);
            mat.SetFloat("_Smoothness", 0.24f);
        }
        if (entry.name == "Nemetona_VerdigrisBronze")
        {
            mat.SetColor("_BaseColor", new Color(0.84f, 0.72f, 0.50f));
            mat.SetFloat("_Metallic", 0.56f);
            mat.SetFloat("_Smoothness", 0.48f);
            var nm = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedPbr + "medieval_blocks_05/medieval_blocks_05_nor_gl_2k.jpg");
            if (nm) { mat.SetTexture("_BumpMap", nm); mat.SetTextureScale("_BumpMap", Vector2.one * 12f); mat.SetFloat("_BumpScale", 0.12f); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetColor("_EmissionColor", new Color(0.06f, 0.045f, 0.02f));
            mat.EnableKeyword("_EMISSION");
        }
        else if (entry.name == "Sanctuary_CarvedStone")
        {
            mat.SetColor("_BaseColor", new Color(0.68f, 0.56f, 0.41f));
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.22f);
            var nm = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedPbr + "medieval_blocks_05/medieval_blocks_05_nor_gl_2k.jpg");
            if (nm) { mat.SetTexture("_BumpMap", nm); mat.SetTextureScale("_BumpMap", Vector2.one * 4f); mat.SetFloat("_BumpScale", 0.48f); mat.EnableKeyword("_NORMALMAP"); }
        }
        else if (entry.name == "Waystone_CarvedStone")
        {
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedPbr + "medieval_blocks_05/medieval_blocks_05_diff_2k.jpg");
            var nm = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedPbr + "medieval_blocks_05/medieval_blocks_05_nor_gl_2k.jpg");
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedPbr + "medieval_blocks_05/medieval_blocks_05_ao_2k.jpg");
            if (diff) { mat.SetTexture("_BaseMap", diff); mat.SetTextureScale("_BaseMap", Vector2.one * 1.4f); }
            if (nm) { mat.SetTexture("_BumpMap", nm); mat.SetTextureScale("_BumpMap", Vector2.one * 1.4f); mat.SetFloat("_BumpScale", 0.95f); mat.EnableKeyword("_NORMALMAP"); }
            if (ao) { mat.SetTexture("_OcclusionMap", ao); mat.SetFloat("_OcclusionStrength", 0.9f); }
            mat.SetColor("_BaseColor", new Color(0.86f, 0.85f, 0.82f));
            mat.SetFloat("_Metallic", 0.04f);
            mat.SetFloat("_Smoothness", 0.24f);
        }
        else if (entry.name == "Waystone_DarkOak")
        {
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedPbr + "wood_table_001/wood_table_001_diff_2k.jpg");
            var nm = AssetDatabase.LoadAssetAtPath<Texture2D>(SharedPbr + "wood_table_001/wood_table_001_nor_gl_2k.jpg");
            if (diff) mat.SetTexture("_BaseMap", diff);
            if (nm) { mat.SetTexture("_BumpMap", nm); mat.SetFloat("_BumpScale", 0.85f); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetColor("_BaseColor", new Color(0.45f, 0.30f, 0.20f));
            mat.SetFloat("_Metallic", 0.03f);
            mat.SetFloat("_Smoothness", 0.34f);
        }
        else if (assetName == "HighlandDragon")
        {
            mat.SetColor("_BaseColor", new Color(1.05f, 1.02f, 1.02f));
            mat.SetFloat("_Smoothness", 0.56f);
            mat.SetColor("_EmissionColor", new Color(0.22f, 0.035f, 0.015f));
            mat.EnableKeyword("_EMISSION");
        }
        else if (assetName == "StormLantern" && entry.name.ToLowerInvariant().Contains("glass"))
        {
            mat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.45f));
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.92f);
            mat.SetColor("_EmissionColor", new Color(1.0f, 0.68f, 0.24f) * 2.5f);
            mat.EnableKeyword("_EMISSION");
        }

        return SaveAsset(mat, matPath);
    }

    public static Material[] ResolveMaterials(string assetName, Renderer r)
    {
        if (!Manifest().TryGetValue(assetName, out var entry)) return r.sharedMaterials;
        var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        if (entry.materials != null)
            foreach (var me in entry.materials)
                map[me.name] = BuildMaterial(assetName, me);

        var orig = r.sharedMaterials;
        var outMats = new Material[orig.Length];
        for (int i = 0; i < orig.Length; i++)
        {
            string key = orig[i] ? orig[i].name.Replace(" (Instance)", "").Trim() : "";
            if (map.TryGetValue(key, out var m)) outMats[i] = m;
            else if (map.Count > 0) outMats[i] = map.Values.First();
            else outMats[i] = orig[i];
        }
        return outMats;
    }

    public static GameObject InstantiateCurated(string assetName, Transform parent, Vector3 position, float yawDeg, float uniformScale = 1f, bool castShadows = true, bool receiveShadows = true)
    {
        PrepareImports();
        if (!Manifest().TryGetValue(assetName, out var entry))
            throw new BuildFailedException("Unknown curated asset: " + assetName);
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(entry.fbx);
        if (!src) throw new BuildFailedException("Missing FBX: " + entry.fbx);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
        go.name = assetName;
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDeg, 0f));
        go.transform.localScale = Vector3.one * uniformScale;

        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.sharedMaterials = ResolveMaterials(assetName, r);
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = receiveShadows;
        }
        return go;
    }

    /// <summary>
    /// Combines all child meshes of a curated FBX into one multi-material Mesh asset normalized
    /// to exact targetHeight with bottom at y=0, so GetComponentInChildren<Renderer>().bounds is exact.
    /// </summary>
    public static GameObject BuildNormalizedSingleMeshPrefab(string assetName, string prefabName, float targetHeight, float extraYaw = 0f)
    {
        PrepareImports();
        if (!Manifest().TryGetValue(assetName, out var entry))
            throw new BuildFailedException("Unknown curated asset: " + assetName);
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(entry.fbx);
        if (!src) throw new BuildFailedException("Missing FBX: " + entry.fbx);

        var temp = Object.Instantiate(src);
        temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        temp.transform.localScale = Vector3.one;

        var combines = new List<CombineInstance>();
        var materials = new List<Material>();

        foreach (var mf in temp.GetComponentsInChildren<MeshFilter>(true))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (!mr || !mf.sharedMesh) continue;
            var mesh = mf.sharedMesh;
            var resolved = ResolveMaterials(assetName, mr);
            var mtx = mf.transform.localToWorldMatrix;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                combines.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = mtx });
                materials.Add(sub < resolved.Length ? resolved[sub] : resolved[0]);
            }
        }
        Object.DestroyImmediate(temp);

        var combined = new Mesh { name = prefabName + " Mesh", indexFormat = IndexFormat.UInt32 };
        combined.CombineMeshes(combines.ToArray(), false, true);
        combined.RecalculateBounds();

        // Exact vertex-level normalization & deterministic yaw: center X/Z, bottom Y=0, height=targetHeight
        var verts = combined.vertices;
        var norms = combined.normals;
        Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f;
        for (int i = 0; i < verts.Length; i++)
        {
            mn = Vector3.Min(mn, verts[i]);
            mx = Vector3.Max(mx, verts[i]);
        }
        float scale = targetHeight / Mathf.Max(0.001f, mx.y - mn.y);
        Vector3 center = new Vector3((mn.x + mx.x) * 0.5f, mn.y, (mn.z + mx.z) * 0.5f);
        Quaternion rot = Quaternion.Euler(0f, extraYaw, 0f);
        for (int i = 0; i < verts.Length; i++)
            verts[i] = rot * ((verts[i] - center) * scale);
        if (norms != null && norms.Length == verts.Length)
        {
            for (int i = 0; i < norms.Length; i++) norms[i] = rot * norms[i];
            combined.normals = norms;
        }
        combined.vertices = verts;
        combined.RecalculateBounds();
        combined.RecalculateTangents();

        string meshPath = MeshDir + prefabName + ".asset";
        EnsureDir(MeshDir);
        if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath)) AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(combined, meshPath);
        AssetDatabase.SaveAssets();
        var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);

        var root = new GameObject(prefabName);
        var mfOut = root.AddComponent<MeshFilter>();
        mfOut.sharedMesh = savedMesh;
        var mrOut = root.AddComponent<MeshRenderer>();
        mrOut.sharedMaterials = materials.ToArray();
        mrOut.shadowCastingMode = ShadowCastingMode.On;
        mrOut.receiveShadows = true;

        string prefabPath = PrefabDir + prefabName + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }
}

namespace CuratedHighland
{
public static class HighlandCreature
{
    public static GameObject Build()
    {
        // Big chunky Palworld Grizzbolt (暴电熊) normalized to exact 1.00m base prefab (scaled to 2.35m tall in live gameplay & preview!)
        return HighlandAssets.BuildNormalizedSingleMeshPrefab("Pal_Grizzbolt", "HighlandDragon", 1.00f, 0f);
    }
}

public static class HighlandWarden
{
    public static GameObject Build()
    {
        var prefab = HighlandAssets.BuildNormalizedSingleMeshPrefab("HighlandWarden", "HighlandWarden", 1.75f, 180f);
        return prefab;
    }
}

public static class HighlandProps
{
    static Material WandMat(string name, Color tint, float metallic, float smoothness, string baseMap, string normalMap, Color? emission = null)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (!string.IsNullOrEmpty(baseMap))
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap);
            if (t) mat.SetTexture("_BaseMap", t);
        }
        if (!string.IsNullOrEmpty(normalMap))
        {
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normalMap);
            if (n) { mat.SetTexture("_BumpMap", n); mat.SetFloat("_BumpScale", 0.85f); mat.EnableKeyword("_NORMALMAP"); }
        }
        if (emission.HasValue)
        {
            mat.SetColor("_EmissionColor", emission.Value);
            mat.EnableKeyword("_EMISSION");
        }
        return HighlandAssets.SaveAsset(mat, HighlandAssets.MatDir + name + ".mat");
    }

    public static GameObject Wand()
    {
        HighlandAssets.PrepareImports();
        string fbxPath = HighlandAssets.PropsRoot + "Models/HeroArcaneWand.fbx";
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (!src) throw new BuildFailedException("Missing HeroArcaneWand.fbx at " + fbxPath);

        string pTex = HighlandAssets.PropsRoot + "Textures/";
        string wWood = HighlandAssets.SharedPbr + "wood_table_001/";

        var mWalnut  = WandMat("HeroWand_Walnut",  new Color(0.46f, 0.27f, 0.16f), 0.04f, 0.56f, wWood + "wood_table_001_diff_2k.jpg", wWood + "wood_table_001_nor_gl_2k.jpg");
        var mLeather = WandMat("HeroWand_Leather", new Color(0.32f, 0.19f, 0.12f), 0.03f, 0.34f, pTex + "Wand_Braid_BaseColor.png", pTex + "Wand_Braid_Normal.png");
        var mGold    = WandMat("HeroWand_Gold",    new Color(0.95f, 0.75f, 0.34f), 0.94f, 0.78f, pTex + "Wand_Brass_BaseColor.png", pTex + "Wand_Brass_Normal.png");
        var mBronze  = WandMat("HeroWand_Bronze",  new Color(0.32f, 0.26f, 0.21f), 0.86f, 0.62f, null, pTex + "Wand_Brass_Normal.png");
        var mJade    = WandMat("HeroWand_Jade",    new Color(0.18f, 0.88f, 0.78f), 0.15f, 0.88f, null, null, new Color(0.14f, 0.92f, 0.84f) * 1.45f);
        var mCrystal = WandMat("HeroWand_Crystal", new Color(0.24f, 0.96f, 0.92f), 0.12f, 0.96f, null, null, new Color(0.18f, 0.94f, 0.90f) * 1.55f);

        var root = (GameObject)PrefabUtility.InstantiatePrefab(src);
        root.name = "HeroArcaneWand";
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] ? mats[i].name : "";
                if (n.Contains("Walnut")) mats[i] = mWalnut;
                else if (n.Contains("Leather")) mats[i] = mLeather;
                else if (n.Contains("Gold")) mats[i] = mGold;
                else if (n.Contains("Bronze")) mats[i] = mBronze;
                else if (n.Contains("Jade")) mats[i] = mJade;
                else if (n.Contains("Crystal")) mats[i] = mCrystal;
                else mats[i] = mGold;
            }
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        var lightGo = new GameObject("ArcaneTipLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0f, 0.335f);
        var pt = lightGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(0.28f, 0.96f, 0.92f);
        pt.intensity = 0.85f;
        pt.range = 1.8f;
        pt.shadows = LightShadows.None;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, HighlandAssets.PrefabDir + "HeroArcaneWand.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    public static void Apply(Transform prairie)
    {
        HighlandAssets.PrepareImports();
        var sign = prairie.Find("Hand gesture trail guide");
        if (sign)
        {
            foreach (Transform c in sign.Cast<Transform>().ToArray())
            {
                if (c.name != "Field guide") Object.DestroyImmediate(c.gameObject);
            }
            var monument = HighlandAssets.InstantiateCurated("WaystoneMonument", sign, sign.position, sign.eulerAngles.y, 1f);
            monument.transform.localPosition = Vector3.zero;
            monument.transform.localRotation = Quaternion.identity;
            monument.layer = GestureTravel.ObstacleLayer;
            var board = sign.Find("Field guide");
            if (board) board.localPosition = new Vector3(0f, 1.35f, -0.008f);
        }
    }
}

public static class HighlandEnvironment
{
    static void AddObstacleCollider(Transform parent, string name, Vector3 pos, float radius, float height)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.layer = GestureTravel.ObstacleLayer;
        var cap = go.AddComponent<CapsuleCollider>();
        cap.radius = radius;
        cap.height = height;
        cap.center = Vector3.up * (height * 0.5f);
    }

    public static void Apply(Transform prairie)
    {
        HighlandAssets.PrepareImports();

        // 1. Strip ALL legacy boxy Kenney trees, rocks, and old colliders!
        foreach (Transform child in prairie.Cast<Transform>().ToArray())
        {
            string n = child.name;
            if (n.StartsWith("tree_") || n.StartsWith("plant_bush") || n.StartsWith("rock_large") || n == "Highland nature")
                Object.DestroyImmediate(child.gameObject);
        }

        // 2. Upgrade Ground with Wind-Rippled Golden Sahara Sand PBR & REMOVE grass blades completely!
        var sandDiff  = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.SharedPbr + "sand_01/sand_01_diff_2k.jpg");
        var sandNorm  = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.SharedPbr + "sand_01/sand_01_nor_gl_2k.jpg");
        var trailDiff = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.SharedPbr + "coast_sand_01/coast_sand_01_diff_2k.jpg");
        var trailNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.SharedPbr + "coast_sand_01/coast_sand_01_nor_gl_2k.jpg");

        var turf = prairie.Find("Rolling steppe");
        if (turf)
        {
            var freshMesh = HighlandAssets.SaveAsset(PrairieLandscape.Ground(), "Assets/Prairie/Baked/Rolling steppe.asset");
            turf.GetComponent<MeshFilter>().sharedMesh = freshMesh;
            var mc = turf.GetComponent<MeshCollider>();
            if (mc) mc.sharedMesh = freshMesh;

            var mr = turf.GetComponent<MeshRenderer>();
            if (mr)
            {
                mr.receiveShadows = true;
                mr.shadowCastingMode = ShadowCastingMode.On;
                // Create a dedicated DesertSand material so no cached green Meadow turf material can ever linger!
                var mat = new Material(Shader.Find("Dojo/Meadow")) { name = "DesertDuneSand" };
                if (sandDiff)  mat.SetTexture("_MainTex", sandDiff);
                if (sandNorm)  mat.SetTexture("_BumpMap", sandNorm);
                if (trailDiff) mat.SetTexture("_PathTex", trailDiff);
                if (trailNorm) mat.SetTexture("_PathBump", trailNorm);
                mat.SetFloat("_BumpScale", 0.95f);
                mat.SetFloat("_Smoothness", 0.22f);
                mat.SetFloat("_Blade", 0f);
                mr.sharedMaterial = HighlandAssets.SaveAsset(mat, HighlandAssets.MatDir + "DesertDuneSand.mat");
            }
        }

        // Remove all green meadow grass blades so the golden desert sand dunes shine cleanly!
        var grassRoot = prairie.Find("Grass and wildflowers");
        if (grassRoot) Object.DestroyImmediate(grassRoot.gameObject);

        // 3. Populate Sun-Baked Desert Citadel Ruins, Photogrammetry Sandstone Cliffs, Boulders & Oasis Accents!
        var nature = new GameObject("Highland nature").transform;
        nature.SetParent(prairie, false);

        GameObject Place(string asset, float x, float z, float yaw, float scale, float sink = 0.06f, float colRadius = 0f, float colHeight = 0f, bool shadow = true)
        {
            float y = PrairieLandscape.Height(x, z) - sink;
            var go = HighlandAssets.InstantiateCurated(asset, nature, new Vector3(x, y, z), yaw, scale, shadow, true);
            if (colRadius > 0.01f)
                AddObstacleCollider(nature, asset + " collider", new Vector3(x, y, z), colRadius, colHeight);
            return go;
        }

        // --- A. Genshin Sumeru Sunken Astral Caliphate Sanctuary Plaza (Inlaid Gold & Lapis Lazuli Dais) ---
        var urpLit = Shader.Find("Universal Render Pipeline/Lit");
        var sandstoneDiff = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.SharedPbr + "medieval_blocks_05/medieval_blocks_05_diff_2k.jpg");
        var sandstoneNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.SharedPbr + "medieval_blocks_05/medieval_blocks_05_nor_gl_2k.jpg");
        var mosaicAlbedo  = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.PropsRoot + "Textures/SanctuaryMosaic_Albedo.jpg");
        var mosaicEmiss   = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.PropsRoot + "Textures/SanctuaryMosaic_Emissive.jpg");

        Material MakeLit(string n, Color col, float met, float sm, Texture2D map = null, Texture2D norm = null, Color? emit = null, Texture2D emitMap = null)
        {
            var m = new Material(urpLit) { name = n, enableInstancing = true };
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", met);
            m.SetFloat("_Smoothness", sm);
            if (map) m.SetTexture("_BaseMap", map);
            if (norm) { m.SetTexture("_BumpMap", norm); m.SetFloat("_BumpScale", 0.48f); m.EnableKeyword("_NORMALMAP"); }
            if (emit.HasValue) { m.SetColor("_EmissionColor", emit.Value); if (emitMap) m.SetTexture("_EmissionMap", emitMap); m.EnableKeyword("_EMISSION"); }
            return HighlandAssets.SaveAsset(m, HighlandAssets.MatDir + n + ".mat");
        }

        var matSumeruStone = MakeLit("Sumeru_Sandstone", new Color(0.94f, 0.80f, 0.60f), 0.06f, 0.26f, sandstoneDiff, sandstoneNorm);
        matSumeruStone.SetTextureScale("_BaseMap", new Vector2(2.6f, 2.6f));
        matSumeruStone.SetTextureScale("_BumpMap", new Vector2(2.6f, 2.6f));
        EditorUtility.SetDirty(matSumeruStone);
        var matSumeruGold  = MakeLit("Sumeru_GildedBronze", new Color(0.96f, 0.78f, 0.36f), 0.90f, 0.76f, null, null, new Color(0.18f, 0.12f, 0.02f));
        var matAstralCore  = MakeLit("Sumeru_AstralTurquoise", new Color(0.24f, 0.94f, 1.0f), 0.15f, 0.88f, null, null, new Color(0.22f, 0.92f, 1.0f) * 2.2f);
        var matBrazierGlow = MakeLit("Sumeru_BrazierFlame", new Color(1.0f, 0.72f, 0.22f), 0.05f, 0.65f, null, null, new Color(1.0f, 0.62f, 0.16f) * 2.4f);
        var matMosaicFloor = MakeLit("Sumeru_SanctuaryMosaic", Color.white, 0.28f, 0.56f, mosaicAlbedo, sandstoneNorm, new Color(0.95f, 0.85f, 0.65f) * 1.15f, mosaicEmiss);
        var matPalmBark    = MakeLit("Sumeru_PalmBark", new Color(0.50f, 0.36f, 0.22f), 0.02f, 0.20f);
        var matPalmFrond   = MakeLit("Sumeru_PalmFrond", new Color(0.22f, 0.66f, 0.36f), 0.04f, 0.36f);
        var matPalmDates   = MakeLit("Sumeru_PalmDates", new Color(0.95f, 0.62f, 0.18f), 0.10f, 0.45f);
        var matEmeraldDome = MakeLit("Sumeru_EmeraldDome", new Color(0.12f, 0.58f, 0.66f), 0.42f, 0.68f, null, null, new Color(0.03f, 0.16f, 0.20f));
        var matLapisStone  = MakeLit("Sumeru_LapisStone", new Color(0.14f, 0.34f, 0.56f), 0.32f, 0.52f, sandstoneDiff, sandstoneNorm, new Color(0.03f, 0.10f, 0.22f));
        var matBannerCloth = MakeLit("Sumeru_BannerCloth", new Color(0.78f, 0.16f, 0.22f), 0.05f, 0.30f);
        var matTerracotta  = MakeLit("Sumeru_Terracotta", new Color(0.78f, 0.44f, 0.24f), 0.06f, 0.46f);
        // Palworld Landmark Materials (World Tree, Syndicate Tower, Ancient Stone, Jade Effigy, Obsidian Volcano Lava!)
        var matTowerStone  = MakeLit("Pal_TowerStone", new Color(0.26f, 0.29f, 0.34f), 0.32f, 0.44f, sandstoneDiff, sandstoneNorm);
        var matAncientSt   = MakeLit("Pal_AncientStone", new Color(0.78f, 0.76f, 0.71f), 0.08f, 0.30f, sandstoneDiff, sandstoneNorm);
        var matJadeGlow    = MakeLit("Pal_JadeGlow", new Color(0.16f, 0.96f, 0.54f), 0.12f, 0.85f, null, null, new Color(0.12f, 0.95f, 0.48f) * 2.4f);
        var matObsidian    = MakeLit("Pal_ObsidianRock", new Color(0.13f, 0.12f, 0.16f), 0.18f, 0.34f, sandstoneDiff, sandstoneNorm);
        var matMagmaGlow   = MakeLit("Pal_MagmaGlow", new Color(1.0f, 0.32f, 0.04f), 0.05f, 0.50f, null, null, new Color(1.0f, 0.30f, 0.03f) * 3.4f);
        var matWorldLeaf   = MakeLit("Pal_WorldCanopy", new Color(0.24f, 0.66f, 0.38f), 0.04f, 0.28f, null, null, new Color(0.04f, 0.14f, 0.08f));
        var matGlacierIce  = MakeLit("Pal_GlacierIce", new Color(0.62f, 0.90f, 1.0f), 0.18f, 0.88f, null, null, new Color(0.18f, 0.58f, 0.85f) * 1.15f);

        GameObject SpawnPropModel(string fbxName, Vector3 pos, float yaw, float scale, Material[] matOverrides)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(HighlandAssets.PropsRoot + "Models/" + fbxName + ".fbx");
            if (!src) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = fbxName;
            inst.transform.SetParent(nature, false);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one * scale;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var orig = r.sharedMaterials;
                var remapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string mn = orig[i] ? orig[i].name.ToLowerInvariant() : "";
                    if (mn.Contains("mosaic")) remapped[i] = matMosaicFloor;
                    else if (mn.Contains("jade")) remapped[i] = matJadeGlow;
                    else if (mn.Contains("magma")) remapped[i] = matMagmaGlow;
                    else if (mn.Contains("gold") || mn.Contains("ring") || mn.Contains("metal")) remapped[i] = matSumeruGold;
                    else if (mn.Contains("cyan") || mn.Contains("core") || mn.Contains("astral") || mn.Contains("glow")) remapped[i] = matAstralCore;
                    else if (mn.Contains("obsidian")) remapped[i] = matObsidian;
                    else if (mn.Contains("tower")) remapped[i] = matTowerStone;
                    else if (mn.Contains("ancient")) remapped[i] = matAncientSt;
                    else if (mn.Contains("worldcanopy")) remapped[i] = matWorldLeaf;
                    else if (mn.Contains("ember") || mn.Contains("flame")) remapped[i] = matBrazierGlow;
                    else if (mn.Contains("bark")) remapped[i] = matPalmBark;
                    else if (mn.Contains("frond")) remapped[i] = matPalmFrond;
                    else if (mn.Contains("date")) remapped[i] = matPalmDates;
                    else if (mn.Contains("emerald") || mn.Contains("dome")) remapped[i] = matEmeraldDome;
                    else if (mn.Contains("lapis")) remapped[i] = matLapisStone;
                    else if (mn.Contains("banner") || mn.Contains("cloth")) remapped[i] = matBannerCloth;
                    else if (mn.Contains("terracotta")) remapped[i] = matTerracotta;
                    else remapped[i] = (matOverrides != null && matOverrides.Length > 0) ? matOverrides[i % matOverrides.Length] : matSumeruStone;
                }
                r.sharedMaterials = remapped;
                r.shadowCastingMode = fbxName.Contains("WorldTree") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = !fbxName.Contains("WorldTree");
            }
            return inst;
        }

        // =========================================================================
        // PALWORLD PALPAGOS ISLANDS — 4 DISTINCT SEAMLESS BIOME REGIONS!
        // =========================================================================

        // --- REGION 1 (CENTER): 初始台地 · WINDSWEPT HILLS (Lush Meadow + Fast Travel + Palbox + Syndicate Tower!) ---
        var ftGo = SpawnPropModel("Pal_FastTravelStatue", new Vector3(-4.6f, PrairieLandscape.Height(-4.6f, 4.4f) - 0.04f, 4.4f), 28f, 1.05f, null);
        if (ftGo) ftGo.name = "Pal_FastTravelStatue";
        var pbGo = SpawnPropModel("Pal_Palbox", new Vector3(4.6f, PrairieLandscape.Height(4.6f, 4.2f) - 0.02f, 4.2f), -32f, 1.08f, null);
        if (pbGo) pbGo.name = "Pal_Palbox";

        // Palworld Blue Base Perimeter Ring & Fast Travel Waypoint Light!
        var vfxMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Highlands/Forms/Resources/SpellForm.mat");
        if (vfxMat)
        {
            var baseRing = new GameObject("Palbox Base Perimeter Ring");
            baseRing.transform.SetParent(nature, false);
            baseRing.transform.position = new Vector3(0.4f, PrairieLandscape.Height(0.4f, 2.2f) + 0.06f, 2.2f);
            baseRing.transform.localScale = Vector3.one * 5.2f;
            baseRing.AddComponent<MeshFilter>().sharedMesh = QuestSealDojo.CompositeSpellVfx.DiscMesh();
            var br = baseRing.AddComponent<MeshRenderer>(); br.sharedMaterial = vfxMat; br.shadowCastingMode = ShadowCastingMode.Off;
            var bpb = new MaterialPropertyBlock();
            bpb.SetColor("_Tint", new Color(0.16f, 0.88f, 1.0f)); bpb.SetColor("_Tint2", new Color(0.45f, 0.96f, 1.0f));
            bpb.SetFloat("_Style", 2f); bpb.SetFloat("_Alpha", 0.55f); br.SetPropertyBlock(bpb);
        }

        // Iconic Glowing Emerald Lifmunk Effigies & Cyan Paldium Ore Nodes around Windswept Hills!
        SpawnPropModel("Pal_LifmunkEffigy", new Vector3(-7.8f, PrairieLandscape.Height(-7.8f, 9.8f), 9.8f), 40f, 1.15f, null);
        SpawnPropModel("Pal_LifmunkEffigy", new Vector3( 8.6f, PrairieLandscape.Height( 8.6f, 8.2f), 8.2f), -45f, 1.15f, null);
        Vector4[] paldiumSpots = {
            new Vector4(-6.2f, 2.4f, 20f, 0.95f), new Vector4(6.8f, 2.8f, 110f, 1.05f),
            new Vector4(-9.2f, 12.2f, 65f, 1.25f), new Vector4(9.5f, 13.4f, 210f, 1.18f),
            new Vector4(-2.2f, 18.8f, 150f, 1.10f), new Vector4(5.2f, 19.6f, 300f, 1.20f),
        };
        foreach (var po in paldiumSpots)
            SpawnPropModel("Pal_PaldiumOre", new Vector3(po.x, PrairieLandscape.Height(po.x, po.y) - 0.12f, po.y), po.z, po.w, null);

        // Rayne Syndicate Boss Tower soaring on the northern ridge of Windswept Hills (framed cleanly beneath the World Tree!)
        SpawnPropModel("Pal_SyndicateTower", new Vector3(0.0f, PrairieLandscape.Height(0.0f, 38.0f) - 0.4f, 38.0f), 12f, 0.82f, null);

        // Windswept Hills Lush Broadleaf Trees & Meadow Ruins (zero clipping with Mammorest or aerial camera!)
        Vector4[] meadowTrees = {
            new Vector4(-10.2f,  4.2f,  25f, 1.35f), new Vector4(-12.6f,  8.8f, 110f, 1.55f),
            new Vector4(-12.2f, 15.8f, 200f, 1.45f), new Vector4( 10.6f,  5.2f,  75f, 1.38f),
            new Vector4( 12.0f, 11.4f, 165f, 1.48f), new Vector4( -7.8f, 22.8f, 290f, 1.52f),
            new Vector4(  8.8f, 22.5f,  40f, 1.48f), new Vector4(-13.4f, -3.5f, 145f, 1.55f),
            new Vector4( 12.8f, -3.8f, 230f, 1.50f),
        };
        foreach (var mt in meadowTrees)
            Place("TreeSmall", mt.x, mt.y, mt.z, mt.w, 0.10f, 0.45f, 3.0f, true);

        Place("FortWall",   10.8f, 19.5f, -28f, 0.86f, 0.35f, 0f, 0f, true);

        // Shimmering Palworld Turquoise Meadow Pond + East Desert Oasis Lagoon!
        var oasisWaterShader = Shader.Find("Dojo/OasisWater");
        var wispyNoiseTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Highlands/Forms/Resources/WispyPlasmaNoise_512.png");
        if (oasisWaterShader)
        {
            var waterMat = new Material(oasisWaterShader) { name = "StarlightOasisWater" };
            if (wispyNoiseTex) waterMat.SetTexture("_NoiseTex", wispyNoiseTex);
            waterMat = HighlandAssets.SaveAsset(waterMat, HighlandAssets.MatDir + "StarlightOasisWater.mat");
            Vector4[] pools = {
                new Vector4(-6.8f,  7.6f, 3.8f, 3.2f), // Windswept Hills Crystal Lake
                new Vector4(20.5f, 13.5f, 5.2f, 4.4f), // Dessicated Desert Oasis Lagoon
            };
            for (int pi = 0; pi < pools.Length; pi++)
            {
                var pool = new GameObject("Palworld Water Pool " + pi);
                pool.transform.SetParent(nature, false);
                float py = PrairieLandscape.Height(pools[pi].x, pools[pi].y) + 0.06f;
                pool.transform.position = new Vector3(pools[pi].x, py, pools[pi].y);
                pool.transform.localScale = new Vector3(pools[pi].z, 1f, pools[pi].w);
                pool.AddComponent<MeshFilter>().sharedMesh = QuestSealDojo.CompositeSpellVfx.DiscMesh();
                var pr = pool.AddComponent<MeshRenderer>(); pr.sharedMaterial = waterMat; pr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // --- REGION 2 (EAST, x > 14): 干燥沙漠 · DESSICATED DESERT (Golden Dunes + Anubis Ruins + Oasis Palms!) ---
        SpawnPropModel("SumeruGrandArch", new Vector3(19.5f, PrairieLandscape.Height(19.5f, 20.0f) - 0.10f, 20.0f), -25f, 1.18f, null);
        SpawnPropModel("SumeruPavilion",  new Vector3(24.5f, PrairieLandscape.Height(24.5f, 12.5f) - 0.08f, 12.5f), -35f, 1.15f, null);
        SpawnPropModel("FloatingSunObelisk", new Vector3(28.0f, PrairieLandscape.Height(28.0f, 28.0f) + 3.5f, 28.0f), -18f, 1.75f, null);
        Vector4[] desertPalms = {
            new Vector4(17.2f, 10.2f,  35f, 1.15f), new Vector4(22.8f, 16.5f, 145f, 1.25f),
            new Vector4(18.5f, 16.2f, 240f, 1.18f), new Vector4(25.2f,  8.5f,  90f, 1.22f),
            new Vector4(16.0f,  5.5f, 190f, 1.10f), new Vector4(28.5f, 17.0f, 310f, 1.30f),
        };
        foreach (var p in desertPalms)
            SpawnPropModel("OasisDatePalm", new Vector3(p.x, PrairieLandscape.Height(p.x, p.y) - 0.08f, p.y), p.z, p.w, null);
        Place("DesertCliff", 34.0f, 22.0f, 215f, 1.65f, 0.95f, 0f, 0f, false);
        Place("DesertCliff", 38.0f, 44.0f, 235f, 2.05f, 1.25f, 0f, 0f, false);

        // --- REGION 3 (NORTHWEST, x < -14, z > 6): 黑曜火山 · MOUNT OBSIDIAN (Volcano Peaks + Lava + Obsidian Tower!) ---
        SpawnPropModel("Pal_VolcanoPeak", new Vector3(-44.0f, PrairieLandscape.Height(-44.0f, 48.0f) - 2.0f, 48.0f), 18f, 1.22f, null);
        SpawnPropModel("Pal_VolcanoPeak", new Vector3(-52.0f, PrairieLandscape.Height(-52.0f, 22.0f) - 2.0f, 22.0f), 135f, 0.82f, null);
        SpawnPropModel("Pal_SyndicateTower", new Vector3(-26.5f, PrairieLandscape.Height(-26.5f, 30.5f) - 0.4f, 30.5f), 42f, 0.74f, null);

        // Jagged obsidian volcanic rock formations around Mount Obsidian!
        Vector4[] obsidianRocks = {
            new Vector4(-17.5f, 13.5f, 30f, 1.35f), new Vector4(-22.0f, 16.0f, 110f, 1.55f),
            new Vector4(-18.0f, 25.0f, 210f, 1.65f), new Vector4(-27.0f, 11.0f, 75f, 1.45f),
        };
        foreach (var or in obsidianRocks)
        {
            var g = Place("DesertBoulderA", or.x, or.y, or.z, or.w, 0.35f, 0f, 0f, true);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = matObsidian;
        }

        // --- REGION 4 (NORTH, z > 24): 白银雪原 · ASTRAL MOUNTAINS + COLOSSAL PALWORLD WORLD TREE!! ---
        // Colossal Palworld World Tree rising 160m into the clouds on the northern horizon — full canopy framed cleanly above the Syndicate Tower!
        SpawnPropModel("Pal_WorldTree", new Vector3(0.0f, -6.0f, 168.0f), 15f, 1.42f, null);

        // Sparkling Glacial Ice Crystal Spires & Snow Cliffs framing Astral Mountains!
        var crystalMesh = QuestSealDojo.CompositeSpellVfx.CrystalSpireMesh();
        Vector4[] iceSpires = {
            new Vector4(-8.5f, 34.0f,  20f, 2.2f), new Vector4( 9.5f, 35.5f, 140f, 2.5f),
            new Vector4(-14.5f, 44.0f, 75f, 3.4f), new Vector4(15.5f, 46.0f, 220f, 3.6f),
            new Vector4(  0.5f, 48.0f, 35f, 3.0f), new Vector4(-5.5f, 27.5f, 185f, 1.45f),
            new Vector4(  6.8f, 28.0f, 310f, 1.55f),
        };
        for (int ii = 0; ii < iceSpires.Length; ii++)
        {
            var sp = iceSpires[ii];
            var ice = new GameObject("AstralIceSpire_" + ii);
            ice.transform.SetParent(nature, false);
            ice.transform.position = new Vector3(sp.x, PrairieLandscape.Height(sp.x, sp.y) - 0.15f, sp.y);
            ice.transform.rotation = Quaternion.Euler(0, sp.z, 0);
            ice.transform.localScale = Vector3.one * sp.w;
            ice.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
            var ir = ice.AddComponent<MeshRenderer>(); ir.sharedMaterial = matGlacierIce; ir.shadowCastingMode = ShadowCastingMode.On;
        }
        // Snow-dusted pine trees in Astral Mountains
        Vector4[] snowPines = {
            new Vector4(-9.0f, 28.5f, 40f, 1.25f), new Vector4( 9.5f, 29.0f, 160f, 1.30f),
            new Vector4(-12.0f, 37.0f, 95f, 1.45f), new Vector4(12.5f, 38.5f, 245f, 1.45f),
        };
        foreach (var sp in snowPines) Place("FirHero", sp.x, sp.y, sp.z, sp.w, 0.12f, 0f, 0f, false);

        // =========================================================================
        // 10-SPECIES AUTHENTIC PALWORLD BIOME ECOSYSTEM (COLOSSAL BOSSES + SMALL PACKS!)
        // =========================================================================
        var dojoFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Coop/DojoUI.ttf");
        void SpawnPal(string asset, string label, int lv, int elem, int hpVal, QuestSealDojo.PalRole role, float x, float z, float yaw, float scale, float patrol, float speed)
        {
            float y = PrairieLandscape.Height(x, z) - 0.02f;
            var go = HighlandAssets.InstantiateCurated(asset, nature, new Vector3(x, y, z), yaw, scale, true, true);
            go.name = $"{label} (Lv.{lv})";
            var agent = go.AddComponent<QuestSealDojo.PalCreatureAgent>();
            agent.Configure(label, lv, elem, hpVal, role, scale, patrol, speed, dojoFont);
        }

        // --- A. 6 COLOSSAL BIOME BOSSES (3.9m ~ 5.8m tall, stationed in their authentic Palworld Biomes!) ---
        // 1. Windswept Hills Boss: Mammorest (森猛犸 · 初始台地巨兽, 5.8m)
        SpawnPal("Pal_Mammorest",   "森猛犸 · 初始台地巨兽", 38, 1, 360, QuestSealDojo.PalRole.ColossalBoss,  -9.8f, 16.5f, 145f, 5.80f, 6.0f, 1.15f);
        // 2. Mount Obsidian Volcano Boss: Blazamut (焰煌 · 黑曜火山领主, 5.5m)
        SpawnPal("Pal_Blazamut",    "焰煌 · 黑曜火山领主",   50, 4, 440, QuestSealDojo.PalRole.ColossalBoss, -18.5f, 18.8f, 132f, 5.50f, 6.5f, 1.45f);
        // 3. Astral Mountains Snow Boss: Frostallion (唤冬兽 · 白银雪原圣兽, 5.4m)
        SpawnPal("Pal_Frostallion", "唤冬兽 · 白银雪原圣兽", 50, 2, 460, QuestSealDojo.PalRole.ColossalBoss,   4.8f, 34.0f, 195f, 5.40f, 7.5f, 1.65f);
        // 4 & 5. Dessicated Desert Bosses: Anubis (阿努比斯 · 砂海法老, 3.9m) & Relaxaurus (佩克龙 · 狂沙巨龙, 4.95m)
        SpawnPal("Pal_Anubis",      "阿努比斯 · 干燥沙漠法老", 47, 1, 320, QuestSealDojo.PalRole.ArchGuardian, 17.5f, 16.5f, 215f, 3.90f, 5.0f, 2.15f);
        SpawnPal("Pal_Relaxaurus",  "佩克龙 · 沙漠绿洲巨龙",   42, 2, 290, QuestSealDojo.PalRole.ColossalBoss, 15.2f, 10.5f, 232f, 4.95f, 5.5f, 1.35f);

        // --- B. 14 BIOME-NATIVE SMALL PACK MOBS (0.92m ~ 1.48m — grazing, swimming, scouting & pack-aggro!) ---
        // Windswept Hills: Lamball Flock (棉悠悠群) + Foxparks Pack (火绒狐群)
        SpawnPal("Pal_Lamball",   "棉悠悠",  5, 1, 45, QuestSealDojo.PalRole.OasisGrazer,  -4.0f,  8.6f, 135f, 0.96f, 4.2f, 1.55f);
        SpawnPal("Pal_Lamball",   "棉悠悠",  6, 1, 48, QuestSealDojo.PalRole.OasisGrazer,  -5.6f, 10.4f, 155f, 1.02f, 4.5f, 1.55f);
        SpawnPal("Pal_Lamball",   "棉悠悠",  5, 1, 45, QuestSealDojo.PalRole.OasisGrazer,  -2.8f, 11.4f, 175f, 0.92f, 4.0f, 1.50f);
        SpawnPal("Pal_Lamball",   "棉悠悠",  7, 1, 52, QuestSealDojo.PalRole.OasisGrazer,  -7.2f, 12.2f, 120f, 1.04f, 4.8f, 1.60f);

        SpawnPal("Pal_Foxparks",  "火绒狐", 10, 4, 62, QuestSealDojo.PalRole.PackScout,     3.4f,  8.4f, 205f, 1.08f, 5.0f, 2.35f);
        SpawnPal("Pal_Foxparks",  "火绒狐", 11, 4, 66, QuestSealDojo.PalRole.PackScout,     5.2f, 11.0f, 220f, 1.12f, 5.2f, 2.40f);
        SpawnPal("Pal_Foxparks",  "火绒狐", 12, 4, 70, QuestSealDojo.PalRole.PackScout,    -1.0f, 14.5f, 180f, 1.06f, 4.8f, 2.35f);

        // Crystal Lake & Astral Snow Border: Pengullet Waddle (企丸丸群) + Chillet Snow Scouts (疾旋鼬群)
        SpawnPal("Pal_Pengullet", "企丸丸",  8, 2, 52, QuestSealDojo.PalRole.LagoonSwimmer, -5.2f,  6.2f, 118f, 0.94f, 3.2f, 1.45f);
        SpawnPal("Pal_Pengullet", "企丸丸",  9, 2, 56, QuestSealDojo.PalRole.LagoonSwimmer, -7.2f,  7.8f, 145f, 0.98f, 3.5f, 1.45f);
        SpawnPal("Pal_Pengullet", "企丸丸", 14, 2, 68, QuestSealDojo.PalRole.LagoonSwimmer, -3.5f, 26.5f, 165f, 1.02f, 4.2f, 1.55f);
        SpawnPal("Pal_Pengullet", "企丸丸", 15, 2, 72, QuestSealDojo.PalRole.LagoonSwimmer,  5.5f, 27.5f, 210f, 1.04f, 4.2f, 1.55f);

        SpawnPal("Pal_Chillet",   "疾旋鼬", 16, 3, 86, QuestSealDojo.PalRole.PackScout,    -3.2f, 15.2f, 165f, 1.38f, 5.8f, 2.55f);
        SpawnPal("Pal_Chillet",   "疾旋鼬", 18, 3, 94, QuestSealDojo.PalRole.PackScout,     2.8f, 24.5f, 195f, 1.44f, 5.8f, 2.55f);
        SpawnPal("Pal_Chillet",   "疾旋鼬", 20, 3, 102, QuestSealDojo.PalRole.PackScout,   -4.5f, 31.5f, 175f, 1.50f, 6.5f, 2.65f);

        // --- C. 360° Perimeter Mountain Ridge & Meadow Foliage ---
        Random.InitState(202612);
        for (int i = 0; i < 32; i++)
        {
            float ang = i * (Mathf.PI * 2f / 32f) + Random.Range(-0.04f, 0.04f);
            float dist = Random.Range(54f, 92f);
            float x = Mathf.Cos(ang) * dist;
            float z = Mathf.Sin(ang) * dist;
            if (z > 24f && Mathf.Abs(x) < 20f) continue; // Keep clear majestic view of the World Tree!
            string asset = (i % 3 == 0) ? "DesertCliff" : ((i % 3 == 1) ? "DesertBoulderA" : "DesertBoulderB");
            float sc = asset == "DesertCliff" ? Random.Range(1.75f, 2.55f) : Random.Range(1.95f, 3.10f);
            var mtn = Place(asset, x, z, (ang * Mathf.Rad2Deg) + 180f, sc, 0.65f, 0f, 0f, false);
            if (x < -16f && z > 8f)
                foreach (var r in mtn.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = matObsidian;
            else if (z > 28f && x < 18f)
                foreach (var r in mtn.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = matGlacierIce;
        }

        Vector2[] meadowFerns = {
            new Vector2(-3.2f, 4.2f), new Vector2(-4.4f, 9.2f), new Vector2(-8.6f, 7.2f), new Vector2(-9.8f, 5.6f),
            new Vector2( 5.8f, 6.2f), new Vector2( 8.6f, 7.4f), new Vector2( 3.5f, 2.3f), new Vector2( 2.0f, 3.7f),
            new Vector2( 4.6f, 4.9f), new Vector2(-4.8f, 2.8f),
        };
        for (int i = 0; i < meadowFerns.Length; i++)
            Place("Fern02", meadowFerns[i].x, meadowFerns[i].y, i * 67f, Random.Range(0.85f, 1.22f), 0.05f, 0f, 0f, false);

        // Ambient floating Palworld breeze pollen & cyan Paldium motes!
        var dustGo = new GameObject("Palpagos Ambient Motes");
        dustGo.transform.SetParent(nature, false);
        dustGo.transform.position = new Vector3(0f, 3.2f, 8.0f);
        var dps = dustGo.AddComponent<ParticleSystem>();
        var dm = dps.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 1f, 0.72f, 0.85f), new Color(0.28f, 0.94f, 1f, 0.85f));
        dm.maxParticles = 140;
        var dem = dps.emission; dem.rateOverTime = 24f;
        var dsh = dps.shape; dsh.shapeType = ParticleSystemShapeType.Box; dsh.scale = new Vector3(26f, 6f, 26f);
        var dpr = dustGo.GetComponent<ParticleSystemRenderer>();
        var sparkTexAsset = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Highlands/Forms/Resources/SoftBokehSpark_256.png");
        var dustMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "AstralStardustMat" };
        dustMat.SetFloat("_Surface", 1f); dustMat.SetFloat("_Blend", 2f);
        if (sparkTexAsset) dustMat.SetTexture("_BaseMap", sparkTexAsset);
        dustMat.SetColor("_BaseColor", new Color(0.92f, 0.98f, 1f, 0.9f));
        dpr.sharedMaterial = HighlandAssets.SaveAsset(dustMat, HighlandAssets.MatDir + "AstralStardustMat.mat");
    }
}

public static class HighlandCamp
{
    public static void Apply(Transform prairie)
    {
        HighlandAssets.PrepareImports();
        // Remove any legacy camp lantern or stray Highland Lantern
        var oldCamp = GameObject.Find("Camp lantern");
        if (oldCamp) Object.DestroyImmediate(oldCamp);
        foreach (Transform c in prairie.Cast<Transform>().ToArray())
            if (c.name == "Highland Lantern" || c.name == "Highland Sanctuary Camp")
                Object.DestroyImmediate(c.gameObject);

        var camp = new GameObject("Highland Sanctuary Camp").transform;
        camp.SetParent(prairie, false);

        // 1. Photogrammetry Stone Fire Pit tucked cleanly onto the left-rear sanctuary terrace (zero foreground clutter!)
        Vector3 firePos = new Vector3(-2.45f, 0.0f, 1.35f);
        HighlandAssets.InstantiateCurated("StoneFirePit", camp, firePos, 18f, 0.85f);

        // Glowing ember mound + crossed charred oak logs inside StoneFirePit
        var emberMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CampEmbers" };
        emberMat.SetColor("_BaseColor", new Color(0.18f, 0.06f, 0.02f));
        emberMat.SetColor("_EmissionColor", new Color(1.0f, 0.36f, 0.04f) * 3.8f);
        emberMat.EnableKeyword("_EMISSION");
        emberMat = HighlandAssets.SaveAsset(emberMat, HighlandAssets.MatDir + "CampEmbers.mat");

        var coal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        coal.name = "Glowing ember bed";
        coal.transform.SetParent(camp, false);
        coal.transform.position = firePos + Vector3.up * 0.11f;
        coal.transform.localScale = new Vector3(0.56f, 0.14f, 0.56f);
        Object.DestroyImmediate(coal.GetComponent<Collider>());
        coal.GetComponent<Renderer>().sharedMaterial = emberMat;

        var charMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CharredLog" };
        charMat.SetColor("_BaseColor", new Color(0.14f, 0.09f, 0.06f));
        charMat.SetFloat("_Smoothness", 0.12f);
        charMat.SetColor("_EmissionColor", new Color(0.65f, 0.16f, 0.02f) * 0.8f);
        charMat.EnableKeyword("_EMISSION");
        charMat = HighlandAssets.SaveAsset(charMat, HighlandAssets.MatDir + "CharredLog.mat");

        for (int i = 0; i < 4; i++)
        {
            var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            log.name = "Campfire log " + i;
            log.transform.SetParent(camp, false);
            float a = i * 88f + 15f;
            log.transform.position = firePos + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.12f, 0.18f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.12f);
            log.transform.rotation = Quaternion.Euler(68f, a, 0f);
            log.transform.localScale = new Vector3(0.08f, 0.34f, 0.08f);
            Object.DestroyImmediate(log.GetComponent<Collider>());
            log.GetComponent<Renderer>().sharedMaterial = charMat;
        }

        // Warm Firelight PointLight
        var fireLightGo = new GameObject("Campfire warm light");
        fireLightGo.transform.SetParent(camp, false);
        fireLightGo.transform.position = firePos + Vector3.up * 0.65f;
        var fl = fireLightGo.AddComponent<Light>();
        fl.type = LightType.Point;
        fl.color = new Color(1.0f, 0.62f, 0.28f);
        fl.intensity = 3.0f;
        fl.range = 6.2f;
        fl.shadows = LightShadows.None;

        // Animated Campfire Flame & Rising Ember ParticleSystem
        var flameGo = new GameObject("Campfire flames");
        flameGo.transform.SetParent(camp, false);
        flameGo.transform.position = firePos + Vector3.up * 0.22f;
        var ps = flameGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.24f, 0.95f), new Color(1f, 0.28f, 0.04f, 0.85f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;
        var em = ps.emission; em.rateOverTime = 28f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.radius = 0.20f; sh.angle = 12f;
        var colLife = ps.colorOverLifetime; colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.88f, 0.40f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 0.55f), new GradientColorKey(new Color(0.25f, 0.06f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.15f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = grad;
        var pr = flameGo.GetComponent<ParticleSystemRenderer>();
        var flameMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "CampFlameMat" };
        flameMat.SetFloat("_Surface", 1f);
        flameMat.SetFloat("_Blend", 2f); // Additive
        flameMat.SetColor("_BaseColor", new Color(1f, 0.62f, 0.18f, 1f));
        pr.sharedMaterial = HighlandAssets.SaveAsset(flameMat, HighlandAssets.MatDir + "CampFlameMat.mat");

        // 2. Weathered Oak Table + Glowing Storm Lantern + Forged-Iron Treasure Chest tucked neatly beside the left hearth!
        Vector3 tblPos = new Vector3(-3.35f, 0.0f, 0.35f);
        HighlandAssets.InstantiateCurated("WoodenTable", camp, tblPos, 32f, 0.88f);

        Vector3 lanternPos = tblPos + new Vector3(0.08f, 0.68f, 0.04f);
        HighlandAssets.InstantiateCurated("StormLantern", camp, lanternPos, 15f, 0.92f);
        var lLightGo = new GameObject("Storm lantern light");
        lLightGo.transform.SetParent(camp, false);
        lLightGo.transform.position = lanternPos + Vector3.up * 0.20f;
        var ll = lLightGo.AddComponent<Light>();
        ll.type = LightType.Point;
        ll.color = new Color(1.0f, 0.72f, 0.32f);
        ll.intensity = 2.0f;
        ll.range = 5.5f;

        Vector3 chestPos = new Vector3(-2.65f, 0.0f, -0.85f);
        HighlandAssets.InstantiateCurated("TreasureChest", camp, chestPos, 55f, 0.88f);
    }
}

public static class AlpineHorizon
{
    public static void Apply(Transform prairie)
    {
        HighlandAssets.PrepareImports();

        // 1. Stylized Genshin Impact Sumeru Desert Procedural Skybox (Cerulean Zenith + Champagne Peach Horizon + Painted Clouds + Sun Halo)
        var genshinSkyShader = Shader.Find("Dojo/GenshinDesertSky");
        var cloudNoise = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Highlands/Forms/Resources/WispyPlasmaNoise_512.png");
        if (genshinSkyShader)
        {
            var skyMat = new Material(genshinSkyShader) { name = "GenshinDesertSky" };
            if (cloudNoise) skyMat.SetTexture("_NoiseTex", cloudNoise);
            skyMat.SetVector("_SunDir", new Vector4(0.32f, 0.42f, 0.85f, 0f));
            skyMat = HighlandAssets.SaveAsset(skyMat, HighlandAssets.MatDir + "GenshinDesertSky.mat");
            RenderSettings.skybox = skyMat;
        }
        var desertTex = AssetDatabase.LoadAssetAtPath<Texture2D>(HighlandAssets.SharedPbr + "DesertSky.jpg");

        // 2. Genshin Luminous Golden-Champagne Sunlight (soft anime shadows, warm 3/4 front-key!)
        var sun = RenderSettings.sun;
        if (sun)
        {
            sun.color = new Color(1.0f, 0.94f, 0.80f);
            sun.intensity = 1.72f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.36f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.35f;
            sun.transform.rotation = Quaternion.Euler(36f, 142f, 0f);
        }

        // 3. Genshin Signature Luminous Warm-Cool Trilight (Cerulean Sky + Champagne Equator + Lavender Shadow Bounce!)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.52f, 0.78f, 1.00f);
        RenderSettings.ambientEquatorColor = new Color(0.95f, 0.83f, 0.67f);
        RenderSettings.ambientGroundColor = new Color(0.66f, 0.58f, 0.74f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.76f, 0.88f, 0.96f);
        RenderSettings.fogDensity = 0.0028f;

        // 4. Global URP Post-Processing Volume (Genshin Impact Dreamy Bloom + Vibrant Pastel Warm-Cool Color Filter!)
        var oldVol = prairie.Find("Highland Post Volume");
        if (oldVol) Object.DestroyImmediate(oldVol.gameObject);
        var volGo = new GameObject("Highland Post Volume");
        volGo.transform.SetParent(prairie, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;

        string profPath = HighlandAssets.CuratedRoot + "HighlandVolumeProfile.asset";
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        var tm = profile.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.ACES);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.06f); // Selective HDR bloom — only magic, crystals & sun rim glow, never chalky walls!
        bloom.intensity.Override(0.42f);
        bloom.scatter.Override(0.70f);

        var ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.Override(0.06f);
        ca.contrast.Override(15f);
        ca.saturation.Override(14f);
        ca.colorFilter.Override(new Color(1.01f, 0.99f, 0.96f));

        var wb = profile.Add<WhiteBalance>(true);
        wb.temperature.Override(5f);
        wb.tint.Override(2f);

        var lgg = profile.Add<LiftGammaGain>(true);
        lgg.lift.Override(new Vector4(0.95f, 0.97f, 1.04f, -0.02f)); // Crisp cool sapphire shadows!
        lgg.gain.Override(new Vector4(1.04f, 1.01f, 0.95f, 0.02f));  // Warm golden-hour sunlit highlights!

        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.14f);
        vig.smoothness.Override(0.58f);

        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profPath))
            AssetDatabase.DeleteAsset(profPath);
        AssetDatabase.CreateAsset(profile, profPath);
        foreach (var comp in profile.components)
        {
            comp.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(comp, profile);
        }
        EditorUtility.SetDirty(profile);
        vol.sharedProfile = profile;

        // 5. Bake Cubemap directly from 4K Desert Panorama for rich golden sky & sand reflections
        var oldProbe = prairie.Find("Highland Sky Reflections");
        if (oldProbe) Object.DestroyImmediate(oldProbe.gameObject);
        if (desertTex)
        {
            var cube = BakeSkyCubemap(desertTex, 112f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 1.05f;
        }
        DynamicGI.UpdateEnvironment();
    }

    static Cubemap BakeSkyCubemap(Texture2D pano, float rotationDeg)
    {
        string srcPath = AssetDatabase.GetAssetPath(pano);
        var imp = AssetImporter.GetAtPath(srcPath) as TextureImporter;
        bool wasReadable = imp && imp.isReadable;
        if (imp && !wasReadable) { imp.isReadable = true; imp.SaveAndReimport(); }

        const int res = 128;
        var cube = new Cubemap(res, TextureFormat.RGBA32, true) { name = "AlpsReflectionCube" };
        float rotRad = rotationDeg * Mathf.Deg2Rad;
        float cosR = Mathf.Cos(rotRad), sinR = Mathf.Sin(rotRad);

        CubemapFace[] faces = {
            CubemapFace.PositiveX, CubemapFace.NegativeX,
            CubemapFace.PositiveY, CubemapFace.NegativeY,
            CubemapFace.PositiveZ, CubemapFace.NegativeZ
        };
        foreach (var face in faces)
        {
            var cols = new Color[res * res];
            for (int y = 0; y < res; y++)
            {
                float v = (y + 0.5f) / res * 2f - 1f;
                for (int x = 0; x < res; x++)
                {
                    float u = (x + 0.5f) / res * 2f - 1f;
                    Vector3 d;
                    switch (face)
                    {
                        case CubemapFace.PositiveX: d = new Vector3( 1, -v, -u); break;
                        case CubemapFace.NegativeX: d = new Vector3(-1, -v,  u); break;
                        case CubemapFace.PositiveY: d = new Vector3( u,  1,  v); break;
                        case CubemapFace.NegativeY: d = new Vector3( u, -1, -v); break;
                        case CubemapFace.PositiveZ: d = new Vector3( u, -v,  1); break;
                        default:                    d = new Vector3(-u, -v, -1); break;
                    }
                    d.Normalize();
                    float rx = d.x * cosR - d.z * sinR;
                    float rz = d.x * sinR + d.z * cosR;
                    float pu = Mathf.Repeat(Mathf.Atan2(rx, rz) / (2f * Mathf.PI) + 0.5f, 1f);
                    float pv = Mathf.Clamp01(Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI + 0.5f);
                    cols[y * res + x] = pano.GetPixelBilinear(pu, pv);
                }
            }
            cube.SetPixels(cols, face);
        }
        cube.Apply(true, true);
        if (imp && !wasReadable) { imp.isReadable = false; imp.SaveAndReimport(); }
        return HighlandAssets.SaveAsset(cube, HighlandAssets.CuratedRoot + "AlpsReflectionCube.asset");
    }
}
}
