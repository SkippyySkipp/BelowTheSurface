#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using ButtonKey=UnityEngine.InputSystem.Key;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// Run-PassagePair.ps1 -Fleet. After admission neither client reads the other
// process's files. Each leg waits for the same game state a player would see.
public sealed partial class PassagePair
{
    bool fleetRun;
    int tier,lastSample;
    BoatTestPlayer sailor;
    FishingProfile account;
    BoatPrefab ship;
    CoopSession.Berth port;
    Keyboard keyboard;
    FleetViewCheck turnCamera;
    // Only the isolated -Tidal runner redirects the tide's sampling point.
    // Leave the actual hull, input, pilot, passengers and collisions live.
    public static Vector3? TideLocation;
    bool tidal;
    float end;
    int Seat=>Stage+1;

    IEnumerator FleetSteps()
    {
        var route=FleetRoute();
        while(route.MoveNext())
        {
            if(route.Current is IEnumerator leg)
            {
                while(leg.MoveNext())yield return leg.Current;
            }
            else yield return route.Current;
        }
    }

    void Keys(params ButtonKey[] keys)
    {
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
    }
    void ObserveFleet()
    {
        if(!sailor || !ship || port==null)return;
        // Speed up only the powered winch, leaving input, boarding, handoff
        // and docking at normal speed. Network timeouts run on the real clock.
        Time.timeScale=ship.WinchDirection!=0 && ship.Driver>0 && ship.AnchorDown>0 && ship.AnchorDown<1?3:1;
        if(Time.realtimeSinceStartup>limit && limit>0)Debug.LogError("FLEET STALL "+Status());
        if(Stage==0 || Get(s,"world") is not CoopState view)return;
        int tick=view.snapshotId;
        if(tick<=lastSample)return;
        lastSample=tick;
        var at=view.boatPoint;
        int wheel=ship.Berthing?-1:ship.Driver;
        float anchor=ship.AnchorDown;
        Debug.Log(FormattableString.Invariant($"CREW STATE {tick} {at.x:R} {at.y:R} {at.z:R} {wheel} {account.CargoCount} {anchor:R} {ship.HullTier}"));
    }
    string Status()=>$"{phase} local={port.Local(sailor.transform.position)} onShip={ship.transform.InverseTransformPoint(sailor.transform.position)} grounded={sailor.IsGrounded} aboard={sailor.Aboard} dock={account.AtHarbor} helm={ship.Driver} anchor={ship.AnchorDown:F3} winch={ship.WinchDirection} crew={ship.AllAboard} swimming={sailor.IsSwimming} focus={Application.isFocused} menu={sailor.MenuOpen} keys={keyboard.wKey.isPressed}";

    void PierStart(BoatTestPlayer actor)
    {
        actor.RestoreMotion(port.World(new Vector3(0,.19f,-end+.96f)),Vector3.zero,0,0,10,null);
        actor.SetNetworkState(false,true,0);
        actor.RestoreLook(Quaternion.Euler(0,port.heading+180,0),12);
        actor.CorrectOwner();
    }

    IEnumerator CrossRamp(bool board)
    {
        Step($"hull {tier} walk "+(board?"on":"off"),8);
        var from=sailor.transform.position;
        var rev=sailor.BoardingRevision;
        float target=board?end+(ship.HasWorkDeck?3.22f:3.31f):end-.79f;
        sailor.RestoreLook(Quaternion.Euler(0,port.heading+(board?180:0),0),12);
        Keys(ButtonKey.W);
        for(;;)
        {
            yield return null;
            float walked=-port.Local(sailor.transform.position).z;
            if(board?walked>=target:walked<=target)break;
            Require(!sailor.IsSwimming && account.AtHarbor && sailor.BoardingRevision==rev,"lost footing crossing gangway "+Status());
        }
        Keys();
        yield return new WaitForSecondsRealtime(.27f);
        Check(account.AtHarbor && !sailor.IsSwimming && sailor.IsGrounded && sailor.BoardingRevision==rev &&
            ship.OnMooredDeck(sailor)==board && Vector3.Distance(from,sailor.transform.position)>2,"walk across gangway "+Status());
        Debug.Log($"CREW RAMP {tier} board={board} "+Status());
    }

