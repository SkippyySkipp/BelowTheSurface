using UnityEngine;
using static UnityEngine.Mathf;
using Motion = BelowTheSurface.Player.DiveInteraction.Motion;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        private Vector3 remoteVelocity;
        private Vector2 direction = Vector2.up;
        private float remoteFall, air, land, run, turn, previousYaw, previousFall;
        private float swimPhase, kickPhase, strokePower, work, pull, lastYawTime;
        private float helmEyeLift;
        private bool wasAirborne, wasClimbing, occluded;
        private Transform hood;
        private Renderer chest;
        private Vector3 deckShift;
        private Quaternion workFacing = Quaternion.identity;
        private int lastWork;
        private bool HandsBusy => servicing || movement.HasPanel || movement.Carried || movement.Carrying || handlingSeal || movement.Struggling || movement.Climbing || work > .05f || Treating;
        private float Age => Time.time - actionStart;
        private bool Treating => motion == Motion.Treat && Age < TreatmentSeconds && kit;
        private static float Ease(float start, float end, float t) =>
            SmoothStep(0, 1, InverseLerp(start, end, t));
        private static float Pulse(float a, float b, float c, float d, float time) =>
            Ease(a,b,time) * (1 - Ease(c,d,time));

        internal void SetVisualVelocity(Vector3 velocity, float fall)
        {
            remoteVelocity = velocity;
            remoteFall = fall;
        }

        private void AnimateDiver(float dt)
        {
            if (!hood)
            {
                hood = harness.Find("Hood");
                chest = harness.GetComponent<Renderer>();
            }
            bool climbing = movement.Climbing;
            bool floating = movement.IsSwimming && !climbing;
            bool jumping = !movement.IsGrounded && !floating && !climbing;
            float fall = movement.RemoteAvatar ? remoteFall : movement.FallSpeed;
            Vector3 speed = transform.InverseTransformDirection(movement.RemoteAvatar ? remoteVelocity : movement.Velocity);
            var planar = new Vector2(speed.x, speed.z);
            float travel = planar.magnitude;
            if (travel > .09f)
                direction = Vector2.Lerp(direction, planar / travel, 1 - Exp(-16 * dt));
            float pace = Clamp01(travel / 4.2f);
            if (floating) pace = Clamp01(Max(movement.MovementAmount, speed.magnitude / 3.2f));
            if (movement.IsGrounded && (wasAirborne || wasClimbing))
                land = wasClimbing ? .62f : Clamp01(-previousFall / 7f);
            wasAirborne = jumping;
            wasClimbing = climbing;
            previousFall = fall;
            float yaw = transform.eulerAngles.y + rideYaw;
            float rate = lastYawTime > 0 ? DeltaAngle(previousYaw,yaw) / Max(.001f,dt) : 0;
            lastYawTime = Time.time;
            previousYaw = yaw;
            turn = Lerp(turn, Clamp(rate / 210, -1, 1), 1 - Exp(-8 * dt));
            land = MoveTowards(land,0,dt*3.3f);
            air = MoveTowards(air,jumping ? 1 : 0,dt*7);
            swim = MoveTowards(swim,floating ? 1 : 0,dt*(climbing ? 6 : 3.6f));
            stride = MoveTowards(stride, climbing ? 0 : pace, dt*5);
            run = Ease(.50f,.94f,stride);
            phase = Repeat(phase + dt * walkFrequency * Lerp(.74f,1.61f,stride), 2*PI);
            float strokeStep = dt * swimFrequency * Lerp(.37f,1.1f,stride);
            swimPhase = Repeat(swimPhase + strokeStep,2*PI);
            kickPhase = Repeat(kickPhase + strokeStep*1.65f,2*PI);
            strokePower = Lerp(.22f,1,stride);
            float pitch = DeltaAngle(0, view.localEulerAngles.x);
            float breath = Sin(Time.time*1.88f);
            float sway = Sin(Time.time*.93f);
            int job = climbing ? 0 : movement.DeckWork;
            if (job != 0) lastWork = job;
            work = MoveTowards(work,job != 0 ? 1 : 0,dt*4.2f);
            float task = SmoothStep(0,1,work);
            var boat = profile.Boat;
            bool crank = Abs(lastWork)==1 && boat && boat.Windlass;
            float squat = 0;
            if (job != 0 && boat)
            {
                // Shift weight over the tool without changing network position or hull collision.
                Vector3 station = crank ? boat.Windlass.TransformPoint(new Vector3(boat.HandleLocal.x,0,0))
                    : Boats.RescueLine.Lead(boat);
                Vector3 aim = Vector3.ProjectOnPlane(station-(transform.position+RenderOffset),Vector3.up);
                workFacing = aim.sqrMagnitude > .01f ? Quaternion.LookRotation(aim) : transform.rotation;
                deckShift = aim - workFacing * new Vector3(crank ? .195f : 0,0,crank ? .57f : .715f);
            }
            if (crank && task > 0)
            {
                Vector3 handle = boat.Windlass.TransformPoint(boat.HandleLocal);
                squat = Clamp01((.81f - (handle.y-(transform.position.y+RenderOffset.y)))/.41f);
            }
            pull = Repeat(pull + dt*1.12f,1);
            float walk = (1-swim)*(1-air)*(1-task);
            float gait = Ease(.005f,.45f,stride)*walk;
            float lean = swim * Lerp(24,swimLean,stride) + (movement.Injured ? 9 : 0);
            if (ThirdPerson) lean += swim * Clamp(pitch*.66f,-47,52) * strokePower;
            float lift = -Cos(2*phase)*bodyBob*(.65f+run)*gait;
            float grab = motion == Motion.Grab ? Pulse(0,.31f,.4f,.83f,Age)*(1-swim)*(1-task) : 0;
            if (grab>0 && liftFrame)
                grab *= InverseLerp(1.4f,.19f,liftFrame.TransformPoint(liftPoint).y-transform.position.y);
            float brace = 0, knee = 0;
            if (climbing)
            {
                brace = Pulse(.21f,.47f,.66f,.97f,movement.ClimbPhase);
                knee = Pulse(.38f,.63f,.75f,.98f,movement.ClimbPhase);
            }
            float compress = .12f*land + .31f*grab + task*(crank ? .14f+.13f*squat : .12f);
            float drop = compress + .026f*gait + .036f*run*gait + .008f;
            body.localScale = Vector3.one*bodyScale;
            body.localRotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.Inverse(transform.rotation)*workFacing,task) *
                Quaternion.Euler(lean,0,-turn*stride*4 + swim*Sin(swimPhase)*6*strokePower);
            if (movement.Carried && ThirdPerson)
                body.localRotation = Quaternion.Euler(75+9*swim,swim*18,67*(1-swim));
            if (movement.InGuardianAttack)
            {
                var pose=movement.BitePose;
                float roll=GuardianLean(out float flail,out float weight);
                float cast=pose.phase==Ocean.GuardianAttack.Throw ? Sin(PI*pose.progress) : 0;
                body.localRotation=Quaternion.Slerp(body.localRotation,
                    Quaternion.Euler(15+9*Cos(flail)-cast*39,roll*.45f,-roll+cast*24),weight);
            }
            else if (movement.Struggling)
                body.localRotation *= Quaternion.Euler(6*Sin(Time.time*8), 16*Sin(Time.time*4), 13*Cos(Time.time*5));
            Vector3 pivot = Vector3.up * ((ThirdPerson ? .98f : 1.36f)*bodyScale);
            Vector3 bob = new Vector3(.022f*Sin(phase)*gait+.009f*sway*(1-stride),
                lift-drop+swim*(.043f*breath+.01f*Cos(swimPhase*2)), -.052f-.09f*compress);
            if (!ThirdPerson) bob.z -= .10f*InverseLerp(10,80,pitch)*(1-task);
            body.localPosition = bob + pivot - body.localRotation*pivot;
            body.position += RenderOffset + deckShift*task;
            float torso = breath*.95f + (4+8*run)*gait*direction.y + 10*land+45*grab+31*brace;
            torso += task*(crank ? 35+9*squat : 22+5*Cos(4*PI*pull));
            if (!ThirdPerson) torso -= 10*InverseLerp(10,80,pitch)*(1-task)*(1-swim);
            float twist = -Cos(phase)*(5+5*run)*gait + 8*Sin(swimPhase)*strokePower*swim;
            if (motion == Motion.Scoop) twist += ScoopYaw(Age)*.28f;
            harness.localRotation = Quaternion.Euler(torso,twist+turn*7,-1.3f*sway-2*gait*Sin(phase));
            hood.localRotation = Quaternion.Euler(Clamp(pitch*.55f - torso*.6f - swim*27,-42,44),
                -twist*.76f + turn*8, sway*1.2f);

            if(movement.InGuardianAttack)
            {
                float roll=GuardianLean(out float a,out float weight);
                harness.localRotation*=Quaternion.Euler((9+8*Cos(a-.3f))*weight,-roll*.64f,roll*.4f);
                hood.localRotation*=Quaternion.Euler(7*Sin(a-.7f)*weight,roll*.54f,-roll*.31f);
            }
            float stroke = (ThirdPerson ? 1 : 0)*swim;
            PoseLeg(left,-1,gait,fall,brace,knee,stroke);
            PoseLeg(right,1,gait,fall,brace,knee,stroke);
            PoseArm(left,-1,gait,breath,fall,pitch);
            PoseArm(right,1,gait,breath,fall,pitch);
            Vector3 eyeOffset = new Vector3(0,-.18f*grab-.048f*land-.15f*knee,.085f*brace);
            if (!ThirdPerson)
            {
                float amplitude = movement.SuitStress*profile.Catalog.vibrationMillimeters*.001f;
                if(movement.InGuardianAttack)
                {
                    if(movement.MenuOpen || PlayerPrefs.GetInt("BTS.Steady")!=0)
                        movement.SnareRoll(0);
                    else
                    {
                        float roll=GuardianLean(out float a,out float w);
                        eyeOffset+=movement.BiteRig.shake*new Vector3(-roll*.002f,.021f*w*Cos(a),.024f*w*Sin(2*a));
                        float cast=movement.BitePose.phase==Ocean.GuardianAttack.Throw ?
                            Sin(PI*movement.BitePose.progress) : 0;
                        movement.SnareRoll(movement.BiteRig.shake*(roll*.24f+cast*11));
                        amplitude+=w*.006f;
                    }
                }
                else if (movement.Struggling && !movement.MenuOpen) amplitude += .008f;
                Vector3 shake = new Vector3(Sin(Time.time*43),Sin(Time.time*57),0);
                if(!movement.MenuOpen && profile.guardianShock>0 && PlayerPrefs.GetInt("BTS.Steady")==0)
                {
                    float t=Time.time;
                    eyeOffset+=profile.guardianShock*new Vector3(.035f*Sin(t*51)+.011f*Sin(t*85),
                        .031f*Cos(t*64),.018f*Sin(t*31));
                }
                // Keep the eye above the working shoulder while turning the crank.
                eyeOffset += transform.InverseTransformVector(RenderOffset+deckShift*task);
                // The back-mounted tanks and breathing hose share the torso mesh.
                // The hose swings over the eye during the forward swim lean. Keep its
                // shadow, restoring the chest when looking down at the suit or walking.
                bool inside = task > .05f || climbing || grab > .09f ||
                    ((floating || swim > .01f) && pitch < 32);
                chest.shadowCastingMode = inside && castShadows ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly :
                    castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                chest.enabled = !inside || castShadows;
                eyeOffset.y -= task*(crank ? .15f+.045f*squat : .15f);
                eyeOffset.z += (crank ? .09f : .015f)*task + .07f*grab;
                var eye=rideYaw==0 ? cameraRest : Quaternion.Euler(0,rideYaw,0)*cameraRest;
                // Lift only the local pilot camera above the bow and controls. Feet, grips and steering stay unchanged.
                var helm = movement.HelmBoat;
                float liftTarget = helm ? (helm.HasWorkDeck ? .36f : .30f) : 0f;
                helmEyeLift = MoveTowards(helmEyeLift, liftTarget, dt*1.8f);
                view.localPosition = eye + eyeOffset + Vector3.up*helmEyeLift + shake*amplitude;
            }
            AnimateHands(dt,pitch,task,crank);
        }

        float GuardianLean(out float angle,out float weight)
        {
            var pose=movement.BitePose;
            var rig=movement.BiteRig;
            bool grab=pose.phase==Ocean.GuardianAttack.Grab;
            bool cast=pose.phase==Ocean.GuardianAttack.Throw;
            angle=grab ? pose.progress-1 : cast ? rig.Beat(1)+pose.progress*4 : rig.Beat(pose.progress);
            weight=grab ? Ocean.GuardianAttack.Ease(pose.progress) : cast ? 1-Ocean.GuardianAttack.Ease(pose.progress) : 1;
            return rig.roll*Sin(angle-.6f)*weight;
        }

        private void PoseLeg(Side limb, float side, float gait, float fall, float brace, float knee, float remoteSwim)
        {
            float t = Repeat(phase/(2*PI)+(side<0 ? .5f : 0),1);
            // During stance the ankle travels back at deck speed. The recovery arc clears the toes.
            float support = Lerp(.59f,.37f,run);
            float swing = InverseLerp(support,1,t);
            float arc = Sin(PI*swing);
            float length = Min(.67f,stride*4.2f*support*2*PI/Max(.01f,walkFrequency*Lerp(.74f,1.61f,stride)));
            float step = length*(t<support ? .5f-t/support : Ease(0,1,swing)-.5f)*gait;
            var foot = new Vector3(side*(.13f+.049f*work) + direction.x*step*.62f,
                .113f+(.108f+run*.19f)*arc*gait, direction.y*step+side*(.024f+.126f*work));
            Vector3 target = transform.position + Quaternion.Slerp(transform.rotation,workFacing,SmoothStep(0,1,work)) *
                (foot*bodyScale) + RenderOffset + deckShift*SmoothStep(0,1,work);
            limb.thigh.localRotation = limb.shin.localRotation = limb.boot.localRotation = Quaternion.identity;
            Solve(limb.thigh,limb.shin,limb.boot,target,body.forward+side*body.right*.16f);
            limb.boot.rotation = body.rotation*Quaternion.Euler(arc*(18+run*23)*gait,side*7,0);
            float kick = side*Sin(kickPhase);
            float flutter = (15+swimSwing*.25f)*kick*strokePower;
            float tuck = air * InverseLerp(-6,3,fall);
            float bend = 14 + strokePower*(13+side*Sin(kickPhase-.87f)*20);
            float blend = Max(swim,air);
            if (movement.Climbing) blend=1;
            float thigh = Lerp(-12*air - tuck*(side<0 ? 46:8),flutter - 12*(1-stride)+remoteSwim*4,swim);
            float shin = Lerp(air*26 + tuck*(side<0 ? 28:62),bend,swim);
            if (movement.Climbing)
            {
                thigh = side<0 ? -106*knee-14*brace : -55*brace;
                shin = side<0 ? 103*knee+14*brace : 77*brace;
            }
            if(movement.RaftSeat){blend=1;thigh=-83;shin=88;}
            limb.thigh.localRotation=Quaternion.Slerp(limb.thigh.localRotation,Quaternion.Euler(thigh,0,side*4),blend);
            limb.shin.localRotation=Quaternion.Slerp(limb.shin.localRotation,Quaternion.Euler(shin,0,0),blend);
            limb.boot.localRotation=Quaternion.Slerp(limb.boot.localRotation,Quaternion.Euler(28*swim+18*air,side*7,0),blend);
            if(movement.InGuardianAttack)
            {
                float roll=GuardianLean(out float a,out float w);
                a+=side*1.4f;
                limb.thigh.localRotation=Quaternion.Slerp(limb.thigh.localRotation,Quaternion.Euler(-31+28*Sin(a),0,side*14+roll),w);
                limb.shin.localRotation=Quaternion.Slerp(limb.shin.localRotation,Quaternion.Euler(49-30*Sin(a-.65f),0,0),w);
                limb.boot.localRotation*=Quaternion.Euler(18*w*Sin(a-1.27f),0,0);
            }
        }

        private void PoseArm(Side arm, float side, float gait, float breath, float fall, float pitch)
        {
            // Oppose the advancing leg. Let the wrist lag the shoulder.
            float beat = side*Cos(phase);
            float shoulder = 6 + breath*.9f + gait*(beat*walkSwing*(1.24f+.63f*run)*direction.y+run*16);
            float elbow = -13 - gait*(14+run*43 + 10*side*Cos(phase-.59f));
            float sweep = 5.5f+breath*.8f + gait*direction.x*beat*12;
            shoulder -= air*(22+side*Clamp(fall*6,-36,36)) + land*22;
            elbow -= 17*air;
            sweep += air*(25+side*7)+land*8;
            float cycle = swimPhase + (side<0 ? PI : 0);
            float power = swimSwing*strokePower*(movement.Injured ? .52f : 1);
            float reach = Sin(cycle), recovery = Cos(cycle);
            float swimPitch = (ThirdPerson ? 0 : pitch*.76f) - Lerp(23,62,stride) - DeltaAngle(0,body.localEulerAngles.x);
            shoulder = Lerp(shoulder,swimPitch - reach*power*.79f,swim);
            elbow = Lerp(elbow,-31-19*recovery*strokePower,swim);
            sweep = Lerp(sweep,Lerp(27,16,stride)+(.42f-.40f*recovery)*power,swim);
            arm.sleeve.localRotation=Quaternion.Euler(shoulder-handHeight,side*swim*12,side*sweep);
            arm.forearm.localRotation=Quaternion.Euler(elbow,-side*(3+swim*18),-side*4);
            arm.glove.localRotation=Quaternion.Euler(6+gait*side*5*Sin(phase),side*5,side*swim*(32+reach*18));
        }

        // Two-link solve in world space. The bend pole selects the elbow/knee side.
        internal static void Solve(Transform root, Transform hinge, Transform tip, Vector3 target, Vector3 pole)
        {
            Vector3 delta=target-root.position;
            if (delta.sqrMagnitude<.000001f) return;
            Vector3 axis=delta.normalized;
            Vector3 upper=hinge.position-root.position;
            float a=upper.magnitude, b=Vector3.Distance(hinge.position,tip.position);
            // During an equipment change the new limb can briefly have no length.
            // Its joint rotations must remain finite until both links are ready.
            if (!float.IsFinite(a+b+delta.sqrMagnitude) || a<.001f || b<.001f) return;
            float d=Clamp(delta.magnitude,Abs(a-b)+.001f,a+b-.0004f);
            float along=(a*a-b*b+d*d)/(2*d);
            Vector3 outward=Vector3.ProjectOnPlane(pole,axis);
            if(outward.sqrMagnitude<.0001f) outward=Vector3.Cross(axis,root.right);
            Vector3 elbow=axis*along+outward.normalized*Sqrt(Max(0,a*a-along*along));
            root.rotation=Quaternion.FromToRotation(upper,elbow)*root.rotation;
            hinge.rotation=Quaternion.FromToRotation(tip.position-hinge.position,axis*d-elbow)*hinge.rotation;
        }
    }
}
