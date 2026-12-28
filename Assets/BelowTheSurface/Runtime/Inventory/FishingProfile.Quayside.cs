using System;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class SaltLoft
    {
        // Freeze the delivered issue separately. Printing tomorrow's page must
        // never change the cargo or reported figure of a skiff already in port.
        public int pressIssue,pressLead,pressStat,pressFigure,pressSeen,pressArchive;
        public int circuitCount,circuitAudience,circuitBest,circuitLights;
        public int circuitGifts,circuitJourneys,circuitLast;
        internal int Invitation(int group)
        {
            int first=TourRequest(group);
            for(int i=0;i<3;i++)
            {
                int item=(first+i)%3;
                if((circuitGifts&1<<(group*3+item))==0)return item;
            }
            return (first+circuitJourneys%3)%3;
        }
        internal static readonly string[] GuestsBySea={"Slipway rigger","Whale naturalist","Lens maker"};
        internal static readonly string[] CargoBySea={"riveted hatch wheel","fluke casting","sea-glass bottle"};
        static readonly string[] Figures={"Hatches opened","Giant sightings","Glass collected"};
        internal static readonly string[] PressNotes={
            "The double rivet matches a hatch from the lost slipway.",
            "A rubbing of the iron rim shows a whale stamped beside the yard number.",
            "Green glass in the seam once held a tiny porthole in the hatch.",
            "The oldest scar follows a length of chain from the sealed cargo hold.",
            "A second, smaller notch belongs to the calf swimming alongside.",
            "A blue splinter on the casting came from the western shallows.",
            "The raised seal is a little wheel from the salvage yard.",
            "The two flukes in the glass mark a mother and her calf.",
            "A bubble in the neck identifies the old glassworks on the west pier."
        };
        internal bool HasCourier=>pressIssue>0 && pressIssue==delivery && pressLead is >=0 and <3 &&
            pressStat is >=0 and <3 && pressFigure>0 && pressSeen is 0 or 1;
        internal int PressIndex=>pressLead*3+pressStat;
        internal bool DeliverIssue()
        {
            if(delivery<=0 || delivery!=edition || pressIssue>=delivery ||
                lead is <0 or >2 || stat is <0 or >2 || figure<=0)return false;
            pressIssue=delivery;pressLead=lead;pressStat=stat;pressFigure=figure;pressSeen=0;
            return true;
        }
        internal string Interview(int issue,int step)
        {
            if(!HasCourier || issue!=pressIssue || step!=pressSeen)return null;
            pressSeen++;revision++;
            if(step==0)return "No. "+pressIssue+"   ·   "+Figures[pressStat]+"   "+pressFigure+"   ·   Inspect the "+CargoBySea[pressLead]+".";
            pressArchive|=1<<PressIndex;
            return PressNotes[PressIndex]+"   ·   "+HarborLog.Bits(pressArchive&511)+"/9";
        }
        internal int PressPage(int start)
        {
            for(int n=0;n<9;n++)
            {
                int k=(Math.Max(0,start)%9+n)%9;
                if((pressArchive&1<<k)!=0)return k;
            }
            return -1;
        }
        internal bool FileCircuit(QuayTour route)
        {
            if(route==null || !route.Complete || route.filed || route.key!=visit-1 || route.distance>.16f ||
                Math.Abs(route.across)>1.05f ||
                route.demo!=tourArrival%3 || !route.Valid)return false;
            var display=route.Plan;
            int lit=HarborLog.Bits(route.lights&7);
            int score=display.Score+lit*6+(route.assisted?0:4);
            if(route.journey)
            {
                if(route.leg!=2 || route.served!=7 || route.ApplauseCount!=3 || (route.gifts&~route.shown)!=0)return false;
                for(int i=0;i<3;i++)
                    if((route.applause&(7<<(3*i)))==0 || HarborLog.Bits((route.gifts>>(3*i))&7)>1)return false;
                tourNotes|=route.applause;
                tourLayouts|=route.layouts;
                scenes=Math.Min(1000000,Math.Max(0,scenes)+3);
                circuitLast=route.applause;
                circuitGifts|=route.gifts;
                circuitAudience|=route.served;
                circuitLights|=route.shown;
                circuitJourneys=Math.Min(1000000,Math.Max(0,circuitJourneys)+1);
                score=route.points/3+(route.assisted?0:4);
            }
            else if(HostTour(route.key,route.arrival)==null)return false;
            route.filed=true;
            circuitCount=Math.Min(1000000,Math.Max(0,circuitCount)+1);
            circuitAudience|=1<<display.Group;
            circuitLights|=(route.lights&7)<<(3*display.Group);
            circuitBest=Math.Max(circuitBest,score);
            revision++;
            return true;
        }
    }

    // Coordinates are metres along and across a surveyed strip of open sea.
    // The host integrates the tender. A client supplies only helm input.
    [Serializable] internal sealed class QuayTour
    {
        public int dock,key,demo,request,arrival,stage,stop,lights;
        public Vector3 start;
        public float heading,length,distance,across,speed,lateral,clock;
        public bool assisted,filed;
        public int pilot=-1;
        public bool journey,answered;
        public int leg,layout,invitations,applause,served,layouts,shown,gifts,displays,points;
        internal int GroupAt(int index)=>(key%3+index)%3;
        internal int ApplauseCount=>HarborLog.Bits(applause&511);
        internal float Station(int index)=>length*(index+1)/3f;
        internal static float Berth(int index)=>index==1?3.6f:-3.6f;
        internal float Goal=>journey?Station(leg):length;
        internal float ToGo=>Math.Max(0,Goal-distance);
        internal int Showing=>Plan.Item(Active);
        internal bool Requested=>journey && stage==1 && Showing==request;
        internal bool Gift=>(gifts&1<<(3*Plan.Group+request))!=0;
        internal int DetailKey=>(Plan.Group+request)%2==0?8:16;
        internal static readonly string[] Details={
            "Shadow on the map","Fold the wing","Count the forks",
            "Show the rivets","Find the hinge","Check for rust",
            "Trace the beam","Follow the tail","Find the polyps"
        };
        internal string Detail=>Details[3*Plan.Group+request];
        internal bool Valid=>dock>0 && key is >=0 and <27 && demo is >=0 and <3 && request is >=0 and <3 &&
            arrival is >=0 and <6 && arrival%3==demo && stage>=0 && stage<=(journey?4:3) && stop is >=0 and <3 &&
            (!journey || leg is >=0 and <3 && layout is >=0 and <27 && layout%3==GroupAt(leg) &&
                invitations is >=0 and <27 && (served&~7)==0 && ((applause|gifts|shown|displays)&~511)==0) &&
            lights is >=0 and <8 && length is >=24 and <=54 && float.IsFinite(start.sqrMagnitude+heading+
                distance+across+speed+lateral+clock) && distance>=0 && distance<=length && Math.Abs(across)<=6;
        internal bool Complete=>stage==3;
        internal ExhibitionPlan Plan=>new ExhibitionPlan(request,journey?layout:key,arrival);
        internal int Active=>Plan.Stop(stop);
        internal float Walk=>stop==0?(journey?3.6f:2.4f):1.19f;
        internal float Watch=>clock-Walk;
        internal bool Lit=>(lights&1<<Plan.Item(Active))!=0;
        internal bool Cue=>stage==1 && !Lit && Watch>=0 && Watch<1.65f;
        internal static QuayTour Begin(SaltLoft book,int pier,Vector3 start,float direction,float metres,bool extended=false)
        {
            if(book==null || book.visit is <1 or >27 || book.tourArrival is <0 or >=6)return null;
            int key=book.visit-1;
            var r=new QuayTour{dock=pier,key=key,request=book.TourRequest(key%3),demo=book.tourArrival%3,
                arrival=book.tourArrival,heading=direction,length=metres,start=start};
            if(extended)
            {
                r.journey=true;r.layout=key;r.displays=book.circuitGifts&511;
                r.invitations=book.Invitation(0)+3*book.Invitation(1)+9*book.Invitation(2);
                r.Prepare();
            }
            return r.Valid?r:null;
        }
        void Prepare()
        {
            int group=GroupAt(leg);
            layout=layout-layout%3+group;
            request=invitations/(group==0?1:group==1?3:9)%3;
            arrival=demo+(Berth(leg)<0?0:3);
            stop=stage=lights=0;clock=0;answered=false;pilot=-1;
        }
        internal int Dwell(int rail)
        {
            int item=Plan.Item(rail);
            int seconds=journey?Math.Clamp(Plan.Seconds(rail),item==request?4:2,6):Math.Max(2,Plan.Seconds(rail));
            return seconds+((lights&1<<item)!=0?1:0)+(journey && item==request && Gift?3:0);
        }
        internal int Interest(bool high)
        {
            int best=Plan.Stop(0);
            for(int i=1;i<3;i++)
            {
                int test=Plan.Stop(i);
                if(high?Dwell(test)>Dwell(best):Dwell(test)<Dwell(best))best=test;
            }
            return best;
        }
        internal int Missed=>Plan.Item(Interest(false));
        internal string Reaction=>ExhibitionPlan.Read(Plan.Group*3+Plan.Item(Interest(true)));
        void Debrief()
        {
            stage=4;
            int shift=Plan.Group*3;
            served|=1<<Plan.Group;
            applause|=1<<(shift+Plan.Item(Interest(true)));
            layouts|=1<<layout;shown|=lights<<shift;
            points+=Plan.Score+6*HarborLog.Bits(lights)+(Gift?12:0);
        }
        internal void Press(int down)
        {
            if(stage==4 && journey && (down&28)!=0)
            {
                if(leg==2){stage=2;clock=0;return;}
                int missed=Missed;
                if((down&8)!=0)layout=layout%9+9*Interest(false);
                else if((down&16)!=0)layout=layout/9*9+3*((missed+(Berth(leg+1)>0?1:0))%3);
                leg++;Prepare();
                return;
            }
            if(stage==1)
            {
                if((down&4)!=0 && Cue)lights|=1<<Showing;
                else if(Requested && Lit && !answered && (down&24)!=0)
                {
                    answered=true;
                    if((down&24)==DetailKey)gifts|=1<<(3*Plan.Group+request);
                }
                return;
            }
            if(stage!=0 && stage!=2)return;
            if((down&24)!=0){pilot=(down&8)!=0?0:1;assisted=true;}
        }
        internal void Advance(float dt,float power,float steer,bool brake)
        {
            if(Complete || !(dt>0) || !float.IsFinite(dt+power+steer))return;
            dt=Math.Min(dt,.1f);clock+=dt;
            if(stage==4)return;
            if(stage==1)
            {
                if(Watch<Dwell(Active))return;
                clock=0;
                if(stop<2)stop++;
                else if(journey)Debrief();
                else stage=2;
                return;
            }
            bool home=stage==2;
            if(brake || Math.Abs(power)+Math.Abs(steer)>.1f)pilot=-1;
            float left=home?distance:ToGo;
            float target=home?0:journey?Berth(leg):pilot==0?-3.6f:3.6f;
            float ahead=pilot<0?Math.Clamp(power,-1f,1f)*5.6f:
                (home?-1:1)*Math.Clamp(left*1.45f,.57f,5.6f);
            float sideways=pilot<0?Math.Clamp(steer,-1f,1f)*2.76f:
                Math.Clamp((target-across)*1.82f,-2.63f,2.63f);
            speed+=Math.Clamp((brake?0:ahead)-speed,-dt*(brake?9:4.1f),dt*(brake?9:4.1f));
            lateral+=Math.Clamp((brake?0:sideways)-lateral,-dt*6,dt*6);
            distance=Math.Clamp(distance+dt*speed,0,Goal);
            float beam=journey?3.87f:5.6f;
            across=Math.Clamp(across+dt*lateral,-beam,beam);
            if(distance==Goal && speed>0 || distance==0 && speed<0)speed=0;
            float offset=home?Math.Abs(across):journey?Math.Abs(across-target):Math.Abs(Math.Abs(across)-3.6f);
            if((home?distance:ToGo)>.16f || offset>(journey&&!home?.53f:1.05f) ||
                Math.Abs(lateral)>.96f || Math.Abs(speed)>1.1f)return;
            if(!home)arrival=demo+(across<0?0:3);
            stage=home?3:1;speed=lateral=clock=0;pilot=-1;
        }
    }
}
