using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        void WrenInput(int action,int target=0,float turn=0,float drive=0)
        {
            var msg=new CoopInput{type="wren",slot=action,revision=rescueBoat?.serial??launchNumber,specimen=target,x=turn,z=drive};
            if(school.Replica)Send(msg);
            else if(peers.TryGetValue(MyBerth,out var p))WrenOrder(MyBerth,p,msg);
            if(action!=2 && ledgerOpen)CloseLedger();
        }

        void HideWren()
        {
            if(wrenRoot)RemoveWatchPart(wrenRoot);
            if(wrenMount)RemoveWatchPart(wrenMount);
            wrenMotor=wrenMount=wrenRoot=null;
            if(local?.Motor && local.Motor.RaftSeat && !local.Motor.Pressurized)local.Motor.ReleaseRaft();
            visibleSkiff=0;
        }
        void RenderWren()
        {
            var w=rescueBoat;
            if(w==null || Race || !local.Profile.Boat || school.Replica && Time.unscaledTime-skiffAt>2.25f)
            {
                if(wrenRoot || visibleSkiff!=0 || local.Motor.RaftSeat && !local.Motor.Pressurized)
                {
                    if(school.Replica)RideWren(null,true);
                    HideWren();
                }
                return;
            }
            var hull=local.Profile.Boat;
            if(w.serial!=visibleSkiff || !wrenRoot)
            {
                HideWren();
                visibleSkiff=w.serial;
                wrenRoot=NewPart("Wren",transform,Vector3.zero);
                wrenRoot.SetPositionAndRotation(w.point,Quaternion.Euler(0,w.yaw,0));
                FoundryPart("WrenHull",wrenRoot,Vector3.zero);
                wrenMotor=NewPart("Tiller",wrenRoot,new Vector3(0,.1f,-1.368f));
                FoundryPart("WrenMotor",wrenMotor,Vector3.zero);
                wrenMount=NewPart("Recovery rollers",transform,Vector3.zero);
                FoundryPart("WrenCradle",wrenMount,Vector3.zero);
                DiveAudio.Play("LiftRatchet",.4f,w.point);
            }
            var q=WrenDock(hull);
            float now=TideClock;
            float release=Mathf.SmoothStep(0,1,now-w.released);
            wrenMount.SetPositionAndRotation(q,hull.transform.rotation*Quaternion.Euler(0,0,-16*release));
            float blend=school.Replica?1-Mathf.Exp(-17*Time.deltaTime):1;
            var surface=w.point;
            surface.y=WaterHeightSampler.Sample(surface).height+(1-release)*.254f;
            float rock=Mathf.Sin(2.4f*now);
            wrenRoot.SetPositionAndRotation(Vector3.Lerp(wrenRoot.position,surface,blend),
                Quaternion.Slerp(wrenRoot.rotation,Quaternion.Euler(-.47f*w.speed+rock*1.18f,w.yaw,rock*1.83f-w.rudder*w.speed),blend));
            wrenMotor.localRotation=Quaternion.Euler(-47*(1-release),-28*w.rudder,0);
            if(school.Replica)RideWren(w,true);
            var helm=Source(w.pilot);
            if(helm?.Visuals)helm.Visuals.SetTiller(wrenMotor);
            if(w.rider!=0 && Source(w.rider)?.Visuals is FirstPersonBodyVisuals passenger && passenger)
                passenger.SetTiller(null);
            if(w.pilot!=MyBerth || Time.unscaledTime<nextTiller)return;
            nextTiller=Time.unscaledTime+.104f;
            var kb=Keyboard.current;
            bool active=kb!=null && Application.isFocused && !ledgerOpen && !local.Inventory.IsOpen &&
                !local.Motor.MenuOpen && !panel && stage==null;
            float turn=active?kb.dKey.ReadValue()-kb.aKey.ReadValue():0;
            float drive=active?kb.wKey.ReadValue()-kb.sKey.ReadValue():0;
            WrenInput(2,0,turn,drive);
        }
        string WrenHint()
        {
            if(rescueBoat==null || !wrenRoot || !local.Profile.Boat)return null;
            var w=rescueBoat;
            if(w.pilot==MyBerth)
            {
                var target=Source(w.distress);
                bool returning=w.rider!=0 || target==null || target.Health.IsDead || !target.Motor.IsSwimming;
                string where=returning?"Cradle   ·   "+Bearing(local.Motor.View,wrenMount.position):
                    "Swimmer   ·   "+Bearing(local.Motor.View,target.Body.position);
                return $"Wren   ·   WASD   ·   {w.speed:0.0} m/s   ·   {where}   ·   [M] Rescue";
            }
            if(w.rider==MyBerth)return "Wren   ·   [M] Rescue to leave your seat";
            return w.distress==MyBerth?"Wren   ·   "+Bearing(local.Motor.View,wrenRoot.position)+"   ·   [M] Rescue to board":null;
        }
    }
}
