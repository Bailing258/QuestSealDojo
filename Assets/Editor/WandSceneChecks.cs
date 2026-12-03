using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEditor.Build;
using UnityEngine;
using QuestSealDojo;
using Object=UnityEngine.Object;
using Debug=UnityEngine.Debug;

public static class WandSceneChecks
{
    static void Check(bool pass,string detail){if(!pass)throw new BuildFailedException("Wand test: "+detail);}
    static DojoPacket Await(DojoLink link,Func<DojoPacket,bool> predicate,string detail)
    {
        var watch=Stopwatch.StartNew();
        while(watch.ElapsedMilliseconds<18000)
        {
            while(link.Read(out var text)){var m=JsonUtility.FromJson<DojoPacket>(text);if(predicate(m))return m;}
            Thread.Sleep(10);
        }
        throw new BuildFailedException("LAN timeout: "+detail);
    }
    static void Room()
    {
        string exe=Path.GetFullPath(Path.Combine(Application.dataPath,"../../DojoRoom/DojoRoom.exe"));
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        using(var server=Process.Start(new ProcessStartInfo(exe,"--bind 127.0.0.1 --port "+port){UseShellExecute=false,CreateNoWindow=true}))
        {
            try
            {
                using(var a=new DojoLink("127.0.0.1",port))using(var b=new DojoLink("127.0.0.1",port))
                {
                    int ia=Await(a,m=>m.k=="welcome","first Unity client").id;
                    int ib=Await(b,m=>m.k=="welcome","second Unity client").id;
                    Check(ia!=ib,"distinct players");
                    var eye=new Vector3(2.2f,1.45f,2.6f);
                    a.Pose(JsonUtility.ToJson(new DojoPose{h=eye,l=eye,r=eye,hands=3}));
                    Await(b,m=>m.k=="state"&&m.players.Any(p=>p.id==ia&&p.hands==3),"other player's controller pose");
                    a.Send("{\"k\":\"quest\"}");
                    var state=Await(b,m=>m.k=="state"&&m.phase==1,"shared quest");
                    var aim=(state.mobs[0].p-eye).normalized;
                    a.Send(JsonUtility.ToJson(new DojoCast{seq=1,rune=9,power=2,weave=117,p=eye,d=aim,reach=18}));
                    var cast=Await(b,m=>m.k=="cast","other player's spell");Check(cast.rune==9&&cast.power==2&&cast.weave==117,"lava variant on peer");
                    Await(b,m=>m.k=="impact"&&m.seq==1,"authoritative hit");
                    Await(a,m=>m.k=="state"&&m.mobs.Any(x=>x.hp==0),"shared monster defeat");
                }
            }
            finally {if(!server.HasExited){server.Kill();server.WaitForExit(4000);}}
        }
    }
    public static void Verify()
    {
        var w=Object.FindFirstObjectByType<WandPlay>();Check(w && w.encounter.warden && w.encounter.monster && w.font,"wand scene bindings");
        var npcBounds=w.encounter.warden.GetComponentInChildren<Renderer>().bounds;
        Check(Mathf.Abs(npcBounds.size.y-1.75f)<.05f && Mathf.Abs(npcBounds.min.y)<.05f,"upright grounded NPC");
        var mobCopy=Object.Instantiate(w.encounter.monster,new Vector3(1,0,1),Quaternion.Euler(0,120,0));
        var mobBounds=mobCopy.GetComponentInChildren<Renderer>().bounds;
        Check(Mathf.Abs(mobBounds.size.y-1f)<.05f && Mathf.Abs(mobBounds.min.y)<.05f,"upright grounded monster after turning");
        Object.DestroyImmediate(mobCopy);
        Check(!Object.FindFirstObjectByType<SealPracticeRoom>() && !GameObject.Find("Poses-Hands"),"legacy input inactive");
        Check(w.encounter.CanTalk(new Vector3(2.1f,1.5f,2)) && !w.encounter.CanTalk(Vector3.one*35),"NPC interaction distance");
        var obj=new GameObject("Controller motion fixture");var eye=new GameObject("Eye fixture").transform;
        eye.SetParent(obj.transform,false);eye.localPosition=Vector3.up*1.6f;
        var travel=obj.AddComponent<GestureTravel>();travel.ground=w.travel.ground;travel.comfort=w.travel.comfort;
        travel.destinationDisc=w.travel.destinationDisc;travel.destinationInk=w.travel.destinationInk;
        for(int i=0;i<90;i++)travel.ControllerTick(obj.transform,eye,Vector2.up,0,false,false,false,1/90f);
        Check(obj.transform.position.z>.8f && obj.transform.position.z<1.3f,"stick walking");
        var start=obj.transform.position;for(int i=0;i<90;i++)travel.ControllerTick(obj.transform,eye,Vector2.up,0,true,false,false,1/90f);
        Check((obj.transform.position-start).magnitude>2f,"grip sprint");
        for(int i=0;i<25;i++)travel.ControllerTick(obj.transform,eye,Vector2.zero,.9f,false,false,false,1/90f);
        Check(Mathf.Abs(Mathf.DeltaAngle(30,obj.transform.eulerAngles.y))<.1f,"snap turn does not repeat while held");
        float peak=0;for(int i=0;i<90;i++){travel.ControllerTick(obj.transform,eye,Vector2.zero,0,false,i==0,false,1/90f);peak=Mathf.Max(peak,obj.transform.position.y);}
        Check(peak>.20f&&peak<.28f&&Mathf.Abs(obj.transform.position.y)<.02f,"jump lands");
        Object.DestroyImmediate(obj);Room();
        Debug.Log("WAND VERIFIED: controller movement, sprint, snap and jump; two Unity clients exchanged tracked pose, quest, lava variant, hit and shared defeat with the packaged LAN server.");
    }
}