using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using NightSign=BelowTheSurface.Ocean.NightWatch.Sign;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int brushingWatch;
        float brushPulse,brushStarted;

        static bool EmptyGrip(Diver d)=>!d.Profile.VacuumInHand && d.Inventory.SelectedSlot is not {IsEmpty:false};
        internal static bool LimpetSeat(BoatPrefab v,out Vector3 seat)
        {
            // Use the boat's own fixed hull colliders. Omit either winch, the stern and the ladder.
            var frame=v.transform;
            // The two skiffs use a flat deck collision slab above their curved garboards.
            // Station -0.97 from the Tidefin/Crownfin loft, between strakes 1 and 2.
            if(!v.HasWorkDeck)
            {
                seat=new Vector3(.618f,-.258f,.97f);
                return frame.TransformPoint(seat).y<OceanRenderer.Active.Settings.waterLevel-.08f;
            }
            float side=v.HalfBeam;
            foreach(float z in new[]{.97f,.82f,1.11f})
            {
                var ray=new Ray(frame.TransformPoint(side+1.5f,-.29f,z),-frame.right);
                float best=0;
                foreach(var c in v.GetComponentsInChildren<Collider>())
                {
                    if(c.isTrigger || !c.enabled || !c.Raycast(ray,out var hit,4.1f))continue;
                    var q=frame.InverseTransformPoint(hit.point);
                    if(q.x>best && q.x<side+.3f)best=q.x;
                }
                if(best<.28f)continue;
                seat=new Vector3(best,-.29f,z);
                return frame.TransformPoint(seat).y<OceanRenderer.Active.Settings.waterLevel-.11f;
            }
            seat=default;
            return false;
        }

        static Vector3 Sleeve(Diver d)=>d.Motor.View.position+d.Body.forward*.29f-d.Body.right*.18f-Vector3.up*.34f;
        internal static float BrushSeconds(NightWatch w,int id)=>w.sign==NightSign.Limpet?1.33f:w.observer==id?1.86f:.91f;
        bool HandleRange(int id,Diver d,NightWatch w)
        {
            if(!CanClean(d) || !EmptyGrip(d) || d.Motor.MenuOpen || d.Inventory.IsOpen || w.reveal>0 ||
                d.Health.Critical || !d.Profile.Boat || d.Motor.LifeVest)return false;
            var eye=d.Motor.View;
            if(w.sign==NightSign.Limpet)
            {
                var v=d.Profile.Boat;
                var q=v.transform.TransformPoint(w.point+Vector3.right*.31f);
                return !v.Underway && v.AnchorDown>=.98f && Aimed(eye,q,1.24f,.81f) &&
                    Vector3.Dot(eye.position-q,v.transform.right)>-.08f && !school.Obstructed(eye,q-eye.position);
            }
            if(w.sign!=NightSign.Louse)return false;
            if(id==w.observer)return true;
            var patient=Source(w.observer);
            if(patient==null || !CanClean(patient) || patient.Profile.Boat!=d.Profile.Boat)return false;
            var at=Sleeve(patient);
            return Aimed(eye,at,1.26f,.76f) && !school.Obstructed(eye,at-eye.position);
        }
        void BreakContact(NightWatch w)
        {
            if(w.helper==0)return;
            w.helper=0;
            w.brushAt=w.lastBrush=0;
            nextHarbor=0;
        }
        void HandleHitch(int id,Peer peer,CoopInput request)
        {
            var w=ActiveWatch;
            if(w==null || w.version!=request.revision || !peer.Harbor.arrived || w.reveal>0 && w.sign!=NightSign.Mason)return;
            if(w.sign==NightSign.Mason)
            {
                if(request.slot==3)RetrieveMason(w,id,peer);
                return;
            }
            if(request.slot==0)
            {
                if(w.helper==id)BreakContact(w);
                return;
            }
            if(!HandleRange(id,peer.Diver,w))return;
            float now=Time.time;
            if(w.helper!=0 && now-w.lastBrush>.42f)BreakContact(w);
            if(request.slot==1 && w.helper==0)
            {
                w.helper=id;
                w.lastBrush=w.brushAt=now;
                nextHarbor=0;
                return;
            }
            if(w.helper!=id || request.slot!=2)return;
            w.lastBrush=now;
            if(now-w.brushAt<BrushSeconds(w,id))return;
            w.reveal=now;w.finish=now+2.22f;
            BreakContact(w);
            NoteWatch(id,peer.Diver,w.sign);
            if(w.sign==NightSign.Louse && id!=w.observer && peers.TryGetValue(w.observer,out var patient))
                NoteWatch(w.observer,patient.Diver,w.sign);
        }
        void TendHitch(Berth b,NightWatch w,BoatPrefab vessel,float now)
        {
            if(w.reveal>0)return;
            if(w.helper>0 && (!peers.TryGetValue(w.helper,out var who) || now-w.lastBrush>.42f ||
                !HandleRange(w.helper,who.Diver,w)))BreakContact(w);
            if(w.sign==NightSign.Limpet)
            {
                if(vessel.Underway || vessel.AnchorDown<.98f || vessel.Bell.Out)CloseWatch(b,now);
                return;
            }
            if(!peers.TryGetValue(w.observer,out var target) || !CanClean(target.Diver) ||
                target.Diver.Profile.Boat!=vessel || target.Diver.Motor.LifeVest)
            {CloseWatch(b,now);return;}
            var vit=target.Diver.Vitals;
            if(vit.GodMode || vit.UnlimitedOxygen || vit.OxygenNormalized<=.4f)
            {CloseWatch(b,now);return;}
            if(now-w.start<6 || now-w.lastDrain<.98f || w.drained>=4)return;
            w.lastDrain=now;
            // At most one half-unit per second, four units overall, never below 40%.
            if(vit.Decant(.5f,Max(12,vit.MaximumOxygen*.4f)))w.drained+=.5f;
        }
        void SendHitch(int version,int phase)
        {
            var action=new CoopInput{type="hitch",revision=version,slot=phase};
            if(school.Replica)Send(action);
            else if(peers.TryGetValue(1,out var host))HandleHitch(1,host,action);
        }
        void EndBrush()
        {
            if(brushingWatch>0)SendHitch(brushingWatch,0);
            brushingWatch=0;
        }
        string HitchHint(bool pressed)
        {
            var w=ActiveWatch;
            if(w==null || w.reveal>0 && w.sign!=NightSign.Mason)return null;
            if(w.sign==NightSign.Mason)return MasonHint(w,pressed);
            if(w.sign is not (NightSign.Louse or NightSign.Limpet))return null;
            var key=local.Interaction.InteractKey;
            bool self=w.sign==NightSign.Louse && w.observer==MyBerth;
            if(self && !EmptyGrip(local))return "Salt louse   ·   Empty your hand to brush it away";
            if(!HandleRange(MyBerth,local,w))return null;
            bool held=Keyboard.current!=null && Keyboard.current[key].isPressed && local.Motor.HasGameplayPointer;
            if(!held || brushingWatch!=w.version)EndBrush();
            if(w.helper!=0 && w.helper!=MyBerth)return "A crewmate is helping";
            string what=self?w.Age(TideClock)<6?"Salt louse   ·   Leak in "+CeilToInt(6-w.Age(TideClock))+" s":"Brush off salt louse":
                w.sign==NightSign.Limpet?"Ease off the suction cups":"Brush your buddy’s sleeve";
            if(pressed && held && brushingWatch==0)
            {
                brushingWatch=w.version;brushStarted=Time.time;brushPulse=Time.time+.125f;
                SendHitch(w.version,1);
            }
            if(brushingWatch==0)return $"[Hold {key}]   "+what;
            if(Time.time>=brushPulse)
            {
                brushPulse=Time.time+.117f;
                SendHitch(w.version,w.helper==MyBerth?2:1);
            }
            return what+"   ·   "+RoundToInt(Clamp01((Time.time-brushStarted)/BrushSeconds(w,MyBerth))*100)+"%";
        }
    }
}
