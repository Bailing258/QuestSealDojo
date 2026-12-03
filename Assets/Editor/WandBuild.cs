using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using QuestSealDojo;
using Object=UnityEngine.Object;

public static class WandBuild
{
    const string AssetsRoot="Assets/Coop/";
    const string Scene=AssetsRoot+"WandPrairie.unity";
    static Material Mat(string label,Color c,bool unlit=false)
    {
        string path=AssetsRoot+label+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){mat=new Material(Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Simple Lit"));AssetDatabase.CreateAsset(mat,path);}
        mat.SetColor("_BaseColor",c);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.24f);EditorUtility.SetDirty(mat);return mat;
    }
    public static void Prepare()
    {
        OptimizeAndroidTexturesForQuest();
        var scene=EditorSceneManager.OpenScene("Assets/SealPractice/SealPractice.unity");
        var old=Object.FindFirstObjectByType<SealEffects>();
        var locomotion=Object.FindFirstObjectByType<GestureTravel>();
        var player=new GameObject("Wand adventure");
        var fx=player.AddComponent<SealEffects>();EditorUtility.CopySerialized(old,fx);
        var travel=player.AddComponent<GestureTravel>();EditorUtility.CopySerialized(locomotion,travel);
        foreach(var root in scene.GetRootGameObjects())if(root!=player && root.name!="Prairie")Object.DestroyImmediate(root);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab");
        var rig=((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<OVRCameraRig>();
        rig.name="OVRCameraRig";rig.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,FantasyKingdomWorld.CastleFacingYaw,0));
        foreach(var cam in rig.GetComponentsInChildren<Camera>(true)){cam.clearFlags=CameraClearFlags.Skybox;cam.farClipPlane=450;cam.cullingMask|=1<<SealEffects.FieldLayer;var ucd=cam.GetUniversalAdditionalCameraData();if(ucd)ucd.renderPostProcessing=false;}
        var e=player.AddComponent<WandEncounter>();e.effects=fx;e.terrain=travel.ground;e.monster=CuratedHighland.HighlandCreature.Build();
        var npc=(GameObject)PrefabUtility.InstantiatePrefab(CuratedHighland.HighlandWarden.Build());
        npc.transform.SetPositionAndRotation(new Vector3(-0.85f,0,3.05f),Quaternion.LookRotation(new Vector3(0.85f,0,-3.05f)));e.warden=npc.transform;
        foreach(var wr in npc.GetComponentsInChildren<Renderer>(true))
            foreach(var wm in wr.sharedMaterials) if(wm && wm.HasProperty("_Metallic")) { wm.SetFloat("_Metallic",0.42f); wm.SetFloat("_Smoothness",0.48f); }
        var npcBlock=new GameObject("Warden collision");npcBlock.transform.position=npc.transform.position;npcBlock.layer=GestureTravel.ObstacleLayer;
        var capsule=npcBlock.AddComponent<CapsuleCollider>();capsule.radius=.28f;capsule.height=1.65f;capsule.center=Vector3.up*.825f;
        var camp=new GameObject("Camp lantern");camp.transform.position=new Vector3(2.8f,0,4);
        var gold=Mat("Wand brass",new Color(.85f,.59f,.25f));
        var jade=Mat("Wand crystal",new Color(.25f,.97f,.83f),true);
        var prairie=GameObject.Find("Prairie").transform;
        var uiFont=AssetDatabase.LoadAssetAtPath<Font>(AssetsRoot+"DojoUI.ttf");
        var fkTerrain=FantasyKingdomWorld.Apply(scene,prairie,travel,e,uiFont);
        CuratedHighland.HighlandCamp.Apply(prairie);
        FantasyKingdomWorld.SnapCampToTerrain(prairie,fkTerrain);
        RelicInstrument.Apply(prairie);
        var sign=prairie.Find("Hand gesture trail guide");
        if(sign)sign.position=new Vector3(-3.8f,0,-2.5f);
        e.traveller=Mat("Traveller cloak",new Color(.19f,.39f,.62f));e.lightStone=jade;
        var play=player.AddComponent<WandPlay>();play.rig=rig;play.encounter=e;play.travel=travel;play.font=uiFont;e.uiFont=uiFont;
        var mapSys=player.AddComponent<PalworldMapSystem>();mapSys.font=play.font;
        var ftObj=GameObject.Find("Pal_FastTravelStatue");if(ftObj)mapSys.fastTravelStatue=ftObj.transform;
        var pbObj=GameObject.Find("Pal_Palbox");if(pbObj)mapSys.palboxTerminal=pbObj.transform;
        play.heroWand=CuratedHighland.HighlandProps.Wand();
        play.grimoireBookPrefab=FantasyKingdomWorld.BuildGrimoirePrefab();
        play.grimoireMandalaMat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Highlands/Forms/Resources/SpellForm.mat");
        play.shaft=Mat("Wand walnut",new Color(.30f,.17f,.10f));play.band=gold;play.gem=jade;play.ink=Mat("Wand ink",new Color(.45f,1,.84f),true);
        var projectConfig=AssetDatabase.LoadAssetAtPath<OVRProjectConfig>("Assets/Oculus/OculusProjectConfig.asset");
        projectConfig.handTrackingSupport=OVRProjectConfig.HandTrackingSupport.ControllersOnly;EditorUtility.SetDirty(projectConfig);
        var settings=UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        foreach(var feature in settings.GetFeatures()) if(feature){
            string key=feature.GetType().Name;
            if(key=="HandTracking" || key=="MetaHandTrackingAim")feature.enabled=false;
            if(key=="OculusTouchControllerProfile"||key=="MetaQuestTouchPlusControllerProfile")feature.enabled=true;
            EditorUtility.SetDirty(feature);
        }
        EditorUtility.SetDirty(settings);
        PlayerSettings.Android.forceInternetPermission=true;
        PlayerSettings.Android.applicationEntry=AndroidApplicationEntry.GameActivity;
        PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)34;
        PlayerSettings.Android.preferredInstallLocation=AndroidPreferredInstallLocation.Auto;
        PlayerSettings.Android.bundleVersionCode=6;
        PlayerSettings.bundleVersion="0.5.1";
        if (EditorUserBuildSettings.androidBuildSubtarget != MobileTextureSubtarget.ASTC)
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{UnityEngine.Rendering.GraphicsDeviceType.Vulkan});
        string manifestPath = Path.Combine(Application.dataPath, "Plugins/Android/AndroidManifest.xml");
        if (!File.Exists(manifestPath) || !File.ReadAllText(manifestPath).Contains("UnityPlayerGameActivity"))
            OVRManifestPreprocessor.GenerateOrUpdateAndroidManifest(true);
        if (File.Exists(manifestPath))
        {
            string xml = File.ReadAllText(manifestPath);
            bool dirty = false;
            if (!xml.Contains("android.app.lib_name"))
            {
                xml = xml.Replace("</activity>", "      <meta-data android:name=\"android.app.lib_name\" android:value=\"game\" />\n    </activity>");
                dirty = true;
            }
            if (!xml.Contains("unityplayer.UnityActivity"))
            {
                xml = xml.Replace("</activity>", "      <meta-data android:name=\"unityplayer.UnityActivity\" android:value=\"true\" />\n    </activity>");
                dirty = true;
            }
            if (dirty) File.WriteAllText(manifestPath, xml);
        }
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        if(!play.font||!rig||!travel.ground || !EditorSceneManager.SaveScene(scene,Scene))throw new BuildFailedException("Incomplete wand scene");
        AssetDatabase.SaveAssets();
    }

    static void OptimizeAndroidTexturesForQuest()
    {
        string[] roots = { "Assets/FantasyKingdom", "Assets/Highlands" };
        var guids = AssetDatabase.FindAssets("t:Texture2D", roots);
        int updated = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || path.Contains("/Resources/ElementalVfx/")) continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer) continue;
                string lower = path.ToLowerInvariant();
                bool isHeavyDetail = importer.textureType == TextureImporterType.NormalMap ||
                    lower.Contains("_normal") || lower.Contains("_nor_") || lower.Contains("_mask") ||
                    lower.Contains("_ao") || lower.Contains("_arm") || lower.Contains("/terrain/");
                int targetMax = lower.EndsWith(".exr") || lower.EndsWith(".hdr") ? 512 : (isHeavyDetail ? 512 : 1024);
                var targetFmt = isHeavyDetail ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6;
                var ps = importer.GetPlatformTextureSettings("Android");
                if (!ps.overridden || ps.maxTextureSize > targetMax || ps.format != targetFmt)
                {
                    ps.name = "Android";
                    ps.overridden = true;
                    ps.maxTextureSize = Mathf.Min(importer.maxTextureSize > 0 ? importer.maxTextureSize : targetMax, targetMax);
                    ps.format = targetFmt;
                    ps.compressionQuality = 50;
                    importer.SetPlatformTextureSettings(ps);
                    importer.SaveAndReimport();
                    updated++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        Debug.Log($"[QuestOptimize] Configured Android ASTC texture overrides on {updated}/{guids.Length} textures.");
    }

    static void Capture(Camera camera,string filename)
    {
        const int width=1920,height=1080;
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
        try
        {
            camera.aspect=width/(float)height;camera.targetTexture=rt;
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
            if(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera,request))UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,request);
            else camera.Render();
            RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
            File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath,"../..",filename)),texture.EncodeToPNG());
        }
        finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(texture);}
    }
    static void View(Camera c,Vector3 from,Vector3 toward,float fov)
    {
        c.transform.SetPositionAndRotation(from,Quaternion.LookRotation(toward-from,Vector3.up));c.fieldOfView=fov;
        foreach(var hb in Object.FindObjectsByType<PalHealthBar>(FindObjectsSortMode.None)) hb.FacePoint(from);
    }
    public static void Preview()
    {
        var play=Object.FindFirstObjectByType<WandPlay>();var encounter=play.encounter;
        var terrain=Object.FindFirstObjectByType<Terrain>();
        Vector3 Fwd=FantasyKingdomWorld.CastleDir;
        Vector3 Rgt=FantasyKingdomWorld.CastleRight;
        Vector3 GroundAt(float f,float r,float yOff){Vector3 p=Fwd*f+Rgt*r;p.y=FantasyKingdomWorld.SampleGroundY(terrain,p)+yOff;return p;}

        var camera=new GameObject("Preview eyes").AddComponent<Camera>();
        var camData=camera.GetUniversalAdditionalCameraData();
        camData.allowXRRendering=false;camData.renderPostProcessing=true;camData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camera.farClipPlane=1200;camera.nearClipPlane=.038f;
        camera.clearFlags=CameraClearFlags.Skybox;

        // 1. Hero First-Person VR Arrival View: Wide-Open Breathing Stone Overlook Vista -> Royal Castle, River, Autumn Maples & Roaming Bosses!
        Vector3 fpEye=GroundAt(-0.4f,0.0f,1.68f);
        View(camera,fpEye,GroundAt(34f,0.5f,6.2f),60);
        var wand=WandPlay.CreateWand(camera.transform,play);
        wand.localPosition=new Vector3(.23f,-.185f,.39f);wand.localRotation=Quaternion.Euler(-12,-20,-5);
        ArcaneTargetingReticle previewReticle=null;
        PalCreatureAgent lockBoss=null;
        foreach(var pal in Object.FindObjectsByType<PalCreatureAgent>(FindObjectsSortMode.None))
            if(pal.speciesName.Contains("佩克龙") || pal.speciesName.Contains("唤冬兽")) { lockBoss=pal; if(pal.speciesName.Contains("佩克龙")) break; }
        if(lockBoss)
        {
            previewReticle=ArcaneTargetingReticle.Create(null,play.font);
            Vector3 wandTip=wand.TransformPoint(Vector3.forward*WandPlay.TipOffset);
            previewReticle.ShowcaseLockOnto(wandTip,fpEye,lockBoss,new Color(0.20f,0.88f,1f),new Color(1f,0.84f,0.30f),1);
        }
        Capture(camera,"Wand-Prairie.png");
        Capture(camera,"Wand-Prairie.png");
        if(previewReticle) Object.DestroyImmediate(previewReticle.gameObject);

        // 1b. Live 3D Immersive VR Start Game / Title Menu floating in front of the sunlit Royal Castle!
        Vector3 menuPos=fpEye+camera.transform.forward*1.85f+Vector3.down*0.03f;
        var showcaseMenu=VrTitleMenuUI.SpawnShowcase(null,menuPos,Quaternion.LookRotation(camera.transform.forward,Vector3.up),play.font);
        Capture(camera,"Start-Menu.png");
        if(showcaseMenu) Object.DestroyImmediate(showcaseMenu.gameObject);
        wand.gameObject.SetActive(false);

        // 2. Close-up of Colossal Grizzbolt + Mammorest + Small Palworld Mobs in the open sunlit meadow with Royal Castle behind!
        View(camera,GroundAt(11.5f,-2.5f,3.2f),GroundAt(28.5f,-10.5f,3.8f),54);
        Capture(camera,"Highland-Guardian.png");

        // 3. Warden NPC Portrait on the stone overlook terrace
        View(camera,new Vector3(0.45f,1.28f,1.65f),encounter.warden.position+Vector3.up*.98f,42);
        Capture(camera,"Highland-Warden.png");

        // 4. Sculpted Arcane Dragon & Pillar Forms in the Fantasy Kingdom Meadow
        var forms=new GameObject("Form field study").transform;
        void Form(int kind,int f,Vector3 where,Vector3 facing,float age)
        {
            var anchor=new GameObject("Spell specimen").transform;anchor.SetParent(forms,false);anchor.SetPositionAndRotation(where,Quaternion.LookRotation(facing));
            SpellForms.Showcase(anchor,f,new SpellMix{kind=kind,form=f,power=3,weave=119},encounter.effects,age);
        }
        View(camera,GroundAt(0.5f,-1.5f,1.75f),GroundAt(10f,-1.0f,2.2f),56);
        Form(4,1,GroundAt(7.2f,-2.2f,1.85f),Rgt*0.7f-Fwd*0.6f,.43f);
        Form(2,2,GroundAt(8.5f,0.8f,0.1f),Fwd,.49f);
        Capture(camera,"Arcane-Forms.png");
        Object.DestroyImmediate(forms.gameObject);

        // 5. 16-Archetype Anti-Homogenized 3D Sculpture Gallery (sampling 16 completely distinct geometries from our 48-Sculpture / 360-Set Forge!)
        var gallery=new GameObject("Composable VFX Gallery").transform;
        var showcaseSpecs=new[]{
            new SpellVfxSpec{id=101,name="赤曜鸟居结界",primaryElement=4,secondaryElement=14,primaryForm=(int)SpellFormKind.ToriiGate,formation=0,sealTopology=0,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=102,name="时砂五重宝塔",primaryElement=13,secondaryElement=1,primaryForm=(int)SpellFormKind.PagodaSpire,formation=1,sealTopology=5,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.3f},
            new SpellVfxSpec{id=103,name="日蚀浮空金字塔",primaryElement=14,secondaryElement=13,primaryForm=(int)SpellFormKind.EgyptianPyramid,formation=2,sealTopology=1,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=104,name="圣雷齿轮钟轮",primaryElement=12,secondaryElement=13,primaryForm=(int)SpellFormKind.ClockworkGear,formation=0,sealTopology=2,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.5f},
            new SpellVfxSpec{id=105,name="星穹梅尔卡巴",primaryElement=5,secondaryElement=15,primaryForm=(int)SpellFormKind.MerkabaStar,formation=3,sealTopology=3,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=106,name="幽渊三叶纽结",primaryElement=16,secondaryElement=5,primaryForm=(int)SpellFormKind.TorusKnotPortal,formation=0,sealTopology=6,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.5f},
            new SpellVfxSpec{id=107,name="翠岚双螺旋柱",primaryElement=3,secondaryElement=10,primaryForm=(int)SpellFormKind.DoubleHelixDNA,formation=1,sealTopology=4,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.5f},
            new SpellVfxSpec{id=108,name="极霜六角雪晶",primaryElement=10,secondaryElement=2,primaryForm=(int)SpellFormKind.SnowflakeFractal,formation=0,sealTopology=0,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=109,name="沧海海神三叉戟",primaryElement=2,secondaryElement=12,primaryForm=(int)SpellFormKind.TridentArray,formation=2,sealTopology=7,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=110,name="熔岩泰坦雷锤",primaryElement=9,secondaryElement=4,primaryForm=(int)SpellFormKind.WarhammerSlam,formation=0,sealTopology=5,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=111,name="蜃影冥界双镰",primaryElement=15,secondaryElement=16,primaryForm=(int)SpellFormKind.ScytheCross,formation=1,sealTopology=2,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.5f},
            new SpellVfxSpec{id=112,name="圣雷分形雷树",primaryElement=12,secondaryElement=10,primaryForm=(int)SpellFormKind.LightningTree,formation=0,sealTopology=7,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.5f},
            new SpellVfxSpec{id=113,name="焰风孔雀圣翎",primaryElement=11,secondaryElement=14,primaryForm=(int)SpellFormKind.PeacockFan,formation=0,sealTopology=0,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=114,name="星穹戴森星核",primaryElement=5,secondaryElement=12,primaryForm=(int)SpellFormKind.DysonSphere,formation=2,sealTopology=3,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.5f},
            new SpellVfxSpec{id=115,name="幽渊漩涡星系",primaryElement=16,secondaryElement=15,primaryForm=(int)SpellFormKind.GalaxySpiral,formation=0,sealTopology=6,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.4f},
            new SpellVfxSpec{id=116,name="时砂哥特圣殿",primaryElement=13,secondaryElement=5,primaryForm=(int)SpellFormKind.CathedralArchRing,formation=0,sealTopology=0,chainMod=1,secondaryForm=-1,scale=0.95f,flowSpeed=1.3f}
        };
        Vector2[] gCoords={
            new Vector2(16.2f,-7.2f), new Vector2(16.5f,-2.4f), new Vector2(16.5f, 2.4f), new Vector2(16.2f, 7.2f),
            new Vector2(12.6f,-6.8f), new Vector2(12.9f,-2.3f), new Vector2(12.9f, 2.3f), new Vector2(12.6f, 6.8f),
            new Vector2( 9.2f,-6.0f), new Vector2( 9.4f,-2.0f), new Vector2( 9.4f, 2.0f), new Vector2( 9.2f, 6.0f),
            new Vector2( 6.0f,-5.0f), new Vector2( 6.2f,-1.7f), new Vector2( 6.2f, 1.7f), new Vector2( 6.0f, 5.0f)
        };
        for(int i=0;i<showcaseSpecs.Length;i++)
        {
            var anchor=new GameObject("VFX_"+i).transform;
            anchor.SetParent(gallery,false);
            anchor.SetPositionAndRotation(GroundAt(gCoords[i].x,gCoords[i].y,0.12f),Quaternion.Euler(0,FantasyKingdomWorld.CastleFacingYaw+180f,0));
            CompositeSpellVfx.SpawnShowcase(anchor,showcaseSpecs[i]);
        }
        View(camera,GroundAt(-0.4f,0.0f,5.6f),GroundAt(11.6f,0.0f,1.6f),62);
        Capture(camera,"Arcane-VFX-Gallery.png");
        Object.DestroyImmediate(gallery.gameObject);

        // 6. Grand Aerial Panoramic Vista of the Entire Unity 6 Fantasy Kingdom (Royal Castle, Terracotta Village, Fortress Walls, Rivers, Autumn Maples & Ocean!)
        View(camera,new Vector3(40f,66f,-135f),new Vector3(180f,18f,200f),58);
        Capture(camera,"Astral-Horizon.png");

        // 7. Elevated Kingdom Valley & Palworld Ecosystem Overview (Camp + Palbox + Fast Travel + All 6 Colossal Bosses + Stone Fortress & Royal Keep!)
        View(camera,GroundAt(-14f,-6f,14.5f),GroundAt(26f,1.5f,4.5f),60);
        Capture(camera,"Pal-Biomes-North.png");

        // 8. Hero Close-up of the 3D Illuminated Open Grimoire Spellbook Lectern (showing Chapter 13 Forbidden Arts: Black Hole, Sky Meteor, Sword Domain, Time-Stop!)
        var lectern=GameObject.Find("CampGrimoireBookUI");
        if(lectern)
        {
            Vector3 bp=lectern.transform.position;
            Vector3 bf=lectern.transform.forward;
            View(camera,bp+bf*0.92f+Vector3.up*0.18f,bp+Vector3.up*0.02f,46);
            Capture(camera,"Grimoire-Spellbook.png");
        }

        // 9. Cataclysmic Forbidden Arts 1080p Showcase spaced cleanly across the wide open valley!
        var fbRoot=new GameObject("ForbiddenArtsShowcase").transform;
        Quaternion fbRot=Quaternion.Euler(0,FantasyKingdomWorld.CastleFacingYaw+180f,0);
        ForbiddenArtRunner.SpawnShowcase(fbRoot,ForbiddenArtKind.BlackHole,GroundAt(26f,-12.0f,0.2f),fbRot,0.92f);
        ForbiddenArtRunner.SpawnShowcase(fbRoot,ForbiddenArtKind.SkyMeteor,GroundAt(36f,-1.0f,0.2f),fbRot,0.92f);
        ForbiddenArtRunner.SpawnShowcase(fbRoot,ForbiddenArtKind.SwordDomain,GroundAt(28f,11.0f,0.2f),fbRot,0.90f);
        View(camera,GroundAt(2.0f,0.0f,8.5f),GroundAt(30f,0.0f,5.2f),60);
        Capture(camera,"Forbidden-Arts.png");
        Object.DestroyImmediate(fbRoot.gameObject);

        // 10. Wide Breathing Valley Combat Showcase: Boss Elemental Orbs, Wand Parry Flash & Pal Spheres against the open river & Royal Castle!
        var combatRoot=new GameObject("CombatShowcase").transform;
        PalBossProjectile.SpawnShowcase(combatRoot,GroundAt(18.5f,-2.5f,2.6f),4);
        PalBossProjectile.SpawnShowcase(combatRoot,GroundAt(23.0f,6.5f,2.9f),12);
        PalSphereCapture.SpawnShowcase(combatRoot,GroundAt(14.5f,2.2f,2.1f),1.45f);
        var parryAnchor=new GameObject("ParryBurst").transform;
        parryAnchor.SetParent(combatRoot,false);
        parryAnchor.SetPositionAndRotation(GroundAt(16.2f,-1.0f,2.2f),fbRot);
        CompositeSpellVfx.SpawnShowcase(parryAnchor,new SpellVfxSpec{
            id=901,name="完美弹反冲击",primaryElement=13,secondaryElement=12,
            primaryForm=(int)SpellFormKind.MerkabaStar,formation=0,sealTopology=2,
            chainMod=1,secondaryForm=-1,scale=0.80f,flowSpeed=1.6f
        });
        View(camera,GroundAt(5.5f,0.0f,3.6f),GroundAt(29.0f,1.5f,3.4f),56);
        Capture(camera,"Combat-Showcase.png");
        Object.DestroyImmediate(combatRoot.gameObject);

        Object.DestroyImmediate(camera.gameObject);
    }
    public static void PrepareAndPreview()
    {
        Prepare();EditorSceneManager.OpenScene(Scene);Preview();
    }
    public static void PrepareVerifyAndPreview()
    {
        Prepare();WandChecks.Verify();ArcaneChecks.Verify();EditorSceneManager.OpenScene(Scene);
        WandSceneChecks.Verify();Preview();
        if(Application.isBatchMode)EditorApplication.Exit(0);
    }
    public static void PrepareAndBuild()
    {
        Prepare();WandChecks.Verify();ArcaneChecks.Verify();EditorSceneManager.OpenScene(Scene);
        WandSceneChecks.Verify();Preview();EditorSceneManager.OpenScene(Scene);QuestApkBuild.Build();
        if(Application.isBatchMode)EditorApplication.Exit(0);
    }
}
