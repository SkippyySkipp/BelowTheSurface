namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Three independent histories. Newest first, five bits per reading:
        // 1..9 original, 10..18 west, 19..27 east. Losing the oldest of six
        // links never removes its resident or story from the wider archive.
        public int tideA,tideB,tideC,currentTide;
        public int browseTide,earlier,forkTo;
        static readonly string[] Harbors={"Copper","Salt","Glass"};
        internal bool TidesOpen=>game==3 && browseTide!=0;
        internal int Thread(int slot)=>slot==0?tideA:slot==1?tideB:tideC;
        int LiveTide=>Thread(currentTide);
        internal int OnShelf=>Thread(browseTide-1)>>(5*earlier);
        internal int ChapterRead=>(OnShelf&31)-1;
        void BindTide(int slot,int value)
        {
            if(slot==0)tideA=value;
            else if(slot==1)tideB=value;
            else tideC=value;
        }
        bool ValidThread(int word)
        {
            if(word<0 || word>>(5*Span)!=0)return false;
            for(;word>0;word>>=5)
            {
                int entry=(word&31)-1;
                if(entry<0 || entry>26 || !HasAccount(entry%9,entry/9))return false;
            }
            return true;
        }
        bool TimelineSane=>game!=3?tideA==0 && tideB==0 && tideC==0 && currentTide==0 &&
            browseTide==0 && earlier==0 && forkTo==0:
            currentTide is >=0 and <3 && ValidThread(tideA) && ValidThread(tideB) && ValidThread(tideC) &&
            (tideA==0?currentTide==0 && tideB==0 && tideC==0:LiveTide!=0) &&
            (!TidesOpen?earlier==0 && forkTo==0:(phase==2 || done && !trial && !Charting) && browseTide is >=1 and <=3 &&
                earlier>=0 && earlier<Span && OnShelf!=0 && forkTo is >=0 and <=3 && forkTo!=browseTide);

        // A resident passes the keepsake to a different district. West and
        // east accounts choose different recipients and different lanes.
        static int NextLetter(int reading)
        {
            int page=reading%9,side=reading/9;
            int gate=(page/3+1+(side==2?1:0))%3;
            int token=(page%3+1+(side==1?1:0))%3;
            return gate*3+token+9*(1+(page+side)%2);
        }
        internal int Letter=>LiveTide==0?-1:NextLetter((LiveTide&31)-1);
        string LetterGuide
        {
            get
            {
                int address=Letter;
                return Heirs[((LiveTide&31)-1)%9]+" asks   ·   "+District[address%9/3]+", "+Tokens[address%3]+
                    (address<18?", west lane":", east lane")+". Keep that story to restore a bridge.";
            }
        }
        internal int Bridge(int street)
        {
            for(int word=LiveTide;word>31;word>>=5)
            {
                int newer=(word&31)-1,older=(word>>5&31)-1;
                if(newer%9/3==street && newer==NextLetter(older))return newer/9;
            }
            return 0;
        }
        int BridgeCount=>(Bridge(0)>0?1:0)+(Bridge(1)>0?1:0)+(Bridge(2)>0?1:0);
        string ThreadTitle=>Harbors[browseTide-1]+"   ·   "+(earlier==0?"Latest":earlier+" back")+"   ·   "+
            Heirs[ChapterRead%9]+"   ·   "+(ChapterRead<9?"Original":ChapterRead<18?"West":"East");
        string ThreadGuide=>forkTo!=0?(Thread(forkTo-1)!=0?
            "Replace "+Harbors[forkTo-1]+"? Its old route will be lost. The archive stays intact.":
            "Start "+Harbors[forkTo-1]+" here. Later events stay on "+Harbors[browseTide-1]+"."):
            District[ChapterRead%9/3]+"   ·   "+Tokens[ChapterRead%3]+"   ·   "+
            (earlier==0?"Rejoin this history or fork it.":"Fork here to change what happens next.");
        string[] ThreadControls()=>forkTo!=0?
            new[]{"Change target","","",Thread(forkTo-1)==0?"Start fork":"Replace","Cancel"}:
            new[]{tideB!=0 || tideC!=0?"Timeline":"",Thread(browseTide-1)>31?"Earlier":"",earlier==0?"Rejoin":"","Fork",done?"Back":"Proposal"};
        void CloseThreads(){browseTide=earlier=forkTo=0;}
        bool Browse(int key)
        {
            if(forkTo!=0)
            {
                if(key==4){forkTo=0;return true;}
                if(key==0)
                {
                    do{forkTo=1+forkTo%3;}while(forkTo==browseTide);
                    return true;
                }
                BindTide(forkTo-1,OnShelf);
                currentTide=forkTo-1;
            }
            else if(key==0)
            {
                do{browseTide=1+browseTide%3;}while(Thread(browseTide-1)==0);
                earlier=0;
                return true;
            }
            else if(key==1){earlier=OnShelf>31?earlier+1:0;return true;}
            else if(key==3){forkTo=1+browseTide%3;return true;}
            else if(key==4){CloseThreads();return true;}
            else currentTide=browseTide-1;
            int page=(LiveTide&31)-1;
            CloseThreads();
            // Return to the dry street with the chosen gate and keepsake.
            // This is a proposal, not another stop or an archive grant.
            first=page%9/3;third=page%3;second=1;phase=plan=choice=0;
            if(done){latest=1+page%9;frames=page/9;}
            Report=Harbors[currentTide]+"   ·   "+BridgeCount+" bridges. "+LetterGuide;
            return true;
        }
        void AppendTide(int reading)
        {
            int retained=(1<<(5*(Span-1)))-1;
            BindTide(currentTide,((LiveTide&retained)<<5)|(reading+1));
        }
    }
}
