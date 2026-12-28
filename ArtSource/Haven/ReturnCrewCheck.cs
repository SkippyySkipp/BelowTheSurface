#if UNITY_EDITOR
using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

// No world, network, player data or GPU required for these checks.
public static class ReturnAirCheck
{
    public static void Run()
    {
        int count=0;
        Verify((ok,label)=>{if(!ok)throw new InvalidOperationException(label);count++;});
        Debug.Log("RETURN AIR PASS "+count);
    }

    internal static void Verify(Action<bool,string> check)
    {
        bool Near(float a,float b)=>Mathf.Abs(a-b)<.001f;
        var forward=Vector3.forward;
        var up=Vector3.up;
        var standard=new DiveReturn.Pace(3,3,1,default);
        var laden=new DiveReturn.Pace(3,1.86f,1,default);
        check(Near(laden.TimeFor(forward*30,default,10),10) &&
            laden.TimeFor(up*30,default,10)>16,"catch drag impedes ascent only");
        check(Near(DiveReturn.Load(true,true,false,false),.79f*.61f) &&
            Near(DiveReturn.Load(false,false,true,false),.73f) &&
            Near(DiveReturn.Load(false,false,true,true),.946f),"panel, carry and braced ram loads");
        var line=new DiveReturn.Pace(3,3,1,.39f*forward);
        check(Near(line.TimeFor(-forward*30,default,10),10) && Near(line.TimeFor(up*30,default,10),10) &&
            Near(line.TimeFor(forward*30,default,10),10/.61f),"soft line only resists an outward stroke");
        check(line.TimeFor(forward*30,-forward,10)>35 &&
            float.IsPositiveInfinity(line.TimeFor(forward*30,-2*forward,10)),"buddy line and opposing current combine");
        check(laden.TimeFor(forward*30,up*-1.5f,10)>16 &&
            float.IsPositiveInfinity(laden.TimeFor(forward*30,up*-2,10)),"cargo and vertical cross-current combine");
        check(!new DiveReturn.Pace(3,3,1,forward).Valid &&
            float.IsPositiveInfinity(laden.TimeFor(up,new Vector3(float.NaN,0,0),0)),"invalid readings fail closed");
        var path=new DiveReturn.Trip(standard,60,30);
        check(path.Add(forward*60,default) && path.Add(up*60,default) &&
            Near(path.Metres,120) && Near(path.Seconds,40.75f) && Near(path.Open,10),
            "deep gallery and turn consume time but no open-circuit air");
        var free=new DiveReturn.Trip(standard,12,float.PositiveInfinity);
        for(int i=0;i<64;i++)free.Add(forward*1.5f,default);
        check(Near(free.Seconds,32) && Near(free.Open,32),"sampling frequency must not charge fictitious turns");
        var powered=new DiveReturn.Trip(new DiveReturn.Pace(3,3,3,default),135,30);
        check(powered.Add(up*135,default) && powered.Seconds<40 && powered.Seconds>25 &&
            Near(powered.Open,10),"ballast fades on ascent");
        var adverse=new DiveReturn.Trip(standard,18,float.PositiveInfinity);
        check(adverse.Add(forward*30,default,-forward) && Near(adverse.Seconds,15) &&
            !adverse.Add(forward*3,default,Vector3.left*4),"each bend accounts for its own sampled current");
        check(DiveReturn.Reserve(10,4,5)==60 && DiveReturn.Reserve(60,4,5)==296 &&
            DiveReturn.Reserve(0,4,5)==0 && DiveReturn.Remaining(100,4,true)==27 &&
            DiveReturn.Remaining(100,4,false)==25,"rescue buffer, longer-trip margin and temporary drafting");
        var trace=new DiveReturn.Trail();
        int capacity=DiveReturn.Trail.Capacity;
        for(int i=0;i<capacity+35;i++)trace.Record(2*i*forward,true,up*i);
        check(trace.Count==capacity && trace.Recent(capacity-1)==forward*70 &&
            trace.Current(capacity-1)==up*35,"wrapped route retains matching current at the oldest point");
        var back=trace.Recent(1);
        trace.Record(back,true);
        check(trace.Count==capacity-1 && trace.Recent(0)==back && trace.Recent(1)==back-2*forward,
            "following the route consumes the bend instead of pointing back into danger");
        trace.Record(back,true,new Vector3(0,float.NaN,0));
        check(trace.Count==0,"invalid sampling breaks the route");
        trace.Record(default,true);
        trace.Record(5*forward,true);
        for(int i=1;i<=9;i++)
        {
            float position=5-.5f*i;
            trace.Record(position*forward,true);
            check(trace.Recent(0).z<=position && trace.Count<=2,"a partial return never grows a reverse loop");
        }
        trace.Record(10*forward,true);
        check(trace.Count==1 && trace.Recent(0)==10*forward,"a discontinuous position discards the tail");
    }
}

