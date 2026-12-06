using System;
using System.IO;
using System.Linq;
using QuestSealDojo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class GiantHuntCheck
{
    static GiantHunt world;
    static WandEncounter encounter;
    static WildGiant snake,beast;
    static Transform player;
    static int frame;
    static Vector3 cameraPosition,cameraAim;
    static Camera camera;
    static RenderTexture rt;
    static Texture2D pixels;
    static string folder;
    static readonly float dt=1f/24;
    static void Need(bool ok,string message){if(!ok)throw new Exception("WILDS "+message);}
    static Vector3 Ground(Vector3 p){
        Need(encounter.terrain.Raycast(new Ray(p+Vector3.up*100,Vector3.down),out var hit,240),"terrain at "+p);
        return hit.point+Vector3.up*1.65f;
    }
    static void Tick(int count){for(int i=0;i<count;i++)world.Step(dt);}
    static void Shot(string cue)
    {
        var center=(snake.Position+beast.Position)*.5f;
        var span=Vector3.Distance(snake.Position,beast.Position);
        var desired=center+new Vector3(-.64f,.82f,-.72f)*Mathf.Max(24,span*1.25f+12);
        Vector3 ground=Ground(desired);desired.y=Mathf.Max(desired.y,ground.y+5);
        var aim=center+Vector3.up*3;
        if(frame==0){cameraPosition=desired;cameraAim=aim;}
        cameraPosition=Vector3.Lerp(cameraPosition,desired,.08f);cameraAim=Vector3.Lerp(cameraAim,aim,.1f);
        camera.transform.position=cameraPosition;camera.transform.LookAt(cameraAim);
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
        RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();RenderTexture.active=null;
        File.WriteAllBytes(Path.Combine(folder,"frame-"+frame.ToString("D4")+".jpg"),pixels.EncodeToJPG(89));
        Vector2 Screen(Vector3 pos){var v=camera.WorldToViewportPoint(pos);return new Vector2(Mathf.Round(v.x*rt.width),Mathf.Round((1-v.y)*rt.height));}
        Vector2 Mark(WildGiant resident,string bone){var t=resident.Body?resident.Body.GetComponentsInChildren<Transform>().FirstOrDefault(b=>b.name==bone):null;return Screen(t?t.position:resident.Position);}
        var s=Mark(snake,"GIANT_VIPER_ Head");var b=Mark(beast,"head_M");var h=Screen(player.position);
        File.AppendAllText(Path.Combine(folder,"events.tsv"),frame+"\t"+cue+"\t"+snake.State+"\t"+snake.BossHp+"\t"+beast.State+"\t"+beast.BossHp+"\t"+PlayerVitality.Hp+"\t"+s.x+"\t"+s.y+"\t"+b.x+"\t"+b.y+"\t"+h.x+"\t"+h.y+"\n");frame++;
    }
    static void Observe(int count,string cue){for(int i=0;i<count;i++){world.Step(dt);Shot(cue);}}
    static Vector3 Mid=>Vector3.Lerp(snake.Home,beast.Home,.5f);
    static void Hurt(WildGiant giant,int power=2){
        var bone=giant.Body.GetComponentsInChildren<Transform>().First(t=>t.name==(giant==snake?"GIANT_VIPER_ Head":"head_M"));
        var p=bone.position;Need(encounter.LocalHit(p-Vector3.up*.12f,p+Vector3.up*.12f,new SpellMix{kind=2,power=power},out _),"spell missed hit volume");
    }
    public static void Run()
    {
        folder=Path.Combine(Environment.GetEnvironmentVariable("GIANT_OUTPUT"),"wild-frames");Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"events.tsv"),"");
        EditorSceneManager.OpenScene("Assets/Coop/WandPrairie.unity");encounter=Object.FindFirstObjectByType<WandEncounter>();
        Need(encounter && encounter.terrain,"game scene");encounter.uiFont=null;
        player=new GameObject("QA explorer").transform;player.position=Ground(Vector3.zero);PlayerVitality.Revive();
        encounter.PopulateWilds(player);world=encounter.Hunt;Need(world.Residents.Count==2,"two habitats populated");
        snake=world.Residents[0];beast=world.Residents[1];
        Need(snake.Alive && beast.Alive,"both residents live immediately");
        foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))c.enabled=false;
        foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))canvas.enabled=false;
        camera=new GameObject("Landscape camera").AddComponent<Camera>();camera.enabled=false;camera.fieldOfView=44;camera.aspect=16f/9;
        camera.stereoTargetEye=StereoTargetEyeMask.None;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;
        rt=new RenderTexture(960,540,24);rt.Create();pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
        Vector3 snakeStart=snake.Position,beastStart=beast.Position;
        Observe(130,"各自在领地巡游");
        Debug.Log("WILDS dens "+snake.Home+" / "+beast.Home+" shifts "+Vector3.Distance(snakeStart,snake.Position)+" / "+Vector3.Distance(beastStart,beast.Position));
        Need(!snake.Alert && !beast.Alert && Vector3.Distance(snakeStart,snake.Position)>.8f && Vector3.Distance(beastStart,beast.Position)>.8f,"independent patrols");
        player.position=Ground(beast.Position+Vector3.ClampMagnitude(beast.Home-snake.Home,5));
        Observe(22,"先靠近林地巨兽");
        Need(beast.Alert && !snake.Alert && snake.BossHp==snake.MaxBossHp,"free approach to Svalt first");
        Vector3 start=player.position;
        for(int i=0;i<165;i++){player.position=Ground(Vector3.Lerp(start,Mid,(i+1)/165f));world.Step(dt);Shot("把追击带到两片领地交界");}
        bool overlap=false, snakeAttack=false, beastAttack=false;
        for(int i=0;i<180;i++){
            if(!snake.Alert)player.position=Ground(Vector3.MoveTowards(player.position,snake.Position,.20f));
            world.Step(dt);
            if(snake.Alert && beast.Alert){
                overlap=true;snakeAttack|=snake.State==WildGiant.Beat.Swing;beastAttack|=beast.State==WildGiant.Beat.Swing;
                if((snake.State==WildGiant.Beat.Swing || beast.State==WildGiant.Beat.Swing) && PlayerVitality.Hp<75)world.Dodge();
            }
            Shot("两只独立感知并追击玩家");
            if(overlap && snakeAttack && beastAttack)break;
        }
        Debug.Log("WILDS overlap="+overlap+" snakeSwing="+snakeAttack+" beastSwing="+beastAttack+" HP="+PlayerVitality.Hp+" states="+snake.State+"/"+beast.State);
        Need(overlap && snakeAttack && beastAttack,"both independently enter melee");
        int otherHP=beast.BossHp;var otherBody=beast.Body;
        while(snake.Alive)Hurt(snake,3);
        Need(snake.State==WildGiant.Beat.Falling && beast.Alive && beast.BossHp==otherHP && beast.Body==otherBody,"death affects only victim");
        player.position=Ground(Vector3.zero);Observe(112,"脱离领地，另一只仍然活动");
        Tick(520);Need(!snake.Alive && beast.Alive && !beast.Alert,"independent disengagement");
        int unchanged=beast.BossHp;Hurt(beast);
        Need(beast.BossHp<unchanged && !snake.Alive,"survivor remains hittable");
        player.position=Ground(beast.Position);Tick(20);
        PlayerVitality.WildThreat(true);PlayerVitality.TakeHit(120,player.position,null);Tick(80);
        Need(world.NeedsRespawn,"player death");player.position=Ground(Vector3.zero);world.RevivePlayer();
        Need(PlayerVitality.Hp==100 && beast.Alive && beast.BossHp<unchanged && !snake.Alive,"player revival preserves residents");
        // A dead species can repopulate only after its own cooldown and out of view.
        player.position=Ground(snake.Home);for(int i=0;i<5100;i++)world.Step(.1f);
        Need(!snake.Alive,"no visible respawn");player.position=Ground(-Vector3.right*35);Tick(2);
        Need(snake.Alive && beast.Body==otherBody,"independent den repopulation");
        var grazer=Object.FindObjectsByType<PalCreatureAgent>(FindObjectsSortMode.None).First(a=>a.role==PalRole.OasisGrazer);
        // This editor scene has no play-mode OnEnable callbacks. Use the same registration as PalCreatureAgent.OnEnable.
        PalEcosystem.Register(grazer);
        grazer.transform.position=snake.Position+Vector3.right;
        Tick(55);
        var fleeing=typeof(PalCreatureAgent).GetField("fleeing",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        Need((bool)fleeing.GetValue(grazer),"nearby grazers react to predator");
        PalEcosystem.Unregister(grazer);
        Debug.Log("WILDS PASS simultaneous patrol, Svalt first, overlapping attacks, independent deaths/leash/respawn, player revival; frames="+frame);
        rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(pixels);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);EditorApplication.Exit(0);
    }
}
