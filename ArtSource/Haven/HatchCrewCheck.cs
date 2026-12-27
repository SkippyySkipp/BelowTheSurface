#if UNITY_EDITOR
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    // Only in-memory playbills. The real lodge and profile stay untouched.
    void VerifyHatchCrew()
    {
        var cards=new Playbill{proven=1,pattern=16};
        SignalTable Room(int style)
        {
            var t=new SignalTable();
            t.Begin(7,style,0,710,13,1000,cards);
            return t;
        }
        bool Finish(SignalTable t,int seat=0)
        {
            for(int i=0;i<4 && !t.HatchPressure;i++)if(!t.Act(seat,0,3000))return false;
            for(int i=0;i<4 && t.HatchTilt!=0;i++)if(!t.Act(seat,1,3100))return false;
            for(int i=0;i<4 && !t.HatchLit;i++)if(!t.Act(seat,2,3200))return false;
            return t.Act(seat,3,3300) && t.won && t.score==t.presses;
        }
        var r=Room(16);
        Check(!r.proven && !r.Act(1,28,1100) && !r.Act(1,0,1100) && !r.Act(0,5,1100) &&
            r.until==0 && r.presses==0,"obsolete hatch proof, stray controls and unseated input refused");
        Check(r.Act(0,1,1150) && r.stage==5 && r.Act(0,2,1200) && r.HatchState==0 &&
            r.Act(0,3,1300) && !r.won && r.tilt==1,"dry pump blocks both drives and a sealed hatch resists");
        Check(r.Act(0,4,1400) && r.stage==7 && r.mark==0 && r.samples==1 && r.presses==4 &&
            r.route=="234" && r.until==61150,"clue counts toward record without changing the proof path or resetting time");
        Check(!r.Expire(61150) && r.Expire(61151) && r.lost && !r.Act(0,0,62000) &&
            r.Remove(0) && !r.Sitting(0),"timeout always releases the room");

        bool solo=true,recover=true;
        for(int style=0;style<27;style++)
        {
            r=Room(style);
            solo&=!r.proven && !r.Act(1,28,1100) && Finish(r) && SignalTable.Proof(style,r.route) &&
                !SignalTable.Proof(style,r.route+"4") && !SignalTable.Proof(style,r.route.Substring(1));
            cards.File(r);
            solo&=cards.Room(style)?.solo==r.presses;
            // Exercise every possible water, load and lens setting, including
            // a dry chamber with the weight stranded at the far end.
            for(int state=0;state<64;state++)
            {
                var test=new SignalTable{mode=7,crew=1,start=1000,layout=style,
                    secret=state&3,guess=(state>>2)&3,choice=state>>4};
                recover&=test.HatchState==state && Finish(test) && test.presses<=10;
            }
        }
        Check(solo && cards.hatchCards?.Count==27,"all 27 unique layouts require their own completed solo replay");
        Check(recover,"all 1,728 mechanical states can be solved in ten switches or fewer");
        cards=JsonUtility.FromJson<Playbill>(JsonUtility.ToJson(cards));
        r=Room(16);
        Check(r.proven && r.fittings==8 && r.number==0 && r.Act(1,28,1100) &&
            !JsonUtility.ToJson(r).Contains("hatchTrail") && r.Act(1,4,1200) && r.mark==0 && r.stage==6,
            "solo proof persists and provides a recorded first clue to the crew");
        Check(r.Act(0,0,1300) && r.Act(1,0,1400) && r.HatchPressure && r.Act(1,2,1500) && r.BeamCell==2 &&
            r.Act(0,4,1600) && r.stage==7 && r.mark==1 && Finish(r,1),
            "tilted lens jumps two cells and an off-trail hint helps the crew recover");
        cards.File(r);
        Check(cards.Room(16)?.team==9 && cards.Room(16)?.solo==8 && cards.Room(15)?.team==0,
            "hinted crew score stays separate from the solo trail and adjacent room");
        r=Room(16);
        Check(r.Act(0,0,1200) && r.Act(0,0,1300) && r.Act(0,2,1400) && Finish(r) &&
            r.presses==7 && r.route=="1132224","using the tilted lens before moving the weight beats the direct solution");
        cards.File(r);
        r=Room(16);
        Check(r.Act(1,28,1100) && r.Act(1,0,1200) && r.Act(0,0,1300) && r.Act(1,4,1400) &&
            r.stage==6 && r.mark==2 && r.fittings==7 && r.number==9,
            "replaying the builder's exact position gives their shortcut rather than a generic clue");
        Check(r.Remove(0) && r.lost && !r.won && !r.Act(1,0,1600) && r.Remove(1),
            "builder disconnect stops a crew run and the guest can always leave");
        r=Room(16);
        Check(r.Act(1,28,1100) && r.Remove(1) && r.copy && !r.End && Finish(r),
            "guest exit leaves the keeper free to finish the crew run");
        cards.File(r);
        Check(cards.Room(16)?.team==8 && cards.Room(16)?.solo==7,"departing guest cannot turn a crew score into solo credit");
        r=Room(16);
        Check(Finish(r),"direct path remains available after a faster proof");
        cards.File(r);
        Check(cards.Room(16)?.trail=="1132224","a slower replay leaves the faster clue trail intact");
        var damaged=cards.Room(16);
        if(damaged!=null)damaged.trail="1134";
        r=Room(16);
        Check(!r.proven && !r.Act(1,28,1100) && Finish(r),"damaged trails require a fresh solo proof");
        cards.File(r);
        Check(cards.hatchCards?.Count==27 && cards.Room(16)?.solo==8,"recovering a proof replaces only its damaged room");
    }
}
#endif
