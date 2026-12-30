using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    // Independent, disposable snapshots. Only public world data goes on this channel.
    // Steam and the dedicated gateway share this layout. Bump the lobby and
    // dedicated join versions together when changing it. LAN uses JSON.
    // Thread-local encoder buffers can be reused between sessions; packet content is overwritten.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static partial class SteamWorld
    {
        internal const byte Tag = 0xfe;
        private static Encoding Utf8 => SteamDiveChannel.Utf8;

        static void WriteHelm(BinaryWriter writer, VesselState vessel)
        {
            writer.Write(vessel.driver);
            writer.Write(vessel.throttle);
            writer.Write(vessel.rudder);
            writer.Write(vessel.stroke);
        }
        static void ReadHelm(BinaryReader reader, VesselState vessel)
        {
            vessel.driver=reader.ReadInt32();
            vessel.throttle=reader.ReadSByte();
            vessel.rudder=reader.ReadSByte();
            vessel.stroke=reader.ReadByte();
        }
        private static void Put(this BinaryWriter w, Vector3 p) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
        private static void Put(this BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        private static Vector3 Point(this BinaryReader r)
        {
            var point=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            if(!float.IsFinite(point.sqrMagnitude))throw new InvalidDataException("Non-finite world vector");
            return point;
        }
        private static Quaternion Rotation(this BinaryReader r)
        {
            var rotation=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            if(!float.IsFinite(Quaternion.Dot(rotation,rotation)))throw new InvalidDataException("Non-finite world rotation");
            return rotation;
        }

        // The relay keeps the returned packet. Only reuse the encoder's staging area.
        [ThreadStatic] static MemoryStream scratch;
        [ThreadStatic] static BinaryWriter writer;

        internal static byte[] Encode(WorldState s)
        {
            var stream=scratch??=new MemoryStream(4096);
            stream.SetLength(0);
            var w=writer??=new BinaryWriter(stream,Utf8,true);
            w.Write(Tag); w.Write(s.snapshotId); w.Write(s.time); w.Put(s.boatPoint); w.Put(s.boatRotation);
            w.Write(s.solarFrozen); w.Write(s.solarOffset); w.Write(s.stormStrength);
            w.Write(s.floorSeed); w.Write(s.weatherStart); w.Write(s.manualTarget);
            w.Write(s.front);
            w.Write(s.climate);
            w.Write(s.packIce.y>0);
            if(s.packIce.y>0)w.Put(s.packIce);
            w.Write(s.visitor);
            if(s.visitor!=0) w.Put(s.visitCenter);
            w.Write((byte)(s.breaches?.Length??0));
            if(s.breaches!=null)foreach(var order in s.breaches)
            {
                w.Write(order.species); w.Write(order.traffic); w.Write(order.target);
                if(order.traffic)w.Write(order.trip);
                w.Write(order.impact);
            }
            bool recent=s.lightning!=0 && s.time-s.boltAt<.8f;
            w.Write(recent);
            if(recent) { w.Write(s.lightning); w.Put(s.bolt); w.Write(s.boltAt); }
            w.Write(s.bellDepth); w.Write(s.bellDirection); w.Write(s.bellBlocked);
            w.Write(s.anchorDown); w.Put(s.anchorBottom); w.Write(s.direction); w.Write(s.winchFlags); WriteHelm(w,s);
            Habitat(w,s);
            w.Write((byte)s.LastBoat);
            for(int n=1;n<=s.LastBoat;n++)
            {
                var b=s.Vessel(n);
                w.Put(b.boatPoint); w.Put(b.boatRotation); w.Write(b.manualTarget);
                w.Write(b.bellDepth); w.Write(b.bellDirection); w.Write(b.bellBlocked);
                w.Write(b.anchorDown); w.Put(b.anchorBottom); w.Write(b.direction); w.Write(b.winchFlags); WriteHelm(w,b);
                Habitat(w,b);
            }
            w.Write(s.migration.id ?? "");
            if (!string.IsNullOrEmpty(s.migration.id))
            {
                w.Put(s.migration.center); w.Write(s.migration.start); w.Write(s.migration.bearing); w.Write(s.migration.curl);
            }
            w.Write(s.guardians?.Length ?? 0);
            if(s.guardians!=null) foreach(var g in s.guardians)
            {
                w.Write(g.index); w.Write(g.phase); w.Put(g.position); w.Put(g.forward);
                if(GuardianAttack.Active(g.phase)) { w.Write(g.victim); w.Write(g.progress); w.Put(g.grip); }
            }
            var tide=s.tide;
            w.Write(tide.serial);
            if(tide.serial!=0)
            {
                w.Write(tide.id); w.Write(tide.start); w.Write(tide.seconds); w.Put(tide.center);
                w.Write(tide.yaw); w.Write(tide.band); w.Write(tide.taken); w.Write((byte)tide.season); w.Write(tide.sites.Length);
                foreach(var spot in tide.sites) w.Put(spot);
            }
            var d = s.dive;
            w.Put(d.shark); w.Put(d.direction); w.Write((byte)d.hunter); w.Write((byte)d.phase);
            w.Write(d.target); w.Write(d.presses); w.Write(d.required); w.Write(d.anglerHit);
            if(d.hunter==CoopSession.Hunter.Mimic) w.Write(d.mimicId);
            w.Write(d.pearls.Length);
            foreach (var pearl in d.pearls) w.Put(pearl);
            w.Write(s.divers.Length);
            foreach (var p in s.divers)
            {
                w.Write(p.id); w.Write(p.acknowledged); w.Write(p.boardingRevision);
                w.Write(p.heldItem ?? ""); w.Write(p.intake ?? ""); w.Write(p.suitId ?? "");
                w.Write(p.heldLength); w.Write(p.intakeLength);
                w.Write(p.heldAppearance); w.Write(p.intakeAppearance);
                w.Write((byte)p.netLevel); w.Write((byte)p.fins); w.Write((byte)p.tanks); w.Write((byte)p.drive);
                w.Write((byte)p.sonar); w.Write((byte)p.vacuumFinish); w.Write((byte)p.ballast); w.Write((byte)p.stealth);
                // The low three bits encode tool state. Two spare bits carry plant finishes.
                w.Write(p.costume); w.Write((byte)(p.armament | (p.forgeMask<<3))); w.Write(p.swing);
                if(p.armament>=3) { w.Put(p.spearPoint); w.Put(p.spearDir); }
                w.Write(p.optic); w.Write(p.opticOn); w.Write(p.helpers); w.Write(p.ropeSide);
                w.Write(p.work); w.Write(p.activeAttractor); w.Write(p.eligible); w.Write(p.hooked);
                w.Write(p.vacuumTaken); w.Write(p.emergency);
                w.Write((byte)((p.chamberLine?1:0)|(p.chamberHose?2:0)|(p.chamberEmergency?4:0)|
                    (p.carrying?8:0)|(p.carried?16:0)|(p.hasPanel?32:0)|((p.crew&3)<<6)));
                w.Put(p.velocity);
                w.Write(p.alarm); w.Write(p.fallSpeed); w.Write(p.groundedAge); w.Write(p.jumpAge); w.Put(p.point);
                w.Write(p.yaw); w.Write(p.pitch); w.Write(p.movement); w.Write(p.oxygen);
                w.Write(p.depth); w.Write(p.health); w.Write(p.vacuumSpeed);
                w.Write((byte)((p.swimming?1:0)|(p.grounded?2:0)|(p.onDeck?4:0)|(p.vacuum?8:0)|(p.climb?16:0)|((p.crew&4)<<3)|(p.lunarBite?64:0)|(p.visiting?128:0)));
                if(p.visiting)w.Write(p.visitSlot);
                w.Write(p.actionSequence); w.Write(p.motion); w.Write(p.level);
                w.Write(p.nickname ?? ""); w.Put(p.grip); w.Write(p.climbPhase);
            }
            w.Write(s.fish.Length);
            foreach (var f in s.fish)
            {
                w.Write(checked((ushort)f.index)); w.Write(checked((ushort)f.speciesNumber));
                FishPoint(w,f.point,s.boatPoint);
                w.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(f.yaw,360)*65535f/360)); w.Write(f.length);
            }
            w.Write(s.bird.id);
            if(s.bird.id!=0){w.Write(s.bird.contact);w.Put(s.bird.point);}
            w.Write(s.drops.Length);
            foreach (var f in s.drops)
            {
                w.Write(f.id); w.Write(f.species); w.Put(f.point); w.Put(f.rotation); w.Write(f.length); w.Write(f.appearance); w.Write(f.swimming);
            }
            return stream.ToArray();
        }

        private static int Count(this BinaryReader r, int max)
        {
            int n = r.ReadInt32();
            if ((uint)n > max) throw new InvalidDataException();
            return n;
        }

        // Compress once per tick for all guests. Every packet stands alone
        // and retains the sequence at bytes 1..4 for segment reassembly.
        internal const byte Packed = 0xfa;
        [ThreadStatic] static MemoryStream compressed;
        [ThreadStatic] static byte[] inflated;

        internal static byte[] Pack(byte[] raw)
        {
            if (raw.Length < 640 || raw.Length > 128 * 1024) return raw;
            var stream = compressed ??= new MemoryStream(4096);
            stream.SetLength(0);
            stream.WriteByte(Packed);
            stream.Write(raw, 1, 4);
            for (int i=0; i<4; i++) stream.WriteByte((byte)(raw.Length >> (i*8)));
            using (var encoder = new DeflateStream(stream, System.IO.Compression.CompressionLevel.Fastest, true))
                encoder.Write(raw, 5, raw.Length - 5);
            return stream.Length < raw.Length - 32 ? stream.ToArray() : raw;
        }

        internal static CoopState Decode(byte[] buffer, int size)
        {
            if (size > 9 && buffer[0] == Packed)
            {
                int count = BitConverter.ToInt32(buffer, 5);
                if (count < 640 || count > 128 * 1024) throw new InvalidDataException();
                var raw = inflated ??= new byte[128 * 1024];
                raw[0] = Tag;
                Buffer.BlockCopy(buffer, 1, raw, 1, 4);
                using var input = new MemoryStream(buffer, 9, size - 9, false);
                using var decoder = new DeflateStream(input, CompressionMode.Decompress);
                int cursor = 5;
                while (cursor < count)
                {
                    int n = decoder.Read(raw, cursor, count - cursor);
                    if (n <= 0) throw new InvalidDataException();
                    cursor += n;
                }
                if (decoder.ReadByte() != -1) throw new InvalidDataException();
                buffer = raw;
                size = count;
            }
            using var stream = new MemoryStream(buffer, 0, size, false);
            using var r = new BinaryReader(stream, Utf8);
            if (r.ReadByte() != Tag) throw new InvalidDataException();
            var s = new CoopState
            {
                type = "world", snapshotId = r.ReadInt32(), time = r.ReadSingle(), boatPoint = r.Point(), boatRotation = r.Rotation(),
                solarFrozen = r.ReadBoolean(), solarOffset = r.ReadSingle(), stormStrength = r.ReadSingle(),
                floorSeed = r.ReadInt32(), weatherStart = r.ReadSingle(), manualTarget = r.ReadInt32(), front=r.ReadByte()
            };
            s.climate=r.ReadByte();
            if(r.ReadBoolean())s.packIce=r.Point();
            if(!WinterLead.Valid(s.packIce))throw new InvalidDataException();
            s.visitor=r.ReadByte();
            if(s.visitor>LegendHunt.All.Length || (s.climate&7)>4 || (s.climate&24)==24 ||
                (s.climate&96)==96 || s.climate>=128)throw new InvalidDataException();
            if(s.visitor!=0)
            {
                s.visitCenter=r.Point();
                if(!float.IsFinite(s.visitCenter.sqrMagnitude))throw new InvalidDataException();
            }
            int orders=r.ReadByte();
            if(orders>BreachOrder.Limit)throw new InvalidDataException();
            if(orders!=0)s.breaches=new BreachOrder[orders];
            for(int i=0;i<orders;i++)
            {
                var order=new BreachOrder { species=r.ReadByte(),traffic=r.ReadBoolean(),target=r.ReadInt32() };
                if(order.traffic)order.trip=r.ReadInt32();
                order.impact=r.ReadSingle();
                if(!order.Valid)throw new InvalidDataException();
                s.breaches[i]=order;
            }
            if(r.ReadBoolean()) { s.lightning=r.ReadInt32(); s.bolt=r.Point(); s.boltAt=r.ReadSingle(); }
            s.bellDepth=r.ReadSingle(); s.bellDirection=r.ReadInt32(); s.bellBlocked=r.ReadBoolean();
            s.anchorDown=r.ReadSingle(); s.anchorBottom=r.Point(); s.direction=r.ReadInt32(); s.winchFlags=r.ReadByte(); ReadHelm(r,s);
            Habitat(r,s);
            int lastBoat=r.ReadByte();
            if(lastBoat>=CoopSession.Capacity)throw new InvalidDataException();
            s.twoBoats=lastBoat>0;
            s.additionalBoats=lastBoat>1 ? lastBoat-1 : 0;
            for(int n=1;n<=lastBoat;n++)
            {
                var b=new VesselState { boatPoint=r.Point(),boatRotation=r.Rotation(),manualTarget=r.ReadInt32(),
                    bellDepth=r.ReadSingle(),bellDirection=r.ReadInt32(),bellBlocked=r.ReadBoolean(),
                    anchorDown=r.ReadSingle(),anchorBottom=r.Point(),direction=r.ReadInt32(),winchFlags=r.ReadByte() };
                if (!float.IsFinite(b.boatPoint.sqrMagnitude) || !float.IsFinite(Quaternion.Dot(b.boatRotation,b.boatRotation)))
                    throw new InvalidDataException();
                ReadHelm(r,b);
                Habitat(r,b);
                if(n==1)s.second=b;else if(n==2)s.third=b;else if(n==3)s.fourth=b;else if(n==4)s.fifth=b;else s.sixth=b;
            }
            s.migration.id=r.ReadString();
            if(s.migration.id.Length>0)
            {
                s.migration.center=r.Point(); s.migration.start=r.ReadSingle();
                s.migration.bearing=r.ReadSingle(); s.migration.curl=r.ReadSingle();
                if(!float.IsFinite(s.migration.start+s.migration.bearing+s.migration.curl))
                    throw new InvalidDataException("Non-finite migration course");
            }
            int limit=LegendHunt.All.Length+(s.visitor==0?0:1);
            s.guardians=new GuardianPose[r.Count(limit)];
            int mask=0;
            for(int i=0;i<s.guardians.Length;i++)
            {
                var g=new GuardianPose { index=r.ReadByte(),phase=r.ReadByte(),position=r.Point(),forward=r.Point() };
                if(GuardianAttack.Active(g.phase)) { g.victim=r.ReadInt32(); g.progress=r.ReadSingle(); g.grip=r.Point(); }
                if(g.index>=limit || (mask & (1<<g.index))!=0 || !g.ValidAttack ||
                    !float.IsFinite(g.position.sqrMagnitude) || !(g.forward.sqrMagnitude is >.95f and <1.05f))
                    throw new InvalidDataException();
                mask|=1<<g.index;
                s.guardians[i]=g;
            }
            s.tide.serial=r.ReadInt32();
            if(s.tide.serial!=0)
            {
                s.tide.id=r.ReadString(); s.tide.start=r.ReadSingle(); s.tide.seconds=r.ReadSingle(); s.tide.center=r.Point();
                s.tide.yaw=r.ReadSingle(); s.tide.band=r.ReadInt32(); s.tide.taken=r.ReadInt32(); s.tide.season=r.ReadByte();
                s.tide.sites=new Vector3[r.Count(12)];
                if(s.tide.serial<1 || s.tide.serial>100000000 || (uint)s.tide.season>3 || (uint)s.tide.band>7 || s.tide.seconds<=0 ||
                    !float.IsFinite(s.tide.center.sqrMagnitude+s.tide.yaw+s.tide.start+s.tide.seconds)) throw new InvalidDataException();
                for(int i=0;i<s.tide.sites.Length;i++)
                {
                    var spot=r.Point();
                    if(!float.IsFinite(spot.sqrMagnitude)) throw new InvalidDataException();
                    s.tide.sites[i]=spot;
                }
            }
            s.dive = new CoopSession.DiveState
                {
                    shark = r.Point(), direction = r.Point(), hunter = (CoopSession.Hunter)r.ReadByte(),
                    phase = (CoopSession.Hunt)r.ReadByte(), target = r.ReadInt32(), presses = r.ReadInt32(),
                    required = r.ReadInt32(), anglerHit = r.ReadBoolean()
                };
            if(s.dive.hunter==CoopSession.Hunter.Mimic) s.dive.mimicId=r.ReadInt32();
            s.dive.pearls=new Vector3[r.Count(256)];
            for (int i = 0; i < s.dive.pearls.Length; i++) s.dive.pearls[i] = r.Point();
            s.divers = new DiverPose[r.Count(CoopSession.Capacity)];
            for (int i = 0; i < s.divers.Length; i++)
            {
                var p = new DiverPose
                {
                    id = r.ReadInt32(), acknowledged = r.ReadInt32(), boardingRevision = r.ReadInt32(),
                    heldItem = r.ReadString(), intake = r.ReadString(), suitId = r.ReadString(),
                    heldLength = r.ReadSingle(), intakeLength = r.ReadSingle(),
                    heldAppearance = r.ReadUInt16(), intakeAppearance = r.ReadUInt16(),
                    netLevel = r.ReadByte(), fins = r.ReadByte(), tanks = r.ReadByte(), drive = r.ReadByte(),
                    sonar = r.ReadByte(), vacuumFinish = r.ReadByte(), ballast = r.ReadByte(), stealth = r.ReadByte(),
                    costume=r.ReadByte(), armament=r.ReadByte(), swing=r.ReadByte()
                };
                p.forgeMask=(byte)(p.armament>>3);
                p.armament&=7;
                if(p.armament>=3) { p.spearPoint=r.Point(); p.spearDir=r.Point(); }
                p.optic=r.ReadInt32(); p.opticOn=r.ReadBoolean(); p.helpers=r.ReadInt32(); p.ropeSide=r.ReadInt32();
                p.work=r.ReadInt32(); p.activeAttractor=r.ReadInt32(); p.eligible=r.ReadBoolean(); p.hooked=r.ReadBoolean();
                p.vacuumTaken=r.ReadBoolean(); p.emergency=r.ReadBoolean();
                byte flags=r.ReadByte();
                p.chamberLine=(flags&1)!=0; p.chamberHose=(flags&2)!=0; p.chamberEmergency=(flags&4)!=0;
                p.carrying=(flags&8)!=0; p.carried=(flags&16)!=0; p.hasPanel=(flags&32)!=0; p.crew=(flags>>6)&3;
                p.velocity = r.Point();
                p.alarm = r.ReadByte(); p.fallSpeed = r.ReadSingle(); p.groundedAge = r.ReadSingle(); p.jumpAge = r.ReadSingle(); p.point = r.Point();
                p.yaw = r.ReadSingle(); p.pitch = r.ReadSingle(); p.movement = r.ReadSingle(); p.oxygen = r.ReadSingle();
                p.depth = r.ReadSingle(); p.health = r.ReadSingle(); p.vacuumSpeed = r.ReadSingle();
                byte movement=r.ReadByte();
                // Two crew bits in flags, one extra bit for boats five and six.
                p.crew|=(movement>>3)&4;
                if((movement&128)!=0)
                {
                    p.visitSlot=r.ReadByte();
                    if(!p.visiting || p.Deck>lastBoat || p.Deck==p.crew || (movement&20)==0)
                        throw new InvalidDataException();
                }
                if (p.crew>lastBoat) throw new InvalidDataException();
                p.swimming=(movement&1)!=0; p.grounded=(movement&2)!=0; p.onDeck=(movement&4)!=0;
                p.lunarBite=(movement&64)!=0;
                p.vacuum=(movement&8)!=0; p.climb=(movement&16)!=0; p.actionSequence = r.ReadInt32(); p.motion = r.ReadInt32(); p.level = r.ReadInt32();
                p.nickname = r.ReadString(); p.grip = r.Point(); p.climbPhase = r.ReadSingle();
                s.divers[i]=p;
            }
            s.fish = new FishSchool.FishPose[r.Count(4096)];
            for (int i = 0; i < s.fish.Length; i++)
                s.fish[i] = new FishSchool.FishPose { index = r.ReadUInt16(), speciesNumber = r.ReadUInt16(),
                    point = FishPoint(r,s.boatPoint), yaw = r.ReadUInt16()*(360f/65535f), length = r.ReadSingle() };
            s.bird.id=r.ReadInt32();
            if(s.bird.id!=0)
            {
                s.bird.contact=r.ReadSingle();s.bird.point=r.Point();
                if(s.bird.id==int.MinValue || !float.IsFinite(s.bird.contact+s.bird.point.sqrMagnitude))throw new InvalidDataException();
            }
            s.drops = new FishSchool.DropPose[r.Count(FishSchool.WorldDropLimit)];
            for (int i = 0; i < s.drops.Length; i++)
                s.drops[i] = new FishSchool.DropPose { id = r.ReadInt32(), species = r.ReadString(),
                    point = r.Point(), rotation = r.Rotation(), length = r.ReadSingle(), appearance = r.ReadUInt16(), swimming = r.ReadBoolean() };
            if (s.front>4 || !float.IsFinite(s.boltAt) || !float.IsFinite(s.bolt.sqrMagnitude) ||
                stream.Position != size || s.divers.Length == 0 || !float.IsFinite(s.time) ||
                !float.IsFinite(s.boatPoint.sqrMagnitude) || !float.IsFinite(Quaternion.Dot(s.boatRotation, s.boatRotation)) ||
                s.dive.hunter > CoopSession.Hunter.Lure || s.dive.phase > CoopSession.Hunt.Restraining)
                throw new InvalidDataException();
            foreach (var p in s.divers)
                if (p.armament>5 || p.forgeMask>3 || !float.IsFinite(p.spearPoint.sqrMagnitude) || !float.IsFinite(p.spearDir.sqrMagnitude) ||
                    p.id <= 0 || !float.IsFinite(p.point.sqrMagnitude) || !float.IsFinite(p.velocity.sqrMagnitude) ||
                    !float.IsFinite(p.yaw) || !float.IsFinite(p.pitch)) throw new InvalidDataException();
            foreach (var f in s.fish)
                if (f.index < 0 || !float.IsFinite(f.point.sqrMagnitude) || !float.IsFinite(f.yaw) ||
                    !float.IsFinite(f.length*f.length) || f.length<=0) throw new InvalidDataException();
            foreach(var drop in s.drops)
                if(!float.IsFinite(drop.length*drop.length) || drop.length<0)throw new InvalidDataException();
            if (!s.HasValidGeometry()) throw new InvalidDataException("Invalid world geometry");
            return s;
        }
    }
}
