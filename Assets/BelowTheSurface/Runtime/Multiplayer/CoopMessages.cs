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
        public bool jump, rescue, winch, weights;
        public int cargoRevision, rescueTarget;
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
        public int acknowledged, boardingRevision;
        public string heldItem, intake, suitId;
        public int netLevel, fins, tanks, drive, sonar, vacuumFinish, ballast, stealth;
        public int optic;
        public bool opticOn;
        public int helpers, ropeSide, work, activeAttractor;
        public bool eligible, hooked, vacuumTaken, emergency;
        public Vector3 velocity;
        public float fallSpeed, groundedAge, jumpAge;
        public Vector3 point;
        public float yaw, pitch, movement, oxygen, depth, health, vacuumSpeed;
        public bool swimming, grounded;
        public bool onDeck, vacuum, climb;
        public int actionSequence, motion, level;
        public string nickname;
        public Vector3 grip;
        public float climbPhase;
    }

    [Serializable] internal sealed class CoopState
    {
        public string type, feedback, suitId;
        public int packLevel, finLevel, attractorLevel;
        public int netLevel, weightLevel;
        public ExpeditionProgress expedition;
        public int lampLevel, visionLevel, optic;
        public bool opticOn;
        public int silentLevel, levelOffset, manualTarget;
        public bool rescueDisabled;
        public int devSwimStep;
        public bool devGod;
        public bool devAir, solarFrozen;
        public float solarOffset, stormStrength;
        public int devLevel;
        public int tankLevel;
        public Boats.BoatPrefab.Hold cargo, boatGear;
        public bool hasVacuum, supportsGear;
        public int peer, selected, revision;
        public int floorSeed;
        public float time, anchorDown, weatherStart;
        public float bellDepth;
        public int bellDirection;
        public bool bellBlocked;
        public int direction;
        public long balance;
        public Vector3 boatPoint, anchorBottom;
        public Quaternion boatRotation;
        public DiverPose[] divers;
        public CoopSession.DiveState dive;
        public FishSchool.FishPose[] fish;
        public FishSchool.DropPose[] drops;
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