public partial class HousingCheck
{
    void VerifyReturnCrew(BoatTestPlayer motor,PlayerVitals vit,FishingProfile p,FishSchool school)
    {
        ReturnAirCheck.Verify(Check);
        var here=motor.View.position;
        var roof=new GameObject("Long low gallery").AddComponent<BoxCollider>();
        var gate=new GameObject("Shin-high obstruction").AddComponent<BoxCollider>();
        var line=motor.BuddyOut;
        try
        {
            roof.size=new Vector3(39,.2f,3);
            roof.transform.position=here+Vector3.up*1.13f;
            gate.enabled=false;
            Physics.SyncTransforms();
            var path=new DiveReturn.Trail();
            var drift=new DiveReturn.Trail();
            for(int i=18;i>=0;i--)
            {
                var sample=here+Vector3.left*(1.25f*i);
                path.Record(sample,true);
                drift.Record(sample,true,i==7?Vector3.forward*3:default);
            }
            float length=DiveReturn.Retrace(path,motor.View,school,Vector3.zero,2,out var first);
            Check(length>11 && length<16 && first==Vector3.left*1.25f,"return through 16 clear strokes "+length);
            roof.size=new Vector3(2,.2f,3);
            roof.transform.position=here+Vector3.up*1.13f+Vector3.right*1.1f;
            var edge=new DiveReturn.Trail();
            edge.Record(here+Vector3.left*1.5f,true);
            edge.Record(here+Vector3.left*.29f,true);
            Physics.SyncTransforms();
            float lip=DiveReturn.Retrace(edge,motor.View,school,Vector3.zero,2,out var nudge);
            Check(float.IsFinite(lip) && nudge.x<-.28f && nudge.x>-.3f,"retain final short step past a lip");
            roof.size=new Vector3(39,.2f,3);
            roof.transform.position=here+Vector3.up*1.13f;
            Physics.SyncTransforms();
            Check(float.IsPositiveInfinity(DiveReturn.Retrace(drift,motor.View,school,Vector3.zero,2,out _)),
                "recorded cross-current invalidates an otherwise clear line");
            motor.BuddyOut=Vector3.left*.33f;
            string read=DiveReturn.Read(motor,vit,p,school,null,path);
            Check(read!=null && read.Contains("Retrace") && read.Contains(" air") && read.Contains("m ~"),
                "tethered divers retain the checked return route "+read);
            gate.transform.position=here+Vector3.left*10.7f+Vector3.down*.96f;
            gate.size=new Vector3(.25f,.4f,2);
            gate.enabled=true;
            Physics.SyncTransforms();
            Check(DiveReturn.Read(motor,vit,p,school,null,path)?.Contains("uncertain")==true,
                "a clear eye line cannot bypass a blocked body");
        }
        finally
        {
            motor.BuddyOut=line;
            gate.enabled=roof.enabled=false;
            Destroy(gate.gameObject);Destroy(roof.gameObject);
            Physics.SyncTransforms();
        }
    }
}
#endif
