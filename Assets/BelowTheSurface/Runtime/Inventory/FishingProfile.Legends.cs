using BelowTheSurface.Ocean;

namespace BelowTheSurface.Inventory
{
    public sealed partial class FishingProfile
    {
        // Local presentation, derived from the existing replicated alarm.
        internal bool EvadingGuardian, LosingGuardian, InCover;
        internal UnityEngine.Vector3? EscapePoint;
        internal long Relics => data.relics;
        internal void ReceiveRelics(long bits) => data.relics=bits;
        internal LegendHunt RelicHunt => LegendHunt.ForTier(NextSuit?.tier ?? 0);
        internal bool NeedsRelics => RelicHunt is LegendHunt h && h.Count(Relics)<h.required;
        // Permanent hunts earn safe passage, but trials and visiting encounters remain dangerous.
        internal bool GuardianPacified(LegendHunt h) => h!=null && h.Count(Relics)>=h.required && !(trial && trialHunt==h);

        // Older saves may have crossed a gate before the hunt existed.
        internal bool CanHunt(LegendHunt h) => h!=null && (trial && trialHunt==h ?
            h.Count(trialBits)<5 : (h==RelicHunt || Suit.tier>=h.tier) && h.Count(Relics)<h.required);

        // Targeted developer grants share the authoritative profile path with the existing
        // unlock-all command. Only validated admin orders call these methods.
        internal bool CanDevGrant=>UnityEngine.Application.isPlaying && data!=null && OnlineCargo==null &&
            !SaveUnavailable && !writingSale && StageCargoPack==null && !StagingExhibit && health && !health.IsDead && !trial;

        internal bool GrantDevSuit(int tier)
        {
            if(!CanDevGrant || !Catalog || tier<=Suit.tier)return false;
            var suit=System.Array.Find(Catalog.suits,s=>s!=null && s.tier==tier);
            if(suit==null || !Catalog.ValidUpgrade(Catalog.Index(suit.id)))return false;
            EquipSuit(suit.id);
            data.expedition.costume=0;
            Save();
            Sold?.Invoke();
            return true;
        }

        internal int GrantDevRelics(int huntIndex,int amount)
        {
            if(!CanDevGrant || (uint)huntIndex>=LegendHunt.All.Length || amount<1 || amount>5)return 0;
            var hunt=LegendHunt.All[huntIndex];
            int count=hunt.Count(Relics),given=0;
            for(int slot=0;slot<5 && given<amount && count<hunt.required;slot++)
            {
                long bit=hunt.Bit(slot);
                if((data.relics&bit)!=0)continue;
                data.relics|=bit;
                given++;count++;
            }
            if(given>0){Save();Sold?.Invoke();}
            return given;
        }

        internal bool GrantDevTitle(int index)
        {
            if(!CanDevGrant || index<=0 || (uint)index>=HarborLog.titles.Length)return false;
            var book=Harbor;
            if(book.AdminTitle(index))return false;
            book.adminTitles|=1<<index;
            Save();
            Sold?.Invoke();
            return true;
        }
        internal bool Recover(LegendHunt h,int slot)
        {
            if(OnlineCargo!=null || (uint)slot>=5 || !CanHunt(h) || (Relics & h.Bit(slot))!=0)
                return false;
            data.relics|=h.Bit(slot);
            Save();
            Sold?.Invoke();
            return true;
        }
    }
}
