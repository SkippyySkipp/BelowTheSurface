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
        public bool jump, rescue, winch;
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
        public string heldItem, intake;
        public int helpers, ropeSide, work;
        public bool hooked;
        public Vector3 velocity;
        public float fallSpeed, groundedAge, jumpAge;
        public Vector3 point;
        public float yaw, pitch, movement, oxygen, depth, health;
        public bool swimming, grounded;
        public bool onDeck, vacuum, climb;
        public int actionSequence, motion, level;
        public string nickname;
        public Vector3 grip;
        public float climbPhase;
    }

    [Serializable] internal sealed class CoopState
    {
        public string type, feedback;
        public int packLevel;
        public int tankLevel;
        public Boats.BoatPrefab.Hold cargo;
        public bool hasVacuum, supportsGear;
        public int peer, selected, revision;
        public float time, anchorDown;
        public int direction;
        public long balance;
        public int anchorPhase, anchorOperator;
        public float anchorElapsed;
        public Vector3 anchorBottom;
        public Vector3 boatPoint;
        public Quaternion boatRotation;
        public DiverPose[] divers;
        public FishSchool.FishPose[] fish;
        public FishSchool.DropPose[] drops;
        public CoopSlot[] slots;
        public FishingProfile.Discovery[] journal;
    }
}
