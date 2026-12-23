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
        public int version, slot, specimen, revision;
        public float x, z, vertical, yaw, pitch;
        public bool jump, rescue, winch, airlock, releaseCarry, weights;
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
        public byte armament, swing, costume;
        public Vector3 spearPoint, spearDir;
        public int acknowledged, boardingRevision, crew;
        public string heldItem, intake, suitId;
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
        public int actionSequence, motion, level;
        public string nickname;
        public Vector3 grip;
        public float climbPhase;
    }

    [Serializable] internal class VesselState
    {
        public int manualTarget;
        public byte winchFlags;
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
        public Vector3 visitCenter;
        public BreachOrder[] breaches;
        public int lightning;
        public Vector3 bolt;
        public float boltAt;
        public DiverPose[] divers;
        public CoopSession.DiveState dive;
        public FishSchool.FishPose[] fish;
        public FishSchool.DropPose[] drops;
    }

    [Serializable] internal sealed class CoopState : WorldState
    {
        public int seat;
        public int guide;
        public long relics;
        public string[] giants;
        public string feedback, suitId;
        public int packLevel, finLevel, attractorLevel;
        public int netLevel, weightLevel;
        public ExpeditionProgress expedition;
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