    IEnumerator Drive()
    {
        Step($"hull {tier} steer {Seat}",8);
        while(!sailor.HelmBoat || !ship.AllAboard || ship.AnchorDown>0 || ship.WinchDirection!=0)yield return null;
        Check(ship.Driver==Seat && sailor.HelmBoat==ship && !sailor.IsSwimming,"only correct driver "+Status());
        // The replica can apply the new driver in Update. Give InventoryHUD its
        // LateUpdate on that frame before checking the rendered state.
        yield return null;
        Check(!((Canvas)Get(sailor.GetComponent<PlayerInventory>().HUD,"canvas")).enabled,"helm HUD exclusive "+Status());
        Check(s.HelmChartVisible && !s.SoundingsChartOpen && !sailor.MenuOpen,"live helm chart "+Status());
        s.TrackSounding(8);
        s.RefreshHelmChart();
        var sky=(VisualElement)Get(Get(s,"helmChart"),"root");
        var target=sky.Q<VisualElement>("helm-target");
        Check(target!=null && sky.style.display.value==DisplayStyle.Flex &&
            target.style.display.value==DisplayStyle.Flex && target.Q<Label>().text==
                (account.NeedsDiveSite ? "First dive buoy":Soundings.Name(8)),"pilot sky course "+Status());
        var start=ship.transform.position;
        float yaw=ship.transform.eulerAngles.y;
        turnCamera.Begin(sailor,ship);
        turnCamera.Watch(sailor,ship,Seat,Seat,tidal);
        Keys(ButtonKey.W,Stage==0?ButtonKey.D:ButtonKey.A);
        float time=Time.time;
        while(Time.time-time<.65f)yield return null;
        Keys();
        yield return new WaitForSecondsRealtime(.3f);
        Check(turnCamera.End(tier,Seat),"camera follows the rendered turn "+Status());
        float angle=Mathf.DeltaAngle(yaw,ship.transform.eulerAngles.y);
        var delta=ship.transform.position-start;
        float forward=Vector3.Dot(delta,Quaternion.Euler(0,yaw,0)*Vector3.forward);
        Debug.Log($"CREW STEER {tier} driver={Seat} forward={forward:F3} yaw={angle:F2} "+Status());
        Check(forward>.15f && (Stage==0?angle:-angle)>1 && ship.Driver==Seat,"throttle and turn "+Status());
        if(tidal && Stage==0)
        {
            Step("ride offshore current "+tier,9);
            yield return new WaitForSecondsRealtime(.28f);
            var inshore=port.Rotation*Vector3.forward;
            var axis=Mathf.Abs(inshore.z)>Mathf.Abs(inshore.x)?
                Vector3.forward*Mathf.Sign(inshore.z):Vector3.right*Mathf.Sign(inshore.x);
            var before=ship.transform.position;
            TideLocation=axis*(ReturnCurrent.Start+42);
            yield return new WaitForSecondsRealtime(.62f);
            TideLocation=axis*(ReturnCurrent.Start-8);
            float push=Vector3.Dot(before-ship.transform.position,axis);
            Check(push>.11f && ship.AllAboard && ship.Driver==1 && visitor.DeckFrame==ship.transform,
                "current carries both sailors "+push+" "+Status());
            Debug.Log(FormattableString.Invariant($"FLEET TIDE {tier} push={push:F3}"));
        }
        turnCamera.FinishWatch();
        if(!BoatPrefab.AnchorsEnabled)
        {
            Check(Call(s,"SteeringAction",false) is string cue && !cue.Contains("[Space]") &&
                !cue.Contains("anchor",StringComparison.OrdinalIgnoreCase),"no anchor controls "+Status());
            Keys(ButtonKey.Space);yield return null;Keys();
            yield return new WaitForSecondsRealtime(.28f);
            Check(ship.Driver==Seat && !ship.AutoDrop && ship.WinchDirection==0 && ship.AnchorDown==0 &&
                sailor.HelmBoat==ship,"Space cannot start a stroke "+Status());
            if(tier==1)
            {
                Check(account.NeedsDiveSite && !ship.InDiveZone,"turning near home keeps the objective");
                var site=ship.FirstDiveSite.Value;
                Debug.Log(FormattableString.Invariant($"FLEET SITE {site.x:F3} {site.y:F3} {site.z:F3}"));
            }
            TideLocation=null;
        }
        for(int stroke=0;BoatPrefab.AnchorsEnabled && stroke<2;stroke++)
        {
            int goal=1-stroke;
            Step($"hull {tier} driver {Seat} anchor to {goal}",15);
            Keys(ButtonKey.Space);
            yield return null;
            Keys();
            while(ship.AnchorDown!=goal || ship.WinchDirection!=0)
            {
                if(ship.Driver!=Seat || sailor.HelmBoat!=ship || !ship.AllAboard)
                {
                    var passenger=Stage==0?visitor:sailor;
                    throw new InvalidOperationException($"crew or helm lost during stroke, feet={ship.transform.InverseTransformPoint(passenger.transform.position)} aboard={passenger.Aboard} swimming={passenger.IsSwimming} grounded={passenger.IsGrounded} "+Status());
                }
                yield return null;
            }
            Check(ship.Underway==(goal==0) && !ship.AutoDrop && !sailor.IsSwimming,"winch completed "+Status());
            TideLocation=null;
            if(tier==1 && goal==1)
            {
                Check(account.NeedsDiveSite && !ship.InDiveZone,"early drop keeps the lesson active "+Status());
                var site=ship.FirstDiveSite.Value;
                Debug.Log(FormattableString.Invariant($"FLEET SITE {site.x:F3} {site.y:F3} {site.z:F3}"));
            }
            yield return new WaitForSecondsRealtime(.18f);
        }
        Step($"hull {tier} release {Seat}",6);
        Call(s,"SteeringAction",true);
        while(ship.Driver!=0 || sailor.HelmInput || !BoatPrefab.AnchorsEnabled && !ship.AtRest)yield return null;
        yield return new WaitForSecondsRealtime(.21f);
        Check(!s.HelmChartVisible && sky.style.display.value==DisplayStyle.None,"helm chart and sky dismissed "+Status());
        s.TrackSounding(-1);
        Check(ship.AnchorDown==0 && ship.WinchDirection==0 && !ship.AutoDrop && sailor.OnDeck &&
            ((Canvas)Get(sailor.GetComponent<PlayerInventory>().HUD,"canvas")).enabled,"release without anchor "+Status());
    }

