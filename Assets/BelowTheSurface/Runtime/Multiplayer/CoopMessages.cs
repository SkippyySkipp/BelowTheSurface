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
        public int lampLevel, visionLevel, optic;
        public bool opticOn;
        public int silentLevel, levelOffset, manualTarget;
        public bool rescueDisabled;
        public int devSwimStep;
        public bool devGod;
        public bool devAir, solarFrozen;
        public float solarOffset, stormStrength;
        public int devLevel;
        public string devChallenge;
        public int tankLevel;
        public Boats.BoatPrefab.Hold cargo, boatGear;
        public bool hasVacuum, supportsGear;
        public int peer, selected, revision;
        public int floorSeed;
        public float time, anchorDown, weatherStart;
        public int direction;
        public long balance;
        public Vector3 boatPoint, anchorBottom;
        public Quaternion boatRotation;
        public DiverPose[] divers;
        public CoopSession.DiveState dive;
        public FishSchool.FishPose[] fish;
        public FishSchool.DropPose[] drops;
        public CoopSlot[] slots;
        public FishingProfile.Discovery[] journal;
        public FishingProfile.Survey[] surveys;
        public string surveyedKey;
        public Vector3 catchPoint;
        public Vector3[] catchPoints;
    }
}
