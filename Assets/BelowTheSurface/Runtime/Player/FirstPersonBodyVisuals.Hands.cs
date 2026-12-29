using UnityEngine;
using BelowTheSurface.Inventory;
using static UnityEngine.Mathf;
using Motion = BelowTheSurface.Player.DiveInteraction.Motion;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        private float leftGrip, rightGrip;
        private bool pullingLine;
        private const float TreatmentSeconds = 1.64f;
        private Transform kit, pad, wrap, liftedItem;
        private Transform liftFrame;
        private Vector3 liftPoint, liftScale;
        private FishGrip heldFish, liftedFish;
        private const float NetHandoff = .36f, ShowCatchEnd = 1.18f;
        private Material dressings;
        private Texture2D weave;
        private Mesh wrapMesh;
        private Vector3 dressingSocket;
        private Quaternion dressingRotation;
        private const float KitGrip = .195f;
        private static readonly Vector3 KitCarryPoint = new(.258f, -.096f, .574f);
        private static readonly Vector3 KitCarryAngles = new(7, 10, -27);
        private float dressedAt = -10;
        private static Vector3 Palm(float side) => new Vector3(-side*.027f, -.105f, .004f);

        // The glove shells are rigid, but the four fingers below the knuckle seam can
        // bend around a shaft. Keep the original atlas, seams, metal plates and cuffs.
        private sealed class FingerCurl
        {
            private MeshFilter filter;
            private Mesh mesh;
            private Vector3[] rest, positions, normals, baseNormals;
            private Vector4[] tangents, baseTangents;
            private float previous = -1;
            private bool split;
            public void Dispose()
            {
                if (mesh) Object.Destroy(mesh);
                mesh = null;
            }

            public void Set(Transform glove, float side, float amount,bool scissors=false)
            {
                if (!filter) filter=glove.GetComponent<MeshFilter>();
                if (filter.sharedMesh!=mesh)
                {
                    Dispose();
                    var source=filter.sharedMesh;
                    if (!source || !source.isReadable) return;
                    mesh=Object.Instantiate(source);
                    mesh.MarkDynamic();
                    filter.sharedMesh=mesh;
                    rest=mesh.vertices;
                    positions=mesh.vertices;
                    baseNormals=mesh.normals;
                    normals=mesh.normals;
                    baseTangents=mesh.tangents;
                    tangents=mesh.tangents;
                    previous=-1;
                }
                if (!mesh || split==scissors && Abs(previous-amount)<.002f) return;
                split=scissors;
                previous=amount;
                for(int i=0;i<rest.Length;i++)
                {
                    Vector3 p=rest[i];
                    if (p.y>-.069f) continue;
                    bool thumb=side*p.x<-.041f && p.z>.013f;
                    float roll=thumb ? 26*Ease(.065f,.116f,-p.y) : 88*Ease(.085f,.153f,-p.y);
                    Quaternion curl=Quaternion.AngleAxis((thumb?side:-side)*roll*amount,Vector3.forward);
                    if(scissors && !thumb && p.z>=-.002f)
                        curl=Quaternion.AngleAxis((p.z>.022f?-1:1)*11*Ease(.073f,.137f,-p.y),Vector3.right);
                    var pivot=thumb ? new Vector3(-.048f*side,-.072f,0) : new Vector3(.017f*side,-.109f,0);
                    positions[i]=pivot+curl*(p-pivot);
                    normals[i]=curl*baseNormals[i];
                    if(i<baseTangents.Length)
                    {
                        var tangent=baseTangents[i];
                        var xyz=curl*new Vector3(tangent.x,tangent.y,tangent.z);
                        tangents[i]=new Vector4(xyz.x,xyz.y,xyz.z,tangent.w);
                    }
                }
                mesh.vertices=positions;
                mesh.normals=normals;
                if (tangents.Length!=0) mesh.tangents=tangents;
            }
        }

        private void Reach(Side arm, Vector3 target, Quaternion wrist, float weight, float curl)
        {
            weight = Clamp01(weight);
            if(weight<=0) return;
            float side = arm==right ? 1 : -1;
            Vector3 goal=target-wrist*(Palm(side)*bodyScale);
            Quaternion hand=Quaternion.Slerp(arm.glove.rotation,wrist,weight);
            Vector3 pole = body.right*(side*.74f) - transform.up - transform.forward*.46f;
            Solve(arm.sleeve,arm.forearm,arm.glove,Vector3.Lerp(arm.glove.position,goal,weight),pole);
            arm.glove.rotation=hand;
            if(side>0) rightGrip=Lerp(rightGrip,curl,weight);
            else leftGrip=Lerp(leftGrip,curl,weight);
        }

        private static float ScoopYaw(float t) =>
            26*Ease(0,.13f,t)-63*Ease(.13f,.41f,t)+37*Ease(.41f,.77f,t);

        private struct FishGrip
        {
            internal float length;
            internal Quaternion angle;
            internal Vector3 left, right;
            internal bool TwoHands => length >= FishCatch.TwoHandLength;
        }

        // Read the actual flank once per specimen. Both fish meshes mark trunk vertices
        // with a positive pattern in UV0.w and the height around each ring in UV0.y.
        // Ignore fins and lures, which can be much wider than the body.
        private FishGrip FitFish(Transform model, ItemDefinition fish, float length)
        {
            float scale = Ocean.FishSchool.ModelScale(length);
            model.localScale = Vector3.one * (scale / bodyScale);
            var grip = new FishGrip { length = length };
            var mesh = model.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            bool wings = fish.SpeciesNumber > 0
                ? Ocean.PelagicCatalog.Families[(fish.SpeciesNumber - 1) / Ocean.PelagicCatalog.Variants].Has('R')
                : fish.ItemId == "twilightray";
            float large = Ease(.82f, 2.5f, length);
            float halfSpan = grip.TwoHands ? Min(.088f, .226f / scale) : 0;
            float centre = Lerp(.032f, wings ? .138f : .117f, large);
            // Cradle the belly, then brace nearer the gills as the tail outgrows
            // the arm span. Roll tall dorsal fins away and keep broad rays upright.
            float height = wings ? .83f : Lerp(-.9f, -.18f, Ease(.6f, 1.7f, length));
            float tilt = wings ? Lerp(44, 5, large) : -54 * large;
            // Observers can see the entire animal broadside. Keep the belly
            // above the deck instead of using the camera-relative tilt.
            if (ThirdPerson)
            {
                height = Lerp(height, -.18f, large);
                centre = .032f;
                tilt = wings ? 27 : 0;
            }
            grip.angle = Quaternion.Euler(0, !grip.TwoHands ? -76 : ThirdPerson ? -90 : -90 - 31 * large, tilt);
            grip.left = new Vector3(-.03f, .06f * height, centre + halfSpan);
            grip.right = new Vector3(-.03f, .06f * height, centre - halfSpan);
            if (mesh && mesh.isReadable)
            {
                using var vertices = UnityEngine.Pool.ListPool<Vector3>.Get(out var points);
                using var coordinates = UnityEngine.Pool.ListPool<Vector4>.Get(out var uv);
                mesh.GetVertices(points);
                mesh.GetUVs(0, uv);
                float bestLeft = float.MaxValue, bestRight = float.MaxValue;
                for (int i = 0; i < uv.Count; i++)
                {
                    Vector3 p = points[i];
                    if (uv[i].w <= 0 || p.x > 0) continue;
                    float dy = Abs(uv[i].y - height) * .06f;
                    float l = Abs(p.z - centre - halfSpan) + dy;
                    float r = Abs(p.z - centre + halfSpan) + dy;
                    if (l < bestLeft) { bestLeft = l; grip.left = p; }
                    if (r < bestRight) { bestRight = r; grip.right = p; }
                }
            }
            grip.left *= scale;
            grip.right *= scale;
            return grip;
        }

        private void HoldFish(Transform model, FishGrip grip, Vector3 eye, Quaternion sight,
            float ready, bool lifting = false)
        {
            bool both = grip.TwoHands;
            float mass = Ease(FishCatch.TwoHandLength, 2.3f, grip.length);
            float bob = (.012f * stride * Sin(phase * 2) + .007f * Sin(Time.time * 1.9f)) * (1 - .55f * mass);
            float lower = lifting ? Ease(.92f, ShowCatchEnd, Age) : 0;
            var target = Framed(new Vector3(both ? 0 : .21f, -.255f + bob, .48f));
            target.y -= .07f * Ease(.55f, 1.1f, grip.length) + .48f * lower;
            target.z += .053f * mass;
            var middle = eye + sight * target;
            var angle = sight * grip.angle;
            if (!lifting && (int)equipped.Rarity >= (int)FishRarity.Rare)
            {
                float t = Time.time, kick = Pow(Max(0, Sin(6*t)), 2) * (grip.TwoHands ? .23f : 1);
                angle *= Quaternion.Euler(10*kick*Sin(39*t), 14*kick*Sin(29*t), 6*kick*Sin(20*t));
            }
            Vector3 offset = both ? angle * ((grip.left - grip.right) * .5f) : Vector3.zero;
            float roll = Lerp(86, 25, mass);
            float curl = Lerp(.54f, .17f, mass);
            Reach(right, middle - offset, sight * Quaternion.Euler(0,-17,-roll) * Quaternion.Euler(-82,0,0), ready, curl);
            var palm = right.glove.TransformPoint(Palm(1));
            Vector3 centre = palm - angle * grip.right;
            if (both)
            {
                Reach(left, middle + offset, sight * Quaternion.Euler(0,17,roll) * Quaternion.Euler(-82,0,0), ready, curl);
                centre = (centre + left.glove.TransformPoint(Palm(-1)) - angle * grip.left) * .5f;
            }
            if (lifting)
            {
                // The right wrist swings the net down during the handoff. Move
                // the fish toward its final sockets independently of that swing.
                Vector3 goal = middle - angle * ((grip.left + grip.right) * .5f);
                centre = Vector3.Lerp(liftFrame.TransformPoint(liftPoint),
                    Vector3.Lerp(goal, centre, Ease(.4f,.48f,Age)), Ease(.06f,.48f,Age));
            }
            model.SetPositionAndRotation(centre, angle);
        }

        private bool handlingSeal, servicing;
        private void AnimateHands(float dt, float pitch, float task, bool crank)
        {
            Vector3 tab = default;
            handlingSeal = profile.Boat && profile.Boat.Bell.PullingTab(movement.CabinSeat,out tab);
            servicing = profile.Boat && movement.CabinSeat>0 && profile.Boat.Bell.Repairer==movement.CabinSeat &&
                profile.Boat.Bell.RepairWindow>=0;
            leftGrip=rightGrip=.12f*(1-swim)+.27f*run;
            pullingLine=false;
            bool climb=movement.Climbing;
            var helm=movement.HelmBoat;
            bool busy=climb || movement.Struggling || task>.01f || helm;
            if (busy && motion==Motion.Treat) actionStart=-10;
            bool treating=Treating;
            bool trophy = liftedItem && liftedFish.TwoHands && liftFrame;
            if (liftedItem && (busy || HandsBusy || field!=0 || motion is not (Motion.Grab or Motion.Scoop) ||
                Age >= (trophy ? ShowCatchEnd : .8f) || (motion == Motion.Scoop && (!equipped || !equipped.IsNet))))
            {
                liftedItem.gameObject.SetActive(false);
                Destroy(liftedItem.gameObject);
                liftedItem=null;
                trophy=false;
            }
            if (wrap)
            {
                if (treating && Age>=.78f) dressedAt=actionStart;
                float elapsed=Time.time-dressedAt;
                float width=Pulse(.78f,1.03f,5.75f,6.15f,elapsed);
                wrap.gameObject.SetActive(!occluded && width>0);
                if (width>0) wrap.localScale=new Vector3(1,width,1);
            }
            if (kit) kit.gameObject.SetActive(treating && !occluded);
            if (pad) pad.gameObject.SetActive(treating && Age<1.42f);
            // Free the off hand while displaying a trophy. An active suction
            // stroke takes priority until the catch has passed through the hose.
            bool vacuum = ShowVacuum;
            bool otherAction = (motion is Motion.Grab or Motion.Pearl && Age < .8f) ||
                (motion==Motion.Cast && Age<.19f);
            bool showHeld = !helm && field==0 && !HandsBusy && !occluded && !(trophy && Age>=NetHandoff) &&
                !(heldFish.TwoHands && vacuum) && !(equipped && equipped.IsFish && otherAction);
            if (held && held.gameObject.activeSelf != showHeld) held.gameObject.SetActive(showHeld);
            draw=MoveTowards(draw,busy || (treating && !HoldingKit) ? 0 : 1,dt*4.8f);
            float aim=Clamp(pitch,-72,75);
            Quaternion facing=transform.rotation;
            Quaternion sight=facing*Quaternion.Euler(aim,0,0);
            // Use a virtual eye for replicas so tool arcs also follow their replicated look.
            Vector3 eye=ThirdPerson ? harness.position+Vector3.up*.54f+transform.forward*.06f : view.position;
            if(movement.InGuardianAttack)
            {
                float roll=GuardianLean(out float a,out float weight);
                var contact=movement.BitePose;
                float push=contact.phase==Ocean.GuardianAttack.Throw ? Sin(PI*contact.progress) : 0;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float beat=a-.36f*sign;
                    var hand=new Vector3(sign*(.255f+.16f*push)+.003f*roll,
                        -.27f+.106f*Cos(beat)+push*.18f,.39f+.09f*Sin(beat));
                    Vector3 brace=contact.grip+Vector3.up*.34f+Ocean.GuardianAttack.Basis(contact.forward)*
                        new Vector3(sign*.36f,.08f*Sin(beat),-.28f);
                    var goal=eye+sight*hand;
                    if(ThirdPerson && contact.phase!=Ocean.GuardianAttack.Throw)goal=Vector3.Lerp(goal,brace,.82f);
                    Reach(sign<0?left:right,goal,sight*Quaternion.Euler(-82+13*Cos(beat),-sign*14,-sign*36),weight,.73f-.48f*push);
                }
            }
            else if (movement.Struggling)
            {
                for (int sign=-1; sign<=1; sign+=2)
                {
                    float t=Time.time*9+sign*1.35f;
                    Vector3 hand=new(sign*(.24f+.085f*Sin(t)),-.22f+.12f*Cos(t),.39f+.1f*Sin(t));
                    Reach(sign<0 ? left : right,eye+sight*hand,sight*Quaternion.Euler(-75+18*Cos(t),-sign*15,-sign*39),1,.61f+.35f*Sin(t));
                }
            }
            else if (movement.Carrying)
            {
                float wave = .027f*Sin(Time.time*3);
                Reach(right,eye+facing*new Vector3(.26f,-.31f+wave,.25f),facing*Quaternion.Euler(-119,-42,-71),1,.87f);
                Reach(left,eye+facing*new Vector3(.08f,-.44f+wave,.36f),facing*Quaternion.Euler(-106,34,65),1-swim*.56f,.78f);
            }
            else if (movement.Carried)
            {
                Reach(right,eye+facing*new Vector3(.1f,-.51f,.25f),facing*Quaternion.Euler(-64,-46,0),.68f,.52f);
            }
            else if (servicing)
            {
                var bell=profile.Boat.Bell;
                var target=bell.Window(profile.Boat,bell.RepairWindow);
                var at=eye+Vector3.ClampMagnitude(target-eye,.68f);
                float stroke=Sin(Time.time*8);
                Reach(right,at+sight*new Vector3(.138f,.12f*stroke,0),sight*Quaternion.Euler(-91,-9,35*stroke),1,.76f);
                Reach(left,at-sight*new Vector3(.175f,.08f,0),sight*Quaternion.Euler(-72,8,56),1,.29f);
            }
            else if (movement.HasPanel)
            {
                Reach(left,eye+sight*new Vector3(-.29f,-.42f,.51f),sight*Quaternion.Euler(-110,0,14),1,.9f);
                Reach(right,eye+sight*new Vector3(.29f,-.42f,.51f),sight*Quaternion.Euler(-110,0,-14),1,.9f);
            }
            else if (handlingSeal)
            {
                var delta = tab-eye;
                var grip = tab - delta.normalized*.095f;
                float side = Vector3.Dot(delta,transform.right);
                float handoff = SmoothStep(0,1,InverseLerp(-.21f,.21f,side));
                Reach(left, grip, sight*Quaternion.Euler(-83,12,54),1-handoff,.88f);
                Reach(right,grip, sight*Quaternion.Euler(-83,-12,-54),handoff,.88f);
            }
            else if (climb) Mantle();
            else if (busy) WorkDeck(task,crank);
            else if (treating) Treat(eye,sight);
            else
            {
                if(held && showHeld)
                {
                    if (equipped.IsFish) HoldFish(held, heldFish, eye, sight, SmoothStep(0,1,draw));
                    else Carry(eye,sight,pitch);
                }
                if(vacuum)
                {
                    float pulse = motion==Motion.Vacuum ? Pulse(0,.12f,.15f,.37f,Age) : 0;
                    float inspect = InspectCatch;
                    Reach(left,eye+sight*Framed(new Vector3(-.27f+.069f*inspect,-.305f+.043f*inspect,.55f+.045f*pulse-.083f*inspect)),
                        sight*Quaternion.Euler(-80,9+35*inspect,-9),SmoothStep(0,1,draw),.94f);
                }
                if (trophy)
                {
                    // The net stays selected. A new action can interrupt the lift at any time.
                    liftedItem.gameObject.SetActive(!occluded);
                    HoldFish(liftedItem, liftedFish, eye, sight, Ease(.21f,.48f,Age), true);
                    if (Age >= NetHandoff) draw = 0;
                }
                else if (Age<.9f && (motion==Motion.Grab || motion==Motion.Pearl))
                {
                    var arm=vacuum ? right : left;
                    float sign=arm==left ? -1 : 1;
                    float reach=Pulse(0,.33f,.4f,.83f,Age);
                    Vector3 target=eye+sight*new Vector3(sign*.035f,-.08f,.8f);
                    if (motion==Motion.Grab)
                    {
                        if (liftFrame) target=liftFrame.TransformPoint(liftPoint);
                        else if (swim<.5f)
                            target=Vector3.Lerp(target,transform.position+RenderOffset+facing*new Vector3(sign*.058f,.16f,.68f),
                                InverseLerp(12,55,pitch));
                    }
                    Reach(arm,target,sight*Quaternion.Euler(-76,-sign*10,-sign*51),reach,Ease(.22f,.39f,Age));
                    if (liftedItem)
                    {
                        // A distant loose catch comes the last few centimetres to the glove.
                        // Never stretch the elbow or move the controller to bridge the gap.
                        Vector3 palm=arm.glove.TransformPoint(Palm(sign));
                        liftedItem.gameObject.SetActive(!occluded);
                        liftedItem.SetPositionAndRotation(Vector3.Lerp(target,palm,Ease(.16f,.36f,Age)),facing);
                        liftedItem.localScale=liftScale*(1-Ease(.59f,.79f,Age));
                    }
                }
                float castAge=Age*(equipped && equipped.IsFood ? 1 : 3.4f);
                if (motion==Motion.Cast && castAge<.66f)
                {
                    float toss=Pulse(0,.17f,.21f,.59f,castAge);
                    float release=Ease(.13f,.32f,castAge);
                    Reach(right,eye+sight*new Vector3(.35f-.21f*release,-.3f+.24f*release,.32f+.46f*release),
                        sight*Quaternion.Euler(-98+22*release,-12,48),toss,1-release);
                }
            }
            if(motion==Motion.Scoop && liftedItem && !trophy)
            {
                bool shown=liftFrame && !occluded && held && held.gameObject.activeInHierarchy && equipped && equipped.IsNet;
                liftedItem.gameObject.SetActive(shown);
                if(shown)
                {
                    // The imported shaft runs down local Y. Follow the actual bag
                    // through its roll, then tuck the fish away as the net settles.
                    float size=Clamp01((ThirdPerson ? heldNetLevel : profile.NetLevel)/3f);
                    var bag=held.TransformPoint(0,-Lerp(.53f,.78f,size),-.028f);
                    float kick=Sin(47*Age);
                    var orientation=held.rotation*Quaternion.Euler(18*kick,90+31*Sin(Age*29),8+16*kick);
                    var haul=Vector3.Lerp(liftFrame.TransformPoint(liftPoint),bag,Ease(.02f,.34f,Age));
                    liftedItem.SetPositionAndRotation(haul+held.forward*(kick*.024f),orientation);
                    liftedItem.localScale=liftScale*(1-Ease(.53f,.78f,Age));
                }
            }
            if(field!=0) FieldPose(eye,sight,occluded || busy);
            RaftPose();
            TossPose(occluded || busy || HandsBusy || equipped);
            PumpPose(view.position,view.rotation,occluded || busy || HandsBusy || equipped);
            ScooterPose(eye,sight,occluded || busy || HandsBusy || vacuum || field!=0 || otherAction);
            CoilPose(eye,sight,occluded || busy || HandsBusy || vacuum || field!=0 || otherAction);
            BrushPose(eye,sight,occluded || busy || HandsBusy || vacuum || field!=0 || otherAction);
            if (helm)
            {
                for (int side=-1; side<=1; side+=2)
                    if (helm.HelmHand(side,out var spot,out var wrist))
                        Reach(side<0 ? left : right,spot,wrist,1,.91f);
            }
            left.fingers.Set(left.glove,-1,leftGrip);
            bool scissors=ShowThrow(eye,sight,occluded || busy || HandsBusy || vacuum || field!=0 || otherAction);
            right.fingers.Set(right.glove,1,rightGrip,scissors);
        }

        private void BeginLift(ItemDefinition item, Vector3 localPoint, float length, ushort appearance)
        {
            if (liftedItem)
            {
                liftedItem.gameObject.SetActive(false);
                Destroy(liftedItem.gameObject);
                liftedItem=null;
            }
            liftFrame=null;
            liftedFish=default;
            if (!body || localPoint==Vector3.zero) return;
            liftFrame=profile.Boat && !movement.IsSwimming ? profile.Boat.transform : transform;
            liftPoint=liftFrame.InverseTransformPoint(transform.TransformPoint(localPoint)+RenderOffset);
            if (!item || !item.HasModel) return;
            liftedItem=item.SpawnModel(body, ThirdPerson ? heldNetLevel : profile.NetLevel).transform;
            if (!ThirdPerson) ShadeGear(liftedItem);
            if (item.IsFish)
            {
                if (length >= FishCatch.TwoHandLength) liftedFish=FitFish(liftedItem, item, length);
                Ocean.CatchAppearance.Apply(liftedItem, appearance, !ThirdPerson);
            }
            liftScale=Vector3.one*(item.IsFish ? Ocean.FishSchool.ModelScale(length)/bodyScale : item.HeldScale);
            foreach (var collider in liftedItem.GetComponentsInChildren<Collider>()) collider.enabled=false;
        }

        // Offset camera-relative grips before solving the arm. Never scale bones or move world contacts.
        Vector3 Framed(Vector3 offset)
        {
            offset.x*=handFraming;
            offset.y*=handFraming;
            offset.z+=(1-handFraming)*.11f;
            return offset;
        }

        private void Carry(Vector3 eye, Quaternion sight,float pitch)
        {
            float ready=SmoothStep(0,1,draw);
            float bob=.014f*stride*Sin(phase*2)+.008f*Sin(Time.time*1.9f);
            Vector3 grip;
            Quaternion item;
            Vector3 socket;
            if (equipped.IsNet)
            {
                float age=motion==Motion.Scoop ? Age : 10;
                float windup=Pulse(0,.12f,.13f,.28f,age);
                float sweep=Pulse(.1f,.32f,.4f,.76f,age);
                float lift=Pulse(.27f,.44f,.47f,.76f,age);
                float release=liftedItem && liftedFish.TwoHands ? Ease(.25f,NetHandoff,age) : 0;
                float yaw=ScoopYaw(age);
                grip=eye+sight*Framed(new Vector3(.295f+.15f*windup-.25f*sweep,
                    -.29f+bob-.072f*windup+.146f*lift-.39f*release,.506f-.127f*windup+.207f*sweep));
                // The handle axis and the thumb agree. Roll the hoop through the water,
                // then rotate the bag down as the catch is lifted out of the stroke.
                var shaft=sight*Quaternion.Euler(-14+17*windup+12*sweep-25*lift+65*release,8+yaw,-18+72*sweep-61*lift);
                Reach(right,grip,shaft,ready,.98f);
                item=right.glove.rotation*Quaternion.Euler(-90,0,0);
                socket=Vector3.zero; // All net pivots are at the center of the wrapped grip.
            }
            else if(equipped.IsFood)
            {
                grip=eye+sight*Framed(new Vector3(.235f,-.205f+bob,.465f));
                item=sight*Quaternion.Euler(-25,16,5);
                Reach(right,grip,sight*Quaternion.Euler(-69,-16,63),ready,.72f);
                socket=new Vector3(.029f,-.051f,-.012f);
            }
            else if(equipped.IsMedical)
            {
                grip=eye+sight*Framed(KitCarryPoint+Vector3.up*bob);
                item=sight*Quaternion.Euler(KitCarryAngles+Vector3.forward*(3*Sin(phase)*stride));
                Reach(right,grip,item*Quaternion.LookRotation(Vector3.left,Vector3.up*.24f-Vector3.forward),ready,.94f);
                socket=Vector3.up*KitGrip;
            }
            else
            {
                grip=eye+sight*Framed(new Vector3(.24f,-.257f+bob,.475f));
                item=transform.rotation*Quaternion.Euler(pitch*.74f,0,bob*160)*equipped.GripRotation;
                Reach(right,grip,sight*Quaternion.Euler(-76,-19,65),ready,.42f);
                socket=Vector3.zero;
            }
            Vector3 palm=right.glove.TransformPoint(Palm(1));
            if (!equipped.IsNet && !equipped.IsFood && !equipped.IsMedical)
                palm=right.glove.TransformPoint(equipped.GripOffset);
            held.SetPositionAndRotation(palm-item*Vector3.Scale(socket,held.lossyScale),item);
        }

        private void Mantle()
        {
            float p=movement.ClimbPhase;
            for (int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                float weight=Pulse(.015f+i*.062f,.23f+i*.045f,.49f+i*.08f,.69f+i*.09f,p);
                var rotation=Quaternion.LookRotation(-side*transform.right,Vector3.up*.24f-transform.forward);
                Vector3 point=movement.Grip+transform.right*(side*.245f)+Vector3.up*.018f;
                Reach(i==0?left:right,point,rotation,weight,Ease(.12f,.27f,p)*.8f);
            }
        }

        private void WorkDeck(float task,bool crank)
        {
            var boat=profile.Boat;
            if (!boat) return;
            if (crank)
            {
                Transform drum=boat.Windlass;
                // Sample the rendered knob after the network-smoothed windlass has rotated.
                Vector3 grip=drum.TransformPoint(boat.HandleLocal);
                Vector3 axis=drum.right;
                if (Vector3.Dot(axis,body.forward-body.right)<0) axis=-axis;
                Quaternion wrist=Quaternion.LookRotation(axis,Vector3.up*.83f-body.forward);
                Reach(right,grip,wrist,task,Ease(.25f,.91f,task));
                Vector3 brace=drum.position+boat.transform.up*.175f;
                Reach(left,brace,Quaternion.LookRotation(-axis,Vector3.up*.21f-body.forward),task,.48f);
            }
            else
            {
                // One hand stays closed along the taut line while the other recovers.
                Vector3 lead=Boats.RescueLine.Lead(boat);
                Vector3 start=lead+body.rotation*new Vector3(0,.307f,-.085f);
                Vector3 end=lead+body.rotation*new Vector3(0,.40f,-.36f);
                if (!occluded)
                {
                    pullingLine=true;
                    RescueRig.Haul(boat,lead,start,end,body.rotation);
                }
                for(int i=0;i<2;i++)
                {
                    float t=Repeat(pull+i*.5f,1);
                    float sign=i==0?-1:1;
                    float stroke=Ease(0,.57f,t)-Ease(.57f,1,t);
                    float open=Pulse(.5f,.63f,.89f,1,t);
                    Vector3 target=Vector3.Lerp(start,end,stroke)+body.rotation*new Vector3(sign*.16f,.135f,0)*open;
                    // The back of each glove faces out and the thumb points up the rope.
                    Quaternion grip=Quaternion.LookRotation(end-start,body.right*sign+Vector3.up*.4f);
                    Reach(i==0?left:right,target,grip*Quaternion.Euler(0,-sign*17*open,-sign*20*open),task,1-open);
                }
            }
        }

        // A separate presentation prop survives consumption of the last stack. Health,
        // quantity and validation stay entirely in PlayerInventory.UseSelectedItem.
        private void BeginTreatment(ItemDefinition item)
        {
            if (!item || !item.HasModel || !body || kit) return;
            kit=item.SpawnModel(body).transform;
            if (!ThirdPerson) ShadeGear(kit);
            kit.localScale=Vector3.one*item.HeldScale;
            kit.name="Field treatment";
            // The folded red selvage repeats along the length of the cotton strip.
            weave=new Texture2D(64,64,TextureFormat.RGB24,true) { name="Field dressing weave" };
            for (int y=0;y<64;y++)
            for (int x=0;x<64;x++)
            {
                int edge=Min(y,63-y);
                Color thread=edge>=4 && edge<=7 ? new Color(.77f,.16f,.12f) : new Color(.97f,.91f,.77f);
                float light=edge<2 ? .7f : (x%4==0 || y%4==0) ? .88f : 1;
                weave.SetPixel(x,y,thread*light);
            }
            weave.Apply(true,true);
            dressings=new Material(nozzleMaterial) { mainTexture=weave, color=Color.white };
            dressings.SetFloat("_Smoothness",.09f);
            // The roll stays under the presentation case so its visibility and scale
            // always follow the same diver, even when their last kit is consumed.
            pad=kit.Find("GEO-Dressing");
            if (pad)
            {
                dressingSocket=pad.localPosition;
                dressingRotation=pad.localRotation;
            }
            wrapMesh=WindGauze();
            var strip=new GameObject("Forearm dressing");
            strip.SetActive(false);
            wrap=strip.transform;
            wrap.SetParent(right.forearm,false);
            wrap.localPosition=new Vector3(.008f,right.glove.localPosition.y*.73f,0);
            strip.AddComponent<MeshFilter>().sharedMesh=wrapMesh;
            strip.AddComponent<MeshRenderer>().sharedMaterial=dressings;
        }

        // Follow the tapered, slightly squared cuff shared by the diving suits.
        private static Mesh WindGauze()
        {
            const float core=.067f, thickness=.0012f, width=.034f, turns=2.25f, rise=.022f;
            float Contour(float axis) => Sign(axis)*Pow(Abs(axis),.84f);
            int count=CeilToInt(turns*24);
            var points=new Vector3[(count+1)*4];
            var uv=new Vector2[points.Length];
            var faces=new int[count*24+12];
            int index=0;
            void Quad(int a,int b,int c,int d)
            {
                faces[index++]=a; faces[index++]=b; faces[index++]=c;
                faces[index++]=a; faces[index++]=c; faces[index++]=d;
            }
            for (int i=0;i<=count;i++)
            {
                float t=(float)i/count;
                float angle=t*turns*2*PI;
                Vector3 radial=new Vector3(Contour(Sin(angle)),0,Contour(Cos(angle)));
                float y=(t-.5f)*rise+.0008f*Sin(3*angle);
                Vector3 along=Vector3.up+radial*.12f;
                Vector3 inner=radial*(core+t*turns*thickness)+Vector3.forward*(.005f*radial.z)+along*y;
                Vector3 outer=inner+radial*thickness;
                Vector3 edge=along*(.5f*width);
                int k=i*4;
                points[k]=outer-edge;
                points[k+1]=outer+edge;
                points[k+2]=inner+edge;
                points[k+3]=inner-edge;
                float u=angle*(core+t*turns*thickness*.5f)/width;
                uv[k]=uv[k+3]=new Vector2(u,0);
                uv[k+1]=uv[k+2]=new Vector2(u,1);
                if (i==0) Quad(0,1,2,3);
                else for (int j=0;j<4;j++)
                {
                    int next=k+(j+1)%4;
                    Quad(k+j-4,k+j,next,next-4);
                }
            }
            int end=count*4;
            Quad(end+3,end+2,end+1,end);
            var mesh=new Mesh { name="Wound dressing", vertices=points, uv=uv, triangles=faces };
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private bool HoldingKit => held && equipped.IsMedical;

        private void Treat(Vector3 eye, Quaternion sight)
        {
            float t=Age;
            float present=Pulse(0,.28f,.43f,.72f,t);
            float press=Pulse(.42f,.81f,1.12f,1.48f,t);
            float take=Pulse(.05f,.34f,1.09f,1.49f,t);
            float stow=HoldingKit ? 0 : Ease(1.33f,TreatmentSeconds,t);
            Vector3 raised=Vector3.Lerp(KitCarryPoint,new Vector3(.117f,-.071f,.604f),present);
            Vector3 tilt=Vector3.Lerp(KitCarryAngles,new Vector3(6,-7,-50),present);
            Vector3 target=eye+sight*Vector3.Lerp(raised,new Vector3(.083f,-.113f,.59f),press);
            Quaternion angle=sight*Quaternion.Euler(Vector3.Lerp(tilt,new Vector3(-8,12,-53),press));
            var wrist=angle*Quaternion.LookRotation(Vector3.left,Vector3.up*.24f-Vector3.forward);
            Reach(right,target,wrist,1-stow,.96f);
            kit.SetPositionAndRotation(right.glove.TransformPoint(Palm(1))-angle*Vector3.up*(KitGrip*kit.lossyScale.y),angle);
            Vector3 latch=kit.TransformPoint(pad ? dressingSocket : new Vector3(-.069f,.125f,-.05f));
            Vector3 band=Vector3.Lerp(right.forearm.position,right.glove.position,.72f+.086f*Sin(18*t));
            band+=sight*new Vector3(-.067f,.076f,.022f);
            // Withdraw perpendicular to the case before sweeping across to the wrist.
            Vector3 pull=latch-angle*Vector3.forward*(.048f*Ease(.34f,.46f,t));
            Vector3 hand=Vector3.Lerp(pull,band,Ease(.43f,.79f,t));
            hand+=sight*Vector3.up*(.095f*Pulse(.39f,.57f,.62f,.81f,t));
            Reach(left,hand,sight*Quaternion.Euler(-76,39,-26),take,.89f*Ease(.24f,.38f,t));
            if (pad)
            {
                pad.SetPositionAndRotation(
                    Vector3.Lerp(latch,left.glove.TransformPoint(Palm(-1)),Ease(.32f,.37f,t)),
                    Quaternion.Slerp(angle*dressingRotation,left.glove.rotation*Quaternion.Euler(90,0,0),
                        Ease(.41f,.62f,t)));
            }
        }
    }
}