    IEnumerator WatchDriver(int id)
    {
        Step($"hull {tier} observe {id}",15);
        while(ship.Driver!=id || account.AtHarbor || sailor.DeckFrame!=ship.transform)yield return null;
        Step($"hull {tier} ride with {id}",40);
        turnCamera.Watch(sailor,ship,Seat,id,tidal);
        bool down=false,up=false;
        int frames=0;
        while(ship.Driver==id)
        {
            Require(!s.HelmChartVisible && !sailor.HelmBoat && !sailor.IsSwimming && !account.AtHarbor && sailor.DeckFrame==ship.transform,"lost passenger "+Status());
            if(ship.AnchorDown==1)down=true;
            if(down && ship.AnchorDown==0)up=true;
            if(!BoatPrefab.AnchorsEnabled)
                Require(ship.AnchorDown==0 && !ship.AutoDrop && ship.WinchDirection==0,"passenger saw anchor "+Status());
            frames++;
            yield return null;
        }
        turnCamera.FinishWatch();
        Check(frames>2 && (!BoatPrefab.AnchorsEnabled || down && up) && ship.Driver==0 && !ship.AutoDrop &&
            ship.WinchDirection==0,"passenger saw correct helm and rig state "+Status());
    }

    IEnumerator FirstVoyage()
    {
        Step("locate shared first dive",18);
        while(ship.Driver!=1 || !account.NeedsDiveSite || !ship.AllAboard ||
            ship.AnchorDown>0 || ship.WinchDirection!=0)yield return null;
        var site=ship.FirstDiveSite.Value;
        Debug.Log(FormattableString.Invariant($"FLEET SITE {site.x:F3} {site.y:F3} {site.z:F3}"));
        float gap=Seafloor.FirstShelfLip(OceanRenderer.Active.FloorSeed,site.x)-site.z;
        Check(Mathf.Abs(port.Local(site).x)<.02f && port.Local(site).z<-end-12 && gap is >=1.49f and <=3.51f,
            "one shared destination on the pier centreline before the drop");
        Step("sail to the first dive",50);
        if(Stage==0)yield return new WaitForSecondsRealtime(.6f);
        while(!ship.InDiveZone)
        {
            // The pilot's release arrives in the authoritative snapshot a few
            // frames before the interpolated guest hull crosses the radius.
            bool arrived=Stage==1 && !BoatPrefab.AnchorsEnabled && ship.Driver==0 &&
                Get(s,"world") is CoopState snapshot && snapshot.driver==0 &&
                Vector3.ProjectOnPlane(snapshot.boatPoint-site,Vector3.up).magnitude<=BoatPrefab.DiveRadius;
            Require(sailor.OnDeck && ship.FirstDiveSite==site &&
                (arrived || ship.Driver==1 && account.NeedsDiveSite),"lost first waypoint "+Status());
            if(arrived && ship.Underway && account.NeedsDiveSite)
            {
                var interaction=sailor.GetComponent<DiveInteraction>();
                var lesson=(FirstDive)Get(interaction,"firstDive");
                lesson.Tick(true,account,sailor.GetComponent<PlayerInventory>(),sailor.GetComponent<PlayerVitals>(),
                    null,sailor.View,interaction.InteractKey,interaction.JournalKey);
                Check((string)Get(lesson,"title")=="Slowing down" && Get(lesson,"mark")==null &&
                    !s.HelmChartVisible,"passenger waits without a pilot marker during buffered arrival");
            }
            if(Stage==0)
            {
                var cue=(string)Call(s,"SteeringAction",false);
                if(cue.Contains("[W] + [D]"))Keys(ButtonKey.W,ButtonKey.D);
                else if(cue.Contains("[W] + [A]"))Keys(ButtonKey.W,ButtonKey.A);
                else if(cue.Contains("[S] toward"))Keys(ButtonKey.S);
                else Keys(ButtonKey.W);
            }
            yield return null;
        }
        if(Stage==0)
        {
            Keys();
            if(BoatPrefab.AnchorsEnabled)yield return new WaitForSecondsRealtime(.4f);
            var cue=(string)Call(s,"SteeringAction",false);
            if(BoatPrefab.AnchorsEnabled)
            {
                Check(cue.Contains("Drop anchor here"),"pilot gets the drop cue at the destination");
                Keys(ButtonKey.Space);yield return null;Keys();
            }
            else
            {
                Check(cue.Contains("Let go") && !cue.Contains("[Space]") && account.NeedsDiveSite,
                    "pilot releases the helm at the destination");
                Keys(ButtonKey.E);yield return null;Keys();
            }
        }
        Step("both players stop at the buoy",20);
        while(!ship.AtRest || account.NextLesson!=FishingProfile.Lesson.Rope)yield return null;
        if(Stage==0 && BoatPrefab.AnchorsEnabled)Call(s,"SteeringAction",true);
        while(ship.Driver!=0 || sailor.HelmInput)yield return null;
        var rig=sailor.GetComponent<DiveInteraction>();
        var guide=(FirstDive)Get(rig,"firstDive");
        guide.Tick(true,account,sailor.GetComponent<PlayerInventory>(),sailor.GetComponent<PlayerVitals>(),
            null,sailor.View,rig.InteractKey,rig.JournalKey);
        Check(!account.NeedsDiveSite && ship.InDiveZone && sailor.OnDeck &&
            (string)Get(guide,"markerLabel")=="Rescue rope","shared rope objective "+Status());
        Debug.Log($"FLEET STOP {Stage} PASS "+Status());
        if(Stage==0)yield return new WaitForSecondsRealtime(1.5f);
    }

