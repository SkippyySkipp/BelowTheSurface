using System;
using System.IO;
using System.Text;
using UnityEngine;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    // Independent, disposable snapshots. Only public world data goes on this channel.
    // Keep the Steam lobby protocol in sync with this layout. LAN and Render still use JSON.
    internal static partial class SteamWorld
    {
        internal const byte Tag = 0xfe;
        private static Encoding Utf8 => SteamDiveChannel.Utf8;

        private static void Put(this BinaryWriter w, Vector3 p) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
        private static void Put(this BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        private static Vector3 Point(this BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static Quaternion Rotation(this BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        internal static byte[] Encode(WorldState s)
        {
            using var stream = new MemoryStream(2048 + 28 * s.fish.Length + 64 * s.drops.Length);
            using var w = new BinaryWriter(stream, Utf8);
            w.Write(Tag); w.Write(s.snapshotId); w.Write(s.time); w.Put(s.boatPoint); w.Put(s.boatRotation);
            w.Write(s.solarFrozen); w.Write(s.solarOffset); w.Write(s.stormStrength);
            w.Write(s.floorSeed); w.Write(s.weatherStart); w.Write(s.manualTarget);
            w.Write(s.bellDepth); w.Write(s.bellDirection); w.Write(s.bellBlocked);
            w.Write(s.anchorDown); w.Put(s.anchorBottom); w.Write(s.direction);
            Habitat(w,s);
            w.Write(s.twoBoats);
            if (s.twoBoats)
            {
                var b=s.second;
                w.Put(b.boatPoint); w.Put(b.boatRotation); w.Write(b.manualTarget);
                w.Write(b.bellDepth); w.Write(b.bellDirection); w.Write(b.bellBlocked);
                w.Write(b.anchorDown); w.Put(b.anchorBottom); w.Write(b.direction);
                Habitat(w,b);
            }
            w.Write(s.migration.id ?? "");
            if (!string.IsNullOrEmpty(s.migration.id))
            {
                w.Put(s.migration.center); w.Write(s.migration.start); w.Write(s.migration.bearing); w.Write(s.migration.curl);
            }
            var d = s.dive;
            w.Put(d.shark); w.Put(d.direction); w.Write((byte)d.hunter); w.Write((byte)d.phase);
            w.Write(d.target); w.Write(d.presses); w.Write(d.required); w.Write(d.anglerHit);
            w.Write(d.pearls.Length);
            foreach (var pearl in d.pearls) w.Put(pearl);
            w.Write(s.divers.Length);
            foreach (var p in s.divers)
            {
                w.Write(p.id); w.Write(p.acknowledged); w.Write(p.boardingRevision);
                w.Write(p.heldItem ?? ""); w.Write(p.intake ?? ""); w.Write(p.suitId ?? "");
                w.Write(p.netLevel); w.Write(p.fins); w.Write(p.tanks); w.Write(p.drive);
                w.Write(p.sonar); w.Write(p.vacuumFinish); w.Write(p.ballast); w.Write(p.stealth);
                w.Write(p.optic); w.Write(p.opticOn); w.Write(p.helpers); w.Write(p.ropeSide);
                w.Write(p.work); w.Write(p.activeAttractor); w.Write(p.eligible); w.Write(p.hooked);
                w.Write(p.vacuumTaken); w.Write(p.emergency);
                w.Write((byte)((p.chamberLine?1:0)|(p.chamberHose?2:0)|(p.chamberEmergency?4:0)|
                    (p.carrying?8:0)|(p.carried?16:0)|(p.hasPanel?32:0)|(p.crew==1?64:0)));
                w.Put(p.velocity);
                w.Write(p.fallSpeed); w.Write(p.groundedAge); w.Write(p.jumpAge); w.Put(p.point);
                w.Write(p.yaw); w.Write(p.pitch); w.Write(p.movement); w.Write(p.oxygen);
                w.Write(p.depth); w.Write(p.health); w.Write(p.vacuumSpeed);
                w.Write(p.swimming); w.Write(p.grounded); w.Write(p.onDeck); w.Write(p.vacuum);
                w.Write(p.climb); w.Write(p.actionSequence); w.Write(p.motion); w.Write(p.level);
                w.Write(p.nickname ?? ""); w.Put(p.grip); w.Write(p.climbPhase);
            }
            w.Write(s.fish.Length);
            foreach (var f in s.fish)
            {
                w.Write(checked((ushort)f.index)); w.Write(checked((ushort)f.speciesNumber));
                FishPoint(w,f.point,s.boatPoint);
                w.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(f.yaw,360)*65535f/360)); w.Write(f.length);
            }
            w.Write(s.drops.Length);
            foreach (var f in s.drops)
            {
                w.Write(f.id); w.Write(f.species); w.Put(f.point); w.Put(f.rotation); w.Write(f.length);
            }
            return stream.ToArray();
        }

        private static int Count(this BinaryReader r, int max)
        {
            int n = r.ReadInt32();
            if ((uint)n > max) throw new InvalidDataException();
            return n;
        }

        internal static CoopState Decode(byte[] buffer, int size)
        {
            using var stream = new MemoryStream(buffer, 0, size, false);
            using var r = new BinaryReader(stream, Utf8);
            if (r.ReadByte() != Tag) throw new InvalidDataException();
            var s = new CoopState
            {
                type = "world", snapshotId = r.ReadInt32(), time = r.ReadSingle(), boatPoint = r.Point(), boatRotation = r.Rotation(),
                solarFrozen = r.ReadBoolean(), solarOffset = r.ReadSingle(), stormStrength = r.ReadSingle(),
                floorSeed = r.ReadInt32(), weatherStart = r.ReadSingle(), manualTarget = r.ReadInt32(),
                bellDepth = r.ReadSingle(), bellDirection = r.ReadInt32(), bellBlocked = r.ReadBoolean(),
                anchorDown = r.ReadSingle(), anchorBottom = r.Point(), direction = r.ReadInt32(),
            };
            Habitat(r,s);
            if (s.twoBoats=r.ReadBoolean())
            {
                var b=s.second=new VesselState { boatPoint=r.Point(),boatRotation=r.Rotation(),manualTarget=r.ReadInt32(),
                    bellDepth=r.ReadSingle(),bellDirection=r.ReadInt32(),bellBlocked=r.ReadBoolean(),
                    anchorDown=r.ReadSingle(),anchorBottom=r.Point(),direction=r.ReadInt32() };
                if (!float.IsFinite(b.boatPoint.sqrMagnitude) || !float.IsFinite(Quaternion.Dot(b.boatRotation,b.boatRotation)))
                    throw new InvalidDataException();
                Habitat(r,b);
            }
            s.migration.id=r.ReadString();
            if(s.migration.id.Length>0)
            {
                s.migration.center=r.Point(); s.migration.start=r.ReadSingle();
                s.migration.bearing=r.ReadSingle(); s.migration.curl=r.ReadSingle();
            }
            s.dive = new CoopSession.DiveState
                {
                    shark = r.Point(), direction = r.Point(), hunter = (CoopSession.Hunter)r.ReadByte(),
                    phase = (CoopSession.Hunt)r.ReadByte(), target = r.ReadInt32(), presses = r.ReadInt32(),
                    required = r.ReadInt32(), anglerHit = r.ReadBoolean(), pearls = new Vector3[r.Count(256)]
                };
            for (int i = 0; i < s.dive.pearls.Length; i++) s.dive.pearls[i] = r.Point();
            s.divers = new DiverPose[r.Count(CoopSession.Capacity)];
            for (int i = 0; i < s.divers.Length; i++)
            {
                var p = new DiverPose
                {
                    id = r.ReadInt32(), acknowledged = r.ReadInt32(), boardingRevision = r.ReadInt32(),
                    heldItem = r.ReadString(), intake = r.ReadString(), suitId = r.ReadString(),
                    netLevel = r.ReadInt32(), fins = r.ReadInt32(), tanks = r.ReadInt32(), drive = r.ReadInt32(),
                    sonar = r.ReadInt32(), vacuumFinish = r.ReadInt32(), ballast = r.ReadInt32(), stealth = r.ReadInt32(),
                    optic = r.ReadInt32(), opticOn = r.ReadBoolean(), helpers = r.ReadInt32(), ropeSide = r.ReadInt32(),
                    work = r.ReadInt32(), activeAttractor = r.ReadInt32(), eligible = r.ReadBoolean(), hooked = r.ReadBoolean(),
                    vacuumTaken = r.ReadBoolean(), emergency = r.ReadBoolean()
                };
                byte flags=r.ReadByte();
                p.chamberLine=(flags&1)!=0; p.chamberHose=(flags&2)!=0; p.chamberEmergency=(flags&4)!=0;
                p.carrying=(flags&8)!=0; p.carried=(flags&16)!=0; p.hasPanel=(flags&32)!=0; p.crew=(flags>>6)&1;
                if (p.crew==1 && !s.twoBoats) throw new InvalidDataException();
                p.velocity = r.Point();
                p.fallSpeed = r.ReadSingle(); p.groundedAge = r.ReadSingle(); p.jumpAge = r.ReadSingle(); p.point = r.Point();
                p.yaw = r.ReadSingle(); p.pitch = r.ReadSingle(); p.movement = r.ReadSingle(); p.oxygen = r.ReadSingle();
                p.depth = r.ReadSingle(); p.health = r.ReadSingle(); p.vacuumSpeed = r.ReadSingle();
                p.swimming = r.ReadBoolean(); p.grounded = r.ReadBoolean(); p.onDeck = r.ReadBoolean(); p.vacuum = r.ReadBoolean();
                p.climb = r.ReadBoolean(); p.actionSequence = r.ReadInt32(); p.motion = r.ReadInt32(); p.level = r.ReadInt32();
                p.nickname = r.ReadString(); p.grip = r.Point(); p.climbPhase = r.ReadSingle();
                s.divers[i]=p;
            }
            s.fish = new FishSchool.FishPose[r.Count(4096)];
            for (int i = 0; i < s.fish.Length; i++)
                s.fish[i] = new FishSchool.FishPose { index = r.ReadUInt16(), speciesNumber = r.ReadUInt16(),
                    point = FishPoint(r,s.boatPoint), yaw = r.ReadUInt16()*(360f/65535f), length = r.ReadSingle() };
            s.drops = new FishSchool.DropPose[r.Count(256)];
            for (int i = 0; i < s.drops.Length; i++)
                s.drops[i] = new FishSchool.DropPose { id = r.ReadInt32(), species = r.ReadString(),
                    point = r.Point(), rotation = r.Rotation(), length = r.ReadSingle() };
            if (stream.Position != size || s.divers.Length == 0 || !float.IsFinite(s.time) ||
                !float.IsFinite(s.boatPoint.sqrMagnitude) || !float.IsFinite(Quaternion.Dot(s.boatRotation, s.boatRotation)) ||
                s.dive.hunter > CoopSession.Hunter.Angler || s.dive.phase > CoopSession.Hunt.Feed)
                throw new InvalidDataException();
            foreach (var p in s.divers)
                if (p.id <= 0 || !float.IsFinite(p.point.sqrMagnitude) || !float.IsFinite(p.velocity.sqrMagnitude) ||
                    !float.IsFinite(p.yaw) || !float.IsFinite(p.pitch)) throw new InvalidDataException();
            foreach (var f in s.fish)
                if (f.index < 0 || !float.IsFinite(f.point.sqrMagnitude) || !float.IsFinite(f.yaw) ||
                    !float.IsFinite(f.length)) throw new InvalidDataException();
            return s;
        }
    }
}
