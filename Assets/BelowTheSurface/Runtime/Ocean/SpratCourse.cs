using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // Pier coordinates. +X is the open side away from the moored skiff.
    [Serializable] internal sealed class SpratCourse
    {
        public const int Basket=1,Relay=2,Medal=3,Hide=4;
        internal static readonly string[] Names={"","Fish basketball","Ring sprint","Bell dive","Hide and seek"};
        internal static readonly string[] Rules={"","Aim the arc at the basket. Practice fish only.",
            "Swim five gates in order. Next page for custom courses.",
            "Jump into the surface ring, then dive to touch the bell.",
            "Two or more divers. First to enter seeks after a ten second head start."};
        internal static readonly Vector3 Hoop=new(5.95f,.67f,-15.62f),Entry=new(4.28f,-1.31f,-15.5f),
            Token=new(9.68f,-3.32f,-15.5f);
        internal static readonly Vector3[] Gates={new(5.6f,-2.93f,-15.5f),new(10.7f,-3.22f,-17.05f),
            new(16.06f,-3.08f,-15.47f),new(12.97f,-2.78f,-11.66f),new(7.72f,-2.93f,-11.43f)};
        // Route zero is the original five-gate race. A host receives only
        // the selection, never positions, finish times or guest split data.
        internal const int Lines=6,Profiles=3,Variants=Lines*Profiles,Custom=100;
        internal static readonly string[] Routes={"Crescent","Crescent return","Crossing","Crossing return","Hairpin","Hairpin return"};
        internal static readonly string[] Depths={"Rolling","Over and under","Pearl dive"};
        static readonly Vector3[] CrossingGates={new(6.42f,-2.87f,-16.8f),new(12.55f,-3.17f,-11.3f),
            new(16.05f,-2.85f,-16.06f),new(10.1f,-3.04f,-16.18f),new(5.9f,-2.93f,-11.56f)};
        static readonly Vector3[] HairpinGates={new(7.90f,-2.81f,-11.3f),new(16.92f,-3.08f,-16.61f),
            new(17.56f,-3.12f,-11.05f),new(11.80f,-2.83f,-11.1f),new(6.63f,-3.17f,-16.32f)};
        internal static readonly Vector3[] Kelp={new(6.7f,-4.19f,-13.62f),new(10.8f,-4.19f,-16.56f),
            new(13.4f,-4.19f,-11.75f),new(15.7f,-4.19f,-14.43f),new(8.83f,-4.19f,-10.24f)};
        public int ticket,game,seeker,winner,winning,tied,joined,route;
        public float go,end;
        public bool closed;
        internal bool Running=>game>0 && !closed;
        internal int Course=>(uint)route<Variants?route:0;
        internal int LineIndex=>Course%Lines;
        internal int Profile=>Course/Lines;
        internal float Gauge=>Profile==2?.67f:Profile==1?.823f:1;
        internal string Title=>game==Relay && Course!=0?Routes[LineIndex]+"   /   "+Depths[Profile]:Names[game];
        internal static bool Select(int item,out int mode,out int choice)
        {
            choice=0;mode=item;
            if(item>=1 && item<=4)return true;
            if(item<=Custom || item>=Custom+Variants)return false;
            choice=item-Custom;mode=Relay;return true;
        }
        internal Vector3 Gate(int i)
        {
            int line=LineIndex;
            int index=(line&1)==0?i:Gates.Length-1-i;
            var p=(line<2?Gates:line<4?CrossingGates:HairpinGates)[index];
            // Keep the return finish clear of the diagonal dive off the pier.
            if(line==1 && index==0)p=new Vector3(6.45f,p.y,-16.5f);
            if(Profile==1)p.y=(i&1)==0?-2.48f:-3.51f;
            if(Profile==2)p.y=-3.54f+Mathf.Abs(2-i)*.591f;
            return p;
        }
        internal Vector3 Prior(int i)=>i>0?Gate(i-1):Entry;
        internal Vector3 Travel(int i)=>(Gate(i)-Prior(i)).normalized;
        internal float Length
        {
            get
            {
                float sum=0;
                for(int i=0;i<Gates.Length;i++)sum+=Vector3.Distance(Prior(i),Gate(i));
                return sum;
            }
        }
        // If the swimmer is already on the far side of a missed hoop, lead
        // them back to the entry side instead of pointing at a blind turn.
        internal bool NeedsTurn(Vector3 at,int i)=>Vector3.Dot(at-Gate(i),Travel(i))>.015f;
        internal Vector3 ReturnPoint(int i)=>Gate(i)-Travel(i)*1.47f;
        internal static bool StartLine(Vector3 p)=>Mathf.Abs(p.x)<=1.99f && p.z is >=-17.48f and <=-13.25f && Mathf.Abs(p.y)<.89f;
        internal static bool Pool(Vector3 p)=>p.x is >-1.956f and <19.75f && p.z is >-18.27f and <-8.56f &&
            p.y is >-4.86f and <4.1f;
        internal static bool Lane(Vector3 p)=>Pool(p) && p.x>2.05f;
        internal static Vector3 Axis(int i)=>(Gates[i]-(i>0?Gates[i-1]:Entry)).normalized;
        internal static bool Cross(Vector3 a,Vector3 b,int i)
        {
            if((uint)i>=Gates.Length)return false;
            return Through(a,b,Gates[i],Axis(i),.94f,out _);
        }
        internal bool Pass(Vector3 a,Vector3 b,int i,out Vector3 point)
        {
            point=default;
            return (uint)i<Gates.Length && Through(a,b,Gate(i),Travel(i),.94f*Gauge,out point);
        }
        static bool Through(Vector3 a,Vector3 b,Vector3 centre,Vector3 axis,float radius,out Vector3 point)
        {
            point=default;
            float start=Vector3.Dot(a-centre,axis),finish=Vector3.Dot(b-centre,axis);
            if(start>0 || finish<=0)return false;
            point=Vector3.Lerp(a,b,-start/(finish-start));
            return (point-centre).sqrMagnitude<radius*radius;
        }
        internal static int Precision(Vector3 at)
        {
            var delta=Entry-at;delta.y=0;
            return Mathf.Clamp(Mathf.RoundToInt(75-45*delta.magnitude),0,75);
        }
        internal string Unit(int value)=>game switch
        {
            Relay=>$"{value*.01f:0.00} s",
            Hide=>value>0?"Escaped":"Found",
            _=>value+" pts"
        };
        internal bool Better(int value,int old)=>game==Relay?old<=0 || value<old:value>old;
    }

    // The practice sprat never exists as a FishCatch. Server calculates the descending
    // intersection with the hoop exactly once, independent of frame rate and client aim hints.
    [Serializable] internal sealed class CastSprat
    {
        public Vector3 from,velocity;
        public float released,lands;
        public bool netted,settled;
        public int sequence;
        internal Vector3 Position(float t)=>from+velocity*t-Vector3.up*(4.905f*t*t);
        internal float Root(float y)
        {
            float d=velocity.y*velocity.y+19.62f*(from.y-y);
            return d>0?(velocity.y+Mathf.Sqrt(d))/9.81f:-1;
        }
        internal void Aim(Vector3 eye,Vector3 forward)
        {
            from=eye+forward*.46f+Vector3.down*.19f;
            velocity=forward*7.85f+Vector3.up*1.13f;
            float t=Root(SpratCourse.Hoop.y);
            netted=t>.08f && (Position(t)-SpratCourse.Hoop).sqrMagnitude<=.457f*.457f;
            lands=netted?t:Mathf.Max(.07f,Root(-1.28f));
        }
        internal bool Award(float now)
        {
            if(settled || now<released+lands)return false;
            settled=true;
            return netted;
        }
    }
}
