#if UNITY_EDITOR
using System;
using System.Linq;
using BelowTheSurface.Boats;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class HousingCheck
{
    // -quayRoute -boardingCrew in the isolated HousingCheck scene. Each trial
    // restores a starting point only. All takeoffs, crossings and landings use
    // the real motors, fitted pier, rails, water sampler and deck colliders.
    void VerifyDockJumps()
    {
        var boat=p.Boat;
        var origin=boat.PassagePoint;
        var slot="qa.boarding.hold."+Guid.NewGuid().ToString("N");
        boat.LoadHold(slot);
        boat.PassagePoint=origin;
        var controller=boat.GetComponent<BoatController>();
        var hull=boat.GetComponent<Rigidbody>();
        var crew=Get(session,"primary");
        var diver=Get(peer,"Diver");
        var use=motor.GetComponent<DiveInteraction>();
        var vitals=motor.GetComponent<PlayerVitals>();
        bool motion=Environment.GetCommandLineArgs().Contains("-boardingMotion");
        Vector3 Feet()=>b.Local(motor.transform.position);
        Vector3 Plank()=>boat.transform.InverseTransformPoint(motor.transform.position);
        bool Aboard()=>boat.OnMooredDeck(motor) && p.AtHarbor && !motor.Aboard;
        void Step(int hz,float speed,float angle,bool jump=false)=>
            motor.StepNetworkInput(Vector2.up*speed,0,b.heading+angle,13,jump,1f/hz);

        void DockJump(int tier,int hz,float offset,float launch)
        {
            string label=$"BOARD hull {tier} dock {hz} Hz";
            int revision=motor.BoardingRevision;
            float end=18.38f+b.pierDepth;
            float angle=180+Mathf.Atan2(offset,4.6f)*Mathf.Rad2Deg;
            motor.RestoreMotion(b.World(new Vector3(offset,.19f,1.3f-end)),Vector3.zero,0,0,10,null);
            motor.SetNetworkState(false,true,0);
            Physics.SyncTransforms();
            for(int i=0;i<hz && -Feet().z<end+launch;i++)Step(hz,1,angle);
            var takeoff=Feet();
            float rise=0;
            bool dry=true;
            for(int i=0;i<hz*2;i++)
            {
                var before=Feet();
                Step(hz,-before.z<end+2.86f?1:0,angle,i==0);
                dry&=!motor.IsSwimming && Vector3.Distance(before,Feet())<.58f;
                rise=Mathf.Max(rise,Feet().y-takeoff.y);
            }
            Check(dry && rise>.7f && Aboard() && motor.BoardingRevision==revision,
                $"{label} jumped {rise:F2} m from {takeoff} to deck {Plank()} dry {dry} grounded {motor.IsGrounded}");
            var from=Feet();
            float hop=0;
            for(int i=0;i<hz;i++)
            {
                Step(hz,0,angle,i==0);
                hop=Mathf.Max(hop,Feet().y-from.y);
            }
            Check(hop>.7f && Aboard() && Vector3.Distance(from,Feet())<.18f,
                $"{label} second jump {hop:F2} m drift {Vector3.Distance(from,Feet()):F3} m");
            for(int i=0;i<hz*3;i++)
            {
                Step(hz,-Feet().z>end-.6f?.59f:0,0);
                dry&=!motor.IsSwimming;
                if(-Feet().z<end-.55f && motor.IsGrounded)break;
            }
            Check(dry && -Feet().z<end-.55f && Feet().y>.07f && motor.IsGrounded && motor.BoardingRevision==revision,
                $"{label} walked back over seam to {Feet()}");
        }

        void Approach(int side,float depth,Vector3? start=null)
        {
            var swimmer=start??boat.RescuePoint(side);
            swimmer.y=p.SeaLevel-depth;
            motor.RestoreMotion(swimmer,Vector3.zero,0,10,10,null);
            motor.SetNetworkState(true,false,0);
            Physics.SyncTransforms();
            Step(60,0,0);
            vitals.ApplyNetworkState(vitals.Oxygen,Mathf.Max(0,p.SeaLevel-motor.View.position.y));
        }

        void Pursuit(Vector3? bearing=null)
        {
            var watch=((Array)Get(session,"watches")).GetValue(0);
            Set(diver,"zone",0);
            Set(diver,"suspicion",1f);
            Set(diver,"unseenFor",0f);
            Set(diver,"alarm",(byte)255);
            var forward=bearing??Vector3.forward;
            Set(watch,"pose",new GuardianPose{position=motor.View.position-forward*12,forward=forward});
            Call(session,"AdvanceGuardian",0,Time.time,.05f);
            Check(vitals.HeadUnderwater && ((GuardianPose)Get(watch,"pose")).phase==GuardianAttack.Pursue,
                "BOARD pursuit active before swim step");
        }

        void FinishClimb(Action<float> swell=null)
        {
            bool old=motor.ServerControlled;
            try
            {
                motor.ServerControlled=true;
                motor.HoldClimb(true);
                // Drive the existing time-based climb without waiting in
                // real time or assigning the final position ourselves.
                for(int i=1;i<=20;i++)
                {
                    swell?.Invoke(i/20f);
                    Set(motor,"climbTime",Time.time-motor.ClimbSeconds*(i/20f)-.001f);
                    Call(motor,"AdvanceClimb");
                }
            }
            finally { motor.ServerControlled=old; }
            for(int i=0;i<60;i++)Step(60,0,0);
        }

        // Apply the same repeatable bob, roll, yaw and translation to each
        // rigidbody. Measure drift against a plank, not the world origin.
        void Swim(int tier,int side=1,bool moving=false,bool chase=false)
        {
            string label=$"BOARD hull {tier} "+(p.AtHarbor?"water":moving?"moving":"stationary");
            Vector3 slip=hull.position;
            Quaternion heading=hull.rotation;
            void Swell(float phase)
            {
                float wave=Mathf.Sin(phase*2*Mathf.PI);
                controller.PlaceMoored(slip+(Vector3.up*.16f+heading*Vector3.forward*.32f)*wave,
                    heading*Quaternion.Euler(wave,4*wave,2*wave));
                Physics.SyncTransforms();
            }
            Approach(side,chase?1.93f:1.1f);
            if(chase)Pursuit();
            var start=Plank();
            bool swimming=motor.IsSwimming;
            int revision=motor.BoardingRevision;
            use.Climb();
            bool caught=motor.Climbing;
            if(chase)
            {
                Set(diver,"zone",-1);
                Set(diver,"alarm",(byte)0);
                Set(diver,"suspicion",0f);
                vitals.ApplyNetworkState(vitals.Oxygen,0);
            }
            if(caught)FinishClimb(moving?Swell:null);
            bool landed=p.AtHarbor?Aboard():motor.OnDeck && motor.DeckFrame==boat.transform;
            Check(swimming && caught && landed && motor.BoardingRevision==revision+1,
                $"{label} {start} swimming {swimming} grip {caught} finish {Plank()} grounded {motor.IsGrounded}");
            if(!moving || !landed)return;
            var plank=Plank();
            var planted=new System.Collections.Generic.List<string>{"[0,0,0]"};
            string Sample(Vector3 delta)
            {
                var v=Quaternion.Inverse(boat.transform.rotation)*delta;
                return FormattableString.Invariant($"[{v.x:F6},{v.y:F6},{v.z:F6}]");
            }
            float rise=0,drift=0;
            bool kept=true;
            for(int i=1;i<=90;i++)
            {
                Swell(i/90f);
                Step(60,0,0,i<=80);
                var delta=boat.transform.TransformVector(Plank()-plank);
                rise=Mathf.Max(rise,Vector3.Dot(delta,boat.transform.up));
                drift=Mathf.Max(drift,Vector3.ProjectOnPlane(delta,boat.transform.up).magnitude);
                kept&=motor.DeckFrame==boat.transform;
                if(motor.OnDeck && motor.IsGrounded)planted.Add(Sample(delta));
            }
            var landing=Sample(boat.transform.TransformVector(Plank()-plank));
            Debug.Log("DECK SAMPLE "+tier+" {\"planted\":["+string.Join(",",planted)+
                "],\"aim\":[0,0,0],\"landing\":"+landing+",\"slip_m\":0.04,\"miss_m\":0.1}");
            Check(kept && motor.OnDeck && rise>.7f && drift<.18f,
                $"{label} held jump {rise:F2} m lateral drift {drift:F3} m frame {kept}");
        }

        void RoundTrip(int tier)
        {
            void Pilot(int cmd)=>Call(session,"PilotCommand",1,peer,new CoopInput{slot=cmd});
            Call(session,"BoardAtPier",peer);
            if(boat.Driver==1)Pilot(2);
            Call(session,"UpdateWinch");
            Check(!p.AtHarbor && motor.DeckFrame==boat.transform && !motor.HelmInput && boat.AtRest,
                $"BOARD hull {tier} walk-on departure");
            if(p.AtHarbor)return;
            Swim(tier,-1,false,tier==3);
            boat.Underway=true;
            Swim(tier,1,true);
            boat.Underway=false;
            if(tier is 1 or 3 or 18)
            {
                Approach(1,1.1f);
                use.Climb();
                bool interrupted=motor.Climbing;
                motor.GetComponent<PlayerDeathController>().Respawn();
                Check(interrupted && motor.enabled && motor.GetComponent<CharacterController>().enabled &&
                    !motor.IsSwimming && !motor.Climbing && !motor.Aboard && motor.Velocity==Vector3.zero && motor.FallSpeed==0,
                    $"BOARD hull {tier} respawn clears interrupted climb");
                Swim(tier);
            }
            motor.RestoreMotion(boat.transform.TransformPoint(boat.HelmSeat),Vector3.zero,0,0,10,hull);
            motor.SetNetworkState(false,true,0);
            Pilot(0);
            Call(session,"UpdateWinch");
            Pilot(4);
            for(int i=0;i<320 && (float)Get(crew,"approachDuration")>0;i++)Call(session,"DockingStep",crew,1f/60);
            Check(p.AtHarbor && !motor.HelmInput && !motor.Aboard && !boat.Berthing && motor.IsGrounded,
                $"BOARD hull {tier} dock released controls");
            if(!p.AtHarbor)return;
            if(tier is 1 or 3 or 18)
            {
                var point=hull.position;
                var rotation=hull.rotation;
                var passage=boat.PassagePoint;
                boat.SaveHold();
                boat.LoadHold(slot);
                controller.PlaceMoored(point,rotation);
                boat.PassagePoint=passage;
                Check(boat.HullTier==tier,$"BOARD hull {tier} reload refit");
            }
            DockJump(tier,60,-.39f,-.32f);
        }

        // The real client prediction path on an isolated host
        // consumes a synthetic keyboard, with no socket attached.
        void KeyboardCrossing()
        {
            if(Get(session,"socket")!=null)throw new InvalidOperationException("Expected an offline host");
            var settings=InputSystem.settings;
            var focus=settings.backgroundBehavior;
            var routing=settings.editorInputBehaviorInPlayMode;
            Keyboard keyboard=null;
            try
            {
                // A headless editor normally swaps editor buffers without
                // advancing the player's frame counter for key-down edges.
                settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard=InputSystem.AddDevice<Keyboard>();
                Set(session,"placed",true);
                int forward=0,edges=0;
                void Press(params Key[] keys)
                {
                    // Use a fresh input update for each tick even though this
                    // batch fixture runs all ticks within one Unity frame.
                    InputSystem.Update();
                    keyboard.MakeCurrent();
                    InputState.Change(keyboard,new KeyboardState(keys));
                    if(keyboard.wKey.wasPressedThisFrame)forward++;
                    if(keyboard.spaceKey.wasPressedThisFrame)edges++;
                    Set(session,"nextInput",Time.unscaledTime);
                    Call(session,"UpdatePredictedMovement",true,keyboard);
                }
                float end=18.38f+b.pierDepth;
                motor.RestoreMotion(b.World(new Vector3(0,.19f,1.3f-end)),Vector3.zero,0,0,10,null);
                motor.SetNetworkState(false,true,0);
                motor.RestoreLook(Quaternion.Euler(0,b.heading+180,0),13);
                Physics.SyncTransforms();
                Press();
                for(int i=0;i<30 && -Feet().z<end-.13f;i++)Press(Key.W);
                float y=Feet().y,rise=0;
                for(int i=0;i<45;i++)
                {
                    if(-Feet().z<end+2.86f)Press(Key.W,Key.Space);
                    else Press(Key.Space);
                    rise=Mathf.Max(rise,Feet().y-y);
                }
                Check(forward==1 && edges==1 && rise>.7f && Aboard(),
                    $"BOARD keyboard W ({forward} presses) and held Space ({edges} presses) jumped {rise:F2} m to {Plank()}");
                Press();
                // A late midair tap must not become another jump on contact.
                for(int i=0;i<60;i++)Step(60,0,0,i==0 || i==33);
                Check(Aboard() && motor.JumpAge>1,"BOARD midair tap cannot bounce off the landing");
            }
            finally
            {
                if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode=routing;
                settings.backgroundBehavior=focus;
            }
        }

        void RelicReturn()
        {
            // Stage the unlocked suit and the boat over the nearest kelp. From
            // here the diver swims both ways without a position correction.
            Call(session,"BoardAtPier",peer);
            if(boat.Driver==1)Call(session,"PilotCommand",1,peer,new CoopInput{slot=2});
            Call(session,"UpdateWinch");
            var site=((LegendGrounds[])Get(session,"grounds"))[0];
            string id="qa.relic.return."+Guid.NewGuid().ToString("N");
            p.Load(id);
            p.EquipSuit(p.Catalog.suits[site.hunt.tier-2].id);
            motor.GetComponent<PlayerHealth>().Revive();
            var prize=site.prizes[0];
            var kelp=site.shelters[0];
            var route=Vector3.ProjectOnPlane(kelp-prize,Vector3.up).normalized;
            controller.PlaceMoored(hull.position,Quaternion.LookRotation(Vector3.Cross(Vector3.up,route)));
            var shift=Vector3.ProjectOnPlane(kelp-boat.RescuePoint(1),Vector3.up);
            controller.PlaceMoored(hull.position+shift,hull.rotation);
            Approach(1,1.1f,prize);
            Check(!p.AtHarbor && p.CanHunt(site.hunt) && p.Relics==0 && motor.IsSwimming,
                $"BOARD relic dive staged over {prize} with suit {p.Suit.tier}");
            const float dt=1f/30;
            float Gap()=>Vector3.Distance(prize,motor.View.position);
            void Stroke(float vertical,Vector2 move=default)
            {
                motor.StepNetworkInput(move,vertical,0,0,false,dt);
                vitals.ApplyNetworkState(vitals.Oxygen,Mathf.Max(0,p.SeaLevel-motor.View.position.y));
            }
            void Sense(float seconds)
            {
                int zone=vitals.HeadUnderwater?(int)Call(session,"HuntZone",diver,motor.View.position):-1;
                var eye=motor.View.position;
                bool covered=zone>=0 && (bool)Call(session,"InCanopy",zone,eye,
                    LegendGrounds.Grove(OceanRenderer.Active,LegendGrounds.CellOf(eye)),(bool)Get(diver,"concealed"));
                Call(session,"Sense",diver,zone,covered,seconds);
            }
            for(int i=0;i<600 && Gap()>LegendGrounds.Grab+.42f;i++)Stroke(-1);
            Sense(.5f);
            Check(Gap()>LegendGrounds.Grab && Gap()<3 && p.Relics==0,
                $"BOARD relic failed reach from {Gap():F2} m gives no prize");
            for(int i=0;i<30 && Gap()>1.28f;i++)Stroke(-1);
            for(int i=0;i<16;i++)Stroke(0);
            Pursuit(route);
            Sense(.5f);
            long bit=site.hunt.Bit(0);
            Check(Gap()<=LegendGrounds.Grab && (byte)Get(diver,"alarm")==255 && p.Relics==bit,
                $"BOARD relic earned in pursuit at {Gap():F2} m, ledger {p.Relics}");
            int ticks=0;
            for(int i=0;i<150;i++)
            {
                var toward=Vector3.ClampMagnitude((kelp-motor.View.position)*.8f,1);
                Stroke(toward.y,new Vector2(toward.x,toward.z));
                Sense(dt);
                Call(session,"AdvanceGuardian",0,Time.time+(++ticks)*dt,dt);
            }
            Check((bool)Get(diver,"concealed") && (byte)Get(diver,"alarm")==253 && !motor.InGuardianAttack,
                $"BOARD relic escaped pursuit under kelp, gap {Vector3.Distance(motor.View.position,kelp):F2} m");
            while(ticks<600 && motor.transform.position.y<p.SeaLevel-1.45f)
            {
                Stroke(1);
                Sense(dt);
                Call(session,"AdvanceGuardian",0,Time.time+(++ticks)*dt,dt);
            }
            use.Climb();
            bool caught=motor.Climbing;
            if(caught)FinishClimb();
            Check(caught && motor.OnDeck && motor.DeckFrame==boat.transform && p.Relics==bit,
                $"BOARD relic escaped in {ticks*dt:F2} s and climbed at {Plank()} grip {caught}");
            p.Load(id);
            Check(p.Relics==bit,"BOARD relic permanently banked once after profile reload");
        }

        for(int tier=1;tier<=BoatPrefab.HullCount;tier++)
        {
            if(tier>1)Check(boat.TryUpgradeHull(tier),"boarding refit "+tier);
            Call(session,"SizePier",b,boat);
            Call(session,"HarborArt");
            Physics.SyncTransforms();
            Call(OceanRenderer.Active,"ApplySettings");
            Call(controller,"FixedUpdate");
            DockJump(tier,30,0,-.13f);
            DockJump(tier,120,.24f,.2f);
            Swim(tier);
            if(motion)RoundTrip(tier);
        }
        if(motion)
        {
            KeyboardCrossing();
            RelicReturn();
        }
    }
}
#endif
