using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed class BellCrane
    {
        internal readonly int pass;
        internal readonly bool live;
        internal int ticks;
        internal float length=1.12f,angle,omega,reel,lead;
        internal bool snag,landed;
        internal BellCrane(bool loaded,int serial)
        {
            live=loaded;pass=serial%7;angle=.138f*Mathf.Cos(pass);
        }
        internal float Target=>.46f*Mathf.Sin(pass*3.87f+.68f);
        internal float Pull=>.68f*Mathf.Sin(pass+ticks*.042f)+.436f*Mathf.Cos(pass+ticks*.094f);
        internal float Position=>length*Mathf.Sin(angle);
        internal float Height=>4.95f-length*Mathf.Cos(angle);
        internal float Speed=>omega*length*Mathf.Cos(angle)+reel*Mathf.Sin(angle);
        internal bool Aligned=>Mathf.Abs(Position-Target)<.167f;
        internal bool Gentle=>Mathf.Abs(Speed)<.213f && Mathf.Abs(reel)<.284f;
        internal bool Tick(int key)
        {
            if(snag || landed || key<0 || key>8 || ticks>=480)return false;
            // A variable length pendulum with two lateral guys. A deep load has
            // greater inertia, and paying out line damps the angular velocity.
            float wind=Pull*(live?1.14f:.82f);
            float trim=key%3-1;
            float drive=key/3-1;
            float motorRate=Height<.92f && drive>0?.212f:.97f;
            reel=Mathf.MoveTowards(reel,motorRate*drive,.173f);
            lead=Mathf.MoveTowards(lead,trim,.146f);
            for(int i=0;i<5;i++)
            {
                const float dt=.02f;
                float couple=-6.24f*Mathf.Sin(angle)+(wind+lead*(live?2.47f:3.02f))*Mathf.Cos(angle);
                float damper=(live?.76f:1.03f)+.49f*Mathf.Abs(lead);
                omega+=dt*((couple-2*reel*omega)/length-damper*omega);
                length=Mathf.Clamp(length+dt*reel,1.12f,5.24f);
                angle+=dt*omega;
            }
            ticks++;
            if(Height<.38f && Mathf.Abs(Position-Target)>.264f || Mathf.Abs(Position)>2.72f)snag=true;
            if(Height<=.118f)
            {
                landed=Aligned && Gentle && !snag;
                snag=!landed;
            }
            if(ticks==480 && !landed)snag=true;
            return true;
        }
    }
    [Serializable] internal sealed class BellLog
    {
        public int trials,docked,best,revision;
        public float depth;
        internal bool File(bool live,string tape,float level)
        {
            if(live && (trials<1 || !float.IsFinite(level) || level<12) || string.IsNullOrEmpty(tape) || tape.Length>480)return false;
            var model=new BellCrane(live,revision);
            foreach(char digit in tape)if(!model.Tick(digit-'0'))return false;
            if(!model.landed)return false;
            if(live)
            {
                docked=Math.Min(99999,docked+1);
                if(best==0 || tape.Length<best)best=tape.Length;
                depth=level;
            }
            else trials=Math.Min(99999,trials+1);
            revision++;
            return true;
        }
    }
    internal sealed partial class HarborLog
    {
        public BellLog derrick;
        internal BellLog Crane=>derrick??=new();
    }
}
