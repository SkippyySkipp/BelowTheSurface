using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Player
{
    internal sealed partial class FirstDive
    {
        private float recoveredUntil;
        private LegendHunt specimen, trackedHunt;
        private int targetSlot = -1, recovered;
        private bool foundCover;

        // Stay on one socket through camera turns. If a diver chooses a different
        // pickup, follow the one the server can actually collect.
        internal static int NextSocket(LegendGrounds site, long bits, Vector3 eye, int previous)
        {
            int closest = site.Closest(bits,eye);
            if (closest < 0 || (uint)previous >= site.prizes.Length ||
                (bits & site.hunt.Bit(previous)) != 0 ||
                (site.prizes[closest]-eye).sqrMagnitude <= LegendGrounds.Grab*LegendGrounds.Grab)
                return closest;
            return previous;
        }

        private bool GuardianLesson(FishingProfile p, OceanRenderer sea, Transform eye, float dt, bool navigationOnly = false)
        {
            if (!p.HuntHints)
            {
                trackedHunt = null;
                return false;
            }
            var sites = sea.HuntingGrounds;
            if (sites == null || sites.Length == 0 || sites[0].seed != sea.FloorSeed) return false;
            var hunt = p.RelicHunt;
            var site = sites[(int)hunt.kind];
            int count = hunt.Count(p.Relics);
            if (trackedHunt != hunt)
            {
                trackedHunt = hunt;
                targetSlot = -1;
                recovered = count;
                foundCover = count > 0;
                recoveredUntil = 0;
            }
            if (count > recovered) recoveredUntil = Time.unscaledTime + 3;
            recovered = count;
            bool complete = count >= hunt.required;
            bool guidingEscape = hunt.TeachesCover && (p.EvadingGuardian || p.LosingGuardian);
            if (complete && Time.unscaledTime >= recoveredUntil && !guidingEscape) return false;

            // The winch card takes priority while the hull is in transit.
            if (!complete && (!p.CanHunt(hunt) || !navigationOnly && p.DeckDisplay && (p.Destination != 0 || !p.Boat.AtRest))) return false;
            if (!camera) camera = Camera.main;
            if (!camera) return false;
            specimen = hunt;
            displayed = -1;
            hold = notice = 0;
            opacity = Mathf.MoveTowards(opacity,1,dt/fadeSeconds);
            title = hunt.name;
            progress = $"{hunt.relic}   {count} / {hunt.required}";
            header = $"FOR {p.NextSuit.displayName}";
            if (complete && !guidingEscape)
            {
                header = "HUNT COMPLETE";
                copy = $"You found them all! Go to Suits in the shop.";
                return true;
            }
            targetSlot = NextSocket(site,p.Relics,eye.position,targetSlot);
            if (!complete && targetSlot >= 0 && p.CanReach(site.prizes[targetSlot]) &&
                (site.prizes[targetSlot]-eye.position).sqrMagnitude <= LegendGrounds.Grab*LegendGrounds.Grab)
            {
                markerLabel = hunt.relic;
                kelpMarker = false;
                Pin(sea.transform,site.prizes[targetSlot]);
                copy = "Stay close for half a second to collect it, even if spotted.";
                return true;
            }
            if (hunt.TeachesCover && p.EvadingGuardian && p.EscapePoint is Vector3 cover)
            {
                header = "FIND COVER";
                copy = "Hide in blue kelp. Stop moving, lights and vacuum off until HIDDEN.";
                markerLabel = "Blue kelp";
                kelpMarker = true;
                Pin(sea.transform,cover);
                return true;
            }
            if (hunt.TeachesCover && p.LosingGuardian)
            {
                copy = "Stay in the blue kelp. Keep hiding!";
                return true;
            }

            if (targetSlot < 0) return false;
            var prize = site.prizes[targetSlot];
            float depth = sea.Settings.waterLevel - prize.y;
            if (!p.CanReach(prize))
            {
                copy = $"Too deep! Stay above {p.DepthLimit:0} m.";
                return true;
            }

            var approach = site.shelters[5];
            // Reaching the patrol from the side is not the same as learning to hide.
            if (p.InCover || count > 0) foundCover = true;
            bool entry = hunt.TeachesCover && !foundCover && p.CanReach(approach);
            Vector3 goal = entry ? approach : prize;
            markerLabel = entry ? "Blue kelp" : hunt.relic;
            kelpMarker = entry;
            Pin(sea.transform,goal);
            if (entry)
                copy = $"{hunt.Territory} · Swim slowly to blue kelp {sea.Settings.waterLevel-goal.y:0} m deep. Lights and vacuum off. Hide inside.";
            else if (Time.unscaledTime < recoveredUntil)
                copy = hunt.TeachesCover ? "Got it! Swim slowly to the next marker. Hide in blue kelp if spotted." :
                    $"Got it! Follow the next marker to {depth:0} m deep.";
            else
                copy = $"{(p.InCover ? "Hidden. Move when clear" : hunt.warning)}. Follow the marker to {depth:0} m deep. Get close to pick it up.";
            return true;
        }
    }
}
