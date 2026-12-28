#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// -vault -whirlpoolStudy in the disposable editor copy.
public partial class HousingCheck
{
    IEnumerator WhirlpoolStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated whirlpool fixture only");
        p.GuideRequest(FishingProfile.Lesson.Skip);
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Call(session,"ShowPlots",false);
        for(int i=0;i<5;i++)yield return null;
        var sea=OceanRenderer.Active;
        var d=((OceanEvents)Get(session,"tides")).Find(Passages.Spiral);
        var boat=p.Boat;
        var controller=boat.GetComponent<BoatController>();
        var point=boat.transform.position;
        var e=new OceanEvent{id=d.id,start=900,seconds=d.duration,serial=271,
            center=point+Vector3.right*8,sites=Array.Empty<Vector3>()};
        float speed=boat.SpeedAt(boat.Installed);
        var previous=(boat.AnchorDown,boat.WinchDirection,boat.AllAboard,boat.Uncrewed,boat.Underway,boat.Bell.Depth);
        float priorSpeed=controller.TransitSpeed;
        bool enabledBefore=controller.enabled;
        const float dt=.02f;
        try
        {
            boat.AnchorDown=0;boat.WinchDirection=0;boat.AllAboard=true;boat.Uncrewed=false;boat.Underway=true;
            boat.Bell.Depth=DivingBell.Dock;
            controller.SetSimulation(true,speed);
            sea.TrackEddy(e,d,905,5);
            var free=controller.PassageMotion(point,dt,5);
            sea.TrackEddy(e,d,925,25);
            var against=controller.PassageMotion(point,dt,25);
            Check(Mathf.Abs(free.z-dt*speed)<.00001f && against.z>=free.z*.7599f && against.z<free.z*.95f &&
                against.x==0 && against.y==0 && e.start==900,"whirlpool real hull step respects warning, lane and capped resistance");
            float inherited=controller.TransitSpeed;
            controller.SetSimulation(false,0);
            Check(controller.PassageMotion(point,dt,25)==Vector3.zero,"whirlpool former driver cannot advance hull");
            sea.TrackEddy(e,d,925,1640);
            controller.SetSimulation(true,inherited);
            Check(Mathf.Abs(inherited-speed)<.0001f && controller.PassageMotion(point,dt,1640)==against &&
                controller.PassageMotion(point+Vector3.right*16,dt,1640)==free,
                "whirlpool guest driver on different clock inherits undiminished engine speed and applies resistance once");
            boat.Bell.Depth=DivingBell.Deployed;
            var bell=controller.PassageMotion(point,dt,1640);
            Check(Mathf.Abs(bell.z-controller.TransitSpeed*dt)<.00001f && bell.z<free.z,
                "whirlpool bell deployment uses ordinary braking");
            boat.Bell.Depth=DivingBell.Dock;
            boat.AllAboard=false;
            var rescue=controller.PassageMotion(point,dt,1640);
            Check(rescue.z<bell.z && Mathf.Abs(rescue.z-controller.TransitSpeed*dt)<.00001f,
                "whirlpool crew overboard leaves normal deceleration in control");
            boat.AllAboard=true;boat.AnchorDown=1;
            Check(controller.PassageMotion(point,dt,1640)==Vector3.zero,"whirlpool anchor holds");
            boat.AnchorDown=0;boat.Uncrewed=true;
            Check(controller.PassageMotion(point,dt,1640)==Vector3.zero,"whirlpool empty deck holds");
            boat.Uncrewed=false;
            controller.SetSimulation(true,speed);
            sea.TrackEddy(default,null,926,1641);
            Check(!sea.eddy.Active(1641) && sea.eddySize==0 && controller.PassageMotion(point,dt,1641)==free,
                "whirlpool interrupted snapshot restores normal lane speed without recoil");
            bool steer=true;
            foreach(float throttle in new[]{.08f,-.11f,.5f,3f,8f})
            {
                var drift=Passages.LaunchDrift(e,d,925,point,throttle,false);
                steer&=drift.z<0 && drift.magnitude<=Mathf.Abs(throttle)*.301f &&
                    Passages.LaunchDrift(e,d,925,point,throttle,true)==Vector3.zero;
            }
            Check(steer,"whirlpool tender steering survives low-speed and reverse strokes, brake cancels drift");
        }
        finally
        {
            (boat.AnchorDown,boat.WinchDirection,boat.AllAboard,boat.Uncrewed,boat.Underway,boat.Bell.Depth)=previous;
            controller.SetSimulation(enabledBefore,priorSpeed);
            sea.TrackEddy(default,null,0,0);
        }

