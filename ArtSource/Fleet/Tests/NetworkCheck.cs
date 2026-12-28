#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Boats;
using System;
using System.Linq;
using System.Collections.Generic;

// Use in an isolated Editor project. Load Jimmy's c702a53 SteamWorld.cs as JimmyWorld.cs,
// renaming the static class and accepting WorldState in its Encode method.
public static class NetworkCheck
{
    static void Require(bool condition,string name)
    {
        if (!condition) throw new Exception(name);
    }
    static void Sample(int players,int fish,bool equipment)
    {
        var s=new WorldState { type="world",snapshotId=401,time=34.67f,boatRotation=Quaternion.identity,
            boatPoint=new(17.689f,.424f,-47.55f),anchorDown=1,anchorBottom=new(17.7f,-8.56f,-47),floorSeed=378912,
            dive=new CoopSession.DiveState{pearls=new Vector3[16],shark=new(3,-11,8),direction=Vector3.right},
            divers=new DiverPose[players],fish=new FishSchool.FishPose[fish],drops=Array.Empty<FishSchool.DropPose>() };
        for(int i=0;i<players;i++)
            s.divers[i]=new DiverPose{id=i+1,acknowledged=1200+i,heldItem="fishing_net",suitId="suit02",nickname="Diver "+i,
                velocity=new(1.12f,-.74f,0),point=new(i*2,-6.1234f,12.123456f),yaw=42.17f,health=100,oxygen=92,
                chamberLine=equipment,carrying=i==1,swimming=true,movement=.77f};
        for(int i=0;i<fish;i++) s.fish[i]=new FishSchool.FishPose{index=i,speciesNumber=i%1000+1,
            point=new(12.34567f*Mathf.Cos(i),-7.452f-i*.241f,37.66666f*Mathf.Sin(i)),yaw=i*31.453f%360,length=.67121f};
        if(equipment) {
            s.bellLock=new CabinLock{owner=2,pump=1,water=.57f,closing=true};
            s.dive.hunter=CoopSession.Hunter.Ray;
            s.dive.phase=CoopSession.Hunt.Rise;
            s.lights=new DivingBell.LightBank {under=true};
            s.lights.aim[3]=112;
            s.migration=new Migration{id="Reef",start=12,center=new(0,-5,42),curl=1};
            s.bellDepth=21;s.bellTarget=32;s.ingress=.24f;
        }
        if (players>3)
        {
            s.twoBoats=true;
            s.second=new VesselState{boatPoint=new(43,.6f,32),boatRotation=Quaternion.identity,anchorDown=.42f,
                bellDepth=12,bellLock=new CabinLock{owner=4},lights=equipment?new DivingBell.LightBank():null};
            for(int i=3;i<players;i++)s.divers[i].crew=1;
        }
        if(equipment)
            s.tide=new OceanEvent{id="salvage",serial=45,start=30,seconds=138,center=Vector3.back*19,
                band=2,yaw=32,taken=1,sites=new[]{Vector3.forward,Vector3.up}};
        s.divers[0].swimming=false;
        s.divers[0].onDeck=true;
        s.divers[0].grounded=false;
        s.divers[0].fallSpeed=4.25f;
        var encoded=SteamWorld.Encode(s);
        var copy=SteamWorld.Decode(encoded,encoded.Length);
        Require(copy.divers[0].onDeck && !copy.divers[0].grounded && !copy.divers[0].swimming &&
            copy.divers[0].fallSpeed==4.25f,"airborne deck rider");
        Require(copy.tide.serial==s.tide.serial && (!equipment || copy.tide.Active(s.time) &&
            copy.tide.id=="salvage" && !copy.tide.Available(0) && copy.tide.Available(1) &&
            copy.tide.sites[1]==Vector3.up && copy.tide.band==2 && copy.tide.yaw==32),"event late join");
        if(players==4 && fish==90 && !equipment)
        {
            var start=System.GC.GetAllocatedBytesForCurrentThread();
            for(int iteration=0;iteration<128;iteration++) SteamWorld.Encode(s);
            long perTick=(System.GC.GetAllocatedBytesForCurrentThread()-start)/128;
            if(perTick>=encoded.Length) Debug.Log($"WIRE encoder warm allocation {perTick} bytes/snapshot");
        }
        if(players==4) {
            var sample=SteamWorld.Decode(encoded,encoded.Length);
            sample.front=4; sample.lightning=8; sample.bolt=Vector3.up; sample.boltAt=sample.time;
            sample.divers[0].armament=5; sample.divers[0].spearDir=Vector3.forward;
            sample.divers[0].costume=2; sample.divers[0].swing=97;
            sample.dive.hunter=CoopSession.Hunter.Mimic; sample.dive.mimicId=3;
            var payload=SteamWorld.Encode(sample);
            var echo=SteamWorld.Decode(payload,payload.Length);
            Require(echo.front==4 && echo.bolt==Vector3.up && echo.lightning==8 && echo.divers[0].costume==2 &&
                echo.divers[0].spearDir==Vector3.forward && echo.divers[0].swing==97 && echo.dive.mimicId==3,"storm payload");
        }
        if(equipment)Require(copy.dive.hunter==CoopSession.Hunter.Ray && copy.dive.phase==CoopSession.Hunt.Rise,"ascent hunter");
        if(players>3)Require(copy.twoBoats && copy.second.bellLock.owner==4 && copy.second.boatPoint==s.second.boatPoint &&
            copy.divers[3].crew==1 && copy.second.anchorDown==.42f,"second crew");
        Require(copy.snapshotId==401 && copy.divers.Length==players && copy.divers[1].carrying,"divers");
        Require(copy.fish.Length==fish && copy.divers[0].point==s.divers[0].point,"physics");
        for(int i=0;i<fish;i++)Require((copy.fish[i].point-s.fish[i].point).magnitude<.009f &&
            Mathf.Abs(Mathf.DeltaAngle(copy.fish[i].yaw,s.fish[i].yaw))<.005f,"fish precision");
        if(equipment) Require(copy.lights.aim[3]==112 && copy.migration.center==s.migration.center &&
            copy.bellLock.owner==2 && copy.bellLock.water==.57f && copy.divers[0].chamberLine,"habitat");
        if(encoded.Length>8192)
        {
            var test=new SteamDiveChannel(default,default,false);
            int count=(encoded.Length+8191)/8192;
            for(int i=count-1;i>=0;i--)
            {
                var fragment=new byte[9+Math.Min(8192,encoded.Length-i*8192)];
                Buffer.BlockCopy(encoded,1,fragment,1,4);
                fragment[5]=(byte)(encoded.Length-1);fragment[6]=(byte)((encoded.Length-1)>>8);
                fragment[7]=(byte)i;fragment[8]=(byte)count;
                Buffer.BlockCopy(encoded,i*8192,fragment,9,fragment.Length-9);
                Require(test.Reassemble(fragment,fragment.Length)==(i==0),"independent blocks");
            }
            Require(test.Snapshot.fish.Length==fish,"large frame");
        }
        int old=JimmyWorld.Encode(s).Length;
        Debug.Log($"WIRE {players} players {fish} fish habitat={equipment} JSON={System.Text.Encoding.UTF8.GetByteCount(JsonUtility.ToJson(s))} Jimmy={old} new={encoded.Length}");
        bool truncated=false;
        try { SteamWorld.Decode(encoded,encoded.Length-1); } catch(System.IO.IOException) { truncated=true; }
        Require(truncated,"truncated frame");
    }

