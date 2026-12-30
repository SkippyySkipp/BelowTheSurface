using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Course checkpoints store both coordinates strictly inside +/-100 km.
    // The tide works on velocity, including when the rudder is centred.
    internal struct ReturnCurrent
    {
        // Save compatibility and the playable boundary are separate. Old
        // voyages outside the run-out can still load and sail home.
        internal const int Sectors=26;
        internal const float ChartExtent=100000, Start=Sectors*OffshoreBank.Span, Warning=Start-130;
        const float Width=78;
        float cross,along;
        bool returning,westEast,northSouth;

        internal static float Radius(Vector3 position)=>Max(Abs(position.x),Abs(position.z));

        // Once caught, carry the hull back across the line. Without hysteresis
        // a boat holding full throttle could sit forever at zero net velocity.
        internal static Vector3 Swim(Vector3 p,Vector3 step,float seconds)
        {
            float Inward(float coordinate,float motion)
            {
                float pull=SmoothStep(0,1,InverseLerp(Start,Start+Width,Abs(coordinate)));
                float sign=Sign(coordinate);
                return motion-sign*pull*Max(0,sign*motion+seconds*3.5f);
            }
            return new Vector3(Inward(p.x,step.x),step.y,Inward(p.z,step.z));
        }

        float Tide(float coordinate,float dt,ref bool caught,ref float weight)
        {
            float reach=(Abs(coordinate)-Start)/Width;
            if(!returning || reach<-.25f)caught=false;
            else if(reach>=0)caught=true;
            float goal=caught?1:SmoothStep(0,1,reach);
            weight=MoveTowards(weight,goal,dt*(caught?.78f:.55f));
            return weight;
        }

        internal Vector3 Apply(Vector3 position,Vector3 drive,float top,float dt,float afloat)
        {
            // A corner is a single tide. Letting one axis go early makes the
            // other fight it, trapping a diagonal approach in a figure eight.
            float range=Radius(position)-Start;
            if(range>=Width*.42f || range>2 && drive.sqrMagnitude<top*top*.36f)returning=true;
            else if(range<=-3)returning=false;
            float x=Tide(position.x,dt,ref westEast,ref cross)*afloat;
            float z=Tide(position.z,dt,ref northSouth,ref along)*afloat;
            if(x==0 && z==0)return drive;
            float sx=Sign(position.x),sz=Sign(position.z);
            // A little alongshore flow keeps a head-on approach moving through
            // the turn. Preserve faster inward travel and both axes at corners.
            drive.x-=sx*x*Max(0,sx*drive.x+top*.63f);
            drive.z-=sz*z*Max(0,sz*drive.z+top*.63f);
            drive.x+=sz*z*top*.31f;
            drive.z-=sx*x*top*.31f;
            return drive;
        }
    }
}
