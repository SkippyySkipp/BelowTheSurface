using BelowTheSurface.Ocean;
using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        bool NaturalPassage(OceanEvents.Definition d,Diver lead)
        {
            if(!Passages.Warned(d.id))return true;
            if(Race || lead.Profile.Learning || lead.Profile.AtHarbor || lead.Health.IsDead ||
                lead.Motor.Hooked || lead.Motor.Pulling || lead.Motor.InGuardianAttack || lead.alarm!=0 ||
                lead.Motor.Struggling || OceanRenderer.Gale || OceanRenderer.Pocket(lead.Motor.View.position)>0)return false;
            var sea=OceanRenderer.Active;
            if(sea.Settings.waterLevel-lead.Motor.View.position.y>15 || sea.GaleCountdown<Passages.Notice+8)return false;
            if(d.id==Passages.Eclipse)return sea.Climate.moon>.72f;
            return !OceanRenderer.BloodMoon && (d.id!=Passages.Spiral || sea.Climate.winter<.24f);
        }

        bool OpenPatch(ref OceanEvent e,OceanEvents.Definition d,float surface)
        {
            e.center+=e.Course*(d.radius*.83f);
            e.center.y=e.id==Passages.Spiral?surface-.52f:Mathf.Max(e.center.y,surface-7.9f);
            e.center.y=Mathf.Min(e.center.y,surface-(e.id==Passages.Spiral?.52f:3.61f));
            float safety=d.radius+10;
            foreach(var b in berths.Values)
                if(b.planted && (b.coast-e.center).sqrMagnitude<(safety+44)*(safety+44))return false;
            if(Wreck is { } site && ((site.origin-e.center).sqrMagnitude<safety*safety ||
                site.morrow is {revision:>0} cutaway && cutaway.Within(e.center,safety) ||
                site.reef is {revision:>0} reef && reef.UnderReef(e.center,safety) ||
                site.gannet is {revision:>0} mine && mine.UnderTrack(e.center,safety)))return false;
            if(DivingBell.Intersects(e.center,safety))return false;
            foreach(var peer in peers.Values)
            {
                var boat=peer.Diver.Profile.Boat;
                if(boat && Vector3.ProjectOnPlane(boat.transform.position-e.center,Vector3.up).sqrMagnitude<safety*safety)return false;
            }
            if(Physics.CheckSphere(e.center,3.5f,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))return false;
            for(int k=0;k<13;k++)
            {
                float a=k*(Mathf.PI/6);
                var p=e.center+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(k==12?0:d.radius*.86f);
                float floor=Seafloor.Height(p);
                if(!float.IsFinite(floor) || floor>e.center.y-4 || OceanRenderer.Active.ReefAt(p,2.3f,out _))return false;
            }
            return true;
        }
        static Vector3 TidePush(OceanEvent e,OceanEvents.Definition d,float now,Diver diver)
        {
            var m=diver.Motor;
            if(e.id==Passages.Spiral && (m.Hooked || m.Pulling || m.Struggling || m.Carried || m.Carrying ||
                m.InGuardianAttack || diver.Health.IsDead || m.Aboard || DivingBell.Sheltered(m.View.position) ||
                OceanRenderer.Pocket(m.View.position)>0))return Vector3.zero;
            return Passages.Stream(e,d,now,diver.Body.position);
        }
        static bool ShouldEnd(OceanEvent e,OceanRenderer sea)
        {
            if(!Passages.Warned(e.id))return false;
            return sea.GaleCountdown<=0 || (e.id==Passages.Eclipse?!OceanRenderer.BloodMoon:OceanRenderer.BloodMoon) ||
                e.id==Passages.Spiral && sea.Climate.winter>.31f;
        }
        static string PassageAdvice(OceanEvent e,OceanEvents.Definition d,float clock,Vector3 delta,Vector3 facing)
        {
            float lead=Passages.Notice-(clock-e.start);
            if(lead>0)return $"{d.title} in {Mathf.CeilToInt(lead)} s   ·   {Passages.Turn(delta,facing)} to avoid";
            if(delta.magnitude>d.radius)return $"{d.title}   ·   Edge {delta.magnitude-d.radius:0} m   ·   {Passages.Turn(delta,facing)} to bypass";
            return e.id switch
            {
                Passages.Spiral=>"Whirlpool   ·   "+Passages.Turn(delta,facing)+" across the foam",
                Passages.Bloom=>"Red tide   ·   +40% on the rust shoal   ·   "+Passages.Turn(delta,facing)+" to leave",
                _=>"Pale crown   ·   Find the first silver swimmer before the light fades"
            };
        }
    }
}
