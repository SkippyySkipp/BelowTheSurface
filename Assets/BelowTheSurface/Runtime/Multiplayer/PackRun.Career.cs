namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // 1..9 address three local requests in each of three ports. Zero is
        // a free passage, including every old save and every trial. This log
        // belongs only to this campaign and never represents a license.
        public int chart,passage,stamps;
        public bool invite,assisted,fulfilled;
        // Free three-stop replays have a self-contained challenge and no
        // career fields. Choosing Replay again clears even its result.
        public int outing;
        public bool outingMet;
        // Instance fields are scalars and immutable strings. Stage a command
        // before publishing it to visitors or replacing the world checkpoint.
        internal PackRun CopyRun()=>(PackRun)MemberwiseClone();
        internal PackRun WorldCheckpoint()
        {
            if(trial || !Sane)return null;
            var saved=CopyRun();
            saved.OpenPark(); // Crew design consent ends with the session.
            saved.premiere=0;
            saved.Report="";
            return saved;
        }
        internal bool Charting=>chart!=0;
        internal bool OnRequest=>passage!=0 && !done;
        internal bool OnCourse=>OnRequest || outing!=0 && !done;
        int Destination=>outing==0?(passage-1)/3:outing-1;
        int Request=>outing==0?(passage-1)%3:game==0?2:game==1?1:outing-1;
        int Brief=>1+3*Destination+Request;
        void MeetRequest()
        {
            if(OnRequest)fulfilled=true;
            else if(outing!=0 && !done)outingMet=true;
        }
        int ChartKey=>game==0?4:1;
        bool Contact(int site)=>(stamps&(7<<(3*site)))!=0;
        bool CareerSane=>chart is >=0 and <=9 && passage is >=0 and <=9 && stamps is >=0 and <512 &&
            (outing==0?!outingMet:trial && outing is >=1 and <=3) &&
            (chart==0?!invite:!trial && done && leg==Span && (!invite || Contact((chart-1)/3))) &&
            (passage==0?!assisted && !fulfilled:!trial && round>0 && (!assisted || Contact(Destination)) &&
                (!done || !fulfilled || (stamps&(1<<(passage-1)))!=0)) &&
            (stamps==0 || !trial && round>0);

        static readonly string[] FilmPitches={"Field notes","Mystery","Comedy"};
        static readonly string[] LocalAid={
            "Bridge hands open a second span.", "Scouts mark the ray’s first sweep and the whale’s first call.",
            "A dive lamp marks the shaft at this lake.", "A courier leaves the keepsake at the tower.",
            "A local pilot lines up your receiver.", "A keeper sets the lens at this post.",
            "A guide lines up the tour in this park.", "A rigger queues Raise on this hull.",
            "A camera crew sets a new rig family for each shot.", "A support car joins the first service."
        };
        string DestinationName(int site)=>game switch
        {
            0=>Towns[site],1=>WildRoutes[site],2=>Craters[site],3=>District[site],
            4=>Hosts[site],5=>KeeperSites[site],6=>Shores[site],7=>ShipNames[site],
            8=>Subjects[site],_=>Lines[site]
        };
        string TaskName(int site,int job)=>game switch
        {
            0=>job==2?"Deliver a council project":"Sign "+Tenants[site*2+job],
            1=>job==0?"Return by this path":job==1?"Take this path then fan the ray’s sand":"Take this path then sound the whale’s wall",
            2=>LakeActivities[job]+" at "+(job+1)*6+" m and recover the core",
            3=>"Leave the "+Tokens[job]+" and keep a side street story",
            4=>job==2?"Ride the first jet":"Visit the "+(job==0?"first":"second")+" side ring",
            5=>"Trace the taps and fit "+Fixtures[job+1],
            6=>"Earn a 3 / 3 recommendation from "+Society[job],
            7=>"Exhibit "+Shapes[job]+" from this hull",
            8=>"Premiere a "+FilmPitches[job]+" cut with all three rig families",
            _=>"Couple a fourth car and identify the passenger at "+Hours[job]
        };
        string ChartStatus
        {
            get
            {
                int site=(chart-1)/3;
                int local=Inventory.HarborLog.Bits((stamps>>(site*3))&7);
                return DestinationName(site)+"   ·   "+local+" / 3 local   ·   "+Inventory.HarborLog.Bits(stamps)+" / 9 requests";
            }
        }
        internal string ChartTask=>((stamps&(1<<(chart-1)))==0?"Request":"Repeat")+" "+((chart-1)%3+1)+"   ·   "+TaskName((chart-1)/3,(chart-1)%3);
        internal string ChartHelp=>(invite?"Help on":Contact((chart-1)/3)?"Help off":"Earn help")+"   ·   "+LocalAid[game];
        internal string RouteNote=>DestinationName(Destination)+"   ·   "+(outingMet?"Challenge met":fulfilled?
            done?"Request sealed":"Request met. Finish all six stops to seal it.":TaskName(Destination,Request));
        string[] TrialControls()=>new[]{"Replay",DestinationName(0),DestinationName(1),DestinationName(2),HasReel?"Screen again":""};
        string[] ChartControls()=>new[]{"Depart","Destination","Request",invite?"Decline help":Contact((chart-1)/3)?"Invite help":"","Back"};
        void Offer(int site)
        {
            chart=site*3+1;
            for(int i=0;i<3;i++)if((stamps&(1<<(site*3+i)))==0){chart+=i;break;}
            invite=Contact(site);
        }
        void EditChart(int key)
        {
            int site=(chart-1)/3;
            if(!Charting)Offer(passage==0?0:Cycle(Destination));
            else if(key==1)Offer(Cycle(site));
            else if(key==2)chart=site*3+1+Cycle((chart-1)%3);
            else if(key==3)invite=!invite;
            else {chart=0;invite=false;}
        }

        // A commission is optional. Returning to open water keeps all
        // previous stamps and removes the temporary help and objectives.
        void CastOff(int key)
        {
            passage=chart;assisted=invite;
            chart=0;invite=fulfilled=false;
            outing=trial?key:0;outingMet=false;
            if(!OnCourse)return;
            seed=1+(seed*31+47*Brief)%7919;
            switch(game)
            {
                case 2:third=Destination;break;
                case 6:parkSlot=Destination;first=Request;break;
                case 7:hullShift=(Destination+3-(round+Layout)%3)%3;break;
                case 8:set=Destination*3;break;
                case 9:
                    branch=Destination;hour=Request;
                    if(assisted)frames=1+Request;
                    break;
            }
            PrepareStop();
            Report=assisted?LocalAid[game]:RouteNote;
        }
        void PrepareStop()
        {
            if(!OnCourse)return;
            switch(game)
            {
                case 1:
                    if(Nature==0)second=Destination;
                    else if(assisted && wakeRoute==Destination)first=Good;
                    break;
                case 3:
                    first=Destination;
                    if(assisted){second=1;third=Request;}
                    break;
                case 5:if(assisted && ReefPost==Destination)first=Dial;break;
                case 8:if(assisted)choice=leg%3*3;break;
            }
        }
        // Check the actual action this passage, never historic journal bits.
        // Companions may perform the work. Only the owner's log travels on.
        void CloseStop()
        {
            if(!OnCourse || fulfilled || outingMet)return;
            bool met=game switch
            {
                0=>phase==2 && Request<2 && Rents(2*Destination+Request),
                1=>wakeRoute==Destination && Nature==Request && (Nature==0?Homeward:choice==1),
                6=>parkSlot==Destination && Signal==Request && Interest==3,
                8=>Cutting && FilmSubject==Destination && FilmKind==Request && FestivalCut,
                _=>false
            };
            if(met)MeetRequest();
        }
    }
}
