using BelowTheSurface.Ocean;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public int passagePin,wick,commissions,quayRevision,orderSlip;
        public long lightsOut;
        public int plateRead,recorder,railPass,mail,rubbings,litany,sounding;
        public bool royalCourt;
        internal string Inlay(int marks)=>((marks&4)!=0?"Flame 1   ":"")+((marks&1)!=0?"Moon 2   ":"")+((marks&2)!=0?"Wave 3":"");
        internal string OrielPage=>litany==3?"Three lights kept ships away from the reef.":Inlay(rubbings);
        internal string MailJob=>mail switch
        {
            0=>"Find the cream label on the terminal counter.",
            1=>"Enter the open rear of the cabin. Check the gap in the right seats.",
            2=>"Look for the pilot’s gauge at the nose.",
            3=>"Use either side opening behind the cockpit. Deliver to the tower.",
            _=>"Halcyon registered mail delivered."
        };
        internal string RailTask=>railPass switch
        {
            0=>"Find the clock under the blue canopy.",
            1 or 2=>"Long hand first, then short. Punches   ·   "+(railPass-1)+" of 2",
            3=>"Through the grille. Pull the handle by the left pipe.",
            _=>"Maintenance route recorded."
        };
        internal string Frequency=>plateRead==1?"III   I   II":"II   III   I";
        internal string RigTask=>recorder>=3?"Black box recovered.":plateRead==0?
            "Dive to either pump below the south deck.":"Climb a south ladder with W. Set "+Frequency+"   ·   "+recorder+" / 3";
        internal int WickStep(long now)=>wick==4 && now>=lightsOut?0:wick;
        internal void Pin(int route)
        {
            passagePin=route;
            if(route>0)trackPetrel=trackMine=trackReef=trackMorrow=false;
        }
    }
    public sealed partial class FishingProfile
    {
        internal string TakeSounding(int n)
        {
            if(n<0 || n>6 || OverLimit || OnlineGearPurchase!=null || !vitals.HeadUnderwater)return null;
            var h=Harbor;
            if(n==6)
            {
                if(h.sounding!=63)return h.sounding==127?null:"Open all six pressure stations before taking the sun glass.";
                h.sounding=127;h.quayRevision++;h.Pin(0);
                vitals.RefillOxygen();PearlReward(2300);
                return "Sun glass   ·   A star sealed into the stone.   +$2300   /   Hold Space in the centre to ascend.";
            }
            vitals.RefillOxygen();
            h.sounding|=1<<n;
            h.quayRevision++;
            SaveHarbor();
            return $"Full oxygen   ·   {HarborLog.Bits(h.sounding&63)} / 6 pressure stations   ·   Ascend in the centre";
        }
        internal string OrielLock()
        {
            var hunt=LegendHunt.All[0];
            if(hunt.Count(Relics)<hunt.required && (Harbor.crowns&1)==0)return "Finish the Megalodon relic hunt or earn its trial crest.";
            if(!Harbor.royalCourt && Expedition.hoards==0 && Expedition.chartValue<=0)return "Survey a Siren court after opening its seal.";
            return null;
        }
        internal string ReadOriel(FarSound bank,int n)
        {
            var h=Harbor;
            if(n<0 || n>=6 || OnlineCargo!=null)return null;
            if(n<3)
            {
                int bit=1<<n;
                if((bank.scripts&bit)==0){bank.scripts|=bit;bank.revision++;}
                h.rubbings|=bit;h.quayRevision++;
                h.Pin(6);SaveHarbor();
                return "Tide scribe   ·   "+h.Inlay(bit)+"   /   Copied into J. Read the pearls in rising order.";
            }
            int readable=(h.rubbings|bank.scripts)&7;
            if(h.litany==3)return null;
            if(readable!=7)return "Record all three tide tablets. The crew can divide the search.";
            if(OrielLock() is string unmet)return unmet;
            h.rubbings=7;
            h.litany=n-3==(h.litany+2)%3?h.litany+1:0;
            h.quayRevision++;
            if(h.litany==3)
            {
                h.Pin(0);PearlReward(1160);
                return "Oriel   ·   A lighthouse, not a throne. The flame has been burning for centuries.   +$1160";
            }
            SaveHarbor();
            return h.litany>0?$"Oriel   ·   {h.litany} / 3   ·   "+h.OrielPage:
                "The pearls go out. Begin with the smallest count.";
        }
        internal string CarryMail(int station)
        {
            var h=Harbor;
            if(station!=h.mail || station<0 || station>3 || OnlineGearPurchase!=null)return null;
            h.mail++;h.quayRevision++;
            if(h.mail==4)
            {
                h.Pin(0);
                PearlReward(825);
                return "Postmaster   ·   Twenty-seven birthday cards, all to one little girl. All dry.   +$825";
            }
            h.Pin(5);SaveHarbor();
            return h.mail switch
            {
                1=>"Claim check 27   ·   Starboard side. Emergency post. Look between the seats.",
                2=>"Wax seal intact. Flight cancelled. Check the centre dial in the cockpit.",
                _=>"Tower   ·   Return the mail to dispatch. Exit through the gap behind you."
            };
        }
        internal string SaltLine(FarSound bank,int stop)
        {
            var h=Harbor;
            if(bank==null || (uint)stop>3 || OnlineGearPurchase!=null)return null;
            // The ticket saves on the diver before the chart saves on the
            // captain. Present an existing punch if the second write was lost.
            if(h.railPass is 3 or 4 && !bank.lifted && stop==0)
            {
                bank.ReleaseGrille();
                h.quayRevision++;
                if(h.railPass==3)h.Pin(4);
                SaveHarbor();
                return "Clock   ·   Ticket recognised. The maintenance grille is opening again.";
            }
            if(h.railPass>=4)return null;
            if(stop==3)
            {
                if(!bank.lifted)return "Grille secured. Read the clock on the platform.";
                h.railPass=4;h.quayRevision++;h.Pin(0);PearlReward(420);
                return "Brine End   ·   A leather wage packet.   +$420   /   Exit past the pipes.";
            }
            if(stop==0)
            {
                if(h.railPass>0)return "Long hand on 2. Short on 7. Long first.";
                h.railPass=1;h.Pin(4);
            }
            else if(stop is 1 or 2 && h.railPass is 1 or 2)
            {
                h.railPass=h.railPass==stop?h.railPass+1:1;
                if(h.railPass==3)bank.ReleaseGrille();
            }
            else return bank.lifted?"The maintenance tunnel is open.":"Read the clock first.";
            h.quayRevision++;SaveHarbor();
            return stop==0?"Train register   ·   Long hand on 2. Short on 7. Punch the long hand first.":
                h.railPass==3?"Grille released   ·   Look left for the handle beyond the tunnel.":
                h.railPass==2?"One hole in the ticket. Find the other coach.":"Wrong coach. Feed the ticket through again.";
        }
        internal string ReadRecorder(int number)
        {
            var h=Harbor;
            if(h.recorder>=3 || number<0 || number>4 || OnlineGearPurchase!=null)return null;
            if(number<2)
            {
                if(h.plateRead>0)return "Relief order   ·   "+h.Frequency;
                h.plateRead=number+1;
                h.quayRevision++;h.Pin(3);SaveHarbor();
                return "Emergency relief   ·   "+h.Frequency+"   /   Try these in the control room. Hold W into a ladder.";
            }
            if(h.plateRead==0)return "No starting pressure. Check the two submerged pumps.";
            int expected=(h.recorder+(h.plateRead==1?2:1))%3;
            h.recorder=expected==number-2?h.recorder+1:0;
            h.quayRevision++;
            if(h.recorder==3)
            {
                h.Pin(0);PearlReward(660);
                return "Recorder   ·   The crew flooded both pumps on purpose. Something was climbing the pipe.   +$660";
            }
            SaveHarbor();
            return (h.recorder==0?"Breaker reset   ·   ":"Latched   ·   "+h.recorder+" / 3   ·   ")+h.Frequency;
        }
        internal string RebuildLight(int stop,long now)
        {
            var h=Harbor;
            int step=h.WickStep(now);
            if(step!=stop || stop<0 || stop>3 || OnlineGearPurchase!=null)return null;
            h.wick=step+1;
            h.quayRevision++;
            if(step==3)
            {
                h.commissions++;
                h.lightsOut=now+600;
                h.Pin(0);
                PearlReward(280);
                return "Tess   ·   There she is. You could read a letter out on the shoal.   +$280";
            }
            h.Pin(1);
            SaveHarbor();
            return step switch
            {
                0=>"Tess   ·   The light’s smoking again. Check the intake under the middle float.",
                1=>"Kelp in the strainer. Oren has a clean wick at the east stall.",
                _=>"Oren   ·   Keep it dry. Use the brass wheel on the north tower."
            };
        }
        internal bool QuaySupplies(FarSound site,bool traveling,long now,int quote,int rate,FishingProfile captain=null)
        {
            var h=Harbor;
            if(OnlineCargo!=null || site==null || now<0 || h.haul.Count>=6 || quote!=(traveling?site.serial:h.quayRevision) || rate!=site.market ||
                now/FarSound.Period!=site.market)return false;
            if(traveling && (!captain || captain.Harbor.petrel?.sound!=site))return false;
            int cost=traveling?site.Cost:270;
            if(Balance<cost || traveling && (!site.alongside || now%FarSound.Period>=FarSound.Trading ||
                site.Stock==0 || h.orderSlip==site.market || h.commissions<=0))return false;
            int part=traveling?site.Part:0;
            int priorSlip=h.orderSlip;
            data.balance-=cost;
            if(traveling){site.sold++;site.serial++;h.orderSlip=site.market;}
            h.haul.Add(new RecoveredPart{part=part,grade=traveling?100:70,ticket=++h.haulSerial});
            h.quayRevision++;
            if(!SaveWithCaptain(traveling?captain:null))
            {
                data.balance+=cost;
                if(traveling){site.sold--;site.serial--;h.orderSlip=priorSlip;}
                h.haul.RemoveAt(h.haul.Count-1);
                h.haulSerial--;h.quayRevision--;
                return false;
            }
            Sold?.Invoke();
            return true;
        }
    }
}