    IEnumerator FleetRoute()
    {
        var people=(IDictionary)Get(s,"peers");
        if(Stage==0)
        {
            var network=(LocalDiveNetwork)Get(s,"lan");
            var endpoint=(IPEndPoint)((TcpListener)Get(network,"listener")).LocalEndpoint;
            Check(endpoint.Address.Equals(IPAddress.Loopback),"nonlocal listener");
            skipper=Motor(people[1]);
            while(!skipper.GetComponent<FishingProfile>().AtHarbor)yield return null;
            File.WriteAllLines(Beacon+".tmp",new[]{endpoint.Port.ToString(),network.Code});
            File.Move(Beacon+".tmp",Beacon);
            Step("await guest",610);
            while(!people.Contains(2) || !(bool)Get(Get(people[2],"Harbor"),"arrived"))yield return null;
            visitor=Motor(people[2]);
            Check(!visitor.IsSwimming && visitor.GetComponent<FishingProfile>().AtHarbor,"guest joined shared home");
        }
        else
        {
            Step("await home",65);
            while(Mine==null || Get(s,"world")==null || !(bool)Get(s,"placed"))yield return null;
            Check((int)Get(s,"myId")==Seat,"guest ID");
        }
        sailor=(BoatTestPlayer)Get(Get(s,"local"),"Motor");
        account=sailor.GetComponent<FishingProfile>();
        ship=account.Boat;
        tidal=Array.IndexOf(Environment.GetCommandLineArgs(),"-pairTidal")>=0;
        TideLocation=null;
        account.GuideRequest(FishingProfile.Lesson.Restart);
        turnCamera=gameObject.AddComponent<FleetViewCheck>();
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard=InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(keyboard);
        Keys();
        Application.targetFrameRate=60;
        Time.maximumDeltaTime=.075f;
        Debug.Log($"CREW READY {Seat} focused={Application.isFocused} anchor={ship.dropSeconds}/{ship.reelSeconds}");
        for(tier=1;tier<=BoatPrefab.HullCount;tier++)
        {
            Step("refit "+tier,30);
            if(Stage==0)
            {
                if(tier>1)Check(ship.TryUpgradeHull(tier),"refit "+tier);
                yield return new WaitForSecondsRealtime(.6f);
            }
            while(ship.HullTier!=tier || !account.AtHarbor || !((IDictionary)Get(s,"berths")).Contains(1))yield return null;
            if(tidal)
            {
                var sea=OceanRenderer.Active;
                var bank=OffshoreBank.Sector(sea.FloorSeed,tier-11,6+tier);
                var site=Seafloor.At(sea,bank.wreck.x,bank.wreck.z,0);
                Check(site.entry?.id==bank.salvage,"chart contains the predicted wreck "+tier);
                Debug.Log(FormattableString.Invariant($"FLEET BANK {tier} {bank.centre.x} {bank.centre.z} {bank.shape} {site.Key} {site.variation} {site.loot:R}"));
            }
            do
            {
                yield return null;
                port=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[1];
            }while(!port.planted || port.shipDock!=1 || (tier>2 && port.pierDepth==0));
            end=18.38f+port.pierDepth;
            if(Stage==0)
            {
                PierStart(skipper);
                PierStart(visitor);
                Physics.SyncTransforms();
            }
            while(Mathf.Abs(port.Local(sailor.transform.position).z+end-.96f)>.3f || !sailor.IsGrounded)
            {
                yield return null;
                port=(CoopSession.Berth)((IDictionary)Get(s,"berths"))[1];
                end=18.38f+port.pierDepth;
            }
            yield return new WaitForSecondsRealtime(.3f);
            yield return CrossRamp(true);
            if(Stage==0)
            {
                yield return CrossRamp(false);
                Step("wait for passenger on deck "+tier,10);
                while(!ship.OnMooredDeck(visitor))yield return null;
                yield return new WaitForSecondsRealtime(.8f);
                Check(ship.OnMooredDeck(visitor) && visitor.IsGrounded,"passenger waiting at launch "+Status());
                var at=visitor.transform.position;
                Call(s,"UseHarborPoint");
                while(ship.Driver!=1)yield return null;
                Check(visitor.DeckFrame==ship.transform && Vector3.Distance(visitor.transform.position,at)<.45f,"kept waiting passenger "+Status());
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-firstVoyage")>=0)
            {
                yield return FirstVoyage();
                yield break;
            }
            if(Stage==0)
            {
                yield return Drive();
                yield return WatchDriver(2);
            }
            else
            {
                yield return WatchDriver(1);
                Step("walk to wheel "+tier,10);
                yield return new WaitForSecondsRealtime(.36f);
                while(!ship.InHelmReach(sailor))
                {
                    var aim=ship.transform.TransformPoint(ship.HelmGrip)-sailor.View.position;
                    var flat=Vector3.ProjectOnPlane(aim,Vector3.up);
                    sailor.RestoreLook(Quaternion.LookRotation(flat),-Mathf.Atan2(aim.y,flat.magnitude)*Mathf.Rad2Deg);
                    if(!ship.InHelmReach(sailor))Keys(ButtonKey.W);
                    yield return null;
                }
                Keys();
                yield return new WaitForSecondsRealtime(.18f);
                Check(Call(s,"SteeringAction",false) is string cue && cue.Contains("Take"),"guest sees helm "+Status());
                Call(s,"SteeringAction",true);
                while(ship.Driver!=2)yield return null;
                yield return Drive();
                Step("take helm again and dock "+tier,12);
                Call(s,"SteeringAction",true);
                while(ship.Driver!=2)yield return null;
                yield return new WaitForSecondsRealtime(.15f);
                Keys(ButtonKey.R);yield return null;Keys();
            }
            Step("return to pier "+tier,35);
            while(!account.AtHarbor || ship.Berthing || !ship.OnMooredDeck(sailor))yield return null;
            Check(ship.Driver==0 && ship.AtRest && !sailor.HelmInput && !sailor.IsSwimming,"docked both "+Status());
            Debug.Log($"FLEET PAIR {Stage} hull={tier} PASS");
            yield return new WaitForSecondsRealtime(.5f);
        }
        if(Stage==0)yield return new WaitForSecondsRealtime(1);
    }
}

// Sample after the first-person animation pass, in the same space as the
// rendered hull. No mouse input is supplied during the scripted turns.
[DefaultExecutionOrder(1000)]
sealed class FleetViewCheck : MonoBehaviour
{
    // A camera locked to a stalled deck can pass the relative-angle test.
    // Also track absolute motion during the same stroke from both seats.
    BoatTestPlayer observer;
    BoatPrefab observed;
    int seat,driver,turnFrames,stopped,flowFrames,stuck;
    float lastHeading,lastEye,started,maxRate,maxSlip;
    Vector3 lastPoint;
    bool current;

