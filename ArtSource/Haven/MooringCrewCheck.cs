#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

public partial class HousingCheck
{
    // First Dive on the shelf where Stillwater used to cover the buoy.
    const int QuaySeed=1891032173;
    static readonly Vector3 OldQuay=new(-57.3216171f,.7f,54.425972f);
    static readonly Vector3 OldSite=new(-53.765007f,0,58.85426f);
    static TideVault QuayWreck()=>new(){seed=QuaySeed,revision=1,origin=new(23.6351986f,-8.038736f,6.65576029f),
            gannet=new GannetCut{revision=1,crossing=new(-16.3648014f,-7.29387f,-38.34424f)},
            reef=new HarpReef{revision=1,origin=new(-3.25307083f,-7.6575284f,48.81049f)},
            morrow=new MorrowCut{revision=1,center=new(-47.59471f,-7.36541748f,17.1581249f)}};
    static void SeedQuayRoute()
    {
        PlayerPrefs.SetInt(DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".shelfSeed",QuaySeed);
        if(!Environment.GetCommandLineArgs().Contains("-savedQuay"))return;
        var wreck=QuayWreck();
        wreck.sound=new FarSound{seed=QuaySeed,revision=8,quay=OldQuay,board=3,
            teeth=new(-117.095619f,0,53.0419731f),derrick=new(-36.7077866f,6,-109.618591f),
            railway=new(-56.37178f,-17.1359348f,110.38562f),strip=new(118.363487f,-14.4195156f,97.14085f),
            oriel=new(110.011574f,-35.7042923f,204.633331f),throat=new(306,-14,986)};
        var data=JsonUtility.ToJson(new HarborLog{petrel=wreck});
        PlayerPrefs.SetString(DiveDisplay.SlotRoot(DiveDisplay.SaveSlot)+".profile.solo","{\"balance\":0,\"journal\":[],\"harbor\":"+data+"}");
    }

    void CheckBuoyContacts(BoatPrefab boat)
    {
        if(boat.HullTier==1)
        {
            Check(PassageBuoys.ModelOpacity(64)==1 && PassageBuoys.ModelOpacity(196)==1 &&
                PassageBuoys.ModelOpacity(520)==1,"surface lights extend past original discovery range");
            Check(PassageBuoys.ModelOpacity(36,10)==0 && PassageBuoys.ModelOpacity(30,10)==.5f &&
                PassageBuoys.ModelOpacity(24,10)==1,"retain underwater beacon fade");
        }
        var hulls=new BuoyHull[2];
        hulls[0].Follow(boat,0);
        hulls[0].centre=Vector3.right*500;
        var heading=Quaternion.Euler(0,37,0);
        int passed=0;
        foreach(int hz in new[]{20,60,120})
        foreach(int direction in new[]{-1,1})
        foreach(int lane in new[]{-1,0,1,2})
        {
            // The second crew crosses a shared chart mark while our own
            // boat stays in port. Use the fitted waterline of each refit.
            ref var hull=ref hulls[1];
            hull.Follow(boat,0);
            var buoy=new BuoyMotion();
            float dt=1f/hz,size=lane==0?1.31f:1;
            float x=lane==2?hull.beam+1.32f:lane*hull.beam;
            float start=direction>0?hull.bow:hull.aft;
            float end=direction>0?hull.aft:hull.bow;
            hull.yaw=37;
            hull.velocity=heading*(Vector3.forward*(direction*11));
            float maxDip=0,maxLean=0,crest=0,swing=0,side=0;
            int strikes=0;
            for(int n=0;n<(start+end+14)/11*hz;n++)
            {
                hull.centre=heading*new Vector3(x,0,direction*(-start-4+11*dt*n));
                buoy.Step(Vector3.zero,size,hulls,dt);
                if(buoy.struck)strikes++;
                maxDip=Mathf.Min(maxDip,buoy.heave);
                crest=Mathf.Max(crest,buoy.heave);
                maxLean=Mathf.Max(maxLean,buoy.lean.magnitude);
                swing=Mathf.Max(swing,buoy.offset.magnitude);
                var local=Quaternion.Inverse(heading)*(buoy.offset-hull.centre);
                side=Mathf.Max(side,Mathf.Abs(local.x));
            }
            hulls[1]=default;
            for(int n=0;n<9*hz;n++)buoy.Step(Vector3.zero,size,hulls,dt);
            bool clean=lane==2 ? strikes==0 && swing==0 :
                strikes>0 && maxDip<-.04f && crest>.01f && maxLean>.09f &&
                swing>0 && swing<hulls[0].beam+9 && side>hulls[0].beam;
            if(!clean || buoy.Active)Check(false,$"float {boat.HullTier} {hz}Hz dir {direction} lane {lane} hits {strikes} dip {maxDip:F2} rise {crest:F2} lean {maxLean:F2} excursion {swing:F2} offset {buoy.offset} side {side:F2}");
            else passed++;
        }
        Debug.Log($"MOOR FLOAT tier {boat.HullTier} {passed}/24 passes");
        hulls[1].Follow(boat,0);
        hulls[1].centre=Vector3.zero;
        hulls[1].yaw=0;
        var parked=new BuoyMotion();
        for(int f=0;f<300;f++)parked.Step(Vector3.zero,1,hulls,1f/60);
        Check(parked.impact==0 && Mathf.Abs(parked.offset.x)>hulls[1].beam+1.13f,
            "remain outside parked hull without repeated splashes "+boat.HullTier);
        // Rotate in place without translating the pivot. The transom sweeps
        // into the light even though the hull has no straight-line velocity.
        var stern=new Vector3(-hulls[1].beam-1.28f,0,-hulls[1].aft*.54f);
        hulls[1].turn=60;
        var turned=new BuoyMotion();
        for(int f=1;f<=30;f++)
        {
            hulls[1].yaw=f;
            turned.Step(stern,1,hulls,1f/60);
        }
        Check(turned.impact>0 && turned.offset.x<0,"turning stern pushes float clear "+boat.HullTier);
        hulls[1]=default;
        for(int f=0;f<600;f++)parked.Step(Vector3.zero,1,hulls,1f/60);
        Check(!parked.Active,"tether settles after departure "+boat.HullTier);
    }

