using System;
using System.IO;
using UnityEngine;
using BelowTheSurface.Ocean;
using BelowTheSurface.Multiplayer;

internal static class PredatorPacketCheck
{
    public static void Run()
    {
        var frame = new WorldState
        {
            boatRotation = Quaternion.identity,
            dive = new CoopSession.DiveState { pearls = Array.Empty<Vector3>() },
            divers = new[] { new DiverPose { id = 1, health = 100, oxygen = 85 } },
            fish = Array.Empty<FishSchool.FishPose>(), drops = Array.Empty<FishSchool.DropPose>()
        };
        foreach (CoopSession.Hunt phase in Enum.GetValues(typeof(CoopSession.Hunt)))
        {
            frame.dive.phase = phase;
            foreach (int count in new[] { 0, 200 })
            {
                frame.dive.pearls = new Vector3[count];
                byte[] data = SteamWorld.Pack(SteamWorld.Encode(frame));
                if (SteamWorld.Decode(data, data.Length).dive.phase != phase)
                    throw new Exception("Phase changed during transmission: " + phase);
            }
        }
        frame.dive.phase = (CoopSession.Hunt)255;
        byte[] bad = SteamWorld.Encode(frame);
        try { SteamWorld.Decode(bad, bad.Length); }
        catch (InvalidDataException) { return; }
        throw new Exception("Unknown phase was accepted");
    }
}
