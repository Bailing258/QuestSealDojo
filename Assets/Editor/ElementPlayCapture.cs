using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using QuestSealDojo;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ElementPlayCapture
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static string output;
    static Camera cam;
    static RenderTexture rt;
    static Texture2D pixels;
    static Transform wand;
    static WandPlay play;
    static SpellFlow charge;
    static Vector3 origin,target;
    static int index,frame,last=-1,startTick,initWait;
    static Vector3 launch,aimLine;
    static float maxBank, foreSweep, jawSweep;
    static Transform observedFore, observedJaw;
    static Quaternion firstFore, firstJaw;
    static bool recording,castSeen,hitSeen,secondDragon;
    static bool BreathPair => TidalStudy && Environment.GetEnvironmentVariable("DOJO_BREATH_PAIR")=="1";
    static string ShotName => BreathPair && index==4 ? (secondDragon?"player":"arc") : names[index];
    static bool ContactStudy => Environment.GetEnvironmentVariable("DOJO_CONTACT")=="1";
    static bool TidalStudy => Environment.GetEnvironmentVariable("DOJO_TIDAL")=="1";
    static bool RelicStudy => Environment.GetEnvironmentVariable("DOJO_RELIC")=="1";
    static bool FieldStudy => TidalStudy || RelicStudy || Environment.GetEnvironmentVariable("DOJO_FIELD")=="1";
    static int Rate => ContactStudy?48:24;
    static readonly int[] elements=TidalStudy?new[]{5,5,8,2,4,10}:RelicStudy?new[]{6,11,13,5,14,12}:FieldStudy?new[]{1,3,7,8,15,16}:new[]{4,10,12,2};
    static readonly string[] names=TidalStudy?new[]{"druse","aegis","comet","nautilus","wyrm","glacier"}:RelicStudy?new[]{"chain","phoenix","clock","orrery","bell","moons"}:FieldStudy?new[]{"shale","wind","sand","meteor","lotus","void"}:new[]{"basalt","rime","corona","tide"};
    static ElementPlayCapture(){EditorApplication.update+=Tick;}
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Coop/WandPrairie.unity");
        var stone=Resources.Load<Shader>("Firelight/FirelightSurface");
        if(!stone || ShaderUtil.ShaderHasError(stone) || !stone.isSupported)throw new Exception("Cloister material shader");
        foreach(string n in new[]{"Rock","Glass","Discharge","Combustion","Ejecta","StrikeFragments","StrikeVapour","WallLiquid"})
        {
            var s=Resources.Load<Shader>("SpellMatter/"+n);
            if(!s || ShaderUtil.ShaderHasError(s)||!s.isSupported)throw new Exception("Shader "+n);
        }
        if(FieldStudy)
            foreach(string n in new[]{"Mineral","Motes","Atmosphere"})
            {
                var shader=Resources.Load<Shader>("FieldMagic/"+n);
                if(!shader || ShaderUtil.ShaderHasError(shader) || !shader.isSupported)throw new Exception("Shader "+n);
            }
        if(TidalStudy){
            var breath=Resources.Load<Shader>("Shenlong/Breath");
            if(!breath || ShaderUtil.ShaderHasError(breath) || !breath.isSupported || !Resources.Load<Texture2D>("Shenlong/CinderScales") || !Resources.Load<Texture2D>("Shenlong/KenneySmoke") || !Resources.Load<Texture2D>("Shenlong/BreathElements"))throw new Exception("Dragon breath shader or atlas");
            var scales=Resources.Load<Shader>("Shenlong/Scales");
            if(!scales || ShaderUtil.ShaderHasError(scales) || !scales.isSupported)throw new Exception("Dragon scales shader");
        }
        if(TidalStudy)foreach(string n in new[]{"Matter","Optics","Wake"}){
            var shader=Resources.Load<Shader>("TidalMagic/"+n);
            if(!shader || ShaderUtil.ShaderHasError(shader) || !shader.isSupported)throw new Exception("Tidal shader "+n);
        }
        if(RelicStudy)foreach(string n in new[]{"Alloy","Bottle","Wavefront","Traces","Sand"}){
            var shader=Resources.Load<Shader>("RelicMagic/"+n);
            if(!shader || ShaderUtil.ShaderHasError(shader) || !shader.isSupported)throw new Exception("Relic shader "+n);
        }
        SessionState.SetBool("SpellCapture",true);
        EditorApplication.isPlaying=true;
    }
    static void Setup()
    {
        play=Object.FindFirstObjectByType<WandPlay>();
        var head=play.rig.centerEyeAnchor;
        typeof(WandPlay).GetMethod("EnterCloister",Private).Invoke(play,new object[]{head});
        if(FieldStudy)for(int j=0;j<(TidalStudy?16:RelicStudy?10:4);j++)typeof(WandPlay).GetMethod("CyclePracticeSpell",Private).Invoke(play,null);
        origin=Object.FindFirstObjectByType<FirelightCloister>().transform.position;
        foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)){c.enabled=false;c.tag="Untagged";}
        foreach(var ui in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))ui.enabled=false;
        cam=new GameObject("Review eye").AddComponent<Camera>();cam.tag="MainCamera";
        cam.GetUniversalAdditionalCameraData().allowXRRendering=false;
        cam.GetUniversalAdditionalCameraData().requiresColorOption=CameraOverrideOption.On;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.065f,.085f,.12f);
        cam.fieldOfView=43;cam.nearClipPlane=.025f;cam.farClipPlane=24;
        rt=new RenderTexture(1440,900,24,RenderTextureFormat.ARGB32){antiAliasing=2};
        rt.Create();cam.targetTexture=rt;cam.aspect=(float)rt.width/rt.height;
        pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        cam.enabled=true;
        wand=WandPlay.CreateWand(null,play);
        charge=SpellFlow.Create(wand,SpellFlow.Stage.Charge,elements[0],TidalStudy?13:RelicStudy?7:FieldStudy?1:0);
        charge.EnableWandLighting();charge.transform.localPosition=Vector3.forward*WandPlay.TipOffset;
        charge.transform.localScale=Vector3.one*.083f;
        target=origin+new Vector3(1.02f,1.66f,5.90f);
        Physics.SyncTransforms();
        Time.captureDeltaTime=1f/Rate;
        output=Environment.GetEnvironmentVariable("DOJO_SHOTS");
        Directory.CreateDirectory(output);
        startTick=Time.frameCount;recording=true;
        Debug.Log("CAPTURE_READY scene="+play.gameObject.scene.name+" renderer="+SystemInfo.graphicsDeviceName);
    }
    static void Tick()
    {
        if(!SessionState.GetBool("SpellCapture",false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        if(Time.frameCount==last)return;
        last=Time.frameCount;
        try
        {
            if(!recording){if(++initWait>8)Setup();return;}
            RenderFrame();
        }
        catch(Exception e){Debug.LogError(e.ToString());SessionState.SetBool("SpellCapture",false);EditorApplication.Exit(19);}
    }
    static void RenderFrame()
    {
        float t=(float)frame/Rate;
        float sway=Mathf.Sin(t*1.13f);
        cam.transform.position=origin+new Vector3(-.018f+.025f*sway,1.62f+.009f*sway,-.035f);
        cam.transform.rotation=Quaternion.Euler(6.0f,-1f+.75f*sway,0);
        if(ContactStudy || (FieldStudy && frame>=72))
        {
            cam.transform.position=origin+new Vector3(.40f,1.76f,3.64f);
            cam.transform.rotation=Quaternion.LookRotation(origin+new Vector3(1.03f,1.62f,5.70f)-cam.transform.position);
            cam.fieldOfView=35;
            if(TidalStudy){
                float lift=index==3?.20f:index==4?.065f:index==5?.09f:0;
                cam.transform.rotation=Quaternion.LookRotation(origin+new Vector3(1.03f,1.62f+lift,5.70f)-cam.transform.position);
                cam.fieldOfView=index==3?40:index==4?39:37;
                if(index==4){
                    cam.transform.position=origin+new Vector3(.31f,1.83f,3.28f);
                    cam.transform.rotation=Quaternion.LookRotation(origin+new Vector3(1.69f,1.62f,5.50f)-cam.transform.position);
                }
            }
        }
        if(FieldStudy && !ContactStudy && frame>=66 && frame<72)
        {
            cam.transform.position=origin+new Vector3(1.19f,1.84f,1.71f);
            cam.transform.rotation=Quaternion.LookRotation(origin+new Vector3(.47f,1.60f,2.95f)-cam.transform.position);
            cam.fieldOfView=58;
        }
        else if(FieldStudy && !ContactStudy && frame<66)cam.fieldOfView=43;
        var tip=origin+new Vector3(.018f+.022f*sway,1.505f+.017f*Mathf.Sin(t*2.1f),.57f+.008f*sway);
        var restDir=new Vector3(-.76f,.24f,.58f).normalized;
        float aim=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.91f,2.63f,t))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.07f,3.7f,t)));
        var dir=Vector3.Slerp(restDir,(target-tip).normalized,aim);
        wand.SetPositionAndRotation(tip-dir*WandPlay.TipOffset,Quaternion.LookRotation(dir));
        float chargeLevel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.54f,t))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.65f,2.75f,t)));
        charge.Sample(t+.68f,chargeLevel);
        if(frame*24==66*Rate)
        {
            object[] args={null,null,0f};
            typeof(WandPlay).GetMethod("ActiveSpell",Private).Invoke(play,args);
            var spec=(SpellVfxSpec)args[0];
            if(spec.primaryElement!=elements[index] || !spec.practiceElement || (FieldStudy && spec.fieldMagic!=index+(TidalStudy?13:RelicStudy?7:1)))throw new Exception("Wrong practice spell "+spec.name);
            play.encounter.CastSpec((SpellMix)args[1],spec,(float)args[2],tip,dir);
            var bolt=Object.FindFirstObjectByType<WandBolt>();
            if(!bolt || (!bolt.IsFireDragon && bolt.GetComponentInChildren<SpellBoltVisual>()==null))throw new Exception("Missing projectile");
            launch=tip;aimLine=dir;maxBank=0;
            if(TidalStudy && index==4){
                var joints=bolt.GetComponentsInChildren<Transform>();
                observedFore=Array.Find(joints,j=>j.name=="ForeNearUpper");
                observedJaw=Array.Find(joints,j=>j.name=="Mandible");
                if(!observedFore || !observedJaw)throw new Exception("Missing fire dragon skeleton");
                firstFore=observedFore.localRotation;firstJaw=observedJaw.localRotation;
                foreSweep=jawSweep=0;
            }
            castSeen=true;Debug.Log("CAPTURE_CAST "+ShotName+" "+bolt.name+" at "+Time.time);
        }
        if(!hitSeen && castSeen && Object.FindFirstObjectByType<SpellImpactEffects>() is SpellImpactEffects impact)
        {
            float delta=Vector3.Distance(impact.transform.position,target);
            if(delta>.72f)throw new Exception("Unexpected impact distance "+delta);
            hitSeen=true;Debug.Log("CAPTURE_HIT "+ShotName+" distanceFromTarget="+delta+" time="+Time.time+" frame="+frame);
        }
        if(TidalStudy && index==4 && frame>=66){
            var traveling=Object.FindFirstObjectByType<WandBolt>();
            if(traveling && !traveling.DragonHasHit){
                foreSweep=Mathf.Max(foreSweep,Quaternion.Angle(firstFore,observedFore.localRotation));
                jawSweep=Mathf.Max(jawSweep,Quaternion.Angle(firstJaw,observedJaw.localRotation));
                var displacement=traveling.transform.position-launch;
                maxBank=Mathf.Max(maxBank,Vector3.ProjectOnPlane(displacement,aimLine).magnitude);
            }
            if(secondDragon){
                cam.transform.position=origin+new Vector3(-.13f,1.62f,-.14f);
                cam.transform.rotation=Quaternion.LookRotation(origin+new Vector3(.56f,1.92f,5.64f)-cam.transform.position);
                cam.fieldOfView=62;
            }else{
                cam.transform.position=origin+new Vector3(-2.40f,2.28f,3.08f);
                Vector3 focus=traveling?traveling.DragonReviewCentre:target;
                cam.transform.rotation=Quaternion.LookRotation(focus+Vector3.up*.09f-cam.transform.position);cam.fieldOfView=53;
            }
            if(frame==126){
                Debug.Log("DRAGON_JOINTS "+ShotName+" fore="+foreSweep+" jaw="+jawSweep);
                if(foreSweep<35 || jawSweep<12)throw new Exception("Fire dragon articulation missing");
                Debug.Log("DRAGON_PATH "+ShotName+" maxBank="+maxBank+" recovered="+(!traveling));
                if(maxBank<.42f || !hitSeen || traveling)throw new Exception("Dragon trajectory or tail handoff incomplete");
            }
        }
        bool quick=Environment.GetEnvironmentVariable("DOJO_QUICK")=="1";
        if(FieldStudy ? (!quick || frame==38 || frame==69 || frame==83 || frame==90 || frame==98 || frame==109 || (BreathPair && index==4 && (frame==74 || frame==79 || frame==86 || frame==93 || frame==101 || frame==104 || frame==119 || frame==126))) : ContactStudy ? (frame>=145 && (!quick || frame==162 || frame==170 || frame==181 || frame==202 || frame==234)) : (!quick || frame==40 || frame==71 || frame==85 || frame==95))
        {
            RenderPipeline.SubmitRenderRequest(cam,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
            RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
            File.WriteAllBytes(Path.Combine(output,ShotName+"-"+frame.ToString("D3")+".jpg"),pixels.EncodeToJPG(94));
            RenderTexture.active=null;
        }
        frame++;
        if(frame<(ContactStudy?266:129))return;
        if(!castSeen || !hitSeen)throw new Exception(names[index]+" incomplete");
        if(BreathPair && index==4 && !secondDragon){secondDragon=true;frame=0;hitSeen=false;castSeen=false;return;}
        if(++index==names.Length)
        {
            Debug.Log((BreathPair?"SEVEN_CASTS_OK":FieldStudy?"SIX_CASTS_OK":"FOUR_CASTS_OK")+" framesPerCast="+frame+" actualGameFrames="+(Time.frameCount-startTick));
            SessionState.SetBool("SpellCapture",false);Time.captureDeltaTime=0;
            EditorApplication.Exit(0);return;
        }
        typeof(WandPlay).GetMethod("CyclePracticeSpell",Private).Invoke(play,null);
        charge.SetElement(elements[index],TidalStudy?index+13:RelicStudy?index+7:FieldStudy?index+1:0);castSeen=false;hitSeen=false;frame=0;
    }
}


