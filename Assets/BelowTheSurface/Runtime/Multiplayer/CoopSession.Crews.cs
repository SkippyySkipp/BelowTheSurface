using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private Crew CrewFor(int index) => index == 1 ? secondary : primary;

        private static void ReplicaHull(Crew crew)
        {
            crew.hull.GetComponent<BoatController>().enabled = false;
            crew.hull.interpolation = RigidbodyInterpolation.None;
            crew.hull.isKinematic = true;
        }

        private void LaunchSecond(bool replica)
        {
            if (secondary != null) return;
            reserve.transform.SetPositionAndRotation(reserve.transform.position + Vector3.right * 26, Quaternion.identity);
            reserve.transform.SetParent(null, true);
            secondary = new Crew(reserve);
            if (OceanRenderer.Active) OceanRenderer.Active.OtherVessel = reserve;
            reserve.Resolve = Resolve;
            reserve.Divers = primary.boat.Divers;
            reserve.GetComponent<BoatController>().EnableDrift(reserve);
            if (replica) ReplicaHull(secondary);
            else
            {
                if (PlayerHost) reserve.LoadHold(InventoryKey + ".second");
                secondary.Moor();
            }
            if (!server) reserve.gameObject.AddComponent<BoatLighting>().Setup(reserve,local.Motor.View);
        }

        private void JoinCrew(int seat)
        {
            ReplicaHull(primary);
            if (seat >= Seats)
            {
                LaunchSecond(true);
                current = secondary;
                if (OceanRenderer.Active)
                {
                    OceanRenderer.Active.Vessel = boat;
                    OceanRenderer.Active.OtherVessel = primary.boat;
                }
            }
            var spawn = boat.PlayerSpawns[seat % Seats];
            local.Profile.AssignVessel(boat);
            local.Interaction.SetBoardingPoint(spawn);
            local.Root.GetComponent<Player.PlayerDeathController>().SetSpawn(spawn);
        }

        private void PopulationChanged(int count)
        {
            count = Mathf.Clamp(count,1,Capacity);
            primary.boat.Divers = count;
            if (secondary != null) secondary.boat.Divers = count;
            school.SetPopulation(count);
            if (!server) local.Root.GetComponent<Inventory.FishingHUD>().RefreshOnline();
        }

        private static bool SharedPurchase(CoopInput order) =>
            order.type is "hull" or "supply" or "bellBuy" or "bellOptics" or "propeller" or "bellUpgrade" or "refrigerate"
            || order.type == "pump" && order.slot >= 3;

        private void UpdateCrews()
        {
            if (secondary == null) { UpdateRescue(); return; }
            primary.members.Clear();
            secondary.members.Clear();
            foreach (var pair in peers) CrewFor(pair.Value.Seat / Seats).members.Add(pair.Key,pair.Value);
            UpdateRescue();
            // Scope winch, maintenance, medical and airlock arbitration to this deck.
            // The global roster stays intact for networking and wildlife.
            current = secondary;
            try { UpdateRescue(); }
            finally { current = primary; }
        }

        private static void CaptureVessel(Crew crew, VesselState state)
        {
            var vessel = crew.boat;
            var bell = vessel.Bell;
            state.boatPoint = crew.hull.position;
            state.boatRotation = crew.hull.rotation;
            state.manualTarget = crew.target;
            state.lights = vessel.HasBell ? bell.Lights : null;
            state.bellWreck = bell.Wreck;
            state.draining = bell.Pumping;
            state.shallow = bell.shallow;
            state.repairer = bell.Repairer;
            state.repairWindow = bell.RepairWindow;
            state.ingress = bell.Ingress;
            state.progress = bell.Progress;
            state.bellLock = bell.Lock;
            state.bellOccupants = bell.Occupants;
            state.bellTarget = bell.Target;
            state.bellDepth = bell.Depth;
            state.bellDirection = bell.Direction;
            state.bellBlocked = bell.Blocked;
            state.anchorDown = vessel.AnchorDown;
            state.anchorBottom = crew.anchorBottom;
            state.direction = vessel.WinchDirection;
        }

        private static void InterpolateHull(Crew crew, VesselState from, VesselState to, float t)
        {
            from ??= to;
            // Show the winch at the same buffered instant as the guest's hull.
            crew.playbackAnchor = Mathf.Lerp(from.anchorDown,to.anchorDown,t);
            crew.hull.position = Vector3.Lerp(from.boatPoint, to.boatPoint, t);
            crew.hull.rotation = Quaternion.Slerp(from.boatRotation, to.boatRotation, t);
        }
    }
}