    internal void Watch(BoatTestPlayer actor,BoatPrefab ship,int station,int helm,bool tidal)
    {
        observer=actor;
        observed=ship;
        seat=station;
        driver=helm;
        current=tidal && helm==1;
        lastPoint=ship.transform.position;
        lastHeading=ship.transform.eulerAngles.y;
        lastEye=actor.View.eulerAngles.y;
        started=-1;
        turnFrames=stopped=flowFrames=stuck=0;
        maxRate=maxSlip=0;
    }

    void Measure()
    {
        if(!observer || !observed)return;
        float heading=observed.transform.eulerAngles.y,eye=observer.View.eulerAngles.y;
        float yaw=Mathf.DeltaAngle(lastHeading,heading);
        float look=Mathf.DeltaAngle(lastEye,eye);
        var point=observed.transform.position;
        var move=point-lastPoint;
        lastHeading=heading;
        lastEye=eye;
        lastPoint=point;
        float dt=Time.unscaledDeltaTime;
        if(dt<=0 || observed.Driver!=driver || observed.AnchorDown!=0 || observed.WinchDirection!=0)return;
        float rate=(driver==1?yaw:-yaw)/dt;
        if(started<0)
        {
            if(rate<12)return;
            started=Time.unscaledTime;
        }
        // Skip the rudder ramp and key-up. Align each player on their own
        // first rendered turn, allowing for network and presentation delay.
        float elapsed=Time.unscaledTime-started;
        if(elapsed is >=.14f and <.48f)
        {
            turnFrames++;
            if(Mathf.Abs(rate)<.1f)stopped++;
            maxRate=Mathf.Max(maxRate,Mathf.Abs(rate));
            maxSlip=Mathf.Max(maxSlip,Mathf.Abs(yaw-look));
        }
        // The tide starts after the .65 s drive and .58 s coast.
        if(current && elapsed is >=1.34f and <1.70f)
        {
            flowFrames++;
            if(move.x==0 && move.z==0)stuck++;
        }
    }