    void CheckQuayRoute(PassageBuoys lights)
    {
        var boat=p.Boat;
        var sea=OceanRenderer.Active;
        var site=boat.FirstDiveSite.Value;
        bool saved=Environment.GetCommandLineArgs().Contains("-savedQuay");
        var wreck=saved ? b.book.petrel : QuayWreck();
        if(!saved)
        {
            b.book.petrel=sea.vault=wreck;
            Set(session,"chartCheck",0f);
            Call(session,"ChartSound",wreck);
        }
        var market=wreck.sound.quay;
        float DistanceToRoute(Vector3 point,Vector3 start,Vector3 end)
        {
            var v=Vector3.ProjectOnPlane(end-start,Vector3.up);
            var offset=Vector3.ProjectOnPlane(point-start,Vector3.up);
            return (offset-v*Mathf.Clamp01(Vector3.Dot(offset,v)/v.sqrMagnitude)).magnitude;
        }
        float clearance=DistanceToRoute(market,b.coast,site);
        Debug.Log(FormattableString.Invariant($"QUAY seed={sea.FloorSeed} coast={b.coast} buoy={site} quay={market} clearance={clearance:F3}"));
        Check(sea.FloorSeed==QuaySeed && Vector3.Distance(b.coast,new(20.5359364f,1.32f,-22.2590523f))<.05f,
            "original shelf and house plot");
        Check(DistanceToRoute(OldQuay,b.coast,OldSite)<BoatPrefab.DiveRadius,"old chart blocks approach");
        if(saved)Check(market==OldQuay && wreck.sound.board==3,"saved market and progress unchanged");
        else Check(Vector3.Distance(site,OldSite)<.05f,"new market preserves first light");
        Check(clearance>=48 && market!=default,"quay clear of the entire first crossing");
        var chart=wreck.sound;
        if(chart.derrick!=default)
            Check(DistanceToRoute(chart.derrick,b.coast,site)>=36,"rig outside the crossing");
        if(chart.teeth!=default)
            for(int i=0;i<3;i++)
                Check(DistanceToRoute(chart.Stack(i),b.coast,site)>=26,"sailing arch outside the crossing "+i);
        var mid=Vector3.Lerp(site,b.coast,.55f);
        Check(b.approach.Near(mid,1) && !b.approach.Near(mid+b.Rotation*Vector3.right*50,48) &&
            !b.approach.Near(site+b.Rotation*Vector3.back*60,48),"reserve the approach without closing distant water");
        Check(lights.FirstStop(cam,boat)==1,"one first light after station placement");
        var eye=saved ? site+b.Rotation*Vector3.forward*41+Vector3.up*2.78f : new Vector3(-37.51f,2.78f,20.58f);
        Frame(saved?"SavedQuayApproach":"QuayApproach",b.Local(eye),b.Local(site+Vector3.up*1.2f),21);
    }
    // Run with -mooringCrew in the isolated HousingCheck scene. Use the
    // actual character controller, live boat and harbor colliders throughout.
    void VerifyMooringCrew()
    {
        if(Environment.GetCommandLineArgs().Contains("-boardingCrew"))
        {
            VerifyDockJumps();
            return;
        }
        if(Environment.GetCommandLineArgs().Contains("-outerRevisit"))
        {
            CheckOuterRevisit();
            return;
        }
        var peers=(IDictionary)Get(session,"peers");
        var island=((IDictionary)Get(session,"homesArt"))[1];
        var boat=p.Boat;
        // Use a new, private hold for every run. The paid upgrade and all
        // 18 refits must remain repeatable on the same disposable project.
        var origin=boat.PassagePoint;
        boat.LoadHold("qa.mooring.hold."+Guid.NewGuid().ToString("N"));
        boat.PassagePoint=origin;
        var passage=boat.transform.position;
        var hull=boat.GetComponent<Rigidbody>();
        var controller=boat.GetComponent<BoatController>();
        var crew=Get(session,"primary");
        Vector3? firstBuoy=null;
        void CheckDestination()
        {
            var point=boat.FirstDiveSite.Value;
            var sea=OceanRenderer.Active;
            var local=b.Local(point);
            float gap=Seafloor.FirstShelfLip(sea.FloorSeed,point.x)-point.z;
            float depth=sea.Settings.waterLevel-Seafloor.Height(point);
            float beyond=sea.Settings.waterLevel-Seafloor.Height(point+b.Rotation*Vector3.back*32);
            Debug.Log($"MOOR buoy seed={sea.FloorSeed} local={local} point={point} gap={gap:F2} depth={depth:F2} beyond={beyond:F2}");
            Check(Mathf.Abs(local.x)<.02f && local.z<-Pier()-12,"buoy straight out from the centre of the pier");
            firstBuoy??=point;
            Check(firstBuoy.Value==point,"the same buoy position after a refit");
            Check(gap is >=1.49f and <=3.51f && depth is >=7 and <=14 && beyond>depth+5,
                "buoy on the shallow side of the first drop");
        }
        void Pilot(int id,int command,float throttle=0,float rudder=0)
        {
            Call(session,"PilotCommand",id,peers[id],new CoopInput{slot=command,z=throttle,x=rudder});
        }
        void Dock(int skipper)
        {
            Call(session,"UpdateWinch");
            Pilot(skipper,4);
            float duration=(float)Get(crew,"approachDuration");
            Check(duration>=3.2f && boat.Berthing && boat.Driver==skipper,"validated timed docking with pilot at helm");
            int frames=Mathf.CeilToInt(duration*60)+3;
            // RunLeg advances the physics body directly. With interpolation
            // enabled the displayed transform can still be a render tick behind.
            var last=hull.position;
            var priorRotation=hull.rotation;
            for(int i=0;i<frames && (float)Get(crew,"approachDuration")>0;i++)
            {
                Call(session,"DockingStep",crew,1f/60);
                float moved=Vector3.Distance(hull.position,last);
                float yawStep=Quaternion.Angle(priorRotation,hull.rotation);
                Check(moved<.5f && yawStep<.57f,$"dock moves continuously, frame {i}, {moved:F4} m and {yawStep:F3} degrees");
                priorRotation=hull.rotation;
                if(i<60)Check(boat.Berthing && boat.Driver==skipper && b.shipDock==0,
                    "not moored and skipper remains at wheel during approach");
                last=hull.position;
            }
            Check(boat.Driver==0 && boat.AtRest && b.shipDock==1 && p.AtHarbor &&
                Vector3.Distance(boat.transform.position,passage)<.035f,"gentle alignment and hands free");
        }
        var rig=motor.GetComponent<DiveInteraction>();
        var hud=motor.GetComponent<FishingHUD>();
        var diver=Get(peer,"Diver");
        float Pier()=>18.38f+b.pierDepth;
        void Refresh()
        {
            Call(session,"HarborArt");
            Call(hud,"UpdateSigns");
            Physics.SyncTransforms();
            Call(OceanRenderer.Active,"ApplySettings");
        }
        void CheckTimber(string name)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var root=(Transform)Get(island,"root");
            var oak=Resources.Load<Material>("Haven/Saltglass");
            var parts=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith(name,StringComparison.Ordinal)).ToArray();
            bool DeckSurface(MeshRenderer part)
            {
                var mesh=part.GetComponent<MeshFilter>().sharedMesh;
                var finish=new MaterialPropertyBlock();
                part.GetPropertyBlock(finish);
                return (name=="Cove" || finish.GetFloat("_Offshore")==4) && part.sharedMaterials.All(m=>m==oak) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2);
            }
            Check(oak && parts.Length>=2 && parts.All(DeckSurface),name+" shares the dock material, grain, occlusion and lamp channels");
        }
        void Place(BoatTestPlayer actor,float z)
        {
            actor.RestoreMotion(b.World(new Vector3(0,.19f,z)),Vector3.zero,0,0,10,null);
            actor.SetNetworkState(false,true,0);
            Physics.SyncTransforms();
        }
        void Walk(BoatTestPlayer actor,bool outwards,int hz,string label)
        {
            int rev=actor.BoardingRevision;
            float end=Pier();
            float target=outwards?end+(boat.HasWorkDeck?3.22f:3.31f):end-.67f;
            var feet=actor.transform.position;
            bool continuous=true;
            for(int j=0;j<hz*4;j++)
            {
                float forward=-b.Local(feet).z;
                bool stop=outwards?forward>=target:forward<=target;
                actor.StepNetworkInput(stop?Vector2.zero:Vector2.up*.59f,0,b.heading+(outwards?180:0),13,false,1f/hz);
                continuous&=!actor.IsSwimming && Vector3.Distance(feet,actor.transform.position)<.39f;
                feet=actor.transform.position;
                if(stop && actor.Velocity.sqrMagnitude<.0001f && actor.IsGrounded)break;
            }
            var at=b.Local(actor.transform.position);
            bool reached=outwards?-at.z>=target-.03f && at.y<-.53f:-at.z<=target+.03f && at.y>.07f;
            Check(continuous && reached && actor.IsGrounded && actor.BoardingRevision==rev &&
                !actor.Aboard && actor.GetComponent<FishingProfile>().AtHarbor,
                label+"  "+hz+" Hz  feet "+at+"  end "+end);
        }
        Refresh();
        var signs=(UnityEngine.UI.Text[])Get(hud,"signs");
        Check(signs.All(label=>label && !label.transform.parent.gameObject.activeSelf),"sea-only station signs hidden at harbor");
        CheckTimber("Cove");
        CheckTimber("SkiffGangway");
        Frame("SkiffThreshold",new Vector3(-.54f,1.71f,-Pier()+.91f),new Vector3(0,-.049f,-Pier()-.61f),62);
        Frame("SkiffGangway",new Vector3(-3.7f,2.24f,-16.05f),new Vector3(0,.04f,-20.08f),55);
        Frame("SkiffBow",b.Local(boat.transform.TransformPoint(new Vector3(0,1.64f,.05f))),
            b.Local(boat.transform.TransformPoint(new Vector3(-.08f,.45f,1.76f))),65);
        Act(1);
        Check(p.AtHarbor && b.dock==1,"lodge cannot trigger departure");
        Place(motor,-Pier()+1);
        Call(session,"DisplayHarbor");
        Check(rig.PierAction=="Set Sail","pier shortcut offered");
        int previousGuide=p.Guide;
        p.ReceiveGuide(0);
        Act(1);
        Check(!p.AtHarbor && !boat.PassagePoint.HasValue && Vector3.Distance(boat.transform.position,passage)<.05f &&
            boat.Driver==1 && motor.HelmBoat==boat && boat.Manual &&
            Vector3.Distance(motor.transform.position,boat.transform.TransformPoint(boat.HelmSeat))<.05f,
            "pier shortcut takes helm without moving the boat");
        var canvas=(Canvas)Get(bag.HUD,"canvas");
        var overlay=(UnityEngine.UIElements.VisualElement)Get(bag.HUD,"hud");
        void CheckPilotView(bool piloting,string label)
        {
            Call(hud,"UpdateSigns");
            Call(bag.HUD,"LateUpdate");
            Check(overlay.ClassListContains("hidden")==piloting && canvas.enabled!=piloting &&
                signs.Where((_,i)=>i!=4).All(sign=>sign.transform.parent.gameObject.activeSelf!=piloting) &&
                signs[4].transform.parent.gameObject.activeSelf==(BoatPrefab.AnchorsEnabled && !piloting && !p.AtFreeHelm),label);
        }
        CheckPilotView(true,"only helm controls on departure");
        Call(rig,"LateUpdate");
        var lesson=(FirstDive)Get(rig,"firstDive");
        session.RefreshHelmChart();
        var sky=(VisualElement)Get(Get(session,"helmChart"),"root");
        Check(Get(lesson,"buoys")!=null && !(bool)Get(lesson,"visible") && session.HelmChartVisible &&
            sky.Q<VisualElement>("helm-target")?.Q<Label>()?.text=="First dive buoy" &&
            sky.Query<VisualElement>("helm-site").ToList().All(pin=>pin.style.display.value==DisplayStyle.None) &&
            p.NeedsDiveSite && !boat.InDiveZone,
            "first pilot sees only the destination alongside the controls");
        var buoyDepth=p.SeaLevel-Seafloor.Height(boat.FirstDiveSite.Value);
        var reading=sky.Q<VisualElement>("helm-target").Q<Label>("helm-depth").text;
        Check(reading.StartsWith($"{buoyDepth:#,0.#} m deep") && reading.Contains("Suit OK"),
            "first buoy uses the actual seabed and the starter suit rating "+reading);
        Check(Get(rig,"helmHint") is string controls && controls.Contains("[W/S]") && controls.Contains("[A/D]") &&
            controls.Contains("[E] Let go") && !controls.Contains("[R] Dock") && !controls.Contains("Hold E") &&
            (BoatPrefab.AnchorsEnabled || !controls.Contains("[Space]") && !controls.Contains("anchor",StringComparison.OrdinalIgnoreCase)),
            "departing pilot sees movement and release keys without a dock prompt during cast-off");
        float castTime=0;
        for(int i=0;i<180 && boat.WinchDirection<0;i++)
        {
            Call(session,"UpdateWinch");
            castTime+=Time.deltaTime;
        }
        Check(boat.Underway && boat.AnchorDown==0 && castTime<=.7f+Time.deltaTime &&
            !(bool)Get(crew,"castingOff"),$"short pier cast-off {castTime:F3}s");
        // Drive the actual kinematic hull, including water sampling and its
        // rotation filter. Heading-only tests would miss a delayed visual bow.
        var simulation=Physics.simulationMode;
        var renderMode=hull.interpolation;
        var startTurn=hull.rotation;
        var portCheck=boat.ClearCourse;
        try
        {
            Physics.simulationMode=SimulationMode.Script;
            hull.interpolation=RigidbodyInterpolation.None;
            var mark=boat.FirstDiveSite.Value;
            CheckDestination();
            bool quayRoute=Environment.GetCommandLineArgs().Contains("-quayRoute");
            if(quayRoute)CheckQuayRoute((PassageBuoys)Get(lesson,"buoys"));
            Check(((PassageBuoys)Get(lesson,"buoys")).FirstStop(Camera.main,boat)==1,
                "one first dive buoy visible from the berth");
            p.ReceiveGuide(3);
            Check(p.NeedsDiveSite,"repair old automatic anchor credit at the dock");
            p.ReceiveGuide(7);
            Check(!p.NeedsDiveSite && p.NextLesson==FishingProfile.Lesson.Swim,"keep an existing diver's rope lesson");
            p.GuideRequest(FishingProfile.Lesson.Restart);
            string Watch()=> $"at={hull.position} site={mark} distance={boat.FirstDiveDistance:F2} anchor={boat.AnchorDown} lesson={p.NextLesson}";
            void FinishStroke()
            {
                Pilot(1,3);
                for(int f=0;f<Mathf.CeilToInt(7/Time.deltaTime) && boat.WinchDirection!=0;f++)
                {
                    Call(session,"UpdateWinch");
                    hull.position+=controller.PassageMotion(hull.position,Time.deltaTime,Time.time);
                }
                Physics.Simulate(Time.fixedDeltaTime);
                motor.HoldWheel();
                Call(p,"TrackDive");
                Call(rig,"LateUpdate");
                Debug.Log("MOOR anchor "+Watch());
            }
            if(BoatPrefab.AnchorsEnabled)
            {
                FinishStroke();
                p.LessonDone(FishingProfile.Lesson.Fish);
                Check(boat.AnchorDown==1 && p.NeedsDiveSite && p.Unseen(FishingProfile.Lesson.Fish) &&
                    ((string)Get(rig,"helmHint")).Contains("Raise anchor"),"anchoring at the pier cannot skip the voyage");
                FinishStroke();
            }
            else
            {
                Pilot(1,3);
                Call(session,"UpdateWinch");
                Check(boat.Driver==1 && boat.WinchDirection==0 && boat.AnchorDown==0 && !(bool)Get(crew,"poweredWinch"),
                    "old helm command has no effect");
                Pilot(1,2);
                Call(session,"UpdateWinch");
                Call(p,"TrackDive");
                p.LessonDone(FishingProfile.Lesson.Fish);
                Check(boat.AtRest && !boat.TransitGuard && p.NeedsDiveSite && p.Unseen(FishingProfile.Lesson.Fish),
                    "stopping at the pier cannot skip the voyage");
                Pilot(1,0);
            }
            for(int f=0;f<2100 && !boat.InDiveZone;f++)
            {
                float bearing=Vector3.SignedAngle(hull.rotation*Vector3.forward,
                    Vector3.ProjectOnPlane(mark-hull.position,Vector3.up),Vector3.up);
                Pilot(1,1,1,Mathf.Abs(bearing)>2 ? Mathf.Sign(bearing) : 0);
                hull.position+=controller.PassageMotion(hull.position,1f/60,Time.time);
                hull.rotation=(Quaternion)Get(controller,"restRotation");
                Call(session,"UpdateWinch");
            }
            Call(p,"TrackDive");
            Call(rig,"LateUpdate");
            Debug.Log("MOOR approach "+Watch());
            Check(boat.FirstDiveSite==mark && boat.InDiveZone && p.NextLesson==FishingProfile.Lesson.Anchor &&
                ((string)Get(rig,"helmHint")).Contains(BoatPrefab.AnchorsEnabled ? "[Space] Drop anchor here" : "[E] Let go"),
                "sail to a stationary reachable first dive and cue the stop");
            if(BoatPrefab.AnchorsEnabled)
            {
                Pilot(1,1,0);
                FinishStroke();
                Check(boat.InDiveZone && boat.FirstDiveMoored && p.NextLesson==FishingProfile.Lesson.Rope &&
                    ((string)Get(rig,"helmHint")).Contains("rope"),"first anchor settles in the zone before the rope lesson");
            }
            else
            {
                // Commit the scripted passage poses before switching the pilot
                // back to the character controller's ground queries.
                Physics.Simulate(Time.fixedDeltaTime);
                motor.HoldWheel();
                Pilot(1,2);
                for(int tick=0;tick<100 && !boat.AtRest;tick++)
                {
                    Call(controller,"FixedUpdate");
                    Physics.Simulate(Time.fixedDeltaTime);
                    // The now free-standing pilot needs the deck-motion tick
                    // normally supplied by Update while the boat coasts.
                    motor.StepNetworkInput(Vector2.zero,0,motor.transform.eulerAngles.y,0,false,Time.fixedDeltaTime);
                    Call(session,"UpdateWinch");
                }
                Call(p,"TrackDive");
                Check(boat.AtRest && boat.InDiveZone && boat.FirstDiveMoored && !boat.TransitGuard &&
                    p.NextLesson==FishingProfile.Lesson.Rope,"release and coast into the rope lesson "+Watch());
            }
            var earned=p.Guide;
            p.ReceiveGuide(0);
            p.ReceiveGuide(earned);
            Check(!p.NeedsDiveSite && p.NextLesson==FishingProfile.Lesson.Rope,"resume a confirmed first dive");
            Pilot(1,2);
            lesson.Tick(true,p,bag,motor.GetComponent<PlayerVitals>(),null,motor.View,rig.InteractKey,rig.JournalKey);
            Check((string)Get(lesson,"markerLabel")=="Rescue rope","release points directly to the rope");
            if(quayRoute)return;
            Pilot(1,0);
            Check(boat.Driver==1 && motor.HelmBoat==boat,
                $"retake helm after first stop, local={boat.transform.InverseTransformPoint(motor.transform.position)} onDeck={motor.OnDeck}");
            if(BoatPrefab.AnchorsEnabled)FinishStroke();
            p.ReceiveGuide(previousGuide);
            controller.PlaceMoored(passage,startTurn);
            motor.RestoreMotion(boat.transform.TransformPoint(boat.HelmSeat),Vector3.zero,0,0,10,hull);
            motor.SetNetworkState(false,true,0);
            motor.HoldWheel();
            boat.ClearCourse=null;
            Pilot(1,1,1,1);
            float dt=Time.fixedDeltaTime;
            float maxError=0,footSlip=0;
            var planted=motor.RiderPoint;
            int count=Mathf.CeilToInt(.55f/dt);
            for(int tick=0;tick<count;tick++)
            {
                Call(controller,"FixedUpdate");
                Physics.Simulate(dt);
                motor.HoldWheel();
                var flat=Quaternion.FromToRotation(hull.rotation*Vector3.up,Vector3.up)*hull.rotation;
                maxError=Mathf.Max(maxError,Quaternion.Angle(flat,(Quaternion)Get(controller,"restRotation")));
                footSlip=Mathf.Max(footSlip,Vector3.Distance(motor.RiderPoint,planted));
            }
            float swing=Mathf.DeltaAngle(startTurn.eulerAngles.y,hull.rotation.eulerAngles.y);
            float advanced=Vector3.Distance(Vector3.ProjectOnPlane(hull.position-passage,Vector3.up),Vector3.zero);
            Check(swing>9 && swing<14 && advanced>.5f && maxError<.1f && footSlip<.01f,
                $"rowing through waves advances {advanced:F3}m and turns {swing:F2}° with {maxError:F3}° bow lag, {footSlip:F5}m foot slip");
        }
        finally
        {
            Physics.simulationMode=simulation;
            hull.interpolation=renderMode;
            boat.ClearCourse=portCheck;
            controller.PlaceMoored(passage,startTurn);
            motor.HoldWheel();
        }

        Pilot(1,1,1,1);
        motor.SetMenuOpen(true);
        Call(session,"PilotKeysAtSea",new object[]{null});
        Call(session,"SteeringAction",true);
        Check(boat.Driver==1 && boat.Throttle==0 && boat.Rudder==0 && motor.OnDeck,
            "menu neutralizes steering without letting a click release the helm");
        motor.SetMenuOpen(false);
        var keys=InputSystem.AddDevice<Keyboard>();
        try
        {
            void Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys,new KeyboardState(held));
                InputSystem.Update();
                Call(session,"PilotKeysAtSea",keys);
            }
            var selected=bag.SelectedIndex;
            Press(Key.E,Key.Space,Key.I,Key.J,Key.Digit3);
            Call(bag,"Update");
            Call(rig,"LateUpdate");
            // Headless Game views have no locked cursor. Dispatch the same release intent.
            if(motor.HelmBoat)Call(session,"SteeringAction",true);
            Check(boat.Driver==0 && !motor.HelmBoat && !bag.IsOpen && !hud.Open && bag.SelectedIndex==selected,
                "release restores walking with equipment intact");
            CheckPilotView(true,"keep station UI hidden during release");
            Call(rig,"LateUpdate");
            Check(Get(rig,"helmHint")==null && !((Get(session,"telegram") as string)?.Contains("[W/S]")??false),
                "no stale helm overlay on release");
            for(int j=0;j<4;j++)
            {
                Press(Key.E);
                Call(session,"UpdateWinch");
            }
            Check(motor.HelmInput && p.Focus==FishingProfile.Station.None && !boat.AutoDrop &&
                boat.WinchDirection==0 && boat.AnchorDown==0 && (!BoatPrefab.AnchorsEnabled || boat.Underway),"held E cannot drop anchor");
            Press();
            Check(!motor.HelmInput && p.AtFreeHelm,"key-up restores interaction at the free helm");
            CheckPilotView(false,"HUD restored with no competing anchor over the seat");
            int guide=p.Guide;
            var vitals=motor.GetComponent<PlayerVitals>();
            void RefreshGuide()=>lesson.Tick(true,p,bag,vitals,null,motor.View,rig.InteractKey,rig.JournalKey);
            p.ReceiveGuide(1);
            RefreshGuide();
            Check(((string)Get(lesson,"copy")).Contains("oars") && ((string)Get(lesson,"copy")).Contains("gold") &&
                (string)Get(lesson,"markerLabel")=="Oars","an early release points back to the oars and destination");
            motor.SetNetworkState(true,false,0);
            RefreshGuide();
            Check((string)Get(lesson,"markerLabel")=="Climb here" && ((string)Get(lesson,"copy")).Contains("surface"),
                "an early jump points a novice back to the boarding rail");
            motor.SetNetworkState(false,true,0);
            var atSeat=motor.transform.position;
            motor.RestoreMotion(boat.transform.TransformPoint(new Vector3(0,boat.HelmSeat.y,1.25f)),
                Vector3.zero,0,0,10,hull);
            motor.SetNetworkState(false,true,0);
            var look=Quaternion.LookRotation(p.StationPoint(FishingProfile.Station.Anchor)-motor.StationEye);
            motor.RestoreLook(Quaternion.Euler(0,look.eulerAngles.y,0),look.eulerAngles.x);
            Check((p.Focus==FishingProfile.Station.Anchor)==BoatPrefab.AnchorsEnabled,"the bow only targets an active anchor");
            RefreshGuide();
            Check((string)Get(lesson,"markerLabel")=="Oars" && !((string)Get(lesson,"copy")).Contains("hold [E]"),
                "no premature anchor instruction at the bow");
            p.ReceiveGuide(guide);
            CheckPilotView(false,"anchor sign follows the rig setting");
            Set(peer,"ZipUntil",Time.unscaledTime+.25f);
            Set(peer,"WinchUntil",Time.unscaledTime+.25f);
            Call(session,"UpdateWinch");
            Check(BoatPrefab.AnchorsEnabled ? boat.WinchDirection==1 && motor.DeckWork==1 :
                boat.WinchDirection==0 && motor.DeckWork==0,"press at the winch after release");
            Set(peer,"ZipUntil",0f);
            Set(peer,"WinchUntil",0f);
            float partialDrop=boat.AnchorDown;
            Call(session,"UpdateWinch");
            Check(BoatPrefab.AnchorsEnabled ? partialDrop>0 && partialDrop<1 && boat.AnchorDown==partialDrop : partialDrop==0,
                "letting go pauses the hand winch");
            motor.RestoreMotion(atSeat,Vector3.zero,0,0,10,hull);
            motor.SetNetworkState(false,true,0);
            Pilot(1,0);
            Pilot(1,3);
            Call(session,"UpdateWinch");
            Check(BoatPrefab.AnchorsEnabled ? boat.AnchorDown>partialDrop && boat.WinchDirection==1 && (bool)Get(crew,"poweredWinch") :
                boat.AnchorDown==0 && boat.WinchDirection==0 && !(bool)Get(crew,"poweredWinch"),
                "Space resumes a partial hand stroke without reversing it");
            Pilot(1,2);
            Set(crew,"poweredWinch",false);
            boat.WinchDirection=0;
            boat.AnchorDown=0;
        }
        finally { InputSystem.RemoveDevice(keys); }
        if(BoatPrefab.AnchorsEnabled)
        {
            Pilot(1,0);
            Pilot(1,3);
            Check(boat.WinchDirection==1 && (bool)Get(crew,"poweredWinch") && !boat.AutoDrop,
                "deliberate anchor command starts a drop");
            Pilot(1,2);
            Call(session,"UpdateWinch");
            Check(!boat.AutoDrop && boat.AnchorDown>0,"a requested drop continues when the pilot steps away");
            boat.AnchorDown=1;
            Call(session,"UpdateWinch");
            Pilot(1,0);
            Pilot(1,3);
            Check(boat.WinchDirection==-1 && !boat.AutoDrop && !(bool)Get(crew,"castingOff"),"normal anchor lift at sea");
            Pilot(1,2);
            Call(session,"UpdateWinch");
            Check(boat.WinchDirection==-1 && !boat.AutoDrop && boat.AnchorDown<1,
                "voluntary release does not reverse a powered lift");
        }
        Pilot(1,0);
        Act(0,1);
        Check(!p.AtHarbor && boat.Driver==1,"deprecated return order cannot teleport the crew");
        Dock(1);
        Refresh();
        Place(motor,-Pier()+1);
        Walk(motor,true,60,"walk aboard before crew departure");
        var localFeet=motor.transform.position;
        int before=motor.BoardingRevision;
        Call(session,"SimulateHarbor");
        Check(p.AtHarbor && motor.BoardingRevision==before && Vector3.Distance(localFeet,motor.transform.position)<.01f,
            "ordinary harbor tick leaves a waiting sailor in place");
        Check(!(bool)Call(session,"ClearToRefit",b),"refit waits until the boarding lane is empty");
        var guest=Call(session,"SpawnDiver",1,true);
        var gp=(FishingProfile)Get(guest,"<Profile>k__BackingField");
        gp.Load("qa.mooring."+Guid.NewGuid().ToString("N"));
        var gm=gp.GetComponent<BoatTestPlayer>();
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        Set(visitor,"Diver",guest);Set(visitor,"Seat",1);Set(visitor,"Id",2);
        peers.Add(2,visitor);
        Call(session,"ArriveAtHarbor",2,visitor);
        var guestCard=(CoopSession.Berth)Get(Get(visitor,"Harbor"),"card");
        Place(gm,-Pier()+1);
        int revision=gm.BoardingRevision;
        gm.Replica=true;
        session.AcceptOwnerPose(2,new ClientAuthPlayerController.Frame{sequence=1,revision=revision,
            point=Vector3.up*.12f,flags=ClientAuthPlayerController.Grounded|ClientAuthPlayerController.Riding});
        Check(gm.BoardingRevision!=revision && !gm.Aboard && !session.MayDrive(2,0) && gp.AtHarbor,
            "a shore pose cannot claim the voyage hull");
        gm.Replica=false;
        Call(session,"BoardAtPier",visitor);
        Refresh();
        var ramp=(Transform)Get(island,"gangway");
        Check(!gp.AtHarbor && !p.AtHarbor && b.shipDock==0 && !ramp.gameObject.activeInHierarchy &&
            boat.WaterToHull==boat.transform.worldToLocalMatrix &&
            !((Transform)Get(island,"root")).Find("Moored crew boat") &&
            boat.Driver==2 && gm.HelmBoat==boat && motor.DeckFrame==boat.transform &&
            Vector3.Distance(motor.transform.position,localFeet)<.05f && guestCard.dock==0,
            "one live hull takes everyone on deck without moving a waiting passenger");
        CheckPilotView(false,"passenger retains station signs and HUD during guest steering");
        Pilot(1,0);Pilot(1,1,1,1);Pilot(1,2);
        Check(boat.Driver==2 && boat.Throttle==0 && boat.Rudder==0,"passenger cannot steal or override controls");
        Pilot(2,1,float.NaN,1);
        Check(boat.Rudder==0,"non-finite helm commands rejected");
        Pilot(2,1,1,1);
        Check(boat.Throttle==1 && boat.Rudder==1 && !session.MayDrive(2,0),"helm commands stay host authoritative");
        var saved=hull.position;
        var heading=hull.rotation;
        var manifest=boat.Storage;
        boat.AnchorDown=0;
        boat.WinchDirection=0;
        boat.Underway=true;
        Set(crew,"poweredWinch",false);
        var priorClear=boat.ClearCourse;
        boat.ClearCourse=null;
        var interpolation=hull.interpolation;
        hull.interpolation=RigidbodyInterpolation.None;
        var counter=boat.transform.InverseTransformPoint(p.StationPoint(FishingProfile.Station.Gear));
        counter.y=boat.HelmSeat.y;
        counter=boat.SafeDeckPoint(counter,.22f);
        motor.RestoreMotion(boat.transform.TransformPoint(counter),Vector3.zero,0,0,10,hull);
        Check(p.SetAdminBalance(175000) && p.Near(FishingProfile.Station.Gear),"purchaser reaches the live boat shop");
        long priorBalance=p.Balance;
        int upgrade=BoatPrefab.AnchorsEnabled?4:3;
        int price=boat.Cost(upgrade,p.Cargo);
        if(!BoatPrefab.AnchorsEnabled)
            Check(!p.CargoAction("pump",4) && !p.CargoAction("pump",5) && boat.Cost(4)==0 && boat.Cost(5)==0 &&
                priorBalance==p.Balance,"hidden anchor upgrades cannot be bought");
        bool bought=false;
        motor.SetMenuOpen(true);
        var stance=motor.RiderPoint;
        float angle=Mathf.DeltaAngle(hull.rotation.eulerAngles.y,motor.transform.eulerAngles.y);
        float drift=0,rotationError=0,maxSpeed=0;
        for(int frame=0;frame<510;frame++)
        {
            float step=frame==300?.235f:1f/60;
            var delta=controller.PassageMotion(hull.position,step,frame*step);
            if(frame==300)
            {
                bool near=p.Near(FishingProfile.Station.Gear);
                bought=p.CargoAction("pump",upgrade);
                Debug.Log($"MOOR purchase near={near} applied={bought} price={price} before={priorBalance} after={p.Balance} worldDistance={Vector3.Distance(p.transform.position,p.StationPoint(FishingProfile.Station.Gear)):F3}");
            }
            hull.position+=delta+Vector3.up*.08f*Mathf.Cos(frame*.27f);
            var keel=(Quaternion)Get(controller,"restRotation");
            hull.rotation=keel*Quaternion.Euler(14*Mathf.Sin(frame*.22f),0,16*Mathf.Cos(frame*.31f));
            motor.StepNetworkInput(Vector2.up,1,90,0,true,step);
            gm.StepNetworkInput(Vector2.up,1,90,0,true,step);
            drift=Mathf.Max(drift,Vector3.Distance(motor.RiderPoint,stance));
            maxSpeed=Mathf.Max(maxSpeed,controller.TransitSpeed);
            rotationError=Mathf.Max(rotationError,Mathf.Abs(Mathf.DeltaAngle(angle,
                Mathf.DeltaAngle(hull.rotation.eulerAngles.y,motor.transform.eulerAngles.y))));
        }
        Check(bought && price>0 && p.Balance==priorBalance-price,"live deck upgrade debited once during transit");
        Check(drift<.01f && rotationError<.15f && motor.OnDeck && gm.OnDeck && maxSpeed>0 &&
            Mathf.Abs(maxSpeed-boat.SpeedAt(boat.Installed))<.02f && manifest==boat.Storage,
            $"shop purchase at speed with full turns and storm roll, relative drift {drift:F5} m yaw {rotationError:F4}°");
        Pilot(2,1,-1,0);
        for(int tick=0;tick<240;tick++)controller.PassageMotion(hull.position,1f/60,tick/60f);
        Check(controller.TransitSpeed<0,"reverse thrust brakes and runs astern");
        Pilot(2,1,0,0);
        motor.SetMenuOpen(false);
        hull.interpolation=interpolation;
        boat.ClearCourse=priorClear;
        controller.PlaceMoored(saved,heading);
        gm.HoldWheel();
        motor.HoldDockingPose();

        // Sail clear of the docking radius into legal water, then physically
        // return on the same bearing. No hull placement in either leg.
        float outbound=(heading*Vector3.forward).z>0?-1:1;
        void RunLeg(float thrust,bool leaving)
        {
            Pilot(2,1,thrust,0);
            for(int tick=0;tick<1440;tick++)
            {
                var distance=Vector3.Distance(hull.position,saved);
                if(leaving?distance>13:distance<4)return;
                Call(session,"UpdateWinch");
                var step=controller.PassageMotion(hull.position,1f/30,tick/30f);
                hull.position+=step;
                gm.HoldWheel();
                motor.HoldDockingPose();
            }
        }
        RunLeg(outbound,true);
        Pilot(2,4);
        Check(Vector3.Distance(hull.position,saved)>13 && boat.Driver==2 && !boat.Berthing,
            "a distant docking request cannot teleport the vessel");
        RunLeg(-outbound,false);
        Check(Vector3.Distance(hull.position,saved)<4,"sail home against the actual progression and pier constraints");
        Dock(2);
        Refresh();
        Check(b.shipDock==1 && guestCard.shipDock==1 && ramp.gameObject.activeInHierarchy &&
            (bool)Call(session,"AtPier",guestCard,guest),"docking restores the live deck under the crew");
        Call(session,"PopulationChanged",3);
        Refresh();
        Check(boat.Expanded && boat.GetComponent<Rigidbody>()==hull && boat.Storage==manifest,"three crew expand the same skiff");
        Place(motor,-Pier()+1);
        Walk(motor,true,60,"expanded skiff boarding");
        Frame("CrewGangway",new Vector3(0,1.83f,-16.31f),new Vector3(0,-.44f,-21.3f),66);
        Call(session,"PopulationChanged",2);
        Refresh();
        Check(!boat.Expanded && boat.Storage==manifest && (bool)Call(session,"AtPier",b,diver),
            "shrinking to two remaps occupants to the same physical deck");
        CheckHelmPacket();
        // An offshore disconnect must vacate the wheel without losing the
        // shared vessel. Grow the same voyage through all six real motors.
        Place(gm,-Pier()+1);
        Call(session,"BoardAtPier",visitor);
        Check(boat.Driver==2 && motor.DeckFrame==boat.transform && !p.AtHarbor,"remote skipper casts off");
        boat.AnchorDown=0; boat.WinchDirection=0; boat.Underway=true;
        Set(crew,"poweredWinch",false);
        Call(session,"RemovePeer",2);
        Call(session,"UpdateWinch");
        Check(boat.Driver==0 && boat.Storage==manifest && (BoatPrefab.AnchorsEnabled ? boat.AutoDrop && boat.WinchDirection==1 :
            boat.AtRest && !boat.AutoDrop && boat.WinchDirection==0),
            "interrupted steering lets go and brakes on disconnect");
        int reconnect=2;
        for(int id=reconnect;id<=6;id++)
        {
            var traveler=Call(session,"SpawnDiver",id-1,true);
            var profile=(FishingProfile)Get(traveler,"<Profile>k__BackingField");
            profile.Load("qa.mooring."+Guid.NewGuid().ToString("N"));
            var sailor=Activator.CreateInstance(peer.GetType(),true);
            Set(sailor,"Diver",traveler);Set(sailor,"Seat",id-1);Set(sailor,"Id",id);
            peers.Add(id,sailor);
            Call(session,"ArriveAtHarbor",id,sailor);
            Call(session,"PopulationChanged",id);
            var passenger=profile.GetComponent<BoatTestPlayer>();
            Check(!profile.AtHarbor && passenger.DeckFrame==boat.transform && motor.DeckFrame==boat.transform &&
                boat.Expanded==(id>=3) && boat.Driver==0 && boat.GetComponent<Rigidbody>()==hull,
                "live crew "+id+" fit same hull without claiming controls");
        }
        for(int id=6;id>=2;id--)Call(session,"RemovePeer",id);
        Check(!boat.Expanded && motor.OnDeck && boat.Storage==manifest && peers.Count==1,
            "crew falls back to one without dropping passenger or hold");
        motor.RestoreMotion(boat.transform.TransformPoint(boat.HelmSeat),Vector3.zero,0,0,10,hull);
        motor.SetNetworkState(false,true,0);
        Pilot(1,0);
        Check(boat.Driver==1,"remaining player takes the vacated helm");
        Dock(1);
        // Reverse the roles from the LAN run. The captain walks on and
        // the guest casts off from the pier. Exercise the physical winch too.
        var mate=Call(session,"SpawnDiver",1,true);
        var other=(FishingProfile)Get(mate,"<Profile>k__BackingField");
        other.Load("qa.windlass."+Guid.NewGuid().ToString("N"));
        var hand=other.GetComponent<BoatTestPlayer>();
        var second=Activator.CreateInstance(peer.GetType(),true);
        Set(second,"Diver",mate);Set(second,"Seat",1);Set(second,"Id",2);
        peers.Add(2,second);
        Call(session,"ArriveAtHarbor",2,second);
        Call(session,"PopulationChanged",2);
        void Crank(object who,FishingProfile owner,BoatTestPlayer actor)
        {
            var station=FishingProfile.Station.Anchor;
            var spot=boat.HasWorkDeck?new Vector3(.931f-boat.HalfBeam,.1f,1.62f):new Vector3(0,.09f,1.25f);
            actor.RestoreMotion(boat.transform.TransformPoint(spot),Vector3.zero,0,0,10,hull);
            actor.SetNetworkState(false,true,0);
            var look=Quaternion.LookRotation(owner.StationPoint(station)-actor.StationEye);
            actor.RestoreLook(Quaternion.Euler(0,look.eulerAngles.y,0),look.eulerAngles.x);
            string label=$"hull {boat.HullTier} sailor {(actor==motor?1:2)}";
            if(!BoatPrefab.AnchorsEnabled)
            {
                Set(who,"WinchUntil",Time.unscaledTime+.45f);
                Call(session,"UpdateWinch");
                Check(actor.OnDeck && owner.Focus!=station && !owner.Near(station) && actor.DeckWork==0 &&
                    boat.AtRest && !boat.TransitGuard && boat.AnchorDown==0 && boat.WinchDirection==0,
                    "disabled station cannot catch a deckhand "+label);
                Set(who,"WinchUntil",0f);
                return;
            }
            Check(owner.Focus==station && actor.OnDeck,"reach anchor "+label);
            float facing=hand.transform.eulerAngles.y;
            void TickPassenger(bool jump=false)=>hand.StepNetworkInput(Vector2.zero,0,facing,0,jump,1f/60);
            foreach(int goal in new[]{1,0})
            {
                Set(who,"ZipUntil",Time.unscaledTime+.45f);
                Set(who,"WinchUntil",Time.unscaledTime+.45f);
                Call(session,"UpdateWinch");
                Check(actor.DeckWork==(goal==1?1:-1),"start hand stroke "+goal+" "+label);
                if(goal==0 && actor==motor)
                {
                    // A passenger jumping while the anchor comes up must stay
                    // in the boat frame, without counting as grounded in flight.
                    for(int f=0;f<12;f++)TickPassenger();
                    var start=hand.RiderPoint;
                    for(int f=0;f<24;f++)TickPassenger();
                    var aim=hand.RiderPoint;
                    TickPassenger(true);
                    Check(!hand.OnDeck && hand.DeckFrame==hull.transform && !boat.Underway,
                        "keep jumping passenger during the lift "+label);
                    for(int f=0;f<90;f++)TickPassenger();
                    var landing=hand.RiderPoint;
                    Check(hand.OnDeck && hand.DeckFrame==hull.transform &&
                        Vector3.Distance(aim,start)<.04f && Vector3.Distance(aim,landing)<.1f,
                        "land on same plank while raising anchor "+label);
                    Debug.Log(FormattableString.Invariant($"MOOR jump {boat.HullTier} {start.x:R} {start.y:R} {start.z:R} {aim.x:R} {aim.y:R} {aim.z:R} {landing.x:R} {landing.y:R} {landing.z:R}"));
                }
                int ticks=Mathf.CeilToInt(7f/Mathf.Max(.001f,Time.deltaTime));
                for(int k=0;k<ticks && boat.AnchorDown!=goal;k++)Call(session,"UpdateWinch");
                Call(session,"UpdateWinch");
                Check(boat.AnchorDown==goal && boat.WinchDirection==0 && actor.DeckWork==0 &&
                    boat.Underway==(goal==0) && boat.TransitGuard==(goal==0),
                    "hold cannot reverse completed stroke "+goal+" "+label);
                Set(who,"WinchUntil",0f);
                Set(who,"ZipUntil",0f);
                Call(session,"UpdateWinch");
                if(goal==1 && actor==motor)
                {
                    // Force one missed ground cast at rest, then verify that
                    // an intentional jump still releases an anchored deck.
                    for(int f=0;f<12;f++)TickPassenger();
                    var mask=Get(hand,"harborMask");
                    try
                    {
                        Set(hand,"harborMask",~0);
                        Call(hand,"ProbeGround");
                    }
                    finally { Set(hand,"harborMask",mask); }
                    Check(hand.OnDeck && hand.DeckFrame==hull.transform,"retain stationary passenger on missed cast "+label);
                    TickPassenger(true);
                    Call(session,"UpdateWinch");
                    Check(!hand.DeckFrame && !boat.AllAboard && boat.WinchLock==BoatPrefab.CrewLock,
                        "allow anchored jump and engage crew lock "+label);
                    for(int f=0;f<90;f++)TickPassenger();
                    Call(session,"UpdateWinch");
                    Check(hand.OnDeck && boat.AllAboard && boat.WinchLock==null,"clear crew lock on landing "+label);
                }
            }
        }
        for(int tier=1;tier<=BoatPrefab.HullCount;tier++)
        {
            if(tier>1)Check(boat.TryUpgradeHull(tier),"real refit "+tier);
            Call(session,"SizePier",b,boat);
            Refresh();
            CheckBuoyContacts(boat);
            float end=Pier();
            if(!BoatPrefab.AnchorsEnabled)
            {
                var portRig=boat.transform.Find("Port anchor");
                Check(portRig && !portRig.gameObject.activeInHierarchy && !boat.Windlass &&
                    !boat.GetComponentsInChildren<Collider>().Any(c=>c.enabled && c.name=="Port windlass") &&
                    boat.transform.Find("Starboard rescue winch").gameObject.activeInHierarchy,
                    "hidden port anchor, clear deck and working rescue rig "+tier);
            }
            if(tier==3)
            {
                foreach(string part in new[]{"WharfDeck","WharfPost","WharfRail","WorkGangway"})CheckTimber(part);
                Frame("WorkGangway",new Vector3(-4.34f,2.93f,-end+2.64f),new Vector3(0,.28f,-end-1.78f),57);
                Frame("WorkThreshold",new Vector3(-.54f,1.71f,-end+.91f),new Vector3(0,-.049f,-end-.61f),62);
            }
            Place(motor,-end+1);
            var slip=boat.transform.position;
            Call(boat.GetComponent<BoatController>(),"FixedUpdate");
            Walk(motor,true,tier%2==0?60:30,"walk on "+tier);
            Place(hand,-end+.96f);
            passage=slip;
            Call(session,"BoardAtPier",second);
            Check(boat.FirstDiveSite.HasValue && boat.FirstDiveDistance>BoatPrefab.DiveRadius,
                "first dive charted away from the pier "+tier);
            CheckDestination();
            for(int f=0;f<180 && boat.WinchDirection<0;f++)Call(session,"UpdateWinch");
            Check(boat.Driver==2 && hand.HelmBoat==boat && motor.OnDeck && boat.AnchorDown==0 &&
                !other.AtHarbor && !p.AtHarbor,"guest launches with captain on board "+tier);
            Pilot(2,2);
            Crank(peer,p,motor);
            Crank(second,other,hand);
            hand.RestoreMotion(boat.transform.TransformPoint(boat.HelmSeat),Vector3.zero,0,0,10,hull);
            hand.SetNetworkState(false,true,0);
            Pilot(2,0);
            Check(boat.Driver==2 && hand.HelmBoat==boat,"guest retakes helm after winch "+tier);
            Dock(2);
            Check(other.AtHarbor && !hand.HelmInput,"guest returns to pier "+tier);
            Place(hand,-end+3);
            Place(motor,-end+1);
            Walk(motor,true,tier%2==0?30:60,"walk on after handoff "+tier);
            Check((bool)Call(session,"AtPier",b,diver) && boat.PassagePoint.HasValue &&
                Vector3.Distance(slip,boat.transform.position)<.01f,"board prompt and stable mooring "+tier);
            var savedGuide=p.Guide;
            p.ReceiveGuide(0);
            Call(session,"DisplayHarbor");
            lesson.Tick(true,p,bag,motor.GetComponent<PlayerVitals>(),null,motor.View,rig.InteractKey,rig.JournalKey,
                rig.DeparturePier,rig.BoardingPoint,rig.DepartureAction);
            Check((Transform)Get(lesson,"markerParent")==boat.transform &&
                (string)Get(lesson,"markerLabel")==(boat.HasWorkDeck?"Wheel":"Oars"),
                "walk-on directions point to the boat controls "+tier);
            p.ReceiveGuide(savedGuide);
            motor.SetNetworkState(false,false,0);
            Check(!(bool)Call(session,"AtPier",b,diver),"airborne launch rejected "+tier);
            motor.SetNetworkState(false,true,0);
            Walk(motor,false,tier%2==0?30:60,"walk off "+tier);
            passage=slip;
            Place(motor,-end+1);
            Call(session,"BoardAtPier",peer);
            Pilot(1,1,1,0);
            boat.AnchorDown=0;
            boat.WinchDirection=0;
            boat.Underway=true;
            Set(crew,"poweredWinch",false);
            var motion=controller.PassageMotion(hull.position,.1f,2);
            Check(boat.Driver==1 && motor.HelmBoat==boat && motion.sqrMagnitude>.000001f &&
                Vector3.Dot(motion,hull.rotation*Vector3.forward)>0 && boat.Storage==manifest,
                "helm pulls clear of pier with existing upgrades "+tier);
            CheckPilotView(true,"pilot view "+tier);
            var initial=hull.rotation;
            var clearance=boat.ClearCourse;
            boat.ClearCourse=null;
            CheckRockPassages(boat,controller,slip,initial);
            float limit=boat.SpeedAt(boat.Installed);
            float yaw=0,runUp=0;
            foreach(int hz in new[]{30,60,120})
            {
                float dt=1f/hz;
                controller.PlaceMoored(slip,initial);
                Pilot(1,1,1,0);
                int ticks=0;
                while(controller.TransitSpeed<limit-.001f && ticks<2*hz)
                    controller.PassageMotion(slip,dt,++ticks*dt);
                runUp=ticks*dt;
                Check(Mathf.Abs(controller.TransitSpeed-limit)<.001f &&
                    runUp<=(boat.HasWorkDeck?1.65f:.95f)+dt,"accelerate to rated speed "+tier+" at "+hz);
                Pilot(1,1,1,1);
                float firstRate=0,steadyRate=0;
                var previous=initial;
                for(int tick=0;tick<hz;tick++)
                {
                    controller.PassageMotion(slip,dt,tick*dt);
                    var current=(Quaternion)Get(controller,"restRotation");
                    steadyRate=Mathf.DeltaAngle(previous.eulerAngles.y,current.eulerAngles.y)/dt;
                    if(tick==0)firstRate=steadyRate;
                    previous=current;
                }
                var turned=(Quaternion)Get(controller,"restRotation");
                float right=Mathf.DeltaAngle(initial.eulerAngles.y,turned.eulerAngles.y);
                float length=boat.HasWorkDeck ? boat.BowLength+boat.SternLength : 4.4f;
                float expected=boat.HasWorkDeck ? 34*Mathf.Pow(4.4f/length,.66f) : tier==1 ? 34 : 32;
                float lockTime=boat.HasWorkDeck ? Mathf.Lerp(.46f,.86f,Mathf.InverseLerp(8,31,length)) : .36f;
                Check(firstRate>=0 && firstRate<.06f*expected && Mathf.Abs(steadyRate-expected)<.14f &&
                    Mathf.Abs(right-expected*(1-.5f*lockTime))<.1f && (yaw==0 || Mathf.Abs(right-yaw)<.08f),
                    $"progressive helm {tier} at {hz} first={firstRate:F2} steady={steadyRate:F2} yaw={right:F2}");
                yaw=right;
                Pilot(1,1,0,0);
                for(int tick=0;tick<hz;tick++)controller.PassageMotion(slip,dt,tick*dt);
                var stopped=(Quaternion)Get(controller,"restRotation");
                Check(turned.Equals(stopped) && Quaternion.Angle(turned,stopped)<.1f &&
                    controller.TransitSpeed==0,$"no steering drift or thrust after key-up {tier} at {hz} (speed {controller.TransitSpeed:F5}, turn {Quaternion.Angle(turned,stopped):F5})");
                Pilot(1,1,0,-1);
                for(int tick=0;tick<hz;tick++)controller.PassageMotion(slip,dt,tick*dt);
                float pivot=Mathf.DeltaAngle(turned.eulerAngles.y,((Quaternion)Get(controller,"restRotation")).eulerAngles.y);
                Check(Mathf.Abs(pivot+right*(boat.HasWorkDeck?.56f:.75f))<.1f &&
                    controller.TransitSpeed==0,"controlled left pivot at rest "+tier+" at "+hz);
                Pilot(1,1,-1,-1);
                for(int tick=0;tick<2*hz;tick++)controller.PassageMotion(slip,dt,tick*dt);
                var reversing=(Quaternion)Get(controller,"restRotation");
                controller.PassageMotion(slip,dt,2);
                var backing=(Quaternion)Get(controller,"restRotation");
                float reverseRate=Mathf.DeltaAngle(reversing.eulerAngles.y,backing.eulerAngles.y)/dt;
                Check(reverseRate<-.85f*expected && reverseRate>-.98f*expected &&
                    controller.TransitSpeed<0,"controlled reverse arc "+tier+" at "+hz);
                Pilot(1,1,0,0);
            }
            Debug.Log($"MOOR handling hull={tier} rated={limit:F2}m/s runup={runUp:F3}s turn={yaw:F1}deg");
            int screws=boat.Storage.propellers;
            boat.Storage.propellers=boat.DriveLimit;
            controller.PlaceMoored(slip,initial);
            Pilot(1,1,1,0);
            for(int tick=0;tick<100;tick++)controller.PassageMotion(slip,1f/60,tick/60f);
            Check(controller.TransitSpeed==boat.SpeedAt(boat.DriveLimit),"full drive bank respects speed cap "+tier);
            CheckOpenWater(boat,controller,slip,initial);
            boat.ClearCourse=clearance;
            Pilot(1,2);
            Check(boat.Driver==0 && boat.Throttle==0 && boat.Rudder==0 && boat.WinchDirection==0 &&
                !boat.AutoDrop && boat.AnchorDown==0,"stepping off controls never orders a drop "+tier);
            for(int tick=0;tick<60;tick++)controller.PassageMotion(slip,1f/60,tick/60f);
            Check(controller.TransitSpeed==0 && boat.AnchorDown==0,"unattended helm brakes without anchoring "+tier);
            boat.Storage.propellers=screws;
            Pilot(1,0);
            var away=b.Rotation*Vector3.back*2;
            controller.PlaceMoored(slip+away,hull.rotation);
            motor.HoldWheel();
            Dock(1);
            Place(motor,-end+1);
        }
        Call(session,"RemovePeer",2);
        Call(session,"PopulationChanged",1);
        Walk(motor,true,60,"last workboat launch");
        var plank=boat.transform.InverseTransformPoint(motor.transform.position);
        var facing=Quaternion.Inverse(boat.transform.rotation)*motor.transform.forward;
        Act(1);
        Check(!p.AtHarbor && b.shipDock==0 && motor.DeckFrame==boat.transform &&
            Vector3.Distance(boat.transform.InverseTransformPoint(motor.transform.position),plank)<.025f &&
            Vector3.Dot(facing,Quaternion.Inverse(boat.transform.rotation)*motor.transform.forward)>.999f,
            "walk-on departure preserves deck position and view");

        for(int i=0;i<180 && boat.WinchDirection<0;i++)Call(session,"UpdateWinch");
        Check(boat.Driver==0 && boat.AnchorDown==0 && boat.Underway==BoatPrefab.AnchorsEnabled &&
            controller.PassageMotion(hull.position,.1f,2)==Vector3.zero,
            "walk-on cast-off waits for a pilot without requiring a second anchor lift");
        motor.RestoreMotion(boat.transform.TransformPoint(boat.HelmSeat),Vector3.zero,0,0,10,hull);
        motor.SetNetworkState(false,true,0);
        Pilot(1,0);
        Pilot(1,1,1,0);
        Check(boat.Driver==1 && Vector3.Dot(controller.PassageMotion(hull.position,.1f,2),
            hull.rotation*Vector3.forward)>0,"walk-on pilot can go ahead immediately");
        Pilot(1,2);

        // Exercise a legacy cargo record and the newer two-axis checkpoint.
        // Only the scratch project's newly allocated, unique key is written.
        var slot="qa.sailing."+Guid.NewGuid().ToString("N");
        var old=JsonUtility.FromJson<BoatPrefab.Hold>(JsonUtility.ToJson(boat.Storage));
        old.charted=false;
        old.routeZ=457;
        PlayerPrefs.SetString(slot+".cargo",JsonUtility.ToJson(old));
        boat.LoadHold(slot);
        Check(hull.position.z==457 && boat.HullTier==BoatPrefab.HullCount && !boat.RecordCourse,
            "legacy northbound checkpoint and purchased hull survive");
        boat.RecordCourse=true;
        controller.PlaceMoored(new Vector3(-35,0,-15),Quaternion.identity);
        boat.CheckpointRoute(-15);
        controller.PlaceMoored(new Vector3(17,0,-15),Quaternion.identity);
        boat.CheckpointRoute(-15);
        controller.PlaceMoored(Vector3.zero,Quaternion.identity);
        boat.LoadHold(slot);
        Check(hull.position.x==17 && hull.position.z==-15 && boat.HullTier==BoatPrefab.HullCount &&
            boat.RecordCourse && boat.Storage.dropLevel==old.dropLevel,
            "lateral-only and southbound travel retain upgrades on reload");
        int recovered=0;
        foreach(var coast in PassageAtlas.Islands)
        {
            var position=controller.ResumeOffshore(coast.centre,hull.rotation);
            if(controller.UnderKeel(position,hull.rotation,out _)>=3 &&
                (coast.centre-position).magnitude<=coast.b*1.4f+40 &&
                controller.ResumeOffshore(position,hull.rotation)==position)recovered++;
        }
        Check(recovered==PassageAtlas.Islands.Length,$"legacy stops clear of {recovered} coasts");
        old.charted=true;
        old.routeX=PassageAtlas.Islands[11].centre.x;
        old.routeZ=PassageAtlas.Islands[11].centre.z;
        var buried=JsonUtility.ToJson(old);
        PlayerPrefs.SetString(slot+".cargo",buried);
        boat.LoadHold(slot);
        Check(controller.UnderKeel(hull.position,hull.rotation,out _)>=3 && boat.RecordCourse &&
            PlayerPrefs.GetString(slot+".cargo")==buried && boat.HullTier==BoatPrefab.HullCount,
            "move stranded checkpoint into water without rewriting the save");
    }

    // Visit two neighbouring sectors and come back after evicting the chart.
    // Positions are synthetic, but clearance, terrain, loot and receipts use
    // the real voyage objects. This only runs in the disposable housing test.
    void CheckOuterRevisit()
    {
        var sea=OceanRenderer.Active;
        var ship=p.Boat;
        var controller=ship.GetComponent<BoatController>();
        var known=new System.Collections.Generic.HashSet<int>();
        int shelf=-1,column=0,tooDeep=0,exposed=0,submerged=0;
        // The finite sea has both open-water wrecks and exposed banks.
        // Exclude reserved trench and beach cells, which have no salvage.
        for(int x=-9;x<=9;x++)
        for(int index=5;index<ReturnCurrent.Sectors-1;index++)
        {
            var bank=OffshoreBank.Sector(sea.FloorSeed,x,index);
            if(!bank.SalvageOpen)continue;
            if(bank.Exposed)exposed++;else submerged++;
            var site=Seafloor.At(sea,bank.wreck.x,bank.wreck.z,0);
            known.Add(bank.shape);
            Check(site.entry?.id==bank.salvage && site.position==bank.wreck+Vector3.up*(sea.Settings.waterLevel-bank.depth) &&
                site.depth>=site.entry.minimumDepth && site.entry.variations[site.variation],"outer salvage "+index);
            if(site.depth>p.DepthLimit)
            {
                long cash=p.Balance;
                Check(!p.CanReach(site.position) && p.SurveySite(site,null,p)==null && p.Balance==cash,
                    "sailing over a deep wreck never grants its salvage "+index);
                tooDeep++;
            }
            if(shelf<0 && bank.depth<=p.DepthLimit && !p.Surveyed(site.Key) &&
                OffshoreBank.Sector(sea.FloorSeed,x,index+1).SalvageOpen)
            {shelf=index;column=x;}
        }
        Check(shelf>=5 && known.Count==OffshoreBank.Shapes,"all bank profiles and reachable starter cache");
        Check(tooDeep>0,"starter equipment still protects the dive limit");
        Check(exposed>0 && submerged>0,"exposed and submerged wreck sectors");
        if(shelf<0)return;
        var sites=new System.Collections.Generic.List<Seafloor.Site>();
        float elapsed=0;
        string claimed=null;
        float speed=ship.SpeedAt(6);
        foreach(int z in new[]{shelf,shelf+1,shelf})
        {
            Call(sea.Discoveries,"Reset",sea);
            var bank=OffshoreBank.Sector(sea.FloorSeed,column,z);
            var bearing=(bank.centre-bank.wreck).normalized;
            var heading=Quaternion.LookRotation(bearing);
            float available=-1;
            float water=sea.Settings.waterLevel;
            Vector3 key=bank.wreck+Vector3.up*(water-bank.depth);
            for(float gap=108;gap>0;gap-=speed/60)
            {
                elapsed+=1f/60;
                var point=bank.wreck-bearing*gap;
                var loaded=OffshoreBank.At(sea.FloorSeed,point);
                if(!loaded.Exists || loaded.centre!=bank.centre)continue;
                if(available<0 && (controller.UnderKeel(bank.centre,heading,out _)<0)==bank.Exposed &&
                    Mathf.Abs(Seafloor.Height(key)-key.y)<.01f)available=elapsed;
            }
            sites.Clear();
            Seafloor.Nearby(sea,key,12,sites);
            Check(available>=0 && available<elapsed && sites.Count==1 && sites[0].entry.id==bank.salvage,
                "cold chart and collision ready before arrival "+z);
            if(sites.Count==0)continue;
            var site=sites[0];
            if(z==shelf)
            {
                if(claimed==null)
                {
                    Check(p.SurveySite(site,null,p)!=null && p.Surveyed(site.Key),"first wreck survey pays");
                    claimed=site.Key;
                }
                else
                {
                    long cash=p.Balance;
                    Check(claimed==site.Key && p.Surveyed(claimed) && p.SurveySite(site,null,p)==null &&
                        p.Balance==cash,"return restores discovery without paying again");
                }
            }
            Debug.Log(FormattableString.Invariant($"BANK VISIT {z} {elapsed:F3} {available:F3} {bank.shape} {site.Key} {p.Surveyed(site.Key)}"));
        }
        float closest=float.PositiveInfinity;
        int visits=0;
        for(int block=8;block<40;block++)
        for(int side=-1;side<=1;side+=2)
        for(int t=0;t<128;t++)
        {
            if(!PassingFleet.TryPassage(sea,block,side,t,390,300,out var traffic))continue;
            var bank=OffshoreBank.At(sea.FloorSeed,traffic.point);
            if(!bank.Exists)continue;
            visits++;
            closest=Mathf.Min(closest,PassageAtlas.Distance(traffic.point));
            if(bank.Exposed)closest=Mathf.Min(closest,bank.BeachDistance(traffic.point));
        }
        Check(visits>1000 && closest>11,$"merchant keel clearance {closest:F1} in {visits} samples");
        var clip=Resources.Load<AudioClip>("DiveSounds/BreakwaterHorn");
        Check(clip && clip.length>2 && clip.loadState!=AudioDataLoadState.Failed,"warning horn imported");
        Debug.Log($"BANK CHART {known.Count} profiles, peak speed {speed}, nearest merchant {closest}, checks {visits}, deep sites {tooDeep}");
    }

    void CheckOpenWater(BoatPrefab boat,BoatController motorBoat,Vector3 origin,Quaternion rotation)
    {
        var sea=OceanRenderer.Active;
        var clear=boat.ClearCourse;
        float throttle=boat.Throttle,turn=boat.Rudder,anchor=boat.AnchorDown;
        float top=boat.SpeedAt(boat.Installed);
        int tier=boat.HullTier;
        boat.SailingSize(out float beam,out float bow,out float aft);
        try
        {
            boat.Rudder=0;
            boat.Throttle=1;
            var dirs=new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back,
                new Vector3(1,0,1).normalized,new Vector3(-1,0,-1).normalized,
                new Vector3(1,0,-1).normalized,new Vector3(-1,0,1).normalized};
            foreach(var dir in dirs)
            {
                int hz=dir.z==0?30:dir.x==0?60:120;
                float dt=1f/hz,peak=0,minimum=top,change=0;
                var start=dir*((ReturnCurrent.Start-9)/ReturnCurrent.Radius(dir));
                motorBoat.PlaceMoored(origin,Quaternion.LookRotation(dir));
                var point=start;
                Vector3 previous=default;
                bool returning=false;
                for(int i=0;i<hz*32;i++)
                {
                    var velocity=motorBoat.PassageMotion(point,dt,i*dt)/dt;
                    float range=ReturnCurrent.Radius(point);
                    if(range>ReturnCurrent.Start)
                    {
                        peak=Mathf.Max(peak,range);
                        minimum=Mathf.Min(minimum,velocity.magnitude);
                        change=Mathf.Max(change,(velocity-previous).magnitude);
                    }
                    if(peak>ReturnCurrent.Start+28 && range<ReturnCurrent.Start-1)
                    {
                        returning=true;
                        break;
                    }
                    previous=velocity;
                    point+=velocity*dt;
                }
                Debug.Log(FormattableString.Invariant($"TIDAL {tier} hz={hz} dir={dir} peak={peak:F2} min={minimum:F3} change={change:F4} return={returning}"));
                Check(returning && peak<ReturnCurrent.ChartExtent-50 && change<top*dt*3.5f &&
                    minimum>top*.045f,"smooth full power return "+tier+" "+dir);
                if(BoatPrefab.AnchorsEnabled)
                {
                    boat.AnchorDown=1;
                    Check(motorBoat.PassageMotion(point,dt,0)==Vector3.zero,"anchor holds in current "+tier);
                    boat.AnchorDown=0;
                }
                else
                {
                    int pilot=boat.Driver;
                    boat.Driver=0;
                    var offshore=dir*((ReturnCurrent.Start+42)/ReturnCurrent.Radius(dir));
                    for(int frame=0;frame<hz*2 && motorBoat.TransitSpeed>0;frame++)
                        offshore+=motorBoat.PassageMotion(offshore,dt,frame*dt);
                    boat.Underway=false;
                    Check(motorBoat.TransitSpeed==0 && boat.AtRest && boat.AnchorDown==0 &&
                        motorBoat.PassageMotion(offshore,dt,0)==Vector3.zero,"stopped hull holds in current "+tier);
                    boat.Driver=pilot;
                    boat.Underway=true;
                }
            }

            // An actual powered bow into a rotated pier face, then glancing along it.
            var wall=Quaternion.Euler(0,37,0);
            boat.ClearCourse=(_,at,_)=>Vector3.Dot(at,wall*Vector3.forward)>0 ?
                new HullContact(wall*Vector3.back,true):default;
            var facing=wall*Vector3.forward;
            var pos=-facing*7;
            motorBoat.PlaceMoored(origin,wall);
            bool deflected=false;
            for(int i=0;i<180;i++)
            {
                var move=motorBoat.PassageMotion(pos,1f/60,i/60f);
                if(Vector3.Dot(move,facing)<-.001f)deflected=true;
                pos+=move;
            }
            Check(deflected && Vector3.Dot(pos,facing)<=0,"fender cushions the bow "+tier);
            pos=-facing*2;
            motorBoat.PlaceMoored(origin,wall*Quaternion.Euler(0,64,0));
            for(int i=0;i<180;i++)pos+=motorBoat.PassageMotion(pos,1f/60,i/60f);
            Check(Vector3.Dot(pos,wall*Vector3.right)>top && Vector3.Dot(pos,facing)<=0,"glancing pier slide "+tier);
            // Cast off parallel to a rotated pier, then back away the other way.
            // A steady rudder must keep gaining angle with both ends clear.
            float IntoPier(Vector3 at,Quaternion heading)
            {
                float dot=Vector3.Dot(heading*Vector3.forward,facing);
                return Vector3.Dot(at,facing)+beam+Mathf.Max(dot*bow,-dot*aft);
            }
            boat.ClearCourse=(_,at,q)=>IntoPier(at,q)>0?new HullContact(-facing,true):default;
            foreach(int direction in new[]{1,-1})
            {
                var angle=wall*Quaternion.Euler(0,90,0);
                motorBoat.PlaceMoored(origin,angle);
                pos=-facing*(beam+.03f);
                boat.Throttle=boat.Rudder=direction;
                bool safe=true;
                for(int i=0;i<30;i++)
                {
                    var move=motorBoat.PassageMotion(pos,.02f,i*.02f);
                    var heading=(Quaternion)Get(motorBoat,"restRotation");
                    pos+=move;
                    safe&=IntoPier(pos,heading)<.0001f && move.magnitude<.02f*(top+3) &&
                        direction*Mathf.DeltaAngle(angle.eulerAngles.y,heading.eulerAngles.y)>.0001f;
                    angle=heading;
                }
                Check(safe,$"continuous cast off beside timber {tier} direction {direction}");
            }
            boat.Throttle=1;
            boat.Rudder=0;
            boat.ClearCourse=null;
            // Open ocean sectors keep underwater salvage. Find a real exposed
            // shoreline before testing the physical stop and reverse.
            var bank=default(OffshoreBank);
            for(int candidate=0;candidate<2304;candidate++)
            {
                int slot=(tier*131+candidate)%2304;
                bank=OffshoreBank.Sector(sea.FloorSeed,slot%48-24,slot/48-24);
                if(bank.Exposed)break;
            }
            Check(bank.Exposed,"exposed bank for "+tier);
            var wreck=Seafloor.At(sea,bank.wreck.x,bank.wreck.z,0);
            Check(wreck.entry?.id==bank.salvage && Mathf.Abs(Seafloor.Height(bank.wreck)+bank.depth-sea.Settings.waterLevel)<.01f,
                "charted wreck fits bank "+tier);
            var toward=(bank.centre-bank.wreck).normalized;
            var bearing=Quaternion.LookRotation(toward);
            motorBoat.PlaceMoored(origin,bearing);
            var atSea=bank.wreck-toward*bow;
            for(int i=0;i<900;i++)atSea+=motorBoat.PassageMotion(atSea,1f/60,i/60f);
            float room=motorBoat.UnderKeel(atSea,bearing,out _);
            boat.Throttle=-1;
            var before=atSea;
            for(int i=0;i<180;i++)atSea+=motorBoat.PassageMotion(atSea,1f/60,i/60f);
            Check(room>=0 && room<2 && Vector3.Dot(before-atSea,toward)>1,
                $"ground on reef and reverse {tier} room={room} backing={Vector3.Dot(before-atSea,toward)}");
            int clearLandings=0;
            for(int j=0;j<PassageAtlas.NewIslands;j++)
            {
                ref readonly var island=ref PassageAtlas.Islands[j];
                var coastYaw=island.Rotation;
                var along=coastYaw*Vector3.forward;
                var centre=island.centre;
                float high=island.b*1.35f+bow+10,low=0;
                for(int sample=0;sample<16;sample++)
                {
                    float gap=(low+high)*.5f;
                    if(motorBoat.UnderKeel(centre-along*gap,coastYaw,out _)>0)high=gap;
                    else low=gap;
                }
                var gate=centre-along*high;
                motorBoat.PlaceMoored(gate,coastYaw);
                boat.Throttle=1;
                var test=gate-along*2;
                for(int t=0;t<210;t++)test+=motorBoat.PassageMotion(test,1f/60,t/60f);
                float water=motorBoat.UnderKeel(test,coastYaw,out _);
                boat.Throttle=-1;
                var stop=test;
                for(int t=0;t<135;t++)test+=motorBoat.PassageMotion(test,1f/60,t/60f);
                if(water>=0 && water<1.5f && Vector3.Dot(stop-test,along)>1)clearLandings++;
                else Check(false,$"shore {j} hull {tier} clearance={water} backing={Vector3.Dot(stop-test,along)}");
            }
            Debug.Log($"ISLAND HULL {tier} {clearLandings}/{PassageAtlas.NewIslands}");
            var outbound=Vector3.forward*5;
            boat.Throttle=1;
            motorBoat.PlaceMoored(origin,Quaternion.identity);
            for(int i=0;i<6*60;i++)outbound+=motorBoat.PassageMotion(outbound,1f/60,i/60f);
            Check(outbound.z>Seafloor.ShelfCenter(sea.FloorSeed,0,0)+5,"sail past the basic suit stop "+tier);
        }
        finally
        {
            motorBoat.PlaceMoored(origin,rotation);
            boat.Throttle=throttle;
            boat.Rudder=turn;
            boat.AnchorDown=anchor;
            boat.ClearCourse=clear;
            motor.HoldWheel();
        }
    }

    // Use the real steering path without relying on whether this random
    // world has already streamed a particular arch into the physics scene.
    void CheckRockPassages(BoatPrefab boat,BoatController controller,Vector3 slip,Quaternion initial)
    {
        var sea=OceanRenderer.Active;
        var saved=sea.vault;
        float stroke=boat.Stroke,throttle=boat.Throttle,rudder=boat.Rudder;
        bool manual=boat.Manual;
        var centre=new Vector3(93,0,56);
        var site=new FarSound{teeth=centre,revision=1};
        boat.SailingSize(out float beam,out float bow,out float aft);
        void Face(Vector3 axis)
        {
            site.quay=centre-axis*72+new Vector3(11.774f,.7f,1.384f);
            controller.PlaceMoored(slip,Quaternion.LookRotation(axis));
        }
        try
        {
            sea.vault=new TideVault{sound=site};
            boat.Rudder=0;
            boat.Throttle=1;
            boat.Manual=false;
            Face(Vector3.forward);
            var approach=site.Stack(2)-Vector3.forward*(bow+1.94f);
            for(int i=0;i<30;i++)approach+=controller.PassageMotion(approach,1f/30,i/30f);
            Check(controller.TransitSpeed==0 && site.Stack(2).z-approach.z>bow+1.58f,
                "guided passage stops before the outer rock "+boat.HullTier);

            boat.Manual=true;
            var along=Quaternion.Euler(0,-60,0)*Vector3.forward;
            for(int k=0;k<3;k++)
            {
                Face(along);
                var rock=site.Stack(k);
                var start=rock-along*(bow+2.6f);
                var point=start;
                for(int i=0;i<60;i++)point+=controller.PassageMotion(point,1f/30,i/30f);
                Check(controller.TransitSpeed==0 && Vector3.Dot(point-start,along)>.1f &&
                    Vector3.Dot(rock-point,along)>bow+1.58f,"bow stops at rotated stack "+k+" hull "+boat.HullTier);
                boat.Throttle=-1;
                Check(Vector3.Dot(controller.PassageMotion(point,1f/30,2),along)<0,"can reverse clear "+k+" hull "+boat.HullTier);
                boat.Throttle=1;
            }
            Face(along);
            var tight=centre-along*(bow+1.70f);
            boat.Throttle=-1;
            Check(Vector3.Dot(controller.PassageMotion(tight,1f/60,0),along)<0,
                "reverse from a close saved position "+boat.HullTier);
            var stern=centre+along*(aft+2.6f);
            for(int i=0;i<60;i++)stern+=controller.PassageMotion(stern,1f/30,i/30f);
            float distance=Vector3.Dot(stern-centre,along)-aft;
            Check(controller.TransitSpeed==0 && distance>1.58f && distance<2.5f,
                "stern stops when reversing at the stack "+boat.HullTier);
            boat.Throttle=1;
            for(int cut=0;cut<2;cut++)
            {
                Face(along);
                var gap=site.Gap(cut);
                var point=gap-along*(bow+3);
                for(int i=0;i<600 && Vector3.Dot(point-gap,along)<aft+3;i++)
                    point+=controller.PassageMotion(point,1f/60,i/60f);
                Check(Vector3.Dot(point-gap,along)>aft+2,
                    $"sail through {PilotSketch.Passes[cut]} hull {boat.HullTier} at {point-gap}");
            }
            Face(along);
            var near=centre+site.Beam*(4.32f+beam)-along*bow;
            boat.Throttle=0;
            boat.Rudder=-1;
            for(int i=0;i<30;i++)controller.PassageMotion(near,1f/30,i/30f);
            Check(Quaternion.Angle((Quaternion)Get(controller,"restRotation"),Quaternion.LookRotation(along))<2,
                "turn cannot sweep bow into rock "+boat.HullTier);
        }
        finally
        {
            sea.vault=saved;
            boat.Manual=manual;
            boat.Stroke=stroke;
            boat.Throttle=throttle;
            boat.Rudder=rudder;
            controller.PlaceMoored(slip,initial);
        }
    }

    void CheckHelmPacket()
    {
        var test=new WorldState {
            boatRotation=Quaternion.identity, driver=23, rudder=-127, throttle=120, stroke=254,winchFlags=192,
            twoBoats=true,second=new VesselState{boatRotation=Quaternion.identity,driver=31,throttle=-110,rudder=11,stroke=9},
            dive=new CoopSession.DiveState{pearls=Array.Empty<Vector3>()},
            divers=new[]{new DiverPose{id=1,health=100,oxygen=90}},
            fish=Array.Empty<FishSchool.FishPose>(),drops=Array.Empty<FishSchool.DropPose>() };
        var bytes=SteamWorld.Pack(SteamWorld.Encode(test));
        var decoded=SteamWorld.Decode(bytes,bytes.Length);
        Check(decoded.driver==23 && decoded.throttle==120 && decoded.rudder==-127 &&
            decoded.winchFlags==192 && decoded.stroke==254 && decoded.second.driver==31 &&
            decoded.second.throttle==-110 && decoded.second.rudder==11 && decoded.second.stroke==9,
            "signed two-vessel helm snapshots and stroke timing survive Steam packet round trip");
        bytes=SteamWorld.Movement(new CoopInput{holdingMenu=true});
        Check(SteamWorld.Movement(bytes,bytes.Length).holdingMenu,"menu hold retained in compact movement stream");
    }
}
#endif
