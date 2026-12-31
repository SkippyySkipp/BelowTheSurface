using BelowTheSurface.Ocean;
using BelowTheSurface.Boats;
using BelowTheSurface.Player;
using UnityEngine;
using static UnityEngine.Mathf;
using A=BelowTheSurface.Ocean.GuardianAttack;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static bool CapturedBy(WorldState frame,int id)
        {
            if(frame?.guardians!=null)
                foreach(var g in frame.guardians)
                    if(g.victim==id && A.Captive(g.phase))return true;
            return false;
        }

        static Vector3 Chest(Diver d) => d.Body.position+Vector3.up*1.02f;

        static void ReleaseDiver(Watch w,bool thrown)
        {
            var motor=w.prey?.Motor;
            if(motor && A.Captive(w.pose.phase) && motor.InGuardianAttack)
            {
                motor.FreeFromGuardian(thrown);
                motor.CorrectOwner();
            }
            w.prey=null;
            w.pose.victim=0;
        }

        static void CancelAttack(Watch w)
        {
            ReleaseDiver(w,false);
            w.pose.phase=A.Patrol;
            w.pose.progress=0;
        }

        void ClearAttacks()
        {
            if(watches!=null)foreach(var watch in watches)if(watch!=null)CancelAttack(watch);
            if(local?.Motor)local.Motor.FreeFromGuardian(false);
            foreach(var d in avatars.Values)if(d.Motor)d.Motor.FreeFromGuardian(false);
        }

        static void Phase(Watch w,byte phase,float now,float seconds)
        {
            w.pose.phase=phase;
            w.pose.progress=0;
            w.started=now;
            w.until=now+Max(.04f,seconds);
            w.source=w.pose.grip;
        }

        static void RecoverAttack(Watch w,float now)
        {
            bool thrown=w.pose.phase==A.Throw;
            ReleaseDiver(w,thrown);
            if(!thrown)
            {
                bool missed=w.pose.phase is A.Telegraph or A.Lunge;
                w.ready=now+(missed && w.rig.missCooldown>=0 ? w.rig.missCooldown : w.rig.cooldown);
            }
            Phase(w,A.Recover,now,w.rig.recovery);
        }

        void AdvanceGuardian(int index,float now,float dt)
        {
            var site=grounds[index];
            var w=watches[index];
            ref var g=ref w.pose;
            var rig=w.rig;
            if(!rig){ CancelAttack(w); w.pilot.Step(ref g,null,dt); return; }
            if(A.Active(g.phase))
            {
                g.progress=InverseLerp(w.started,w.until,now);
                if(g.phase==A.Recover)
                {
                    g.grip=Vector3.Lerp(w.source,g.position+A.Basis(g.forward)*rig.socket,A.Ease(g.progress));
                    if(g.progress>=1)CancelAttack(w);
                }
                else AnimateStrike(w,index,now,dt);
                return;
            }

            Diver target=null;
            int id=0;
            float best=float.PositiveInfinity;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d==null || Pacified(d,index) || d.zone!=index || d.alarm!=Pursued || !Diving(d) || Protected(d)
                    || d.Motor.Struggling || d.Motor.Carried || d.Motor.Carrying)continue;
                float sq=(Chest(d)-g.position).sqrMagnitude;
                // Do not let a nearer diver behind rock monopolize pursuit.
                if(d.unseenFor>0)sq+=10000;
                if(sq<best){best=sq;target=d;id=pair.Key;}
            }
            Vector3? goal=null;
            if(target!=null && now>=w.ready)
            {
                if(g.phase!=A.Pursue)school.ScatterFrom(g.position,15,Vector3.zero);
                g.phase=A.Pursue;
                var point=target.unseenFor>0 ? target.lastSeen : Chest(target);
                goal=point;
                bool faces=best<4 || Vector3.Dot(g.forward,(point-g.position).normalized)>=rig.facing;
                if(target.unseenFor==0 && faces && best<=rig.reach*rig.reach &&
                    !school.Obstructed(target.Motor.View,g.position-target.Motor.View.position))
                {
                    // Keep the same victim throughout the warning, even in a crowd.
                    w.prey=target;
                    g.victim=id;
                    w.aim=w.touch=point;
                    w.lastTrack=now;
                    w.velocity=Vector3.zero;
                    // At point-blank range start behind the contact plane.
                    // The jaws must pass forward across it even on a short strike.
                    w.drawBack=Max(.67f,rig.socket.z-Vector3.Dot(point-g.position,A.Basis(g.forward)*Vector3.forward)+1.1f);
                    g.grip=g.position+A.Basis(g.forward)*rig.socket;
                    Phase(w,A.Telegraph,now,rig.warning);
                    return;
                }
            }
            else
            {
                if(now<w.searchUntil && (w.search-g.position).sqrMagnitude>8)goal=w.search;
                else if(now>=w.ready)foreach(var peer in peers.Values)
                {
                    var d=peer.Diver;
                    if(d==null || Pacified(d,index) || d.zone!=index || d.concealed || d.suspicion<.32f || d.unseenFor>.7f)continue;
                    goal=d.lastSeen;
                    break;
                }
                g.phase=goal.HasValue ? A.Detect : A.Patrol;
            }
            w.pilot.Step(ref g,goal,dt);
        }

        void AnimateStrike(Watch w,int index,float now,float dt)
        {
            ref var g=ref w.pose;
            var a=w.rig;
            var d=w.prey;
            bool held=A.Captive(g.phase);
            if(d==null || !d.Motor || !peers.TryGetValue(g.victim,out var peer) || peer.Diver!=d ||
                !Diving(d) || Pacified(d,index) || d.Motor.Carried || d.Motor.Pulling || d.Profile.GodMode || d.Health.GodMode ||
                DivingBell.Sheltered(d.Motor.View.position) ||
                (!held && (d.zone!=index || d.alarm!=Pursued || Protected(d) || d.Motor.Struggling)) ||
                (held && !d.Motor.InGuardianAttack))
            {
                RecoverAttack(w,now);
                return;
            }

            float t=g.progress;
            var axes=A.Basis(g.forward);
            var m=d.Motor;
            switch(g.phase)
            {
                case A.Telegraph:
                    // Read the swim line early, then leave a fixed dodge window.
                    // Sample displacement so both owner snapshots and local movement work.
                    if(now-w.started < a.tracking && w.until-now>.5f && d.unseenFor==0 && dt>0)
                    {
                        Vector3 sample=Chest(d);
                        // Measure across several network updates. Per-frame velocity
                        // would read zeroes and spikes on a high-FPS host.
                        float interval=now-w.lastTrack;
                        if(interval>=.12f)
                        {
                            var swim=Vector3.ClampMagnitude((sample-w.touch)/interval,8);
                            w.velocity=Vector3.Lerp(w.velocity,swim,1-Exp(-8*interval));
                            w.touch=sample;
                            w.lastTrack=now;
                        }
                        var lead=Vector3.ClampMagnitude(w.velocity*(w.until-now+a.lunge),a.maxLead);
                        var line=Vector3.ClampMagnitude(sample+lead-g.position,a.reach+2);
                        if(line.sqrMagnitude>.01f)
                        {
                            g.forward=Vector3.RotateTowards(g.forward,line.normalized,2.4f*dt,0);
                            axes=A.Basis(g.forward);
                            w.aim=g.position+line;
                        }
                    }
                    g.grip=Vector3.Lerp(w.source,g.position+axes*(a.socket+new Vector3(0,.21f,-w.drawBack)),A.Ease(t));
                    if(t>=1)Phase(w,A.Lunge,now,a.lunge);
                    break;
                case A.Lunge:
                    g.grip=Vector3.Lerp(w.source,w.aim,A.Ease(t));
                    if(t<1)break;
                    var chest=Chest(d);
                    if((g.grip-chest).sqrMagnitude>a.contact*a.contact ||
                        school.Obstructed(m.View,g.position-m.View.position) ||
                        !LegendGrounds.OpenWater(g.position,chest))
                    {
                        RecoverAttack(w,now);
                        break;
                    }
                    // Close on the current chest before loading the body. The
                    // first frame moves no player, even on a glancing hit.
                    w.touch=chest;
                    Phase(w,A.Grab,now,a.clasp);
                    m.CorrectOwner();
                    break;
                case A.Grab:
                    g.grip=Vector3.Lerp(w.source,w.touch,A.Ease(t));
                    if(t>=1)Phase(w,A.Thrash,now,a.thrash);
                    break;
                case A.Thrash:
                    Vector3 desired=w.touch+axes*a.Swing(t);
                    bool clear=m.SweepGuardian(desired-Vector3.up*1.02f,dt);
                    g.grip=Chest(d);
                    if(!clear && (g.grip-desired).sqrMagnitude>.49f)
                    {
                        RecoverAttack(w,now);
                        break;
                    }
                    if(t<1)break;
                    // The jaw-opening event is the sole damage edge. Change
                    // state before callbacks, including lethal damage and death.
                    Phase(w,A.Throw,now,a.tumble);
                    w.ready=now+a.cooldown;
                    w.velocity=axes*Vector3.forward*a.impulse+Vector3.up*a.lift;
                    // GuardianHit accepts a fraction of maximum health. Rounding .5 here
                    // would grant the shield while discarding the entire bite.
                    d.Health.GuardianHit(a.damage*(1-.04f*d.Profile.Research(5)),a.protection);
                    if(d.Health.IsDead){ RecoverAttack(w,now);return; }
                    break;
                case A.Throw:
                    g.grip=Vector3.Lerp(w.source,g.position+axes*a.socket,A.Ease(t));
                    float step=Min(.1f,Max(0,dt));
                    float decay=Exp(-a.drag*step);
                    var offset=w.velocity*(a.drag>.001f ? (1-decay)/a.drag : step);
                    if(!m.SweepGuardian(d.Body.position+offset,step))w.velocity=Vector3.zero;
                    else w.velocity*=decay;
                    if(t>=1){ RecoverAttack(w,now);return; }
                    break;
            }
            if(A.Captive(g.phase))m.ReactToGuardian(a,g);
        }

        void ReadGuardianMotion(BoatTestPlayer m,int id)
        {
            if(watches!=null)foreach(var w in watches)
                if(w.awake && w.pose.victim==id && A.Captive(w.pose.phase))
                {
                    m.ReactToGuardian(w.rig,w.pose);
                    return;
                }
            m.FreeFromGuardian(m.BitePose.phase==A.Throw);
        }
    }
}
