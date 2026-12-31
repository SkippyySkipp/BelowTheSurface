using System;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    [Serializable] internal sealed class CoopEnvelope
    {
        public int peer;
        public string message;
        public bool left;
    }

    [Serializable] internal sealed class CoopInput
    {
        public string joinCode;
        public string type, identity, nickname;
        public int sequence;
        public int version, slot, specimen, revision, aquarium;
        public float x, z, vertical, yaw, pitch;
        public bool jump, rescue, winch, airlock, releaseCarry, weights, holdingMenu;
        public int cargoRevision, rescueTarget, quotePlayers, boatRevision;
    }

    [Serializable] internal sealed class CoopSlot
    {
        public string item;
        public int count;
        public FishCatch[] catches;
    }

    [Serializable] internal struct DiverPose
    {
        public int id;
        public byte armament, swing, costume, forgeMask;
        public Vector3 spearPoint, spearDir;
        public int acknowledged, boardingRevision, crew;
        public string heldItem, intake, suitId;
        public float heldLength, intakeLength;
        public ushort heldAppearance, intakeAppearance;
        public int netLevel, fins, tanks, drive, sonar, vacuumFinish, ballast, stealth;
        public int optic;
        public bool opticOn;
        public int helpers, ropeSide, work, activeAttractor;
        public bool eligible, hooked, vacuumTaken, emergency, chamberLine, chamberHose, chamberEmergency, carrying, carried, hasPanel;
        public Vector3 velocity;
        public byte alarm;
        public bool lunarBite;
        public float fallSpeed, groundedAge, jumpAge;
        public Vector3 point;
        public float yaw, pitch, movement, oxygen, depth, health, vacuumSpeed;
        public bool swimming, grounded;
        // onDeck selects the hull reference frame. A jumping rider is onDeck but not grounded.
        public bool onDeck, vacuum, climb;
        public byte visitSlot;
        public bool visiting => visitSlot!=0;
        public int Deck => visiting ? visitSlot-1 : crew;
        public int actionSequence, motion, level;
        public string nickname;
        public Vector3 grip;
        public float climbPhase;
    }

    [Serializable] internal class VesselState
    {
        public int manualTarget;
        public byte winchFlags;
        // Positive ids own the wheel. Zero is vacant and the negative value
        // holds passengers on deck for the final mooring manoeuvre.
        internal const int Berthing=-1;
        public int driver;
        public sbyte throttle, rudder;
        public byte stroke;
        public float anchorDown;
        public Boats.DivingBell.LightBank lights;
        public Boats.CabinLock bellLock;
        public int bellOccupants;
        public float bellDepth, bellTarget;
        public int bellDirection;
        public bool bellBlocked, bellWreck, draining, shallow;
        public int repairer, repairWindow;
        public float ingress, progress;
        public int direction;
        public Vector3 boatPoint, anchorBottom;
        public Quaternion boatRotation;
    }

    // This is the entire LAN and gateway broadcast surface. Keep accounts and bags private.
    [Serializable] internal class WorldState : VesselState
    {
        public string type;
        public int snapshotId;
        public bool solarFrozen;
        public bool twoBoats;
        public VesselState second,third,fourth,fifth,sixth;
        // Unity JSON creates empty nested records even when they are absent.
        public int additionalBoats;
        public int LastBoat=>twoBoats?1+additionalBoats:0;
        public VesselState Vessel(int crew)=>crew switch{1=>second,2=>third,3=>fourth,4=>fifth,5=>sixth,_=>this};
        public Swoop bird;
        public GuardianPose[] guardians;
        public OceanEvent tide;
        public Migration migration;
        public float solarOffset, stormStrength;
        public int floorSeed;
        public float time, weatherStart;
        public byte front, climate, visitor;
        public Vector3 visitCenter,packIce;
        public BreachOrder[] breaches;
        public int lightning;
        public Vector3 bolt;
        public float boltAt;
        public DiverPose[] divers;
        public CoopSession.DiveState dive;
        public FishSchool.FishPose[] fish;
        public FishSchool.DropPose[] drops;

        // Unity's physics and culling operate in single-precision world space.
        // Reject corrupt coordinates before they reach transforms or mesh scales.
        internal static bool ValidPoint(Vector3 point) => point.sqrMagnitude < 1e12f;
        static bool ValidRotation(Quaternion rotation) => Quaternion.Dot(rotation, rotation) is > .95f and < 1.05f;

        static bool ValidVessel(VesselState vessel) => vessel != null &&
            ValidPoint(vessel.boatPoint) && ValidPoint(vessel.anchorBottom) && ValidRotation(vessel.boatRotation) &&
            vessel.anchorDown is >= 0 and <= 1 && vessel.bellDepth is >= 0 and < 1e6f &&
            vessel.bellTarget is >= 0 and < 1e6f &&
            float.IsFinite(vessel.ingress + vessel.progress + vessel.bellLock.inner + vessel.bellLock.outer + vessel.bellLock.water);

        internal bool HasValidGeometry()
        {
            if (LastBoat < 0 || LastBoat >= CoopSession.Capacity || !ValidVessel(this) ||
                !float.IsFinite(time + weatherStart + solarOffset + stormStrength + boltAt) || !ValidPoint(bolt) ||
                divers == null || fish == null || drops == null || dive == null ||
                !ValidPoint(dive.shark) || !ValidPoint(dive.direction)) return false;
            for (int n = 1; n <= LastBoat; n++)
                if (!ValidVessel(Vessel(n))) return false;
            foreach (var diver in divers)
                if (!ValidPoint(diver.point) || !ValidPoint(diver.velocity) || !ValidPoint(diver.grip) ||
                    (diver.heldLength != 0 && !FishSchool.ValidLength(diver.heldLength)) ||
                    (diver.intakeLength != 0 && !FishSchool.ValidLength(diver.intakeLength)) ||
                    !ValidPoint(diver.spearPoint) || !ValidPoint(diver.spearDir) ||
                    !float.IsFinite(diver.yaw + diver.pitch + diver.movement + diver.fallSpeed + diver.groundedAge +
                        diver.jumpAge + diver.climbPhase + diver.vacuumSpeed + diver.oxygen + diver.depth + diver.health)) return false;
            foreach (var swimmer in fish)
                if (!ValidPoint(swimmer.point) || !float.IsFinite(swimmer.yaw) || !FishSchool.ValidLength(swimmer.length)) return false;
            foreach (var drop in drops)
                if (!ValidPoint(drop.point) || !ValidRotation(drop.rotation) ||
                    (drop.length != 0 && !FishSchool.ValidLength(drop.length))) return false;
            if (!WinterLead.Valid(packIce) || !ValidPoint(packIce))return false;
            if (visitor != 0 && !ValidPoint(visitCenter)) return false;
            if (bird.id != 0 && (!ValidPoint(bird.point) || !float.IsFinite(bird.contact))) return false;
            if (!string.IsNullOrEmpty(migration.id) && (!ValidPoint(migration.center) ||
                !float.IsFinite(migration.start + migration.bearing + migration.curl))) return false;
            if (tide.serial != 0 && ((uint)tide.season>3 || !ValidPoint(tide.center) || !float.IsFinite(tide.start + tide.seconds + tide.yaw))) return false;
            if (tide.sites != null)
                foreach (var site in tide.sites) if (!ValidPoint(site)) return false;
            if (guardians != null)
                foreach (var guardian in guardians)
                    if (!guardian.ValidAttack || !ValidPoint(guardian.position) || !(guardian.forward.sqrMagnitude is > .95f and < 1.05f)) return false;
            if (dive.pearls != null)
                foreach (var pearl in dive.pearls) if (!ValidPoint(pearl)) return false;
            return true;
        }
    }

    [Serializable] internal sealed class CoopState : WorldState
    {
        public int seat;
        public int guide;
        public FishingProfile.ReefRun reefRun;
        public int reefCount, reefBand;
        public bool reefStep;
        public long relics;
        public string[] giants;
        public string feedback, suitId;
        public int packLevel, finLevel, attractorLevel, foodPack, baitSpeed;
        public int netLevel, weightLevel;
        public ExpeditionProgress expedition;
        public CoopSession.CourtOrder court;
        public int lampLevel, visionLevel, optic;
        public bool opticOn;
        public int silentLevel, levelOffset;
        public bool rescueDisabled, chamberRescue;
        public int devSwimStep;
        public bool devGod;
        public bool devAir;
        public int devLevel;
        public int tankLevel;
        public Boats.BoatPrefab.Hold cargo, boatGear;
        public bool hasVacuum, supportsGear, storyRewards;
        public int peer, selected, revision;
        public long balance;
        public CoopSlot[] slots;
        public string fishLedger;

        // Large species journals share the 128 KiB transport budget with the pack.
        // Store exact floats and discovery order, independent of the local save format.
        internal static string PackJournal(System.Collections.Generic.IReadOnlyList<FishingProfile.Discovery> entries)
        {
            using var bytes = new System.IO.MemoryStream();
            using var writer = new System.IO.BinaryWriter(bytes);
            writer.Write(entries.Count);
            foreach (var item in entries)
            {
                writer.Write(item.speciesId);
                writer.Write(item.caught);
                writer.Write(item.firstDepth);
                writer.Write(item.longest);
            }
            return Convert.ToBase64String(bytes.GetBuffer(),0,(int)bytes.Length);
        }

        internal FishingProfile.Discovery[] ReadJournal()
        {
            if (string.IsNullOrEmpty(fishLedger)) return null;
            try
            {
                using var bytes = new System.IO.MemoryStream(Convert.FromBase64String(fishLedger));
                using var reader = new System.IO.BinaryReader(bytes);
                int count = reader.ReadInt32();
                if (count < 0 || count > bytes.Length/13) return null;
                var result = new FishingProfile.Discovery[count];
                for (int i=0; i<count; i++)
                    result[i] = new FishingProfile.Discovery
                    {
                        speciesId=reader.ReadString(), caught=reader.ReadInt32(),
                        firstDepth=reader.ReadSingle(), longest=reader.ReadSingle()
                    };
                return result;
            }
            catch (FormatException) { return null; }
            catch (System.IO.IOException) { return null; }
        }
        public FishingProfile.Survey[] surveys;
        public string surveyedKey;
        public Vector3 catchPoint;
        public Vector3[] catchPoints;
    }
}