        // Locate a clear band of real ocean outside the mooring and hull.
        bool found=false;
        for(int j=0;j<40 && !found;j++)
        {
            var at=point+Quaternion.Euler(0,j*137,0)*Vector3.forward*(36+j);
            at.y=sea.Settings.waterLevel-.52f;
            found=true;
            for(int k=6;k<=23;k+=2)
            {
                var test=at+new Vector3(k,-2,0);
                if(Seafloor.Height(test)>test.y-3 || sea.ReefAt(test,3,out _) ||
                    Physics.CheckSphere(test,3,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))
                {found=false;break;}
            }
            if(found)e.center=at;
        }
        if(!found)throw new InvalidOperationException("No clear corridor for whirlpool escape");
        var players=(IDictionary)Get(session,"peers");
        if(players.Contains(2))throw new InvalidOperationException("Free crew seat required");
        var helper=Get(session,"local");
        var mate=Activator.CreateInstance(peer.GetType(),true);
        var patient=Call(session,"SpawnDiver",1,true);
        var gp=(FishingProfile)Get(patient,"<Profile>k__BackingField");
        var guest=gp.GetComponent<BoatTestPlayer>();
        var crew=(IDictionary)session.GetType().GetProperty("crewPeers",flags).GetValue(session);
        var current=typeof(CoopSession).GetMethod("TidePush",BindingFlags.Static|BindingFlags.NonPublic);
        Vector3 Push(object diver)=>(Vector3)current.Invoke(null,new object[]{e,d,925f,diver});
        void Place(BoatTestPlayer mtr,Vector3 at)
        {
            mtr.SetNetworkState(true,false,0);
            mtr.AcceptReplicaPose(at,Vector3.zero,0,null);
            mtr.Hooked=false;mtr.SetRescue(boat,0,0,false);
            mtr.RestoreLook(Quaternion.identity,0);
        }
        try
        {
            gp.Load("swirl-qa-"+Guid.NewGuid().ToString("N"));
            Set(mate,"Diver",patient);Set(mate,"Seat",1);Set(mate,"Id",2);
            players.Add(2,mate);
            if(crew!=players)crew.Add(2,mate);
            var at=e.center+new Vector3(8,-2,0);
            Place(motor,at);Place(guest,at+Vector3.forward*1.34f);
            motor.View.LookAt(guest.transform.position+Vector3.up);
            Physics.SyncTransforms();
            Check(Push(helper).z>1 && Push(patient).z>0,"whirlpool both live divers inside the twisting current");
            guest.Hooked=true;guest.SetRescue(boat,1,1,false);
            Check(Push(patient)==Vector3.zero && Push(helper)!=Vector3.zero,"whirlpool winch only shields attached crew");
            guest.SetRescue(boat,0,0,false);
            Check(Push(patient)==Vector3.zero,"whirlpool slack rescue line stays safe");
            guest.Hooked=false;
            Check(Push(patient).z>0 && Push(patient).magnitude<1.21f,"whirlpool released tether resumes capped flow");
            gp.GetComponent<PlayerHealth>().ApplyNetworkState(1);
            Set(peer,"ZipUntil",Time.unscaledTime+2);
            Set(peer,"GripTarget",2);Set(peer,"GripTime",.66f);
            Call(session,"Assist");
            Check(motor.Carrying && guest.Carried && Push(helper)==Vector3.zero && Push(patient)==Vector3.zero,
                "whirlpool real crew lift shields both helper and injured patient");
            Set(mate,"LetGo",true);Call(session,"Assist");
            Check(!motor.Carrying && !guest.Carried && Push(helper).z>0 && Push(patient).z>0,
                "whirlpool release hands current back to both divers");
            Place(motor,at);
            motor.RestoreLook(Quaternion.LookRotation(Vector3.right),0);
            Set(motor,"stepSeconds",.04f);
            motor.Current=Push(helper);
            Call(motor,"MoveSwimming",Vector2.zero,0f,false);
            Check((motor.transform.position-at).sqrMagnitude<.0025f,"whirlpool no idle sweep");
            int strokes=0;
            while(motor.transform.position.x-e.center.x<d.radius && strokes++<190)
            {
                motor.Current=Push(helper);
                Call(motor,"MoveSwimming",Vector2.up,0f,false);
            }
            Check(strokes<190 && motor.transform.position.x-e.center.x>=d.radius && Push(helper)==Vector3.zero,
                "whirlpool outward swim crosses the foam on the actual capsule");
            motor.Current=guest.Current=Vector3.forward;
            e.start=Time.time-e.seconds-1;
            Set(session,"tide",e);
            sea.TrackEddy(e,d,e.start+20,Time.time);
            Call(session,"SimulateTides");
            Check(motor.Current==Vector3.zero && guest.Current==Vector3.zero && sea.eddySize==0 &&
                ((OceanEvent)Get(session,"tide")).serial==0,"whirlpool expiry clears hull driver and both diver currents");
        }
        finally
        {
            if(crew!=players)crew.Remove(2);
            players.Remove(2);
            guest.gameObject.SetActive(false);
            Destroy(guest.gameObject);
        }
    }
}
#endif
