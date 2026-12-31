using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // One pilot per active hunt on the host. Remote divers get the existing
    // position, facing and attack state. They do not run a second pursuit.
    internal sealed class GuardianPatrol
    {
        internal readonly struct Shape
        {
            internal readonly float span, below, above, radius, cruise, turn;
            // Swept horizontal reach, lowest and highest animated extremity,
            // orbit size, patrol speed and yaw limit in degrees per second.
            internal Shape(float reach,float low,float high,float loop,float speed,float yaw)
            {span=reach;below=low;above=high;radius=loop;cruise=speed;turn=yaw;}
        }

        internal static readonly Shape[] Shapes={
            new(19,5.7f,6,8.3f,3.15f,70),   // Megalodon
            new(16,12.1f,11.2f,5.6f,1.53f,52), // Kraken
            new(13,6.8f,8.2f,4.5f,1.21f,57),   // Scylla
            new(25,6f,6.1f,8.6f,3.07f,67),   // Jörmungandr
            new(13,10.6f,8.6f,5.2f,1.46f,50),  // Umibōzu
            new(29,7.6f,8.1f,8.9f,2.69f,49),   // Leviathan
            new(21,11.4f,13,5.9f,1.37f,48)     // Cthulhu
        };

        readonly LegendGrounds home;
        readonly Shape shape;
        readonly bool swims;
        readonly float sense;
        float orbit,beat,yawRate,pitchRate;
        float bottom,ceiling;
        Vector3 checkedAt,velocity;
        bool sampled,returning;
        int previous;

        internal GuardianPatrol(LegendGrounds site)
        {
            home=site;
            int id=(int)site.hunt.kind;
            shape=Shapes[id];
            swims=site.hunt.kind is Legend.Megalodon or Legend.Midgard or Legend.Leviathan;
            orbit=id*2.3f+.26f;
            beat=id*1.28f;
            sense=(id&1)==0?1:-1;
        }

        internal static float KrakenCeiling(Vector3 point)
        {
            var sea=OceanRenderer.Active;
            float water=sea.Settings.waterLevel;
            if(WaterHeightSampler.TrySample(point,out var wave))water=Min(water,wave.height);
            return water-Shapes[(int)Legend.Kraken].above-.5f;
        }

        internal GuardianPose Spawn()
        {
            Vector3 radial=LegendGrounds.Radial(orbit);
            Vector3 p=home.center+radial*shape.radius;
            p=DeepWater.FreeWater(p,3.2f);
            Sound(p);
            p.y=Clamp(p.y,bottom+.6f,ceiling);
            if(home.hunt.kind==Legend.Kraken)p.y=Min(p.y,KrakenCeiling(p));
            var dir=LegendGrounds.Radial(orbit+sense*(swims?PI*.54f:PI*.79f));
            return new GuardianPose{index=(byte)home.hunt.kind,position=p,forward=dir};
        }

        void Sound(Vector3 at)
        {
            // The bed consists of 2 m triangles. Bound the entire swept disc
            // (including the tail in a turn) by the highest surrounding vertices.
            // Reuse the world's height cache. A 4 m margin covers the next swim
            // step and every corner of the enclosing triangles.
            // The seabed under a vertical chase does not change with altitude.
            var drift=at-checkedAt;
            if(sampled && drift.x*drift.x+drift.z*drift.z<1.44f)return;
            var sea=OceanRenderer.Active;
            var map=sea.Discoveries;
            float r=shape.span+4.25f;
            float bed=float.NegativeInfinity;
            for(float z=Ceil((at.z-r)*.5f)*2;z<=at.z+r;z+=2)
            {
                float w=Sqrt(Max(0,r*r-(z-at.z)*(z-at.z)));
                for(float x=Ceil((at.x-w)*.5f)*2;x<=at.x+w;x+=2)
                    bed=Max(bed,map.VertexHeight(sea,x,z));
            }
            bottom=bed+shape.below;
            ceiling=Max(bottom+.7f,sea.Settings.waterLevel-shape.above);
            sampled=true;
            checkedAt=at;
        }

        // Glide around the rim of a hiding place instead of teleporting four
        // metres sideways the instant a head reaches it.
        static void Avoid(Vector3 p, Vector3 center,float radius,ref Vector3 travel)
        {
            var d=p-center;
            if(d.sqrMagnitude>(radius+3.5f)*(radius+3.5f))return;
            Deflect(d.normalized,d.magnitude-radius,ref travel);
        }

        static void Deflect(Vector3 n,float clearance,ref Vector3 travel)
        {
            float approach=-Vector3.Dot(travel,n);
            if(approach<=0)return;
            var tangent=Vector3.Cross(n,Vector3.up);
            if(Vector3.Dot(tangent,travel)<0)tangent=-tangent;
            float force=1-SmoothStep(0,1,clearance/3.5f);
            travel+=(n+.6f*tangent)*(force*approach);
        }

        internal void Step(ref GuardianPose g,Vector3? target,float elapsed)
        {
            float dt=Clamp(elapsed,0,.1f);
            if(dt<=0)return;
            Sound(g.position);
            bool attack=g.phase==2;
            bool pursuit=target.HasValue && !attack;
            var offset=g.position-home.center;
            var flat=new Vector3(offset.x,0,offset.z);
            if(!target.HasValue && previous is 1 or 2)
            {
                // Rejoin the nearest portion of the patrol after a miss.
                orbit=Atan2(flat.x,flat.z);
                returning=true;
            }
            previous=g.phase;
            beat+=dt;
            if(!target.HasValue)
                orbit=Repeat(orbit+sense*dt*shape.cruise/shape.radius*(.91f+.16f*Sin(beat*.71f)),2*PI);
            var radial=LegendGrounds.Radial(orbit);
            var tangent=LegendGrounds.Radial(orbit+sense*PI*.5f);
            float radius=shape.radius+.81f*Sin(orbit*2+.53f)+.44f*Sin(beat*.73f);
            float rise=1.17f*Sin(beat*.43f+orbit)+.48f*Sin(beat*.94f);
            Vector3 patrol=home.center+radial*radius+Vector3.up*rise;
            bool chasing=pursuit && g.phase==GuardianAttack.Pursue;
            // Use a shallower approach during a chase, while keeping the body pivot
            // submerged. Ease back down after breaking contact, even near the surface.
            float top=chasing ? Max(ceiling,OceanRenderer.Active.Settings.waterLevel-Max(4,shape.above*.62f)) : ceiling;
            bool kraken=home.hunt.kind==Legend.Kraken;
            if(kraken)top=Min(top,KrakenCeiling(g.position));
            var goal=target??patrol;
            goal.y=Clamp(goal.y,bottom+.73f,top);
            var desired=goal-g.position;
            float speed=chasing ? Clamp(home.hunt.speed*1.52f,6.35f,8.45f) : shape.cruise;
            if(!target.HasValue)
            {
                if(returning && desired.sqrMagnitude<10)returning=false;
                desired+=tangent*(returning?1.61f:3.74f);
                if(returning)speed*=1.24f;
                speed=Lerp(speed,6.35f,InverseLerp(10,32,offset.y));
            }
            // Keep enough room to turn toward a nearby diver. Otherwise the
            // pivot can overrun the target before the jaw has finished aiming.
            if(pursuit && g.phase==GuardianAttack.Pursue)
            {
                float range=(target.Value-g.position).magnitude;
                desired*=SmoothStep(0,1,InverseLerp(3.2f,6,range));
            }
            desired=Vector3.ClampMagnitude(desired*(pursuit?1.4f:.86f),speed);
            foreach(var p in home.shelters)Avoid(g.position,p,4.06f,ref desired);
            foreach(var reef in home.reefs)
            {
                if(reef.drift || g.position.y>reef.crown.y+5)continue;
                var column=reef.crown;
                column.y=g.position.y;
                Avoid(g.position,column,reef.radius+4.5f,ref desired);
            }
            // Start banking before the hard sweep reaches a deep-water spire.
            // The expanded core is only used to anticipate collisions.
            var clear=DeepWater.ClearStone(g.position,7.6f);
            var nudge=clear-g.position;
            if(nudge.sqrMagnitude>.0001f)
                Deflect(nudge.normalized,3.5f-nudge.magnitude,ref desired);
            // Armour and tails follow the arc. Upright sentinels can drift
            // sideways while sweeping their gaze between the relics.
            Vector3 look=target.HasValue?target.Value-g.position:desired;
            if(!target.HasValue && !returning)
            {
                float index=Repeat(beat*.21f,home.prizes.Length);
                int slot=(int)index;
                Vector3 relic=Vector3.Lerp(home.prizes[slot],home.prizes[(slot+1)%home.prizes.Length],
                    SmoothStep(0,1,index-slot));
                Vector3 cache=Vector3.Lerp(home.center,relic,swims?.21f:.39f)-g.position;
                float scan=.5f+.5f*Sin(.63f*beat+.6f*orbit);
                look=Vector3.Slerp(look.normalized,cache.normalized,swims?.08f+.19f*scan:.48f+.42f*scan);
                look.y+=.115f*Sin(.72f*beat)-.065f;
            }
            if(!attack)
            {
                float yaw=Atan2(g.forward.x,g.forward.z)*Rad2Deg;
                float pitch=Asin(Clamp(g.forward.y,-1,1))*Rad2Deg;
                float span=new Vector2(look.x,look.z).magnitude;
                float azimuth=span>.045f?Atan2(look.x,look.z)*Rad2Deg:yaw;
                float slope=Clamp(Atan2(look.y,Max(span,.03f))*Rad2Deg,-74,74);
                float maxTurn=shape.turn*(pursuit?1:.63f);
                if(chasing)maxTurn=swims ? 80f : 74f;
                yawRate=MoveTowards(yawRate,Clamp(DeltaAngle(yaw,azimuth)*3,-maxTurn,maxTurn),maxTurn*4*dt);
                pitchRate=MoveTowards(pitchRate,Clamp((slope-pitch)*3,-43,43),167*dt);
                yaw+=yawRate*dt;
                pitch=Clamp(pitch+pitchRate*dt,-75,75);
                Vector3 across=LegendGrounds.Radial(yaw*Deg2Rad);
                g.forward=across*Cos(pitch*Deg2Rad)+Vector3.up*Sin(pitch*Deg2Rad);
                if(swims)
                {
                    // A long animal swings its head first and never reverses
                    // through its own tail to get back onto the circuit.
                    var horizontal=new Vector3(desired.x,0,desired.z);
                    float along=Vector3.Dot(across,horizontal);
                    var steer=across*Max(0,along);
                    if(along<0)steer+=across*.34f;
                    var slip=horizontal-across*along;
                    desired=steer+.28f*slip+Vector3.up*desired.y;
                }
            }
            else
            {
                yawRate=pitchRate=0;
                // Ease back against the current before the committed bite.
                desired=-g.forward*.57f;
            }
            if(chasing)desired=Vector3.ClampMagnitude(desired,speed);
            float response=attack?6:chasing?5.2f:pursuit?3.4f:2.4f;
            velocity=Vector3.Lerp(velocity,desired,1-Exp(-response*dt));
            Vector3 to=g.position+velocity*dt;
            Vector3 guide=g.forward;
            to=Boats.DivingBell.Swim(g.position,to,3.2f,velocity.magnitude*dt,ref guide);
            to=DeepWater.FreeWater(to,3.2f);
            if(kraken)
            {
                // Do not let a shallow bed or obstacle push the guardian out of the sea.
                // Stay in the previous open-water column instead of following onto the bank.
                Sound(to);
                float cap=KrakenCeiling(to);
                if(bottom>cap || Seafloor.Height(to)+shape.below>cap)
                {
                    to=g.position;
                    Sound(to);
                    cap=KrakenCeiling(to);
                    velocity=Vector3.zero;
                }
                to.y=Min(Clamp(to.y,bottom,Max(top,g.position.y)),cap);
            }
            else to.y=Clamp(to.y,bottom,Max(top,g.position.y));
            g.position=to;
        }
    }
}