    internal void FinishWatch()
    {
        observer=null;
        Debug.Log(FormattableString.Invariant($"FLEET MOTION {observed.HullTier} {seat} {driver} turn={turnFrames} stopped={stopped} peak={maxRate:F2} slip={maxSlip:F4} tide={flowFrames} stuck={stuck}"));
    }

    BoatTestPlayer pilot;
    BoatPrefab boat;
    float lastBoat,lastView,peak,drift,roll;
    int moving,frozen;
    Vector3 rest;
    internal void Begin(BoatTestPlayer actor,BoatPrefab ship)
    {
        pilot=actor;
        boat=ship;
        lastBoat=ship.transform.eulerAngles.y;
        lastView=actor.View.eulerAngles.y;
        rest=EyeOffset();
        moving=frozen=0;
        peak=drift=roll=0;
    }
    Vector3 EyeOffset()=>Quaternion.Euler(0,-pilot.View.eulerAngles.y,0)*
        (pilot.View.position-boat.transform.TransformPoint(boat.HelmSeat));
    void LateUpdate()
    {
        Measure();
        if(!pilot)return;
        var view=pilot.View;
        float bow=boat.transform.eulerAngles.y,eye=view.eulerAngles.y;
        float turn=Mathf.DeltaAngle(lastBoat,bow),look=Mathf.DeltaAngle(lastView,eye);
        if(Mathf.Abs(turn)>.05f)
        {
            moving++;
            if(Mathf.Abs(look)<.005f)frozen++;
        }
        peak=Mathf.Max(peak,Mathf.Abs(turn-look));
        drift=Mathf.Max(drift,Vector3.Distance(EyeOffset(),rest));
        roll=Mathf.Max(roll,Mathf.Abs(Mathf.DeltaAngle(0,view.eulerAngles.z)));
        lastBoat=bow;
        lastView=eye;
    }
    internal bool End(int hull,int seat)
    {
        pilot=null;
        Debug.Log(FormattableString.Invariant($"FLEET VIEW {hull} {seat} moving={moving} frozen={frozen} peak={peak:F5} drift={drift:F5} roll={roll:F4}"));
        return moving>0 && frozen==0 && peak<.1f && roll<.1f;
    }
}
#endif
