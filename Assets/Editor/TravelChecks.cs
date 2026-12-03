using QuestSealDojo;
using UnityEditor.Build;
using UnityEngine;

internal static class TravelChecks
{
    static void Check(bool ok,string message)
    { if(!ok) throw new BuildFailedException("Gesture travel check failed: "+message); }
    static float Swing(float period,bool twoArms,bool separated)
    {
        var input=new ArmStride();
        float peak=0;
        for(int i=0;i<260;i++)
        {
            float t=i/90f, dz=.15f*Mathf.Sin(t*2*Mathf.PI/period);
            input.Sample(new Vector3(separated?-.22f:-.04f,-.3f,.38f+dz),new Vector3(separated?.22f:.04f,-.3f,.38f-(twoArms?dz:0)),false,t);
            peak=Mathf.Max(peak,input.Speed);
        }
        for(int i=260;i<300;i++) input.Sample(new Vector3(-.22f,-.3f,.38f),new Vector3(.22f,-.3f,.38f),false,i/90f);
        Check(input.Speed==0,"stop at rest");
        return peak;
    }
    internal static void Verify()
    {
        Check(Mathf.Approximately(Swing(1.04f,true,true),1.22f),"separated slow alternating wrists walk");
        Check(Mathf.Approximately(Swing(.48f,true,true),2.65f),"fast alternating wrists run");
        Check(Swing(.48f,false,true)==0,"single wrist cannot drive running");
        Check(Swing(.48f,true,false)==0,"hands together cannot drive running");
        var input=new ArmStride();
        int jumps=0;
        for(int i=0;i<80;i++)
        {
            float y=-.45f+Mathf.Min(i*.0105f,.25f);
            input.Sample(new Vector3(-.18f,y,.35f),new Vector3(.18f,y,.35f),true,i/90f);
            if(input.Jump) jumps++;
            Check(input.Speed==0,"symmetric lifting cannot run");
        }
        Check(jumps==1,"one gesture triggers exactly one jump");
        input.Reset();Check(!input.Jump && input.Speed==0,"tracking loss resets input");
        Debug.Log("Verified synthetic walk/run cadence, stop, single-hand rejection, seal separation, jump and tracking reset");
    }

    internal static void VerifyScene(GestureTravel original)
    {
        var fixture=new GameObject("Synthetic locomotion check");
        try
        {
            var rig=new GameObject("Tracking origin").transform;rig.SetParent(fixture.transform,false);
            var head=new GameObject("Eyes").transform;head.SetParent(rig,false);head.localPosition=new Vector3(0,1.60f,0);
            var travel=fixture.AddComponent<GestureTravel>();travel.ground=original.ground;travel.comfort=original.comfort;
            travel.destinationInk=original.destinationInk;travel.destinationDisc=original.destinationDisc;
            const float dt=1/90f;
            float time=0;
            var sample=new TravelObservation { Tracked=true };
            void Advance() { time+=dt;travel.Advance(rig,rig,head,sample,time,dt); }
            rig.position=new Vector3(.3f,0,0);
            for(int i=0;i<380;i++)
            {
                float swing=.16f*Mathf.Sin(i*dt*2*Mathf.PI/.51f);
                sample.LeftWrist=new Vector3(-.2f,1.20f,.4f+swing);sample.RightWrist=new Vector3(.2f,1.20f,.4f-swing);
                Advance();
            }
            Check(rig.position.z>4 && rig.position.z<4.70f,"running stops against the actual practice target");
            var stopped=rig.position;sample.Tracked=false;Advance();
            Check(Vector3.Distance(rig.position,stopped)<.002f,"tracking loss immediately brakes");
            var straight=new FingerShape {BendCosine=1};var open=new SealHand {Index=straight,Middle=straight,Ring=straight,Little=straight};
            rig.position=Vector3.zero;sample.Tracked=true;sample.Detailed=true;sample.Left=sample.Right=open;
            float peak=0;
            for(int i=0;i<100;i++)
            {
                float y=1.15f+Mathf.Min(i*.012f,.26f);
                sample.LeftWrist=new Vector3(-.23f,y,.36f);sample.RightWrist=new Vector3(.23f,y,.36f);
                Advance();peak=Mathf.Max(peak,rig.position.y);
            }
            Check(peak>.20f && peak<.29f && Mathf.Abs(rig.position.y)<.01f,"actual virtual jump rises once and lands on the field");
            var goal=new Vector3(1.25f,0,2.55f);
            var finger=new Vector3(.23f,1.20f,.45f);
            sample.Left.Palm=new Vector3(-.22f,1.18f,.36f);
            sample.Right=new SealHand {Palm=finger,Index=new FingerShape {BendCosine=1,Tip=finger,Direction=(goal-finger).normalized}};
            for(int i=0;i<45;i++) Advance();
            Check(rig.position.sqrMagnitude<.001f,"pointing alone does not teleport");
            sample.Pinched=true;
            for(int i=0;i<32;i++) Advance();
            Check(Vector3.Distance(rig.position,goal)<.035f && Quaternion.Angle(rig.rotation,Quaternion.identity)<.001f,
                "point then pinch teleports to the actual ground while preserving view direction");
            var retained=rig.position;sample.Pinched=false;sample.Sealing=true;
            for(int i=0;i<90;i++) Advance();
            Check(Vector3.Distance(retained,rig.position)<.002f,"sealing suppresses travel");
            Debug.Log("Scene motion checks passed: block at target, tracking brake, jump height and landing, aimed teleport, view orientation and seal suppression.");
        }
        finally { Object.DestroyImmediate(fixture); }
    }

}
