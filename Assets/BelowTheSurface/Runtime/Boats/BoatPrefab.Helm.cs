using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    public sealed partial class BoatPrefab
    {
        const float WideScale=1.68f;
        bool wideCrew,wideRig,rigReady;
        internal bool Expanded => wideCrew && !HasWorkDeck;
        internal float SkiffWidth => Expanded ? .94f*WideScale : .94f;
        // Keep the centre aisle and fourth spawn clear along the entire bow.
        const float PilotSide=-.68f;
        internal Vector3 HelmSeat => HasWorkDeck ? new(PilotSide,.06f,.70f) : new(0,.044f,.485f);
        internal Vector3 HelmGrip => HasWorkDeck ? new(PilotSide,.97f,1.021f) : new(0,.98f,.72f);

        // A tied boat still uses shore movement. Test the physical deck, before
        // the motor attaches to a moving platform, for both boarding and hints.
        internal bool OnMooredDeck(BoatTestPlayer motor)
        {
            if(!motor.IsGrounded || motor.IsSwimming || motor.Climbing)return false;
            var local=transform.InverseTransformPoint(motor.transform.position);
            float rail=HasWorkDeck?HalfBeam:SkiffWidth;
            return Mathf.Abs(local.x)<=rail-.12f && local.y>-.08f && local.y<.65f &&
                (SafeDeckPoint(local,.05f)-local).sqrMagnitude<.09f;
        }

        internal bool InHelmReach(BoatTestPlayer motor)
        {
            var point=transform.InverseTransformPoint(motor.PhysicsPoint);
            var offset=Vector3.Scale(point-HelmSeat,transform.lossyScale);
            if(Mathf.Abs(offset.y)>.55f || offset.sqrMagnitude>2.05f*2.05f)return false;
            // At the seat E belongs to the helm even when looking at the bow.
            var to=transform.TransformPoint(HelmGrip)-motor.View.position;
            return offset.sqrMagnitude<.46f*.46f || Vector3.Dot(motor.View.forward,to.normalized)>.58f;
        }

        internal void FitCrew(int count)
        {
            wideCrew=count>=3;
            ApplyHull();
        }

        // Full-size load bearing stations. Cargo, mast and the canopy retain their
        // original dimensions. Derive both fits from the same immutable measurements.
        Mesh standardSeal;
        (Vector3 position,Vector3 size,Quaternion rotation)[] stations;
        void SaveStations()
        {
            if(smallMask)standardSeal=smallMask.GetComponent<MeshFilter>().sharedMesh;
            stations=new (Vector3,Vector3,Quaternion)[smallHull.Length];
            for(int i=0;i<stations.Length;i++)
            {
                var c=smallHull[i];
                stations[i]=(c.transform.localPosition,c.size,c.transform.localRotation);
            }
        }
        void FitStations()
        {
            for(int i=0;i<stations.Length;i++)
            {
                var c=smallHull[i];
                if(c==canopy || c.transform==locker || c.transform==bait) continue;
                var (at,size,rotation)=stations[i];
                if(Expanded)
                {
                    if(c.name is "Gunwale" or "Quarter" or "Bow rail" or "Stem")
                    {
                        at.x*=WideScale;
                        var axis=rotation*Vector3.forward;
                        axis.x*=WideScale;
                        size.z*=axis.magnitude;
                        rotation=Quaternion.LookRotation(axis);
                    }
                    else if(c.name is "Floor" or "Transom" or "Bow step" or "Stern step")
                        size.x*=WideScale;
                }
                c.transform.SetLocalPositionAndRotation(at,rotation);
                c.size=size;
            }
        }

        Transform helmRig,wheel;
        readonly Transform[] sweep=new Transform[2];
        readonly Transform[] rowlock=new Transform[2];
        readonly bool[] immersed=new bool[2];
        readonly Vector3[] sprayPoint=new Vector3[2];
        readonly float[] sprayStart={-3,-3};
        MarineSpray oarSpray;
        static GameObject rigModel;
        internal Transform Fitting(string part,Transform parent,Vector3 offset)
        {
            if(!rigModel)rigModel=Resources.Load<GameObject>("Fleet/HelmRig");
            var mount=new GameObject(part).transform;
            mount.SetParent(parent,false);
            mount.localPosition=offset;
            var group=mount.gameObject.AddComponent<LODGroup>();
            var levels=new LOD[3];
            var finish=new MaterialPropertyBlock();
            finish.SetColor("_Paint",HasWorkDeck ? HullFinish : DockPaint);
            finish.SetColor("_Brightwork",DockTrim);
            finish.SetColor("_Signal",DockSignal);
            for(int i=0;i<3;i++)
            {
                var source=rigModel.transform.Find(part+"_LOD"+i);
                var model=Instantiate(source,mount,false);
                var renderer=model.GetComponent<MeshRenderer>();
                renderer.SetPropertyBlock(finish);
                levels[i]=new LOD(i==0 ? .105f : i==1 ? .031f : .003f,new Renderer[]{renderer});
            }
            group.SetLODs(levels);
            group.RecalculateBounds();
            return mount;
        }

        void SeatWindlass(bool rescue)
        {
            // OceanTest and the standalone prefab have different original hub
            // offsets. Follow the measured spindle while leaving its crank free.
            var winch=rescue ? rescueWinch : portWinch;
            foreach(string part in new[]{"Saddle","Sheave"})
                if(winch.Find(part)?.GetComponent<MeshRenderer>() is MeshRenderer retired)
                    retired.enabled=false;
            Vector3 hub=(rescue ? rescueHub : anchorHub)+WinchOffset(rescue);
            var bearing=Fitting("DrumBearing",helmRig,hub);
            if(!rescue)Fitting("Fairlead",helmRig,hub);
            else
            {
                bearing.localRotation=Quaternion.Euler(0,180,0);
                bearing.localScale=Vector3.one*.77f;
            }
            if(!HasWorkDeck)
            {
                var knee=Fitting("RailKnee",helmRig,hub);
                knee.localRotation=bearing.localRotation;
                knee.localScale=bearing.localScale;
            }
        }
        void RefreshHelm()
        {
            rigReady=true;
            wideRig=Expanded;
            if(HeadlessHull)return;
            if(helmRig)
            {
                helmRig.gameObject.SetActive(false);
                Destroy(helmRig.gameObject);
            }
            helmRig=new GameObject("Helm").transform;
            helmRig.SetParent(transform,false);
            if(AnchorsEnabled)SeatWindlass(false);
            SeatWindlass(true);
            if(HasWorkDeck)
            {
                var family=Alien || Storage.fleetTier is 12 or 13 ? "Comet" : MetalHull ? "Sounding" : "Pilot";
                Fitting(family+"Post",helmRig,new(PilotSide,.06f,1.23f));
                wheel=Fitting(family+"Wheel",helmRig,HelmGrip);
                return;
            }
            var name=(HasCrownfin?"Crown":"Tide")+(Expanded?"Long":"")+"Sweep";
            for(int i=0;i<2;i++)
            {
                Vector3 pivot=new((i*2-1)*(Expanded?1.451f:.88f),.67f,.72f);
                rowlock[i]=Fitting("Thole",helmRig,pivot);
                sweep[i]=Fitting(name,helmRig,pivot);
                immersed[i]=false;
            }
            AnimateHelm(true);
        }

        void AnimateHelm(bool snap=false)
        {
            if(!helmRig)return;
            if(HasWorkDeck)
            {
                wheel.localRotation=Quaternion.AngleAxis(-80*Rudder,Vector3.forward);
                return;
            }
            // Rowing reverses the power arc. A turn checks the inside blade.
            // Feather each blade on recovery, while its inboard grip stays in hand.
            bool rowing=Driver!=0 || Berthing;
            float phase=Stroke*Mathf.PI*2;
            float reach=Expanded ? 1.361f : .715f;
            for(int i=0;i<2;i++)
            {
                int side=i*2-1;
                var oar=sweep[i];
                float force=!rowing ? 0 : Mathf.Clamp(Throttle-side*Rudder,-1,1);
                float effort=Mathf.Abs(force);
                float yaw=Mathf.Cos(phase)*.142f/reach*force;
                float dip=(Expanded ? .295f : .397f)+Mathf.Lerp(.009f*Mathf.Sin(Time.time*1.8f+i),
                    (Expanded?.115f:.14f)*Mathf.Sin(phase),effort);
                // Ship the oars along the outside of the rail when the seat
                // is vacant. The hinged fork turns with the loom, leaving
                // both the boarding plank and the passage between riders free.
                if(!rowing)
                {
                    yaw=1.378f;
                    dip=.009f*Mathf.Sin(Time.time*1.35f+i)-.063f;
                }
                rowlock[i].localRotation=Quaternion.AngleAxis(-side*yaw*Mathf.Rad2Deg,Vector3.up);
                Vector3 aim=new(side*Mathf.Cos(yaw)*Mathf.Cos(dip),-Mathf.Sin(dip),Mathf.Sin(yaw)*Mathf.Cos(dip));
                float roll=Mathf.SmoothStep(0,78,Mathf.Sin(phase)*2+.3f)*effort;
                var pose=Quaternion.FromToRotation(Vector3.right*side,aim)*Quaternion.Euler(roll,side>0 ? 180 : 0,0);
                oar.localRotation=!snap && !rowing && Time.deltaTime>0 ?
                    Quaternion.RotateTowards(oar.localRotation,pose,Time.deltaTime*219) : pose;
                if(effort>.1f)
                {
                    var tip=oar.TransformPoint(Vector3.left*(Expanded ? 1.95f : 1.68f));
                    bool wet=WaterHeightSampler.TrySample(tip,out var water) && tip.y<=water.height;
                    var sea=OceanRenderer.Active;
                    if(sea && sea.HasSnowSurface)sea.TouchSnow(oar,tip,.24f,.18f);
                    if(wet && !immersed[i] && Time.time-sprayStart[i]>.46f)
                    {
                        tip.y=water.height;
                        sprayPoint[i]=tip;
                        sprayStart[i]=Time.time;
                        oarSpray??=new MarineSpray();
                        DiveAudio.Paddle(tip,effort);
                    }
                    immersed[i]=wet;
                }
                else immersed[i]=false;
                oarSpray?.Draw(sprayPoint[i],(Time.time-sprayStart[i])*1.85f,false,.57f,.34f);
            }
        }
        internal bool HelmHand(int side,out Vector3 spot,out Quaternion wrist)
        {
            var part=HasWorkDeck ? wheel : sweep[side<0?0:1];
            if(!part)
            {
                spot=default;
                wrist=default;
                return false;
            }
            if(HasWorkDeck)
            {
                spot=part.TransformPoint(.241f*side,.054f,0);
                wrist=part.rotation*Quaternion.Euler(-82,-side*8,-side*14);
            }
            else
            {
                spot=part.TransformPoint(Expanded ? 1.361f : .715f,0,0);
                // Roll around the forearm, keeping the fingertips pointing past
                // the shaft. A world-space bank would point both wrists sideways.
                wrist=transform.rotation*Quaternion.Euler(-65,-side*5,0)*Quaternion.AngleAxis(-side*79,Vector3.up);
            }
            return true;
        }
    }
}