    static float Stalls(int latency,int loss,int host,int fps,bool improved)
    {
        var rng=new System.Random(latency+loss);
        var packets=new List<(float at,float stamp)>();
        float next=0;
        for(int k=0;k<60*host;k++) {
            float stamp=k/(float)host;
            if(stamp<next)continue;
            next=Mathf.Max(next+.05f,stamp+.025f);
            if(rng.Next(100)<loss)continue;
            float jitter=(float)rng.NextDouble()*.038f+(rng.Next(18)==0?.069f:0);
            packets.Add((stamp+latency*.0005f+jitter,stamp));
        }
        packets.Sort();
        float last=-1,play=0,arrival=0,j=0,pad=0;
        int stalls=0,index=0;
        for(int i=0;i<fps*60;i++)
        {
            float now=i/(float)fps,dt=1f/fps;
            while(index<packets.Count && packets[index].at<=now)
            {
                float stamp=packets[index++].stamp;
                if(stamp<=last)continue;
                if(last<0)play=stamp-(improved?.09f:.075f);
                else j=Mathf.Lerp(j,Mathf.Min(.2f,Mathf.Abs(now-arrival-(improved?stamp-last:.05f))),.1f);
                last=stamp;arrival=now;
            }
            if(last<0)continue;
            float delay=last-play;
            float rate;
            if(improved) rate=CoopSession.PlayoutRate(delay,dt,.05f,j,ref pad);
            else rate=Mathf.Clamp(1+(delay-Mathf.Clamp(.075f+j*2,.075f,.24f))*2.5f,.85f,1.15f);
            play=Mathf.Min(last,play+dt*rate);
            if(now>2 && play>=last)stalls++;
        }
        return stalls*100f/(fps*58);
    }
    static void FramedStream()
    {
        var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
        listener.Start(1);
        try
        {
            using var sender=new System.Net.Sockets.TcpClient{NoDelay=true};
            sender.Connect(System.Net.IPAddress.Loopback,((System.Net.IPEndPoint)listener.LocalEndpoint).Port);
            using var receiver=new DiveStream(listener.AcceptTcpClient());
            using var writer=sender.GetStream();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            string Next()
            {
                while(!receiver.Finished && timer.ElapsedMilliseconds<10000)
                {
                    if(receiver.Read(out var row))return row;
                    System.Threading.Thread.Yield();
                }
                return null;
            }
            // A split length field, an incomplete multi-byte character,
            // consecutive writes, then an orderly close after the last frame.
            for(int i=0;i<256;i++)
            {
                string label="Skiff "+i+" · 海";
                var data=System.Text.Encoding.UTF8.GetBytes(label);
                var header=BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(data.Length));
                writer.Write(header,0,2);
                Require(!receiver.Read(out _) && !receiver.Finished,"short header");
                writer.Write(header,2,2);
                writer.Write(data,0,data.Length-1);
                Require(!receiver.Read(out _) && !receiver.Finished,"partial payload");
                writer.Write(data,data.Length-1,1);
                if(i==255)sender.Client.Shutdown(System.Net.Sockets.SocketShutdown.Send);
                Require(Next()==label,"exact framed delivery "+i);
            }
            Require(Next()==null && receiver.Finished && string.IsNullOrEmpty(receiver.Error),"clean EOF");
            Debug.Log("WIRE signed off after 256 split LAN frames");
        }
        finally{listener.Stop();}
    }
    // Simulate a slow reader without relying on CPU load, OS buffer sizes
    // or sleeps. Only hold the first write. Use real TCP for the full drain.
    static void DelayedWorld()
    {
        var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
        listener.Start(1);
        try
        {
            using var client=new System.Net.Sockets.TcpClient();
            client.Connect(System.Net.IPAddress.Loopback,((System.Net.IPEndPoint)listener.LocalEndpoint).Port);
            using var receiver=new DiveStream(client);
            using var sender=new DiveStream(listener.AcceptTcpClient());
            var blocked=new System.Threading.Tasks.TaskCompletionSource<bool>();
            typeof(DiveStream).GetField("pending",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                .SetValue(sender,blocked.Task);
            sender.Send("guest arrived");
            for(int k=0;k<512;k++)
            {
                sender.SendWorld("sea "+k);
                if(k==166)sender.Send("parent identities");
                if(k==264)sender.Send("owner receipt");
            }
            sender.Send("guest acknowledged");
            Require(!sender.Finished,"world samples never starve the reliable queue");
            blocked.SetResult(true);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            foreach(string expected in new[]{"guest arrived","parent identities","owner receipt","sea 511","guest acknowledged"})
            {
                string got=null;
                do
                {
                    sender.Read(out _);
                    if(receiver.Read(out got))break;
                    System.Threading.Thread.Yield();
                }while(timer.ElapsedMilliseconds<5000 && !sender.Finished && !receiver.Finished);
                Require(got==expected,"order after stall, expected "+expected+" got "+got);
            }
            Require(!receiver.Read(out _) && !sender.Finished,"no stale backlog after resume");
            var hold=new System.Threading.Tasks.TaskCompletionSource<bool>();
            typeof(DiveStream).GetField("pending",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                .SetValue(sender,hold.Task);
            for(int k=0;k<128;k++)sender.Send("grant "+k);
            sender.SendWorld("sea 512");
            Require(!sender.Finished,"world retains its own bounded slot");
            sender.Send("over limit");
            Require(sender.Finished && sender.Error.Contains("stalled"),"backpressure still limits reliable commands");
            hold.SetResult(true);
            Debug.Log("WIRE delivered ordered receipts and one current world after 512 paused snapshots");
        }
        finally{listener.Stop();}
    }
    public static void Run()
    {
        FramedStream();
        DelayedWorld();
        Sample(2,45,false);Sample(4,90,false);Sample(4,90,true);Sample(4,380,true);Sample(4,650,true);Sample(6,150,true);Sample(6,3900,true);
        var input=new CoopInput{type="move",sequence=1678,jump=true,x=.735f,z=-.55f,yaw=223.233f,pitch=-4.672f,airlock=true,winch=true,weights=true};
        var packed=SteamWorld.Movement(input);
        var decoded=SteamWorld.Movement(packed,packed.Length);
        Require(decoded.jump && input.pitch==decoded.pitch && decoded.weights && decoded.winch && decoded.airlock && decoded.x==input.x,"movement");
        Debug.Log($"WIRE move JSON={JsonUtility.ToJson(input).Length} packed={packed.Length}");
        for(int i=-100;i<=100;i++)Require(Mathf.Abs(CoopSession.Expand(CoopSession.Compress(i*.01f))-i*.01f)<.018f,"voice");
        foreach(int ms in new[]{50,100,150,200})foreach(int loss in new[]{1,3,5})
        {
            float old=0,after=0;
            foreach(int host in new[]{30,60})foreach(int guest in new[]{60,180})
            {
                old+=Stalls(ms,loss,host,guest,false);after+=Stalls(ms,loss,host,guest,true);
            }
            Debug.Log($"WIRE RTT={ms} loss={loss} stalls {old/4:F3}% -> {after/4:F3}%");
        }
        Debug.Log("WIRE OK");
    }
}
#endif
