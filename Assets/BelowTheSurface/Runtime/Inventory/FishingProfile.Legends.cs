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

        // Older saves may have crossed a gate before the hunt existed.
        internal bool CanHunt(LegendHunt h) => h!=null && (trial && trialHunt==h ?
            h.Count(trialBits)<5 : (h==RelicHunt || Suit.tier>=h.tier) && h.Count(Relics)<h.required);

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
