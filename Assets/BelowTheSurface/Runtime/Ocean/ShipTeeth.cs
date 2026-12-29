using System;
using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class FarSound
    {
        public Vector3 teeth;
        internal const float StackSpacing=22, PillarOffset=2.641f;
        internal static readonly Vector3 PillarSize=new(2.69f,7.416f,3.161f);
        static readonly float StackWidth=PillarOffset+PillarSize.x*.5f, StackDepth=PillarSize.z*.5f;
        internal Vector3 Eyepiece=>quay+new Vector3(-11.774f,1.59f,-1.384f);
        internal Vector3 Rim=>new(Eyepiece.x,quay.y-.70f,Eyepiece.z);
        internal Vector3 Sightline=>(teeth-Rim).normalized;
        internal Vector3 Beam=>Vector3.Cross(Vector3.up,Sightline);
        internal Vector3 Stack(int n)=>teeth+Beam*((n-1)*StackSpacing);
        internal Vector3 Gap(int n)=>teeth+Beam*((n==0?-.5f:.5f)*StackSpacing);
        internal Vector3 Keyhole(int n)=>Stack(n==0?1:2)+Vector3.up*2.38f;
        internal Vector3 MarkEye(int n)=>Eyepiece-(Keyhole(n)-Eyepiece).normalized*1.199f;
        internal Vector3 Anchorage(int n)=>Gap(n)+Sightline*17+Beam*(n==0?-4:4);
        // A guided passage follows +Z at a fixed X. Project all three rock
        // footprints onto that axis, including the outer edges of rotated stacks.
        internal static bool BlocksLane(Vector3 centre,Vector3 along,float x,float halfWidth)
        {
            float reach=halfWidth+Mathf.Abs(along.z)*StackWidth+Mathf.Abs(along.x)*StackDepth;
            for(int k=-1;k<=1;k++)
                if(Mathf.Abs(centre.x+along.z*(k*StackSpacing)-x)<=reach)return true;
            return false;
        }

        // The keyholes are for sighting, not sailing. Test each stack separately
        // on both pairs of horizontal axes so both navigable cuts stay open.
        // Use chart data even when the distant colliders have streamed out.
        internal static bool BlocksHull(Vector3 centre,Vector3 along,BoatPrefab vessel,
            Vector3 at,Quaternion heading,float margin=0)
            =>BlocksHull(centre,along,vessel,at,heading,out _,margin);

        internal static bool BlocksHull(Vector3 centre,Vector3 along,BoatPrefab vessel,
            Vector3 at,Quaternion heading,out Vector3 normal,float margin=0)
        {
            normal=default;
            if(centre==default || Mathf.Abs(at.x-centre.x)>64 || Mathf.Abs(at.z-centre.z)>64)return false;
            vessel.SailingSize(out float width,out float bow,out float aft);
            var fore=heading*Vector3.forward;
            fore.y=0;
            fore.Normalize();
            var side=Vector3.Cross(Vector3.up,fore);
            var across=Vector3.Cross(Vector3.up,along);
            var delta=at+fore*((bow-aft)*.5f)-centre;
            float length=(bow+aft)*.5f+margin;
            width+=margin;
            float c=Mathf.Abs(Vector3.Dot(fore,along)),s=Mathf.Abs(Vector3.Dot(fore,across));
            if(Mathf.Abs(Vector3.Dot(delta,along))>StackDepth+length*c+width*s)return false;
            for(int k=-1;k<=1;k++)
            {
                var d=delta-across*(k*StackSpacing);
                float x=Vector3.Dot(d,across),z=Vector3.Dot(d,along);
                float overX=StackWidth+width*c+length*s-Mathf.Abs(x);
                if(overX<0)continue;
                float overFore=length+StackDepth*c+StackWidth*s-Mathf.Abs(Vector3.Dot(d,fore));
                float overSide=width+StackWidth*c+StackDepth*s-Mathf.Abs(Vector3.Dot(d,side));
                if(overFore<0 || overSide<0)continue;
                float overZ=StackDepth+length*c+width*s-Mathf.Abs(z);
                normal=overX<overZ ? across*Mathf.Sign(x) : along*Mathf.Sign(z);
                if(Mathf.Min(overFore,overSide)<Mathf.Min(overX,overZ))
                    normal=overFore<overSide?fore*Mathf.Sign(Vector3.Dot(d,fore)):side*Mathf.Sign(Vector3.Dot(d,side));
                return true;
            }
            return false;
        }

        internal bool FindTeeth(TideVault v,OceanRenderer sea,Predicate<Vector3> busy,Func<Vector3,Vector3,bool> obstructs)
        {
            if(teeth!=default)return false;
            for(int i=0;i<117;i++)
            {
                float delta=(((i%9)+4)%9-4)*10;
                Vector3 along=Quaternion.Euler(0,delta,0)*Vector3.left;
                Vector3 beam=Vector3.Cross(Vector3.up,along);
                float r=48+i/9*8;
                var point=Rim+along*r;
                bool Near(Vector3 p,int radius=41)=>p!=default && (p-point).sqrMagnitude<radius*radius;
                if(obstructs(point,along) || gorge!=null && Near(gorge.at,56) || Near(derrick) || Near(railway) || Near(strip) || Near(throat) || Near(oriel) ||
                    Near(v.origin) || busy(point) || v.gannet!=null && Near(v.gannet.crossing) ||
                    v.morrow!=null && Near(v.morrow.center) || v.reef!=null && Near(v.reef.origin))continue;
                bool clear=true;
                // The arch footings reach the bottom. Only the keel envelope matters
                // in the open lanes. A buried site below a sailing lane can coexist.
                for(int k=-1;clear && k<=1;k++)
                {
                    var p=point+beam*(k*StackSpacing);
                    if(k!=0 && busy(p)){clear=false;break;}
                    float h=Seafloor.Height(p);
                    if(!float.IsFinite(h) || h>p.y-4.7f || h<p.y-(k<0?44:59) || WinterLead.Overhead(p) ||
                       sea.ReefAt(p,5,out _) || Seafloor.Reserved(sea,p.x,p.z,0,5))clear=false;
                }
                for(int k=-1;clear && k<=1;k+=2)
                    for(int j=-3;clear && j<=5;j++)
                    {
                        var p=point+beam*(k*StackSpacing*.5f)+along*(j*5.4f);
                        float h=Seafloor.Height(p);
                        if(!float.IsFinite(h) || h>p.y-3.8f || WinterLead.Overhead(p) ||
                           sea.ReefAt(p,5.9f,out _))clear=false;
                    }
                if(!clear)continue;
                teeth=point;
                return true;
            }
            return false;
        }
    }

    [Serializable] internal sealed partial class PilotSketch
    {
        public int revision,found,sailed,heading,follow,first,safe,returning,views,world;
        public long turn;
        public Vector3 sketch;
        public int landmark;
        public bool custom,leftPier;
        internal static readonly string[] Passes={"Gull Cut","Hidden Reach"};
        internal bool Known(int n)=>n is 0 or 1 && (found&(1<<n))!=0;
        internal bool Allowed(int n)=>n==0 || n==1 && (sailed&1)!=0;
        internal static bool OnRail(Vector3 eye,FarSound s)
        {
            Vector3 p=eye-s.quay;
            return p.x is >=-11.59f and <=-9.15f && p.z is >=-2.96f and <=-.18f && p.y is >.94f and <2.31f;
        }
        internal static int Through(FarSound s,Vector3 eye,Vector3 view)
        {
            if(!OnRail(eye,s))return -1;
            Vector3 delta=s.Eyepiece-eye;
            if(Vector3.Dot(view,delta.normalized)<.957f)return -1;
            for(int n=0;n<2;n++)
            {
                var aim=(s.Keyhole(n)-eye).normalized;
                if(Vector3.Dot(aim,view)<.9983f)continue;
                if(Vector3.Cross(delta,aim).magnitude<.215f)return n;
            }
            return -1;
        }
        internal bool Record(FarSound s,int n,Vector3 eye,Vector3 sight)
        {
            if((found!=0 || sailed!=0) && world!=s.seed || !Allowed(n) || Through(s,eye,sight)!=n || Known(n))return false;
            world=s.seed;
            found|=1<<n;
            heading=n+1;
            return true;
        }
        internal bool Copy(FarSound s,int n,Vector3 eye,Vector3 sight)
        {
            if(world!=s.seed || !Known(n) || !OnRail(eye,s) || Vector3.Dot((s.Keyhole(n)-eye).normalized,sight)<.9983f)return false;
            sketch=eye-s.Eyepiece;
            landmark=n;custom=true;leftPier=false;world=s.seed;
            return true;
        }
        internal bool Recognise(FarSound s,Vector3 eye,Vector3 sight,int tilt)
        {
            if(!custom || !leftPier || !OnRail(eye,s) || tilt!=0 || world!=s.seed ||
               (eye-sketch-s.Eyepiece).sqrMagnitude>.181f ||
               Vector3.Dot((s.Keyhole(landmark)-eye).normalized,sight)<.9983f)return false;
            views++;custom=false;return true;
        }
        // Both sides of the gap must be crossed on deck. A single position sample
        // on the far side after a reconnect cannot complete a passage.
        internal bool Cross(FarSound s,int n,Vector3 from,Vector3 to,bool aboard)
        {
            if(!aboard || !Known(n) || heading!=n+1 || world!=s.seed || (sailed&(1<<n))!=0 ||
               (from-to).sqrMagnitude>7*7)return false;
            var p=from-s.Gap(n);var q=to-s.Gap(n);
            float a=Vector3.Dot(p,s.Sightline),b=Vector3.Dot(q,s.Sightline);
            if(!(a<0 && b>=0))return false;
            Vector3 w=Vector3.Lerp(p,q,-a/(b-a));
            if(Mathf.Abs(Vector3.Dot(w,s.Beam))>6.69f || Mathf.Abs(w.y)>11)return false;
            sailed|=1<<n;heading=0;return true;
        }
    }
}

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public PilotSketch pilotBook;
        internal PilotSketch Sketch=>pilotBook??=new PilotSketch();
    }
}
