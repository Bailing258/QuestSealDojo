using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using QuestSealDojo;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

public static class PrairieSetup
{
    const string Folder = "Assets/Prairie/";
    const string Generated = Folder+"Baked/";
    const string Practice = "Assets/SealPractice/SealPractice.unity";
    static T Save<T>(T source, string file) where T : Object
    {
        string path=Generated+file;
        var prior=AssetDatabase.LoadAssetAtPath<T>(path);
        if (!prior) { AssetDatabase.CreateAsset(source,path); return source; }
        EditorUtility.CopySerialized(source,prior);
        EditorUtility.SetDirty(prior); Object.DestroyImmediate(source);
        return prior;
    }
    static Material MaterialFor(string name, string shader, Color tint)
    {
        var mat = new Material(Shader.Find(shader)) {name=name};
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",tint);
        if (mat.HasProperty("_Tint")) mat.SetColor("_Tint",tint);
        return Save(mat,name+".mat");
    }
    static GameObject Child(Transform root,string label)
    {
        var go=new GameObject(label); go.transform.SetParent(root,false);return go;
    }
    static GameObject Surface(Transform root,Mesh mesh,Material mat)
    {
        var go=Child(root,mesh.name);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        return go;
    }

    static Mesh SealMesh()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"VRLabs/Circle.fbx");
        var mesh = Object.Instantiate(model.GetComponentInChildren<MeshFilter>().sharedMesh);
        // Rotate the imported disc into the local XY plane and give its face planar coordinates for the seal ink.
        var b=mesh.bounds; var size=b.size;
        int thin=size.x<size.y && size.x<size.z ? 0 : (size.y<size.z ? 1 : 2);
        int first=(thin+1)%3, second=(thin+2)%3;
        var vertices=mesh.vertices; var uv=new Vector2[vertices.Length];
        for(int i=0;i<vertices.Length;i++)
        {
            var p=vertices[i]-b.center;
            vertices[i]=new Vector3(p[first]/b.extents[first],p[second]/b.extents[second],p[thin]/Mathf.Max(b.extents[first],b.extents[second]));
            uv[i]=new Vector2(vertices[i].x*.5f+.5f,vertices[i].y*.5f+.5f);
        }
        mesh.name="VRLabs seal disc";mesh.vertices=vertices;mesh.uv=uv;mesh.RecalculateBounds();
        return Save(mesh,"Seal disc.asset");
    }

    static readonly Dictionary<string,Material> palette=new Dictionary<string,Material>();
    static Material Painted(string slot)
    {
        if(palette.TryGetValue(slot,out var mat)) return mat;
        var name=slot.ToLowerInvariant();
        string hex="#8d5c35";
        if(name.Contains("leaf")) hex="#6a9448";
        else if(name.Contains("bark")) hex="#664d38";
        else if(name.Contains("grass")) hex="#708348";
        else if(name.Contains("dirt")||name.Contains("default")) hex="#827d70";
        else if(name.Contains("cream")) hex="#f4d49a";
        else if(name.Contains("red")) hex="#a83e30";
        else if(name.Contains("gold")) hex="#f3b538";
        else if(name.Contains("rope")) hex="#b89b61";
        else if(name.Contains("light")||name.Contains("endgrain")) hex="#ba8756";
        else if(name.Contains("deep")) hex="#61412e";
        ColorUtility.TryParseHtmlString(hex,out var tint);
        mat=MaterialFor("Surface "+slot,"Universal Render Pipeline/Simple Lit",tint);
        mat.SetFloat("_Smoothness",.05f);mat.enableInstancing=true;EditorUtility.SetDirty(mat);
        palette.Add(slot,mat);return mat;
    }

    static GameObject Model(Transform root,string asset,Vector3 ground,float height,float yaw)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(asset);
        if(!prefab) throw new BuildFailedException("Missing model "+asset);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);
        var trans=go.transform;
        trans.SetPositionAndRotation(ground,Quaternion.Euler(0,yaw,0));
        var renderers=go.GetComponentsInChildren<MeshRenderer>();
        Bounds bounds=renderers[0].bounds;
        foreach(var r in renderers)
        {
            var slots=r.sharedMaterials;
            for(int i=0;i<slots.Length;i++) slots[i]=Painted(slots[i] ? slots[i].name : "stone");
            r.sharedMaterials=slots; bounds.Encapsulate(r.bounds);
        }
        float scale=height/Mathf.Max(.001f,bounds.size.y);
        trans.localScale*=scale;
        var offset=bounds.center-ground;
        trans.position-=new Vector3(offset.x,bounds.min.y-ground.y,offset.z)*scale;
        return go;
    }

    static void Plant(Transform root,string name,float x,float z,float h,float angle)
    {
        var basePoint=new Vector3(x,PrairieLandscape.Height(x,z)-.035f,z);
        Model(root,Folder+"Kenney/"+name+".fbx",basePoint,h,angle);
        if(name.Contains("bush")) return;
        var obstacle=Child(root,name+" collider");obstacle.layer=GestureTravel.ObstacleLayer;
        obstacle.transform.position=basePoint;
        var shape=obstacle.AddComponent<CapsuleCollider>();
        shape.radius=name.StartsWith("tree") ? h*.085f : h*.68f;
        shape.height=name.StartsWith("tree") ? h*.75f : h;
        shape.center=Vector3.up*(shape.height*.5f);
    }

    static void Populate(Transform root)
    {
        Plant(root,"tree_detailed", -12,17,6.2f,31);
        Plant(root,"tree_default",-14,18,4.3f,-37);
        Plant(root,"tree_plateau",17,31,5.3f,135);
        Plant(root,"tree_default",21,32,4.4f,20);
        Plant(root,"rock_largeA",5.3f,8.6f,.76f,23);
        Plant(root,"rock_largeB",6.4f,8.0f,.41f,148);
        Plant(root,"rock_largeB",-4.5f,9.4f,.48f,33);
        Random.InitState(604);
        for(int i=0;i<44;i++)
        {
            float a=Random.value*Mathf.PI*2, d=Random.Range(28f,145f);
            float x=Mathf.Cos(a)*d,z=Mathf.Sin(a)*d;
            Plant(root,i%3==0?"tree_plateau":(i%2==0?"tree_detailed":"tree_oak"),x,z,Random.Range(3.2f,7.6f),Random.value*360);
            if(i%2==0) Plant(root,"plant_bush",x+2f,z-.7f,Random.Range(.7f,1.55f),Random.value*360);
        }
        var target=Model(root,"Assets/Art/TrainingDummy.fbx",new Vector3(.30f,0,5.1f),2.15f,0);
        target.name="Practice target";
        // Face the bullseye toward the player independent of FBX axis conversion.
        var center=target.GetComponentsInChildren<Transform>().First(t=>t.name.Contains("Center_Gold"));
        Vector3 flat=Vector3.ProjectOnPlane(center.GetComponent<Renderer>().bounds.center-target.transform.position,Vector3.up);
        if(flat.sqrMagnitude>.0001f) target.transform.Rotate(0,Vector3.SignedAngle(flat,Vector3.back,Vector3.up),0,Space.World);
        // Give the training post a straw archery face that is legible several metres away.
        for(int i=0;i<5;i++)
        {
            float[] diameters={.79f,.65f,.48f,.30f,.12f};
            string[] finishes={"Rope_Hemp_Tan","Target_Paint_Red","Target_Paint_Cream","Target_Paint_Red","Target_Paint_Gold"};
            var face=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            face.name="Straw target ring "+i;face.transform.SetParent(root,false);
            face.transform.SetPositionAndRotation(new Vector3(.30f,1.35f,i==0 ? 4.84f : 4.798f-i*.014f),Quaternion.Euler(90,0,0));
            face.transform.localScale=new Vector3(diameters[i], i==0?.041f:.009f, diameters[i]);
            face.GetComponent<MeshRenderer>().sharedMaterial=Painted(finishes[i]);
            Object.DestroyImmediate(face.GetComponent<Collider>());
        }
        var collider=Child(root,"Practice target hitbox");
        collider.layer=SealEffects.FieldLayer;
        collider.transform.position=new Vector3(.30f,1.07f,5.1f);
        collider.AddComponent<BoxCollider>().size=new Vector3(.80f,2.14f,.68f);
    }

    static void BuildTrailSign(Transform root)
    {
        var frame=Child(root,"Hand gesture trail guide");
        frame.transform.position=new Vector3(-2.30f,0,2.95f);
        frame.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(frame.transform.position,Vector3.up));
        var post=GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.transform.SetParent(frame.transform,false);post.transform.localPosition=new Vector3(0,.67f,.095f);
        post.transform.localScale=new Vector3(.08f,1.34f,.09f);
        post.GetComponent<MeshRenderer>().sharedMaterial=Painted("Wood_Warm_Deep");
        var board=GameObject.CreatePrimitive(PrimitiveType.Quad);
        board.name="Field guide";board.transform.SetParent(frame.transform,false);
        board.transform.localPosition=new Vector3(0,1.35f,0);board.transform.localScale=new Vector3(1.24f,.71f,1);
        var ink=MaterialFor("Trail instructions","Universal Render Pipeline/Unlit",Color.white);
        ink.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture>(Folder+"TrailGuide.png"));
        board.GetComponent<MeshRenderer>().sharedMaterial=ink;EditorUtility.SetDirty(ink);
        post.layer=GestureTravel.ObstacleLayer;board.layer=GestureTravel.ObstacleLayer;
    }

    static void Atmosphere(Transform root)
    {
        var sky=MaterialFor("Cloudfield sky","Dojo/Cloudfield",Color.white);
        sky.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture>(Folder+"Cloudfield.jpg"));
        sky.SetFloat("_Rotation",-92f);EditorUtility.SetDirty(sky);
        Lightmapping.lightingDataAsset=null;
        LightmapSettings.lightmaps=Array.Empty<LightmapData>();
        RenderSettings.skybox=sky;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.74f,.82f,.90f);
        RenderSettings.ambientEquatorColor=new Color(.49f,.55f,.42f);
        RenderSettings.ambientGroundColor=new Color(.34f,.31f,.23f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogColor=new Color(.71f,.80f,.80f);RenderSettings.fogDensity=.0048f;
        var sun=Child(root,"Late morning sunlight").AddComponent<Light>();
        sun.type=LightType.Directional;sun.color=new Color(1f,.93f,.78f);
        sun.intensity=1.23f; sun.shadows=LightShadows.Soft;sun.shadowStrength=.65f;
        sun.transform.rotation=Quaternion.Euler(43,-42,0);RenderSettings.sun=sun;
    }

    [MenuItem("Build/Prepare prairie practice scene")]
    public static void Prepare()
    {
        SealRuleChecks.Verify();TravelChecks.Verify();palette.Clear();
        if(!AssetDatabase.IsValidFolder(Generated.TrimEnd('/'))) AssetDatabase.CreateFolder(Folder.TrimEnd('/'),"Baked");
        var scene=EditorSceneManager.OpenScene(Practice);
        foreach(var go in scene.GetRootGameObjects())
        {
            Debug.Log("Practice scene root: "+go.name);
            if(go.name=="RoomEnvironment"||go.name=="Prairie") Object.DestroyImmediate(go);
            else if(go.name=="Dialog"||go.name=="ISDKExampleMenu") go.SetActive(false);
        }
        var tags=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layer=tags.FindProperty("layers").GetArrayElementAtIndex(SealEffects.FieldLayer);
        if(layer.stringValue!=""&&layer.stringValue!="Practice field") throw new BuildFailedException("Practice collision layer already in use");
        layer.stringValue="Practice field";
        var solids=tags.FindProperty("layers").GetArrayElementAtIndex(GestureTravel.ObstacleLayer);
        if(solids.stringValue!="" && solids.stringValue!="Practice obstacles") throw new BuildFailedException("Obstacle layer already in use");
        solids.stringValue="Practice obstacles";tags.ApplyModifiedProperties();
        var root=new GameObject("Prairie").transform;
        Atmosphere(root);
        var ground=MaterialFor("Meadow turf","Dojo/Meadow",Color.white);
        ground.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture>(Folder+"MeadowGround.jpg"));
        EditorUtility.SetDirty(ground);
        var groundMesh=Save(PrairieLandscape.Ground(),"Rolling steppe.asset");
        var turf=Surface(root,groundMesh,ground);
        turf.layer=SealEffects.FieldLayer; turf.AddComponent<MeshCollider>().sharedMesh=groundMesh;
        var grass=MaterialFor("Wind grass","Dojo/Meadow",Color.white);
        grass.SetFloat("_Blade",1);EditorUtility.SetDirty(grass);
        var grassRoot=Child(root,"Grass and wildflowers").transform;
        for(int x=-3;x<3;x++)
            for(int z=-3;z<3;z++)
                Surface(grassRoot,Save(PrairieLandscape.Grass(x,z),"Grass "+x+" "+z+".asset"),grass);
        Populate(root);
        foreach(var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            cam.clearFlags=CameraClearFlags.Skybox;cam.farClipPlane=550;
            cam.cullingMask |= 1 << SealEffects.FieldLayer;
        }
        var room=Object.FindFirstObjectByType<SealPracticeRoom>();
        var fx=room.GetComponent<SealEffects>() ?? room.gameObject.AddComponent<SealEffects>();
        fx.sparks=MaterialFor("Fire and sparks","Dojo/Spell",Color.white);
        fx.wind=MaterialFor("Slash strokes","Dojo/Spell",Color.white);
        fx.wind.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture>(Folder+"VRLabs/WindArc.png"));fx.wind.SetFloat("_Mode",1);
        fx.sealInk=MaterialFor("Seal ink","Dojo/Spell",Color.white);fx.sealInk.SetFloat("_Mode",2);
        fx.core=MaterialFor("Fireball heart","Universal Render Pipeline/Unlit",new Color(1f,.94f,.55f));
        fx.core.renderQueue=3004;EditorUtility.SetDirty(fx.core);
        fx.sealDisc=SealMesh();EditorUtility.SetDirty(fx.wind);EditorUtility.SetDirty(fx.sealInk);EditorUtility.SetDirty(fx);
        var travel=room.GetComponent<GestureTravel>() ?? room.gameObject.AddComponent<GestureTravel>();
        travel.ground=turf.GetComponent<MeshCollider>();
        travel.comfort=MaterialFor("Peripheral shade","Dojo/Motion comfort",Color.white);
        travel.destinationDisc=fx.sealDisc;
        travel.destinationInk=MaterialFor("Teleport landing","Dojo/Spell",new Color(.32f,1f,.76f));
        travel.destinationInk.SetFloat("_Mode",2);
        EditorUtility.SetDirty(travel.destinationInk);EditorUtility.SetDirty(travel);
        BuildTrailSign(root);
        PlayerSettings.Android.bundleVersionCode=2;PlayerSettings.bundleVersion="0.2.0";
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Practice,true)};
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene)) throw new BuildFailedException("Could not save prairie scene");
        AssetDatabase.SaveAssets();
        Verify();
    }

    public static void Verify()
    {
        var scene=EditorSceneManager.OpenScene(Practice);
        var fx=Object.FindFirstObjectByType<SealEffects>();
        var travel=Object.FindFirstObjectByType<GestureTravel>();
        if(!travel || !travel.ground || !travel.destinationDisc || !travel.destinationInk || !travel.comfort
            || ShaderUtil.ShaderHasError(travel.comfort.shader)) throw new BuildFailedException("Missing gesture locomotion setup");
        if(scene.GetRootGameObjects().Any(g=>g.name=="RoomEnvironment"&&g.activeInHierarchy) || !GameObject.Find("Prairie")
            || !fx || !fx.core || !fx.sealDisc || !fx.wind.GetTexture("_MainTex") || !RenderSettings.skybox
            || !Object.FindFirstObjectByType<OVRCameraRig>() || !GameObject.Find("Poses-Hands"))
            throw new BuildFailedException("Incomplete field, rig or spell assets");
        Physics.SyncTransforms();
        if(!Physics.Raycast(new Vector3(.3f,1.35f,0),Vector3.forward,out var hit,8f,1<<SealEffects.FieldLayer)
            || hit.collider.name!="Practice target hitbox") throw new BuildFailedException("Target is unreachable");
        if(!Physics.Raycast(Vector3.up*.5f,Vector3.down,out hit,1f,1<<SealEffects.FieldLayer)) throw new BuildFailedException("Spawn ground is missing");
        TravelChecks.VerifyScene(travel);
        var testRoot=new GameObject("Spell collision check");
        var emitter=testRoot.AddComponent<SealEffects>();
        emitter.sparks=fx.sparks;emitter.wind=fx.wind;emitter.sealInk=fx.sealInk;emitter.core=fx.core;emitter.sealDisc=fx.sealDisc;
        var orb=emitter.Launch(new Vector3(.3f,1.35f,.45f),Vector3.forward);
        try
        {
            bool hitTarget=false;
            for(int i=0;i<90 && !hitTarget;i++) hitTarget=orb.Advance(1f/90);
            if(!hitTarget || orb.transform.position.z<4.4f || orb.transform.position.z>4.86f
                || !emitter.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled && r.name=="Expanding seal"))
                throw new BuildFailedException("Fireball failed to hit the target and emit the impact ring");
            Debug.Log("Actual training fireball reached the target and emitted the impact effect");
        }
        finally { Object.DestroyImmediate(orb.gameObject);Object.DestroyImmediate(testRoot); }
        Debug.Log("Verified prairie spawn, tracked hands rig, seal FX, target and ground collisions");
    }

    public static void Preview()
    {
        Verify();
        var camera=new GameObject("Preview camera").AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(new Vector3(0,1.62f,0),Quaternion.Euler(2,0,0));
        camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.fieldOfView=64;camera.farClipPlane=550;
        camera.nearClipPlane=.04f;camera.clearFlags=CameraClearFlags.Skybox;
        var fx=Object.FindFirstObjectByType<SealEffects>();
        Render(camera,"Prairie.png");
        Random.InitState(520);
        var start=new Vector3(.31f,1.38f,.64f);var end=Vector3.MoveTowards(start,new Vector3(.30f,1.35f,4.76f),1.16f);
        var direction=(end-start).normalized;var orb=fx.Launch(end,direction);
        // Step the same emitters used in play so the screenshot shows one moment in flight.
        var emitters=fx.GetComponentsInChildren<ParticleSystem>();
        for(int i=0;i<18;i++)
        {
            fx.Plume(Vector3.Lerp(start,end,i/18f),Vector3.Lerp(start,end,(i+1)/18f),direction);
            foreach(var emitter in emitters) emitter.Simulate(.011f,false,false,false);
        }
        fx.Pulse(start,camera.transform.forward,.12f);
        Render(camera,"Prairie-Fire.png");
        Object.DestroyImmediate(orb.gameObject);Object.DestroyImmediate(camera.gameObject);
    }

    static void Render(Camera camera,string filename)
    {
        const int w=1440,h=860;
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
        var old=RenderTexture.active;
        camera.aspect=(float)w/h;camera.targetTexture=rt;
        var request=new UniversalRenderPipeline.SingleCameraRequest { destination=rt };
        if(RenderPipeline.SupportsRenderRequest(camera,request)) RenderPipeline.SubmitRenderRequest(camera,request);
        else camera.Render();
        RenderTexture.active=rt;
        var texture=new Texture2D(w,h,TextureFormat.RGB24,false);
        texture.ReadPixels(new Rect(0,0,w,h),0,0);texture.Apply();
        File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath,"../..",filename)),texture.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(texture);RenderTexture.ReleaseTemporary(rt);
    }
    public static void PreparePreviewBuild() { Prepare(); Preview(); Verify(); QuestApkBuild.Build(); }
    public static void PreparePreview() { Prepare();Preview(); }
}