namespace BelowTheSurface.Inventory
{
    internal sealed partial class Playbill
    {
        public int bestIllusions;
    }

    internal sealed partial class SignalTable
    {
        // Seat votes last for one visit to one show. The fourth figure has
        // no bearing on the solution and can never cost the crew a turn.
        public int hauntVotes,fooled;
        public bool witness;
        public long lastTrick;
        internal bool FourthGuest=>mode==2 && !End && step==2 && crew!=0 && hauntVotes==crew &&
            (seed&3)==1 && !witness;
        internal int Pulse(long now)=>(int)((System.Math.Max(0L,now-start)+seed%1213+step*839)%3500);
        internal bool BlindSpot(long now)=>Pulse(now) is >=1600 and <2660;
        bool HauntCommand(int chair,int n,long now)
        {
            int bit=1<<chair;
            if(n==4 && (hauntVotes&bit)==0){hauntVotes|=bit;return true;}
            if(n==6 && (hauntVotes&bit)!=0){hauntVotes&=~bit;return true;}
            if(n==5 && FourthGuest){witness=true;return true;}
            if(n>3 || turn!=chair || step>=3)return false;
            int trick=Digit(layout,step);
            if(n==3)
            {
                // Only a solo builder may play against the clock. The host
                // samples the sightline, never a submitted client timestamp.
                if(Count!=1 || lastTrick>0 && now-lastTrick<900)return false;
                lastTrick=now;
                if(!BlindSpot(now)){tilt++;return true;}
                fooled++;
            }
            else if(n!=trick)
            {
                tilt++;turn=Next(turn);
                if(Count>1 && turn==starter)turn=Next(turn);
                return true;
            }
            Record(trick);score++;won=step==3;
            turn=Next(turn);
            if(Count>1 && turn==starter)turn=Next(turn);
            return true;
        }
    }
}
