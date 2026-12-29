#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using ButtonKey=UnityEngine.InputSystem.Key;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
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
        var start=ship.transform.position;
        float yaw=ship.transform.eulerAngles.y;
        Keys(ButtonKey.W,Stage==0?ButtonKey.D:ButtonKey.A);
        float time=Time.time;
        while(Time.time-time<.65f)yield return null;
        Keys();
        yield return new WaitForSecondsRealtime(.3f);
        float angle=Mathf.DeltaAngle(yaw,ship.transform.eulerAngles.y);
        var delta=ship.transform.position-start;
        float forward=Vector3.Dot(delta,Quaternion.Euler(0,yaw,0)*Vector3.forward);
        Debug.Log($"CREW STEER {tier} driver={Seat} forward={forward:F3} yaw={angle:F2} "+Status());
        Check(forward>.15f && (Stage==0?angle:-angle)>1 && ship.Driver==Seat,"throttle and turn "+Status());
        for(int stroke=0;stroke<2;stroke++)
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
            yield return new WaitForSecondsRealtime(.18f);
        }
        Step($"hull {tier} release {Seat}",6);
        Call(s,"SteeringAction",true);
        while(ship.Driver!=0 || sailor.HelmInput)yield return null;
        yield return new WaitForSecondsRealtime(.21f);
        Check(ship.AnchorDown==0 && ship.WinchDirection==0 && !ship.AutoDrop && sailor.OnDeck &&
            ((Canvas)Get(sailor.GetComponent<PlayerInventory>().HUD,"canvas")).enabled,"release without anchor "+Status());
    }

    IEnumerator WatchDriver(int id)
    {
        Step($"hull {tier} observe {id}",15);
        while(ship.Driver!=id || account.AtHarbor || sailor.DeckFrame!=ship.transform)yield return null;
        Step($"hull {tier} ride with {id}",40);
        bool down=false,up=false;
        int frames=0;
        while(ship.Driver==id)
        {
            Require(!sailor.HelmBoat && !sailor.IsSwimming && !account.AtHarbor && sailor.DeckFrame==ship.transform,"lost passenger "+Status());
            if(ship.AnchorDown==1)down=true;
            if(down && ship.AnchorDown==0)up=true;
            frames++;
            yield return null;
        }
        Check(frames>2 && down && up && ship.Driver==0 && !ship.AutoDrop && ship.WinchDirection==0,"both strokes reached passenger "+Status());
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
            skipper.GetComponent<FishingProfile>().GuideRequest(FishingProfile.Lesson.Skip);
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
            Step("return to pier "+tier,12);
            while(!account.AtHarbor || ship.Berthing || !ship.OnMooredDeck(sailor))yield return null;
            Check(ship.Driver==0 && ship.AnchorDown==1 && !sailor.HelmInput && !sailor.IsSwimming,"docked both "+Status());
            Debug.Log($"FLEET PAIR {Stage} hull={tier} PASS");
            yield return new WaitForSecondsRealtime(.5f);
        }
        if(Stage==0)yield return new WaitForSecondsRealtime(1);
    }
}
#endif
