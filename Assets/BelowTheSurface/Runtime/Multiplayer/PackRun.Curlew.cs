using BelowTheSurface.Inventory;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Each buyer has a wall of three berths, one per recovered section.
        // This ledger is exclusive to the shipyard. It never grants cash or inventory.
        public int wall,commission,line,tonnage,lastPlinth;
        public bool split;
        // Slot need only record the foreman's departure from the offered
        // rotation. Existing careers have a zero shift and retain their orders.
        public int hullShift;
        static readonly string[] ShipNames={"Iris liner","Northlight tender","Millrace packet"};
        internal int YardHull=>(leg+round+Layout+hullShift)%3;
        internal string ShipName=>ShipNames[YardHull];
        internal int Bypass=>(Keel+Signal+1)%3;
        internal int Ratchet=>(Roll(11)+Keel)%3;
        internal bool PawlReady=>third==Ratchet;
        internal string Interlock=>YardHull==1?"Ice belt   ·   Isolator "+(Bypass+1)+" supplies the flooded line":
            "Paddle brake   ·   Tooth "+(third+1)+" / 3   ·   "+(PawlReady?"Aligned":"Catch "+(Ratchet+1));
        static readonly string[] Buyers={"Museum","Clockmaker","Dock guild"};
        static readonly string[] Shapes={"Arch","Beacon","Wheelhouse"};
        static readonly string[] Motions={"Raise","Slew","Lower"};
        internal int Strakes=>HarborLog.Bits(choice);
        internal int Orders=>line==0?0:line<=3?1:line<=15?2:3;
        internal bool YardSane=>game!=7?hullShift==0 && wall==0 && commission==0 && line==0 && tonnage==0 && lastPlinth==0 && !split:
            hullShift is >=0 and <=2 && (phase<=6 || phase==7 && YardHull!=0 && !done && first==Keel &&
            line==0 && choice==0) && choice<=7 && commission is >=0 and <=2 && line is >=0 and <=63 && (line==0 ||
            (line&3)!=0 && (line<=3 || (line>>2&3)!=0)) && tonnage is >=0 and <=99999999 &&
            wall is >=0 and <=262143 && lastPlinth is >=0 and <9;
        internal bool YardPermit(int k,bool owner)=>owner || game!=7 || phase is >0 and <5 || phase==7 || phase==0 && k==3;
        internal int Buyer=>(commission+Layout+leg)%3;
        internal bool WantsGear=>Buyer==1 || Buyer==2 && Narrow;
        internal int Fee=>2+(split==WantsGear?3:0)+(Buyer==Signal?2:0);
        internal int BerthId=>3*Buyer+leg%3;
        internal int Plinth(int berth)=>(wall>>(berth*2))&3;
        internal int TowerStyle=>done?System.Math.Max(0,Plinth(lastPlinth)-1):second;
        internal bool Severed(int n)=>(choice&(1<<n))!=0;
        internal int NextSeam=>!Severed((Keel+1)%3)?(Keel+1)%3:(Keel+2)%3;
        string RigList()
        {
            string text="";
            for(int i=Orders-1;i>=0;i--)text+=(i==Orders-1?"":" / ")+Motions[(line>>(2*i)&3)-1];
            return text.Length==0?"Crane idle":text;
        }
        string YardStatus()
        {
            string item=split?"Escapement":"Intact room";
            return phase switch
            {
                0=>ShipName+"   ·   "+Buyers[Buyer]+"   ·   "+item+"   ·   "+Fee+" yard marks",
                7=>Interlock,
                1=>ShipName+"   ·   Beam "+(Keel+1)+" carries the load",
                2=>"Pump room   ·   Bay "+(Signal+1)+" flooded",
                3=>item+"   ·   Brace "+(Keel+1)+"   ·   "+Strakes+" / "+(split?2:1)+" seams",
                4=>RigList(),
                5=>"Landed   ·   "+item+"   ·   "+Buyers[Buyer],
                _=>Shapes[second]+"   ·   "+Buyers[Buyer]+"   ·   Berth "+(BerthId+1)
            };
        }
        string YardGuide()=>phase switch
        {
            0=>Buyers[Buyer]+" wants "+(WantsGear?"the mechanism.":"the room intact.")+" "+Buyers[Signal]+" pays two extra marks.",
            7=>YardHull==1?"Close the ice belt crossover before running the pump.":
                PawlReady?"Set the brake to lock both wheels.":"Jog a tooth either way to line up the catch.",
            1=>"Brace beam "+(Keel+1)+" before draining the deck.",
            2=>"Isolate bay "+(Signal+1)+" and pump it dry.",
            3=>split?"Strip both outer seams around brace "+(Keel+1)+".":"Cut one seam away from the brace to keep the room whole.",
            4=>"Queue Raise, Slew, Lower. Run the crane or clear the queue.",
            5=>"The foreman can sell the load or build a public sculpture.",
            _=>Plinth(BerthId)>0?"Exhibit replaces the previous piece at this berth.":"Choose a form and mount it on the quay."
        };
        string YardDetail=>tonnage+" yard marks   ·   "+(phase==6?Shapes[second]:phase>0?ShipName:
            YardHull==0?"Board and trace the load":YardHull==1?"Twin ballast lines":"Moving paddle drive");
        string[] YardControls()=>phase switch
        {
            7=>YardHull==1?new[]{"Close 1","Close 2","Close 3","",""}:
                new[]{"Reverse","Jog","Brake","",""},
            0=>new[]{"Buyer","Ship","","Board",split?"Keep whole":"Strip parts"},
            1=>new[]{"Brace 1","Brace 2","Brace 3","",""},
            2=>new[]{"Pump 1","Pump 2","Pump 3","",""},
            3=>new[]{Severed(0)?"":"Cut 1",Severed(1)?"":"Cut 2",Severed(2)?"":"Cut 3","",""},
            4=>new[]{"Raise","Slew","Lower","Run crane","Clear"},
            5=>new[]{"","","","Sculpt","Sell"},
            _=>new[]{"Form","","","Exhibit","Back"}
        };
        bool YardAction(int key)
        {
            switch(phase)
            {
                case 0:
                    if(key==0)commission=Cycle(commission);
                    else if(key==1)hullShift=Cycle(hullShift);
                    else if(key==4)split=!split;
                    else phase=1;
                    break;
                case 1:
                    if(key!=Keel)return Retry("Frame still under tension. Trace the lit load path.");
                    first=key;
                    phase=YardHull==0?2:7;
                    if(YardHull==2)third=(Ratchet+1+leg%2)%3;
                    break;
                case 7:
                    if(YardHull==1)
                    {
                        if(key!=Bypass)return Retry("Backflow in the ice jacket. Follow the paired valve.");
                    }
                    else
                    {
                        if(key<2){third=(third+(key==0?2:1))%3;break;}
                        if(!PawlReady)return Retry("The brake won't seat between teeth. Jog the wheel.");
                    }
                    Report=YardHull==1?"Ice jacket isolated. The other line is safe to drain.":"Both paddles locked. The deck is safe to drain.";
                    third=0;phase=2;
                    break;
                case 2:
                    if(key!=Signal)return Retry("Dry compartment. The flooded bay is still sealed.");
                    phase=3;
                    break;
                case 3:
                    if(key==Keel)return Retry("Leave the brace intact.");
                    choice|=1<<key;third=key;
                    if(!split || Strakes==2)
                    {
                        phase=4;
                        if(assisted && YardHull==Destination)line=1;
                    }
                    else Report="Outer section removed. The clockwork is showing.";
                    break;
                case 4:
                    if(key==4)line=0;
                    else if(key<3)
                    {
                        if(Orders==3)return Retry("Queue full. Run it or clear the orders.");
                        line=(line<<2)|(key+1);
                    }
                    else
                    {
                        if(line!=27){line=0;return Retry("Swing interlock. Raise first and lower last.");}
                        phase=5;line=0;
                    }
                    break;
                case 5:
                    if(key==3)phase=6;
                    else return FinishYard(false);
                    break;
                case 6:
                    if(key==0)second=Cycle(second);
                    else if(key==4)phase=5;
                    else return FinishYard(true);
                    break;
            }
            return true;
        }
        bool FinishYard(bool exhibit)
        {
            int fee=exhibit?1:Fee;
            if(exhibit)
            {
                if(OnCourse && YardHull==Destination && second==Request)MeetRequest();
                lastPlinth=BerthId;
                int shift=2*lastPlinth;
                wall=(wall&~(3<<shift))|((second+1)<<shift);
            }
            tonnage=System.Math.Min(99999999,tonnage+fee);
            commission=line=hullShift=0;split=false;
            return Complete((exhibit?"Sculpture unveiled. ":"Load delivered. ")+fee+" yard mark"+(fee==1?"":"s")+" earned.");
        }
    }
}
