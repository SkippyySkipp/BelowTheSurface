using System;
using System.IO;
using UnityEngine;
using BelowTheSurface.Boats;

namespace BelowTheSurface.Multiplayer
{
    internal static partial class SteamWorld
    {
        internal const byte MoveTag=0xfd;

        // Movement retains full precision and ordered delivery. Transactions stay on the validated JSON path.
        internal static byte[] Movement(CoopInput input)
        {
            using var stream=new MemoryStream(30);
            using var w=new BinaryWriter(stream,Utf8);
            w.Write(MoveTag);
            w.Write(input.sequence);
            w.Write(input.x); w.Write(input.z); w.Write(input.vertical);
            w.Write(input.yaw); w.Write(input.pitch); w.Write(input.rescueTarget);
            w.Write((byte)((input.jump?1:0)|(input.rescue?2:0)|(input.winch?4:0)|
                (input.airlock?8:0)|(input.releaseCarry?16:0)|(input.weights?32:0)));
            return stream.GetBuffer();
        }

        internal static CoopInput Movement(byte[] bytes,int size)
        {
            if (size!=30 || bytes[0]!=MoveTag) throw new InvalidDataException();
            using var stream=new MemoryStream(bytes,1,size-1,false);
            using var r=new BinaryReader(stream,Utf8);
            var m=new CoopInput {type="move",sequence=r.ReadInt32(),x=r.ReadSingle(),z=r.ReadSingle(),
                vertical=r.ReadSingle(),yaw=r.ReadSingle(),pitch=r.ReadSingle(),rescueTarget=r.ReadInt32()};
            byte flags=r.ReadByte();
            m.jump=(flags&1)!=0; m.rescue=(flags&2)!=0; m.winch=(flags&4)!=0;
            m.airlock=(flags&8)!=0; m.releaseCarry=(flags&16)!=0; m.weights=(flags&32)!=0;
            return m;
        }

        private static void Habitat(BinaryWriter w,VesselState s)
        {
            w.Write(s.bellTarget);
            w.Write(s.bellOccupants);
            w.Write(s.bellWreck); w.Write(s.shallow); w.Write(s.draining);
            w.Write(s.repairer); w.Write(s.repairWindow); w.Write(s.ingress); w.Write(s.progress);
            var l=s.bellLock;
            w.Write(l.owner); w.Write(l.pump); w.Write(l.water); w.Write(l.inner); w.Write(l.outer);
            w.Write(l.openingFromLock); w.Write(l.closing);
            var video=s.surveillance;
            w.Write(video!=null);
            if (video==null) return;
            w.Write(video.channel); w.Write(video.owner); w.Write(video.dark); w.Write(video.under);
            foreach(int aim in video.aim) w.Write(aim);
            foreach(int beam in video.beam) w.Write(beam);
        }

        private static void Habitat(BinaryReader r,VesselState s)
        {
            s.bellTarget=r.ReadSingle(); s.bellOccupants=r.ReadInt32();
            s.bellWreck=r.ReadBoolean(); s.shallow=r.ReadBoolean(); s.draining=r.ReadBoolean();
            s.repairer=r.ReadInt32(); s.repairWindow=r.ReadInt32(); s.ingress=r.ReadSingle(); s.progress=r.ReadSingle();
            s.bellLock=new CabinLock { owner=r.ReadInt32(),pump=r.ReadInt32(),water=r.ReadSingle(),inner=r.ReadSingle(),
                outer=r.ReadSingle(),openingFromLock=r.ReadBoolean(),closing=r.ReadBoolean() };
            if(!r.ReadBoolean())return;
            var video=s.surveillance=new DivingBell.Surveillance { channel=r.ReadInt32(),owner=r.ReadInt32(),
                dark=r.ReadBoolean(),under=r.ReadBoolean() };
            for(int i=0;i<video.aim.Length;i++)video.aim[i]=r.ReadInt32();
            for(int i=0;i<video.beam.Length;i++)video.beam[i]=r.ReadInt32();
        }

        // Only presentation poses are quantized. Never round host catch tests or diver physics.
        private static void FishPoint(BinaryWriter w,Vector3 p,Vector3 origin)
        {
            Vector3 cm=(p-origin)*100;
            if (Mathf.Abs(cm.x)>32766 || Mathf.Abs(cm.y)>32766 || Mathf.Abs(cm.z)>32766)
            {
                w.Write(short.MinValue);
                w.Put(p);
                return;
            }
            w.Write((short)Mathf.RoundToInt(cm.x));
            w.Write((short)Mathf.RoundToInt(cm.y));
            w.Write((short)Mathf.RoundToInt(cm.z));
        }
        private static Vector3 FishPoint(BinaryReader r,Vector3 origin)
        {
            short x=r.ReadInt16();
            return x==short.MinValue ? r.Point() : origin+new Vector3(x,r.ReadInt16(),r.ReadInt16())*.01f;
        }
    }
}
