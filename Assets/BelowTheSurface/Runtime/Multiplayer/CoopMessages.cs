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
        public string type, identity;
        public int version, slot, specimen, revision;
        public float x, z, vertical, yaw, pitch;
        public bool jump;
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
        public Vector3 point;
        public float yaw, pitch, movement, oxygen, depth, health;
        public bool swimming, grounded;
    }

    [Serializable] internal sealed class CoopState
    {
        public string type, feedback;
        public int peer, selected, revision;
        public float time;
        public long balance;
        public Vector3 boatPoint;
        public Quaternion boatRotation;
        public DiverPose[] divers;
        public FishSchool.FishPose[] fish;
        public FishSchool.DropPose[] drops;
        public CoopSlot[] slots;
        public FishingProfile.Discovery[] journal;
    }
}
