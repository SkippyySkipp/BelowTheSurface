using BelowTheSurface.Inventory;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        enum HelmOrder { Take, Thrust, Release, Anchor, Dock }
        Vector2 lastCourse;
        float nextCourse;
        int sentWheel;

        Berth HomePort(Crew crew)
        {
            foreach(var card in berths.Values)
                if(card.planted && CrewFor(card.seat/Seats)==crew)return card;
            return null;
        }

        static float BoatReach(BoatPrefab vessel) =>
            (vessel.HasWorkDeck ? Mathf.Max(vessel.BowLength,vessel.SternLength) : 2.34f)*vessel.transform.lossyScale.z;

        static bool AtWheel(Diver diver,BoatPrefab vessel)
        {
            var motor=diver.Motor;
            if(!motor.IsGrounded || motor.IsSwimming || motor.Climbing || motor.Carried || motor.Carrying ||
                motor.InGuardianAttack || diver.Health.IsDead || motor.VisitingDeck)return false;
            return vessel.InHelmReach(motor);
        }

        bool InApproach(Crew crew,Berth home)
        {
            if(home==null || crew.mooredAt!=0 || crew.boat.PassagePoint.HasValue)return false;
            var target=Slip(home,crew.boat);
            float reach=Mathf.Max(10,BoatReach(crew.boat)+4);
            return (target-crew.hull.position).sqrMagnitude<=reach*reach &&
                home.Local(crew.hull.position).z<-PierEnd-home.pierDepth-.8f;
        }

        string HomeBearing(Crew crew)
        {
            var home=HomePort(crew);
            if(home==null)return "Home pier unavailable";
            var vector=Slip(home,crew.boat)-crew.hull.position;
            float turn=Vector3.SignedAngle(Vector3.ProjectOnPlane(crew.hull.rotation*Vector3.forward,Vector3.up),
                Vector3.ProjectOnPlane(vector,Vector3.up),Vector3.up);
            string bearing=Mathf.Abs(turn)<5?"ahead":$"{Mathf.Abs(turn):0}° {(turn>0?"right":"left")}";
            return $"Home {vector.magnitude:0} m  ·  {bearing}";
        }

        string SteeringAction(bool pressed)
        {
            if(current==null || OwnBerth==null || local.Health.IsDead || local.Motor.MenuOpen)return null;
            if(boat.Berthing && local.Motor.DeckFrame==boat.transform)return "Drawing alongside…";
            if(boat.Driver==MyBerth)
            {
                if(pressed)
                {
                    local.Motor.HelmKeyHeld=true;
                    SendHelm(HelmOrder.Release);
                    return string.Empty;
                }
                var home=HomePort(current);
                bool near=InApproach(current,home);
                string release=$"[{local.Interaction.InteractKey}] Let go";
                string forward=DiveBindings.Current(DiveBindings.Binding.Forward).ToString();
                string back=DiveBindings.Current(DiveBindings.Binding.Back).ToString();
                string left=DiveBindings.Current(DiveBindings.Binding.Left).ToString();
                string right=DiveBindings.Current(DiveBindings.Binding.Right).ToString();
                string service=!BoatPrefab.AnchorsEnabled ? "" :
                    boat.WinchDirection>0 ? $"Lowering anchor · {boat.AnchorDown*100:0}%" :
                    boat.WinchDirection<0 ? $"Raising anchor · {(1-boat.AnchorDown)*100:0}%" :
                    boat.AnchorDown>0 ? "[Space] Raise anchor" : "[Space] Drop anchor";
                if(local.Profile.NeedsDiveSite && !current.castingOff && boat.WinchDirection==0)
                {
                    if(!BoatPrefab.AnchorsEnabled && boat.InDiveZone && boat.AllAboard && !boat.Bell.Out)
                        return $"At the buoy!    {release} to stop here";
                    var delta=boat.FirstDiveSite.Value-hull.position;
                    var bearing=Vector3.SignedAngle(Vector3.ProjectOnPlane(hull.rotation*Vector3.forward,Vector3.up),
                        Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up);
                    float tolerance=Mathf.Clamp(Mathf.Atan2(BoatPrefab.DiveRadius*.6f,boat.FirstDiveDistance)*Mathf.Rad2Deg,3,12);
                    service=boat.AnchorDown>0 ? "[Space] Raise anchor and try again" :
                        boat.InDiveZone ? "[Space] Drop anchor here!" :
                        Mathf.Abs(bearing)>155 ? $"Back up with [{back}] toward the buoy" :
                        Mathf.Abs(bearing)>tolerance ? (bearing>0 ? $"Hold [{forward}] + [{right}] to turn right" : $"Hold [{forward}] + [{left}] to turn left") :
                        $"Hold [{forward}] toward the buoy";
                }
                else if(local.Profile.Learning && local.Profile.NextLesson==Inventory.FishingProfile.Lesson.Rope && boat.FirstDiveSite.HasValue && boat.AnchorDown>=1)
                    service="Anchor down! Let go to find your rope.";
                if(boat.Bell.Out)service=""; // Prominent red warning is drawn separately at the helm.
                else if(!boat.AllAboard)service="Waiting for crew";
                else if(boat.AnchorDown==0 && ReturnCurrent.Radius(hull.position)>=ReturnCurrent.Warning)
                    service=ReturnCurrent.Radius(hull.position)>=ReturnCurrent.Start ?
                        "Strong current · Steer back" : "Edge of the chart · Current ahead";
                else if(!near && !local.Profile.NeedsDiveSite && boat.WinchDirection==0 &&
                    OceanRenderer.Active is {HasFloor:true} sea)
                {
                    var bank=OffshoreBank.At(sea.FloorSeed,hull.position);
                    if(PassageAtlas.Distance(hull.position)<28)
                        service=$"Shallows · Back out [{back}] or swim ashore";
                    else if(bank.SalvageOpen)
                    {
                        float shore=bank.ShoreDistance(hull.position);
                        if(bank.Exposed && shore<26 && boat.AnchorDown==0)service=$"Shallow reef · Back out [{back}]";
                        else if(shore<85 && DiscoveryCatalog.Current && DiscoveryCatalog.Current.density>0)
                        {
                            var offset=bank.wreck-hull.position;
                            float m=new Vector2(offset.x,offset.z).magnitude;
                            if(m<60)service=$"Gold buoy · Wreck {bank.depth:0} m deep"+(service.Length>0?"    "+service:"");
                        }
                    }
                }
                // Keep docking visible after tutorial/route/status text takes priority.
                if(home!=null && !current.castingOff)
                    service+=(service.Length>0?"    ":"")+(near?"[R] Dock":"[R] Dock near home");
                string gap=Screen.safeArea.width<900?"\n":"    ";
                return $"[{forward}/{back}] Forward / back    [{left}/{right}] Turn{gap}"+(service.Length>0?service+"    ":"")+release;
            }
            if(!AtWheel(local,boat))return null;
            if(OwnBerth.dock!=0 ? !AtPier(OwnBerth,local) : local.Motor.DeckFrame!=boat.transform)return null;
            if(boat.Driver!=0)return null;
            if(pressed)SendHelm(HelmOrder.Take);
            string action=OwnBerth.dock!=0?"Set Sail":boat.HasWorkDeck?"Take the wheel":"Take the oars";
            return $"[{local.Interaction.InteractKey}] {action}";
        }

        void SendHelm(HelmOrder order,Vector2 course=default)
        {
            var input=new CoopInput{type="steerBoat",slot=(int)order,x=course.x,z=course.y};
            if(!school.Replica && peers.TryGetValue(MyBerth,out var peer))PilotCommand(MyBerth,peer,input);
            else Send(input);
        }

        void PilotKeysAtSea(Keyboard keys)
        {
            if(keys==null || !keys[local.Interaction.InteractKey].isPressed)local.Motor.HelmKeyHeld=false;
            if(current==null || boat.Driver!=MyBerth || local.Health.IsDead)
            {
                sentWheel=0;
                return;
            }
            if(telegram==WalkToOars || telegram==WalkToWheel)noticeUntil=0;
            bool reading=keys!=null && !local.Motor.MenuOpen && !local.Inventory.IsOpen &&
                !local.Inventory.MenuOpen && !panel && !ledgerOpen && Application.isFocused;
            // Letting go wins over a simultaneous Space or dock press.
            if(reading && keys[local.Interaction.InteractKey].wasPressedThisFrame)return;
            if(reading && keys.rKey.wasPressedThisFrame && InApproach(current,HomePort(current)))
            {
                SendHelm(HelmOrder.Dock);
                return;
            }
            if(BoatPrefab.AnchorsEnabled && reading && keys.spaceKey.wasPressedThisFrame)SendHelm(HelmOrder.Anchor);
            var course=reading?DiveBindings.Movement(keys):Vector2.zero;
            if(sentWheel==MyBerth && lastCourse==course && Time.unscaledTime<nextCourse)return;
            lastCourse=course;
            sentWheel=MyBerth;
            nextCourse=Time.unscaledTime+.22f;
            SendHelm(HelmOrder.Thrust,course);
        }

        void PilotCommand(int id,Peer peer,CoopInput input)
        {
            var crew=CrewFor(peer.Seat/Seats);
            var vessel=crew.boat;
            var d=peer.Diver;
            if(id<=0 || d.Profile.Boat!=vessel || d.Health.IsDead || d.Motor.InGuardianAttack ||
                !float.IsFinite(input.x) || !float.IsFinite(input.z) || crew.approachDuration>0)return;
            var order=(HelmOrder)input.slot;
            if(order==HelmOrder.Take)
            {
                if(vessel.Driver!=0 || !AtWheel(d,vessel))return;
                if(d.Profile.AtHarbor)
                {
                    if(!AtPier(peer.Harbor.card,d))return;
                    if(BoardAtPier(peer) is string notice)Tell(id,notice);
                    return;
                }
                if(d.Motor.DeckFrame!=vessel.transform || crew.mooredAt!=0)return;
                TakeWheel(crew,id,peer);
                return;
            }
            if(vessel.Driver!=id || d.Motor.DeckFrame!=vessel.transform || d.Profile.AtHarbor)return;
            switch(order)
            {
                case HelmOrder.Thrust:
                    crew.lastHelmInput=Time.unscaledTime;
                    vessel.Throttle=Mathf.Clamp(input.z,-1,1);
                    vessel.Rudder=Mathf.Clamp(input.x,-1,1);
                    break;
                case HelmOrder.Release:
                    ReleaseWheel(crew,peer);
                    break;
                case HelmOrder.Anchor:
                    if(!BoatPrefab.AnchorsEnabled)break;
                    if(vessel.Bell.Out || !vessel.AllAboard || vessel.AutoDrop || crew.poweredWinch)break;
                    // A deckhand can let go halfway through a hand-cranked stroke.
                    // A deliberate Space press finishes it without reversing the drum.
                    if(vessel.WinchDirection==0)vessel.WinchDirection=vessel.AnchorDown>=1?-1:1;
                    crew.poweredWinch=true;
                    break;
                case HelmOrder.Dock:
                    var port=HomePort(crew);
                    if(!InApproach(crew,port))break;
                    if(vessel.Bell.Out || !vessel.AllAboard)
                    {
                        Tell(id,"Bring the entire crew and diving bell aboard before docking.");
                        break;
                    }
                    foreach(var passenger in peers.Values)
                    {
                        var member=passenger.Diver;
                        if(member.Profile.Boat==vessel && !member.Profile.AtHarbor && !member.Motor.OnDeck)
                        {
                            Tell(id,"Wait for everyone to have both feet on deck.");
                            return;
                        }
                    }
                    StartApproach(crew,peer,port);
                    break;
            }
        }

        void TakeWheel(Crew crew,int id,Peer peer)
        {
            var vessel=crew.boat;
            vessel.Manual=true;
            vessel.RecordCourse=!Race;
            vessel.Driver=id;
            // The bell must finish travelling before the vessel is underway. The
            // winch tick will enable travel automatically once it is fully home.
            if(!BoatPrefab.AnchorsEnabled)vessel.Underway=!vessel.Bell.Out;
            if(authority)authority.HandOver(peer.Seat/Seats,1);
            vessel.ClearCourse=SafeCourse;
            crew.lastHelmInput=Time.unscaledTime;
            var motor=peer.Diver.Motor;
            var body=crew.hull;
            var feet=body.position+body.rotation*Vector3.Scale(vessel.HelmSeat,vessel.transform.lossyScale);
            motor.RestoreMotion(feet,Vector3.zero,0,0,10,body);
            motor.RestoreLook(Quaternion.Euler(0,body.rotation.eulerAngles.y,0),8);
            motor.SetNetworkState(false,true,0);
            motor.CorrectOwner();
            peer.WinchUntil=peer.ZipUntil=peer.RescueUntil=0;
            motor.DeckWork=0;
            motor.HelmBoat=vessel;
            motor.HoldWheel();
        }

        static void ReleaseWheel(Crew crew,Peer peer)
        {
            if(peer!=null)
            {
                peer.Diver.Motor.HelmBoat=null;
                peer.WinchUntil=peer.ZipUntil=peer.RescueUntil=0;
                peer.FinishedStroke=true;
            }
            crew.boat.Driver=0;
            crew.boat.Throttle=crew.boat.Rudder=0;
        }

        // Letting go intentionally only cuts thrust. A lost pilot still needs
        // the safety brake, including when a powered lift was in progress.
        static void EmergencyStop(Crew crew,Peer peer)
        {
            ReleaseWheel(crew,peer);
            crew.castingOff=crew.poweredWinch=false;
            if(!BoatPrefab.AnchorsEnabled)return;
            if(crew.boat.AnchorDown>=1)crew.boat.WinchDirection=0;
            if(crew.boat.AnchorDown<1)
            {
                crew.boat.AutoDrop=true;
                crew.boat.WinchDirection=1;
            }
        }

        // Input, never a position, is leased to the driver. A missing command
        // brakes promptly, a disconnected or incapacitated pilot lets go.
        bool ServiceWheel(Crew crew)
        {
            if(crew.riderTier!=crew.boat.HullTier)
            {
                crew.riderTier=crew.boat.HullTier;
                RefitRiders(crew);
            }
            if(crew.approachDuration>0)
            {
                DockingStep(crew,Time.deltaTime);
                return true;
            }
            var vessel=crew.boat;
            if(vessel.Driver==0)return false;
            float silent=Time.unscaledTime-crew.lastHelmInput;
            if(!peers.TryGetValue(vessel.Driver,out var peer) || silent>3 || peer.Diver.Health.IsDead ||
                peer.Diver.Profile.Boat!=vessel || peer.Diver.Profile.AtHarbor || peer.Diver.Motor.InGuardianAttack ||
                peer.Diver.Motor.DeckFrame!=vessel.transform || peer.Diver.Motor.Carried)
            {
                EmergencyStop(crew,peer);
                return false;
            }
            if(silent>.68f)vessel.Throttle=vessel.Rudder=0;
            peer.Diver.Motor.HoldWheel();
            return false;
        }

        // Keel samples cover the beam, bow and stern. The house and
        // pier are in their own local frame and may be streamed out remotely.
        HullContact SafeCourse(BoatPrefab vessel,Vector3 at,Quaternion heading)
        {
            vessel.SailingSize(out float beam,out float bow,out float aft);
            var forward=heading*Vector3.forward;
            var sea=OceanRenderer.Active;
            int steps=Mathf.Clamp(Mathf.CeilToInt((bow+aft)/Mathf.Max(beam,1.3f)),3,8);
            for(int i=0;i<=steps;i++)
            {
                var point=at+forward*Mathf.Lerp(-aft+beam*.5f,bow-beam*.5f,(float)i/steps);
                float width=i==steps?beam*.58f:beam;
                if(sea && sea.HasFloor && sea.ReefAt(point,width,out var shoal) && shoal.crown.y>point.y-1)
                    return new HullContact(point-shoal.crown);
                foreach(var port in berths.Values)
                {
                    if(!port.planted || (point-port.coast).sqrMagnitude>85*85)continue;
                    var local=port.Local(point);
                    var face=HullContact.BoxFace(local,Mathf.Max(3,port.pierWidth*.5f)+width,-PierEnd-port.pierDepth-width,0);
                    if(face==default)face=HullContact.BoxFace(local,19+width,-10-width,32+width);
                    if(face==default && Tidebank.DistanceToShore(local.x,local.z)<width)
                        face=new Vector3(local.x,0,(local.z-11)*2.19f).normalized;
                    if(face!=default)return new HullContact(port.Rotation*face,true);
                }
            }
            return default;
        }
    }
}
