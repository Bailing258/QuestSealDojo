using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuestSealDojo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class FantasyKingdomWorld
{
    public const string DemoScenePath = "Assets/FantasyKingdom/Scenes/Demo.unity";

    // Scenic emerald hilltop crest facing directly NE (+42 deg) overlooking the full valley, Palworld Bosses, River, Waterfall & Royal Castle!
    public static readonly Vector3 SpawnOriginFK = new Vector3(59.4f, -14.8f, 169.8f);
    public const float CastleFacingYaw = 42f;
    public static Vector3 CastleDir => Quaternion.Euler(0f, CastleFacingYaw, 0f) * Vector3.forward;
    public static Vector3 CastleRight => Quaternion.Euler(0f, CastleFacingYaw, 0f) * Vector3.right;

    public static float TrueTerrainY(Terrain terrain, Vector3 worldPos)
    {
        if (!terrain || !terrain.terrainData) return 0f;
        return terrain.SampleHeight(worldPos) + terrain.transform.position.y;
    }

    public static float SampleGroundY(Terrain terrain, Vector3 worldPos)
    {
        if (!terrain || !terrain.terrainData) return 0f;
        float raw = TrueTerrainY(terrain, worldPos);
        // Smooth flat stone overlook terrace around (0, 0, 0) (r < 4.5m) so VR spawn, Warden NPC & jump checks sit cleanly at y = 0!
        float d = new Vector2(worldPos.x, worldPos.z).magnitude;
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.2f, 8.8f, d));
        return Mathf.Lerp(0f, raw, blend);
    }

    static MeshCollider BuildWalkableCollider(Transform parent, Terrain terrain)
    {
        const int segs = 120;
        const float halfSize = 130f; // 260m x 260m walkable VR meadow + valley + fortress road!
        var mesh = new Mesh { name = "FantasyKingdomWalkableGround", indexFormat = IndexFormat.UInt32 };
        var verts = new Vector3[(segs + 1) * (segs + 1)];
        var tris = new int[segs * segs * 6];
        int vi = 0;
        for (int z = 0; z <= segs; z++)
        {
            float wz = Mathf.Lerp(-halfSize, halfSize, z / (float)segs);
            for (int x = 0; x <= segs; x++)
            {
                float wx = Mathf.Lerp(-halfSize, halfSize, x / (float)segs);
                float wy = SampleGroundY(terrain, new Vector3(wx, 0f, wz));
                verts[vi++] = new Vector3(wx, wy, wz);
            }
        }
        int ti = 0;
        for (int z = 0; z < segs; z++)
        {
            for (int x = 0; x < segs; x++)
            {
                int i0 = z * (segs + 1) + x;
                int i1 = i0 + 1;
                int i2 = i0 + (segs + 1);
                int i3 = i2 + 1;
                tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
            }
        }
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh = HighlandAssets.SaveAsset(mesh, HighlandAssets.MeshDir + "FantasyKingdomWalkableGround.asset");

        var go = new GameObject("FantasyKingdom Walkable Ground");
        go.transform.SetParent(parent, false);
        go.layer = SealEffects.FieldLayer;
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        return mc;
    }

    public static Terrain Apply(Scene targetScene, Transform prairie, GestureTravel travel, WandEncounter encounter, Font uiFont)
    {
        HighlandAssets.PrepareImports();

        // 1. Remove old procedural terrain visuals & legacy prairie props while keeping GestureTravel/SealEffects references clean
        if (prairie)
        {
            foreach (Transform child in prairie.Cast<Transform>().ToArray())
            {
                if (child.name == "Hand gesture trail guide") continue;
                Object.DestroyImmediate(child.gameObject);
            }
            var oldMf = prairie.GetComponent<MeshFilter>();
            if (oldMf) Object.DestroyImmediate(oldMf);
            var oldMr = prairie.GetComponent<MeshRenderer>();
            if (oldMr) Object.DestroyImmediate(oldMr);
            var oldMc = prairie.GetComponent<MeshCollider>();
            if (oldMc) Object.DestroyImmediate(oldMc);
        }

        // Remove any previous FantasyKingdomWorld root
        foreach (var r in targetScene.GetRootGameObjects())
            if (r.name == "FantasyKingdomWorld") Object.DestroyImmediate(r);

        // 2. Open FantasyKingdom Demo.unity additively and move all visual world roots cleanly into WandPrairie
        var demoScene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Additive);
        var fkRoot = new GameObject("FantasyKingdomWorld");
        SceneManager.MoveGameObjectToScene(fkRoot, targetScene);

        // Preserve exact ground height at SpawnOriginFK
        Terrain demoTerrain = null;
        foreach (var r in demoScene.GetRootGameObjects())
        {
            var t = r.GetComponentInChildren<Terrain>(true);
            if (t) { demoTerrain = t; break; }
        }
        float actualOriginY = demoTerrain
            ? demoTerrain.SampleHeight(new Vector3(SpawnOriginFK.x, 0f, SpawnOriginFK.z)) + demoTerrain.transform.position.y
            : SpawnOriginFK.y;
        Vector3 worldShift = new Vector3(-SpawnOriginFK.x, -actualOriginY, -SpawnOriginFK.z);

        string[] skipRoots = { "SceneSetup", "Canvas", "SceneIDMap" };
        foreach (var root in demoScene.GetRootGameObjects().ToArray())
        {
            if (skipRoots.Contains(root.name))
            {
                Object.DestroyImmediate(root);
                continue;
            }
            SceneManager.MoveGameObjectToScene(root, targetScene);
            root.transform.SetParent(fkRoot.transform, true);
            root.transform.position += worldShift;
        }

        // Close additive Demo scene cleanly
        EditorSceneManager.CloseScene(demoScene, true);
        SceneManager.SetActiveScene(targetScene);

        // Strip any extra Cameras, AudioListeners, desktop ProbeVolumes, or Missing Scripts imported from Demo.unity
        foreach (var cam in fkRoot.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(cam.gameObject);
        foreach (var al in fkRoot.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(al);
        foreach (var rp in fkRoot.GetComponentsInChildren<ReflectionProbe>(true))
        {
            if (rp.mode == ReflectionProbeMode.Realtime) rp.enabled = false;
        }
        foreach (var mb in fkRoot.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!mb) continue;
            string tn = mb.GetType().Name;
            if (tn.Contains("ProbeVolume")) Object.DestroyImmediate(mb);
        }
        foreach (var tr in fkRoot.GetComponentsInChildren<Transform>(true))
        {
            if (tr) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(tr.gameObject);
        }

        // Clear any stray trees/rocks right inside the 10m player spawn clearing OR directly blocking the narrow 18m castle sightline
        foreach (var mr in fkRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!mr || !mr.gameObject) continue;
            string n = mr.gameObject.name.ToLowerInvariant();
            bool isScatterTreeOrRock = n.Contains("tree") || n.Contains("pine") || n.Contains("bush") || n.Contains("rock") || n.Contains("stone");
            if (!isScatterTreeOrRock) continue;
            Vector3 p = mr.bounds.center;
            float distSpawn = new Vector2(p.x, p.z).magnitude;
            // Keep spawn pad + immediate front hero stage completely unobstructed
            if (distSpawn < 9.5f)
            {
                mr.gameObject.SetActive(false);
                continue;
            }
            // Clear the stray foreground & river-island pines right in the middle of the Royal Castle silhouette!
            float along = Vector2.Dot(new Vector2(p.x, p.z), new Vector2(CastleDir.x, CastleDir.z));
            float across = Mathf.Abs(Vector2.Dot(new Vector2(p.x, p.z), new Vector2(CastleRight.x, CastleRight.z)));
            if (along > 6f && along < 45f && across < 7.0f && mr.bounds.size.y > 2.5f)
                mr.gameObject.SetActive(false);
        }

        // 3. Configure Cinematic Golden-Afternoon Lighting + Official Unity 6 Fantasy Kingdom HDRI Skybox!
        Light mainSun = null;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            if (!mainSun) { mainSun = l; }
            else { Object.DestroyImmediate(l.gameObject); }
        }
        if (!mainSun)
        {
            mainSun = new GameObject("Kingdom Sun").AddComponent<Light>();
            mainSun.type = LightType.Directional;
        }

        // Disable FantasyKingdom's old RTS zoom volumes so our refined AAA Volume governs exposure & selective bloom cleanly
        var fkVols = fkRoot.transform.Find("Volumes");
        if (fkVols) fkVols.gameObject.SetActive(false);

        // Apply Genshin azure painted sky + refined AAA Post-Processing Volume, then lock in Golden-Hour Fantasy Kingdom Lighting!
        CuratedHighland.AlpineHorizon.Apply(prairie);

        mainSun.color = new Color(1.00f, 0.90f, 0.72f);
        mainSun.intensity = 2.35f;
        mainSun.shadows = LightShadows.Soft;
        mainSun.shadowStrength = 0.76f; // Crisp rich grounded shadows for dramatic 3D depth!
        mainSun.shadowBias = 0.035f;
        mainSun.shadowNormalBias = 0.32f;
        mainSun.transform.rotation = Quaternion.Euler(26f, 308f, 0f); // Golden 3/4 cross-lighting across Castle, Valley & Bosses!
        RenderSettings.sun = mainSun;

        // Deep Ghibli/Genshin warm-sun vs cool-sapphire shadow contrast (no washed-out flat ambient!)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.32f, 0.54f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.56f, 0.50f);
        RenderSettings.ambientGroundColor = new Color(0.18f, 0.24f, 0.20f);
        RenderSettings.reflectionIntensity = 0.85f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.66f, 0.80f, 0.95f);
        RenderSettings.fogDensity = 0.00175f;
        DynamicGI.UpdateEnvironment();

        // 4. Find shifted Terrain, tune LOD for Quest 3 GPU, & create 1:1 walkable MeshCollider on FieldLayer for VR locomotion + Pal ecology!
        var terrain = fkRoot.GetComponentInChildren<Terrain>(true);
        if (terrain)
        {
            terrain.heightmapPixelError = 12f;
            terrain.basemapDistance = 120f;
            terrain.detailObjectDistance = 35f;
            terrain.detailObjectDensity = 0.25f;
            terrain.treeDistance = 160f;
            terrain.treeBillboardDistance = 45f;
            terrain.treeMaximumFullLODCount = 16;
            terrain.shadowCastingMode = ShadowCastingMode.Off;
        }
        var walkable = BuildWalkableCollider(fkRoot.transform, terrain);
        if (travel) travel.ground = walkable;
        if (encounter) encounter.terrain = walkable;

        // 5. Place Sanctuary Camp, Palworld Base Landmarks & Full Living 10-Species Palworld Ecosystem onto FantasyKingdom!
        PopulatePalworldInKingdom(prairie, terrain, uiFont);

        Debug.Log($"[FantasyKingdomWorld] Integrated successfully! shift={worldShift}, terrain={(terrain ? terrain.name : "none")}, walkable tris={walkable.sharedMesh.triangles.Length / 3}");
        return terrain;
    }

    static void PopulatePalworldInKingdom(Transform prairie, Terrain terrain, Font uiFont)
    {
        var ecoRoot = new GameObject("Kingdom Palworld Ecosystem").transform;
        ecoRoot.SetParent(prairie, false);

        Vector3 Fwd = CastleDir;   // NE toward the Royal Castle!
        Vector3 Rgt = CastleRight; // SE across the sunlit hillside!

        Vector3 At(float forward, float right, float yOffset = 0f, bool onTerrace = false)
        {
            Vector3 p = Fwd * forward + Rgt * right;
            p.y = (onTerrace ? 0f : TrueTerrainY(terrain, p)) + yOffset;
            return p;
        }

        // Real 2K Photogrammetry PBR Materials (weathered medieval stone + walnut wood + brushed antique bronze — ZERO flat plastic!)
        Material MakePbrMat(string name, string texFolder, string texPrefix, Color tint, float metal, float smooth, Vector2 tiling, Color? emission = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (!string.IsNullOrEmpty(texFolder))
            {
                string root = HighlandAssets.SharedPbr + texFolder + "/" + texPrefix;
                var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "_diff_2k.jpg");
                var norm = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "_nor_gl_2k.jpg");
                var ao   = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "_ao_2k.jpg");
                if (diff) { m.SetTexture("_BaseMap", diff); m.SetTextureScale("_BaseMap", tiling); }
                if (norm) { m.SetTexture("_BumpMap", norm); m.SetFloat("_BumpScale", 0.95f); m.EnableKeyword("_NORMALMAP"); }
                if (ao)   { m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 0.78f); }
            }
            if (emission.HasValue) { m.SetColor("_EmissionColor", emission.Value); m.EnableKeyword("_EMISSION"); }
            return HighlandAssets.SaveAsset(m, HighlandAssets.MatDir + name + ".mat");
        }
        var matStone   = MakePbrMat("FK_PalStone",   "medieval_blocks_05", "medieval_blocks_05", new Color(0.92f, 0.90f, 0.85f), 0.04f, 0.26f, new Vector2(2.4f, 2.4f));
        var matTerrace = MakePbrMat("FK_TerraceStone","medieval_blocks_05", "medieval_blocks_05", new Color(0.92f, 0.90f, 0.86f), 0.03f, 0.22f, new Vector2(7.5f, 7.5f));
        var matWood    = MakePbrMat("FK_PalWood",    "wood_table_001",     "wood_table_001",     new Color(0.76f, 0.68f, 0.60f), 0.04f, 0.34f, new Vector2(1.5f, 1.5f));
        var matMetal   = MakePbrMat("FK_PalMetal",   null,                 null,                 new Color(0.22f, 0.20f, 0.18f), 0.76f, 0.56f, Vector2.one);
        var matGold    = MakePbrMat("FK_PalGold",    null,                 null,                 new Color(0.78f, 0.62f, 0.30f), 0.82f, 0.66f, Vector2.one);
        var matCyan    = MakePbrMat("FK_PalCyan",    null,                 null,                 new Color(0.14f, 0.72f, 0.92f), 0.15f, 0.88f, Vector2.one, new Color(0.12f, 0.68f, 1.0f) * 1.45f);
        var matJade    = MakePbrMat("FK_PalJade",    null,                 null,                 new Color(0.14f, 0.82f, 0.44f), 0.12f, 0.86f, Vector2.one, new Color(0.12f, 0.82f, 0.42f) * 1.65f);

        // --- 0. Carved Medieval Stone Castle-Overlook Terrace embedded seamlessly into the hillside (ZERO floating props!) ---
        var terraceGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        terraceGo.name = "Kingdom Stone Overlook Terrace";
        terraceGo.transform.SetParent(ecoRoot, false);
        terraceGo.transform.position = new Vector3(0.4f, -0.78f, 0.8f);
        terraceGo.transform.localScale = new Vector3(9.4f, 0.78f, 9.4f); // Top flush at y = 0.0, skirt extends 1.56m into the hill!
        Object.DestroyImmediate(terraceGo.GetComponent<Collider>());
        var tMr = terraceGo.GetComponent<MeshRenderer>();
        tMr.sharedMaterial = matTerrace;
        tMr.shadowCastingMode = ShadowCastingMode.Off;
        tMr.receiveShadows = true;

        // Subtle stepped stone rim + lush Fantasy Kingdom grass & bushes framing the terrace edge organically!
        var trimGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trimGo.name = "Terrace Stone Rim";
        trimGo.transform.SetParent(ecoRoot, false);
        trimGo.transform.position = new Vector3(0.4f, -0.86f, 0.8f);
        trimGo.transform.localScale = new Vector3(10.0f, 0.80f, 10.0f);
        Object.DestroyImmediate(trimGo.GetComponent<Collider>());
        trimGo.GetComponent<MeshRenderer>().sharedMaterial = matStone;

        string[] fkFoliagePaths = {
            "Assets/FantasyKingdom/Art/Prefabs/Foliage/Scatter/Scatter_Grass_01.prefab",
            "Assets/FantasyKingdom/Art/Prefabs/Foliage/Scatter/Scatter_Grass_04.prefab",
            "Assets/FantasyKingdom/Art/Prefabs/Foliage/Scatter/Scatter_Grass_09.prefab",
            "Assets/FantasyKingdom/Art/Prefabs/Foliage/Trees/Bush_01.prefab",
            "Assets/FantasyKingdom/Art/Prefabs/Foliage/Trees/Bush_02.prefab"
        };
        for (int fi = 0; fi < 16; fi++)
        {
            float ang = fi * (360f / 16f) * Mathf.Deg2Rad;
            // Leave center castle sightline open, frame the left/right terrace perimeter with lush bushes & meadow grass!
            Vector3 fp = new Vector3(0.4f + Mathf.Cos(ang) * 4.85f, 0f, 0.8f + Mathf.Sin(ang) * 4.85f);
            fp.y = TrueTerrainY(terrain, fp) - 0.04f;
            var pref = AssetDatabase.LoadAssetAtPath<GameObject>(fkFoliagePaths[fi % fkFoliagePaths.Length]);
            if (!pref) continue;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pref);
            inst.name = "TerraceFoliage_" + fi;
            inst.transform.SetParent(ecoRoot, false);
            inst.transform.SetPositionAndRotation(fp, Quaternion.Euler(0f, fi * 47f, 0f));
            inst.transform.localScale = Vector3.one * ((fi % 5 >= 3) ? 0.65f : 1.05f);
        }

        GameObject SpawnProp(string fbxName, float forward, float right, float yawRelCastle, float scale, float sink = 0.02f, bool onTerrace = false)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Highlands/Props/Models/{fbxName}.fbx");
            if (!src) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = fbxName;
            inst.transform.SetParent(ecoRoot, false);
            inst.transform.SetPositionAndRotation(At(forward, right, -sink, onTerrace), Quaternion.Euler(0f, CastleFacingYaw + yawRelCastle, 0f));
            inst.transform.localScale = Vector3.one * scale;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var orig = r.sharedMaterials;
                var remapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string mn = orig[i] ? orig[i].name.ToLowerInvariant() : "";
                    if (mn.Contains("jade") || mn.Contains("emerald") || fbxName.Contains("Lifmunk")) remapped[i] = matJade;
                    else if (mn.Contains("glow") || mn.Contains("cyan") || mn.Contains("paldium") || mn.Contains("crystal") || mn.Contains("screen")) remapped[i] = matCyan;
                    else if (mn.Contains("gold") || mn.Contains("brass")) remapped[i] = matGold;
                    else if (mn.Contains("wood") || mn.Contains("oak")) remapped[i] = matWood;
                    else if (mn.Contains("metal") || mn.Contains("iron") || mn.Contains("frame")) remapped[i] = matMetal;
                    else remapped[i] = matStone;
                }
                r.sharedMaterials = remapped;
            }
            return inst;
        }

        void SpawnPal(string asset, string cnName, int lv, int elem, int hp, PalRole role, float forward, float right, float yawRelCastle, float heightScale, float patrol, float speed)
        {
            Vector3 pos = At(forward, right, 0f, false);
            var go = HighlandAssets.InstantiateCurated(asset, ecoRoot, pos, CastleFacingYaw + yawRelCastle, 1.0f);
            go.name = $"{asset}_{cnName}";
            var agent = go.AddComponent<PalCreatureAgent>();
            agent.Configure(cnName, lv, elem, hp, role, heightScale, patrol, speed, uiFont);
        }

        // --- A. Clean, Wide-Open Sanctuary & Far-Flanked Palworld Landmarks (ZERO foreground clutter!) ---
        // Fast Travel Statue tucked gracefully by the left pine ridge (16m out, clad in 2K medieval stone + antique bronze!)
        var ft = SpawnProp("Pal_FastTravelStatue", 15.5f, -13.5f, 48f, 0.92f, 0.08f, false);
        ft.name = "Pal_FastTravelStatue";

        // Palbox Terminal tucked cleanly on the right sunlit meadow knoll (OUT of the river, OUT of the player's face!)
        var pb = SpawnProp("Pal_Palbox", 13.0f, 14.5f, -45f, 0.90f, 0.06f, false);
        pb.name = "Pal_Palbox";

        var vfxMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Highlands/Forms/Resources/SpellForm.mat");

        // --- A2. Camp Illuminated 3D Open Grimoire Spellbook Lectern sitting flush on the RIGHT terrace edge ---
        var bookPrefab = BuildGrimoirePrefab();
        var lecternBase = SpawnProp("ArcaneScrollShrine", 3.10f, 2.45f, 152f, 0.78f, 0.02f, true);
        if (lecternBase)
        {
            lecternBase.name = "CampGrimoireLectern";
            foreach (Transform c in lecternBase.transform.Cast<Transform>().ToArray())
                if (c.name.Contains("Scroll") || c.name.Contains("Halo")) Object.DestroyImmediate(c.gameObject);
            var openBookGo = new GameObject("CampGrimoireBookUI");
            openBookGo.transform.SetParent(lecternBase.transform, false);
            openBookGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            openBookGo.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            var bookUi = openBookGo.AddComponent<GrimoireBookUI>();
            bookUi.previewChapter = 60;
            bookUi.previewRow = 0;
            bookUi.Initialize(new GrimoireProgression(false), uiFont, bookPrefab, vfxMat, true);
        }

        // 4 Exploration Scroll Shrines spaced naturally across the 4 scenic zones of the Kingdom
        var shrines = new (string id, string title, float fwd, float rgt, float yaw)[]
        {
            ("shrine_0", "翠谷卷轴碑", 18.0f, -19.0f,  42f),
            ("shrine_1", "河畔卷轴碑", 24.0f,  19.5f, -55f),
            ("shrine_2", "古堡卷轴碑", 44.0f,  -4.0f, 175f),
            ("shrine_3", "红枫卷轴碑", 38.0f, -24.5f, 125f),
        };
        foreach (var sh in shrines)
        {
            var sgo = SpawnProp("ArcaneScrollShrine", sh.fwd, sh.rgt, sh.yaw, 0.95f, 0.06f, false);
            if (!sgo) continue;
            sgo.name = "ScrollShrine_" + sh.id;
            var comp = sgo.AddComponent<ArcaneScrollShrine>();
            comp.Configure(sh.id, sh.title, uiFont);
        }

        // Tasteful Paldium Crystal Ore Nodes spaced naturally along trails (replaced smooth green blobs for crisp stone-crystal realism!)
        SpawnProp("Pal_PaldiumOre", 14.5f, -16.5f, 20f, 0.95f, 0.08f, false);
        SpawnProp("Pal_PaldiumOre", 23.0f, 16.5f, -45f, 1.05f, 0.08f, false);
        SpawnProp("Pal_PaldiumOre", 34.0f, -18.0f, 65f, 1.15f, 0.08f, false);

        // --- B. 6 COLOSSAL PALWORLD BIOME BOSSES SPREAD WIDE ACROSS THE BREATHING KINGDOM VALLEY (22m ~ 58m!) ---
        SpawnPal("Pal_Mammorest",   "森猛犸 · 王城翠谷巨兽",   38, 1, 360, PalRole.ColossalBoss, 26.5f, -18.5f, 145f, 4.90f, 7.0f, 1.25f);
        SpawnPal("Pal_Grizzbolt",   "暴电熊 · 雷霆霸主",       40, 4, 310, PalRole.ColossalBoss, 19.5f, -11.5f, 152f, 4.25f, 6.0f, 1.45f);
        SpawnPal("Pal_Relaxaurus",  "佩克龙 · 翡翠河谷巨龙",   42, 2, 290, PalRole.ColossalBoss, 29.0f,  13.5f, 212f, 4.55f, 6.0f, 1.35f);
        SpawnPal("Pal_Anubis",      "阿努比斯 · 王城守护法老", 47, 1, 320, PalRole.ArchGuardian, 44.0f,   3.5f, 192f, 3.85f, 5.5f, 2.10f);
        SpawnPal("Pal_Blazamut",    "焰煌 · 红枫炽焰领主",     49, 4, 420, PalRole.ColossalBoss, 44.0f, -23.5f, 138f, 5.10f, 7.0f, 1.35f);
        SpawnPal("Pal_Frostallion", "唤冬兽 · 苍穹圣兽",       50, 2, 440, PalRole.ColossalBoss, 43.0f,  18.5f, 218f, 5.05f, 7.5f, 1.60f);

        // --- C. 14 SMALL PACK MOBS IN AIRY, NATURAL GRAZING POCKETS (ZERO PILE-UP!) ---
        SpawnPal("Pal_Lamball",   "棉悠悠",  5, 1, 45, PalRole.OasisGrazer,  14.5f,  -8.2f, 135f, 0.92f, 4.5f, 1.45f);
        SpawnPal("Pal_Lamball",   "棉悠悠",  6, 1, 48, PalRole.OasisGrazer,  17.2f, -10.4f, 155f, 0.96f, 4.5f, 1.50f);
        SpawnPal("Pal_Lamball",   "棉悠悠",  5, 1, 45, PalRole.OasisGrazer,  18.8f,  -5.8f, 175f, 0.90f, 4.5f, 1.45f);
        SpawnPal("Pal_Lamball",   "棉悠悠",  7, 1, 52, PalRole.OasisGrazer,  22.5f, -13.2f, 125f, 0.98f, 5.0f, 1.55f);

        SpawnPal("Pal_Foxparks",  "火绒狐", 10, 4, 62, PalRole.PackScout,    15.5f,   7.4f, 205f, 1.02f, 5.2f, 2.25f);
        SpawnPal("Pal_Foxparks",  "火绒狐", 11, 4, 66, PalRole.PackScout,    19.8f,  10.2f, 220f, 1.06f, 5.2f, 2.35f);
        SpawnPal("Pal_Foxparks",  "火绒狐", 12, 4, 70, PalRole.PackScout,    24.0f,   2.4f, 185f, 1.02f, 5.0f, 2.30f);

        SpawnPal("Pal_Pengullet", "企丸丸",  8, 2, 52, PalRole.LagoonSwimmer, 19.0f,  12.5f, 122f, 0.92f, 3.6f, 1.40f);
        SpawnPal("Pal_Pengullet", "企丸丸",  9, 2, 56, PalRole.LagoonSwimmer, 22.5f,  15.2f, 148f, 0.96f, 3.8f, 1.40f);
        SpawnPal("Pal_Pengullet", "企丸丸", 14, 2, 68, PalRole.LagoonSwimmer, 33.5f,   8.5f, 170f, 0.98f, 4.5f, 1.50f);
        SpawnPal("Pal_Pengullet", "企丸丸", 15, 2, 72, PalRole.LagoonSwimmer, 36.0f,  16.5f, 210f, 1.00f, 4.5f, 1.50f);

        SpawnPal("Pal_Chillet",   "疾旋鼬", 16, 3, 86, PalRole.PackScout,    31.0f, -10.5f, 165f, 1.32f, 6.0f, 2.50f);
        SpawnPal("Pal_Chillet",   "疾旋鼬", 18, 3, 94, PalRole.PackScout,    38.0f,   5.2f, 195f, 1.38f, 6.0f, 2.50f);
        SpawnPal("Pal_Chillet",   "疾旋鼬", 20, 3, 102, PalRole.PackScout,   42.0f, -14.0f, 175f, 1.44f, 6.5f, 2.60f);

        // Soft floating sunlit pollen & cyan Paldium motes in the castle breeze!
        var dustGo = new GameObject("Kingdom Ambient Motes");
        dustGo.transform.SetParent(ecoRoot, false);
        dustGo.transform.position = At(10f, 0f, 3.2f);
        var dps = dustGo.AddComponent<ParticleSystem>();
        var dm = dps.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        dm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.72f, 0.85f), new Color(0.32f, 0.94f, 1f, 0.85f));
        dm.maxParticles = 120;
        var dem = dps.emission; dem.rateOverTime = 20f;
        var dsh = dps.shape; dsh.shapeType = ParticleSystemShapeType.Box; dsh.scale = new Vector3(26f, 6f, 26f);
        var dpr = dustGo.GetComponent<ParticleSystemRenderer>();
        var sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Highlands/Forms/Resources/SoftBokehSpark_256.png");
        var dustMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "KingdomMotesMat" };
        dustMat.SetFloat("_Surface", 1f); dustMat.SetFloat("_Blend", 2f);
        if (sparkTex) dustMat.SetTexture("_BaseMap", sparkTex);
        dustMat.SetColor("_BaseColor", new Color(0.95f, 0.98f, 1f, 0.9f));
        dpr.sharedMaterial = HighlandAssets.SaveAsset(dustMat, HighlandAssets.MatDir + "KingdomMotesMat.mat");
    }

    public static void SnapCampToTerrain(Transform prairie, Terrain terrain)
    {
        if (!prairie || !terrain) return;
        var camp = prairie.Find("Highland Sanctuary Camp");
        if (!camp) return;
        foreach (Transform child in camp)
        {
            Vector3 p = child.position;
            float gy = SampleGroundY(terrain, p);
            if (child.name.Contains("WoodenTable") || child.name.Contains("TreasureChest") || child.name.Contains("StoneFirePit"))
                child.position = new Vector3(p.x, gy - 0.01f, p.z);
            else if (child.name.Contains("StormLantern"))
            {
                var tbl = camp.Find("WoodenTable");
                if (tbl) child.position = new Vector3(p.x, tbl.position.y + 0.68f, p.z);
            }
            else if (child.name.Contains("Storm lantern light"))
            {
                var tbl = camp.Find("WoodenTable");
                if (tbl) child.position = new Vector3(p.x, tbl.position.y + 0.88f, p.z);
            }
            else if (child.name.Contains("Campfire") || child.name.Contains("ember"))
            {
                var fp = camp.Find("StoneFirePit");
                if (fp) child.position = new Vector3(p.x, fp.position.y + (child.name.Contains("light") ? 0.58f : 0.14f), p.z);
            }
        }
    }

    public static GameObject BuildGrimoirePrefab()
    {
        AssetDatabase.Refresh();
        var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Highlands/Props/Models/GrimoireBook.fbx");
        if (!src) return null;

        Material MakeMat(string name, Color col, float metal, float smooth, Color? em = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (em.HasValue) { m.SetColor("_EmissionColor", em.Value); m.EnableKeyword("_EMISSION"); }
            return HighlandAssets.SaveAsset(m, HighlandAssets.MatDir + name + ".mat");
        }

        var matLeather = MakeMat("Grimoire_LeatherMat", new Color(0.18f, 0.08f, 0.12f), 0.08f, 0.36f); // Deep royal burgundy leather
        var matGold    = MakeMat("Grimoire_GoldMat",    new Color(0.84f, 0.66f, 0.28f), 0.85f, 0.72f, new Color(0.18f, 0.12f, 0.02f)); // Antique brushed gold clasps
        var matPage    = MakeMat("Grimoire_PageMat",    new Color(0.92f, 0.87f, 0.76f), 0.00f, 0.14f); // Warm aged parchment
        var matGem     = MakeMat("Grimoire_GemMat",     new Color(0.18f, 0.78f, 0.98f), 0.18f, 0.94f, new Color(0.16f, 0.76f, 1.0f) * 1.85f);

        var temp = (GameObject)PrefabUtility.InstantiatePrefab(src);
        temp.name = "GrimoireBookPrefab";
        foreach (var r in temp.GetComponentsInChildren<Renderer>(true))
        {
            var orig = r.sharedMaterials;
            var remapped = new Material[orig.Length];
            for (int i = 0; i < orig.Length; i++)
            {
                string mn = orig[i] ? orig[i].name.ToLowerInvariant() : "";
                if (mn.Contains("gold")) remapped[i] = matGold;
                else if (mn.Contains("parchment") || mn.Contains("page")) remapped[i] = matPage;
                else if (mn.Contains("gem") || mn.Contains("cyan")) remapped[i] = matGem;
                else remapped[i] = matLeather;
            }
            r.sharedMaterials = remapped;
        }
        string prefabPath = HighlandAssets.PrefabDir + "GrimoireBookPrefab.prefab";
        var saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
        Object.DestroyImmediate(temp);
        return saved;
    }
}
