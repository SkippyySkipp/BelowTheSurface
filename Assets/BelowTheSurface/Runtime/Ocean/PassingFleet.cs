using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static BelowTheSurface.Ocean.MarineSculpt;

namespace BelowTheSurface.Ocean
{
    // Background shipping has no inventory, gameplay hull or save slot. The
    // weather clock and voyage seed give every observer the same accident.
    internal sealed class PassingFleet : System.IDisposable
    {
        internal static readonly string[] Hulls={"Bluebell","Marigold","Verdigris","Spindrift","Sounder"};
        readonly Mesh[] hull=new Mesh[Hulls.Length];
        readonly int[] iceTier=new int[Hulls.Length];
        readonly Material[][] paint=new Material[Hulls.Length][];
        readonly MaterialPropertyBlock props=new();
        readonly Mesh[] monster=new Mesh[2];
        Task<LegendSculpt> preparing;
        int species;
        readonly Material skin=new(Resources.Load<Shader>("Legends"));
        readonly Material spraySkin=new(Resources.Load<Shader>("BreachSpray")){enableInstancing=true};
        readonly Matrix4x4[] fragments=new Matrix4x4[384];
        readonly Mesh foam;
        int lastAlarm=int.MinValue;

        // Three visible blocks, two lanes each. Keep the state keyed to the
        // voyage when the camera crosses a block or returns from a dive.
        struct Passage
        {
            internal int key, trip;
            internal float last, height;
            internal Vector3 up;
            internal HullSwell response;
        }
        readonly Passage[] rides = new Passage[6];

        Quaternion FollowSwell(ref Vector3 point, int block, int key, int trip, float yaw, float now, Bounds bounds)
        {
            ref var ride = ref rides[((block % 3 + 3) % 3) * 2 + (key > block * 19 ? 1 : 0)];
            Quaternion heading = Quaternion.Euler(0, yaw, 0);
            Vector3 length = heading * Vector3.forward * Clamp(bounds.extents.z * .77f, 3f, 12f);
            Vector3 width = heading * Vector3.right * Clamp(bounds.extents.x * .85f, 1f, 4f);
            var bow = WaterHeightSampler.Sample(point + length);
            var stern = WaterHeightSampler.Sample(point - length);
            var port = WaterHeightSampler.Sample(point - width);
            var starboard = WaterHeightSampler.Sample(point + width);
            var mid = WaterHeightSampler.Sample(point);
            float height = (bow.height + stern.height + port.height + starboard.height + 2 * mid.height) / 6 + .21f;
            Vector3 normal = bow.normal + stern.normal + port.normal + starboard.normal + mid.normal * 2;
            float dt = now - ride.last;
            if (ride.key != key || ride.trip != trip || dt < -.1f || dt > .45f)
                ride = new Passage { key = key, trip = trip, height = height, up = Vector3.up };
            ride.last = now;
            ride.response.Follow(ref ride.height, ref ride.up, height, normal, .58f,
                Lerp(2.5f, 6, OceanRenderer.Storm), Clamp(dt, 0, .12f));
            point.y = ride.height;
            return Quaternion.FromToRotation(Vector3.up, ride.up) * heading;
        }
        internal struct TrafficPassage
        {
            internal int key, trip, fate;
            internal uint rng;
            internal float time, sink, heading, lateral;
            internal Vector3 point;
        }

        internal static bool TryPassage(OceanRenderer sea, int block, int side, float now,
            float cycle, float calm, out TrafficPassage passage)
        {
            int key = block * 19 + side;
            float clock = now + PelagicClimate.Hash(sea.FloorSeed, key) % 127;
            int trip = FloorToInt(clock / 128);
            float t = clock - 128 * trip - 64;
            uint rng = PelagicClimate.Hash(sea.FloorSeed ^ key * 577, trip);
            bool storm = sea.StormStrength > .01f && Repeat(now - t - sea.WeatherStart, cycle) > calm;
            int fate = Fate(rng, storm);
            float sink = fate > 0 ? SmoothStep(0, 1, (t + .12f) / (fate == 1 ? 13f : 6.7f)) : 0;
            passage = default;
            if (sink >= 1 || Abs(t) > 61) return false;

            float distance = fate == 0 || t < -8 ? t : t < 0 ? -t * t / 16 - 4 : -4;
            float heading = (rng & 256) == 0 ? 1 : -1;
            float turn = Clamp01((Abs(distance) - 32) / 29);
            // Three parallel tracks on either side of the player fleet. Adjacent
            // passages never share a track and one track repeats every 555 m.
            int lane = (block % 3 + 3) % 3;
            float offshore = SmoothStep(0, 7, turn);
            float lateral = .051f * Cos(key + distance * .017f) +
                side * Sign(distance) * 7 * 6 * turn * (1 - turn) / 29;
            passage = new TrafficPassage
            {
                key = key, trip = trip, fate = fate, rng = rng, time = t,
                sink = sink, heading = heading, lateral = lateral,
                point = new Vector3(side * (104 + lane * 34 + offshore) + Sin(key + distance * .017f) * 3,
                    sea.Settings.waterLevel, block * 185 + 87 + side * 44 + heading * distance * 3.18f)
            };
            // Never send a merchant through a fixed cape. Suppress the
            // entire leg if any part of its track crosses the beach.
            float axis=side*(104+lane*34);
            float centerZ=block*185+87+side*44;
            if(Abs(centerZ)>ReturnCurrent.Start-200)return false;
            for(int i=-10;i<=10;i++)
                if(PassageAtlas.Distance(axis,centerZ+20*i)<32)return false;
            return true;
        }

        internal PassingFleet()
        {
            foam=new Mesh{name="Wake and spray",
                vertices=new[]{new Vector3(-1,-1),new Vector3(-1,1),new Vector3(1,1),new Vector3(1,-1)},
                triangles=new[]{0,1,2,2,3,0}};
            foam.bounds=new Bounds(Vector3.zero,Vector3.one*3);
        }
        void Burst(int count)
        {
            if(count==0)return;
            if(SystemInfo.supportsInstancing)
                Graphics.DrawMeshInstanced(foam,0,spraySkin,fragments,count,null,ShadowCastingMode.Off,false,0,null,LightProbeUsage.Off);
            else for(int i=0;i<count;i+=4)Graphics.DrawMesh(foam,fragments[i],spraySkin,0,null,0,null,ShadowCastingMode.Off,false);
        }
        internal static int Fate(uint roll,bool storm)
        {
            if(storm)return roll%10<3?1:roll%10<6?2:roll%10<9?3:0;
            return roll%12==0 ? 2+(int)((roll>>8)&1) : 0;
        }
        // One worker, at most one speculative mesh upload per frame. Never
        // capture the fleet or a Unity object in a task that can outlive it.
        void PrepareEncounter()
        {
            if(preparing!=null)
            {
                if(!preparing.IsCompleted)return;
                Animal(species);
            }
            for(int i=0;i<monster.Length;i++)
            {
                if(monster[i])continue;
                int id=i;
                species=id;
                preparing=Task.Run(()=>LegendSculpt.Sculpt(id));
                break;
            }
        }

        Mesh Animal(int id)
        {
            if(monster[id])return monster[id];
            // Joining a voyage mid-attack still draws the very first frame.
            if(preparing!=null && species==id)
            {
                var pending=preparing;
                preparing=null;
                monster[id]=pending.GetAwaiter().GetResult().FinishAnimal(id);
            }
            else monster[id]=LegendSculpt.Make(id);
            monster[id].UploadMeshData(true);
            return monster[id];
        }

        void Breach(int id,Vector3 p,float t,float clock,float sign)
        {
            var animal=Animal(id);
            float u=InverseLerp(-3.8f,4.2f,t);
            float up=Sin(u*PI);
            float gape=SmoothStep(0,1,(t+1.84f)*.94f)*(1-SmoothStep(0,1,(t+.05f)*3.9f));
            // Attack the inboard rail from the side. Keep the head outboard
            // as the keel rolls so the mouth stays clear of the deck.
            float pitch=id==0?Lerp(-69,38,u):Lerp(-76,-114,u);
            var rot=Quaternion.Euler(pitch,sign*(id==0?-116:90),15*Sin(u*6));
            if(id==0)
            {
                float approach=SmoothStep(0,1,(t+3.8f)/4);
                p+=new Vector3(sign*Lerp(13.8f,4.13f,approach),Lerp(-20,2.67f,up),-2.71f);
            }
            else p.y+=Lerp(-19,-2.33f,up);
            props.Clear();
            props.SetFloat("_Species",id);props.SetFloat("_Beat",clock);
            props.SetFloat("_Strike",gape);props.SetFloat("_Life",SmoothStep(0,1,4*Min(u,1-u)));
            props.SetFloat("_Phase",2);props.SetVector("_Swim",new Vector4(.14f,.1f,1,1.72f*clock));
            Graphics.DrawMesh(animal,Matrix4x4.TRS(p,rot,Vector3.one*(id==0?1.39f:1.12f)),skin,0,null,0,props,ShadowCastingMode.Off,false);
        }
        readonly System.Collections.Generic.HashSet<(int target,bool traffic,float impact)> sounded=new();
        void OrderedBreach(BreachOrder order,Vector3 root,int side,Vector3 eye,float now)
        {
            float t=now-order.impact;
            if(t< -3.8f || t>=4.2f || (eye-root).sqrMagnitude>195*195)return;
            Breach(order.species,root,t,now,-side);
            if(t>=-.18f && t<.32f && sounded.Add((order.target,order.traffic,order.impact)))
                Player.DiveAudio.Play("JawClap",.78f*InverseLerp(158,36,(eye-root).magnitude),Vector3.MoveTowards(eye,root,7));
            if(t> -1 && t<4)Burst(Spray(root,t,order.species+2,side,0));
        }

        // Clear-air scattering now carries most of the approach. Reduce
        // coverage only at the edge of the 195 m shipping lane.
        internal static float HorizonFade(float range)=>SmoothStep(0,1,InverseLerp(174,195,range));

        internal void Draw(OceanRenderer sea,Vector3 eye,float cycle,float calm)
        {
            PrepareEncounter();
            float now=sea.WaveTime;
            sea.Traffic.Clear();
            var orders=sea.Breaches;
            if(orders==null || orders.Length==0)sounded.Clear();
            else foreach(var order in orders)
            {
                if(order.traffic)continue;
                var boat=sea.BreachHull(order.target);
                if(!boat)continue;
                float beam=boat.HasWorkDeck?boat.HalfBeam:1.25f;
                int side=(order.target&1)==0?-1:1;
                var at=boat.transform.position;
                at.x-=side*(beam+(order.species==1?1.6f:0));
                at.y=WaterHeightSampler.Sample(at).height;
                OrderedBreach(order,at,side,eye,now);
            }
            int block=FloorToInt(eye.z/185);
            for(int b=block-1;b<=block+1;b++)
            for(int side=-1;side<=1;side+=2)
            {
                if (!TryPassage(sea, b, side, now, cycle, calm, out var passage)) continue;
                int key = passage.key, trip = passage.trip, fate = passage.fate;
                uint rng = passage.rng;
                float t = passage.time, sink = passage.sink, heading = passage.heading, lateral = passage.lateral;
                bool calamity = fate > 0;
                var p = passage.point;
                float range=(eye-p).magnitude;
                if(range>195 || range<3)continue;
                int model=(int)(rng%(uint)Hulls.Length);
                if(!hull[model])
                {
                    string name=Hulls[model];
                    for(int tier=3;tier<=Boats.BoatPrefab.HullCount;tier++)
                        if(Boats.BoatPrefab.HullName(tier)==name){iceTier[model]=tier;break;}
                    var source=Resources.Load<GameObject>("Fleet/"+name);
                    var part=source.transform.Find(name+"_LOD0");
                    hull[model]=part.GetComponent<MeshFilter>().sharedMesh;
                    paint[model]=Boats.BoatPrefab.HullSkin(part.GetComponent<MeshRenderer>(),iceTier[model]);
                }
                if(paint[model]==null)continue;
                var ride=FollowSwell(ref p,b,key,trip,Atan2(lateral,heading*3.18f)*Rad2Deg,now,hull[model].bounds);
                Vector3 root=p;
                if(t<53 && (!calamity || t< -12))
                    sea.Traffic.Add(($"{Hulls[model]}  ·  {range:0} m  #{key}",key,trip));
                if(orders!=null)foreach(var order in orders)
                    if(order.traffic && order.target==key && order.trip==trip)
                        OrderedBreach(order,root,side,eye,now);
                float panic=calamity?SmoothStep(0,1,(t+8)/7):0;
                float list=panic*(fate==1?30:13)+Sin(now*2.1f)*panic*7;
                float hit=calamity && fate!=1?Exp(-t*t*1.96f):0;
                p.y+=hit*(fate==2?1.7f:1.08f)-sink*18;
                if(fate==2)p.x+=side*.89f*hit;
                var q=ride*Quaternion.Euler(54*sink-29*hit,0,side*(list+sink*63+hit*36));
                props.Clear();
                props.SetColor("_Paint",Color.HSVToRGB((rng%91)/91f,.76f,.61f));
                props.SetColor("_Brightwork",new Color(.92f,.63f,.31f));
                props.SetColor("_Signal",new Color(1,.58f,.21f));
                props.SetFloat("_Power",sink>.19f?0:1);
                // Fade unplayable shipping into the sky before its 195 m
                // draw boundary. A player's boat has no such range limit.
                props.SetFloat("_PassageHaze",HorizonFade(range));
                var matrix=Matrix4x4.TRS(p,q,Vector3.one*1.3f);
                if(range<60 && sea.RailIce>0)sea.DrawRailIce(iceTier[model],matrix);
                for(int j=0;j<paint[model].Length;j++)
                    Graphics.DrawMesh(hull[model],matrix,paint[model][j],0,null,j,props,ShadowCastingMode.Off,false);
                if(calamity && fate!=1 && t> -3.8f && t<4.2f)Breach(fate-2,root,t,now,-side);
                int alarm=unchecked((int)rng);
                if(calamity && t>-.21f && t<.25f && range<147 && lastAlarm!=alarm)
                {
                    lastAlarm=alarm;
                    Player.DiveAudio.Play(fate==1?"KeelKnock":"JawClap",.76f*InverseLerp(152,43,range),Vector3.MoveTowards(eye,root,7));
                }
                if(range>122)continue;
                int n=0;
                for(int j=0;j<54;j++)
                {
                    float age=Repeat(now*.68f+j*.381f,1);
                    float spread=(j%2==0?1:-1)*(.48f+age*1.65f);
                    var bead=root+new Vector3(spread,.04f,-heading*(5.3f+age*5.7f));
                    float r=(1-age)*(.46f+.13f*Sin(j))*(1-panic);
                    if(r>.01f)fragments[n++]=Matrix4x4.TRS(bead,Quaternion.identity,new Vector3(r,r*.47f,r*1.85f));
                }
                if(calamity && t> -1 && t<4)
                    n=Spray(root,t,fate,side,n);
                Burst(n);
            }
        }
        int Spray(Vector3 root,float t,int fate,int side,int n)
        {
            for(int j=0;j<316;j++)
            {
                float a=j*2.4f;
                float burst=.5f+.5f*Sin(a*5.77f);
                float u=(t+1.11f-.88f*burst)*(.46f+.25f*burst);
                if(u<=0 || u>=1)continue;
                var ray=Dir(a);
                var origin=root;
                if(fate==2)origin+=new Vector3(-side*4.13f,0,-2.71f);
                float speed=1.65f+3.6f*burst;
                float height=(fate==1?.78f:1.88f)*(1+.64f*Cos(a*7.9f));
                if(j%4==0)height*=.28f;
                var spray=origin+ray*(1.5f+u*speed);
                spray.y+=4*u*(1-u)*height;
                var velocity=ray*speed+Vector3.up*(4-8*u)*height;
                float r=(.025f+.068f*burst)*Sin(u*PI);
                if(j%4==0)r*=5.1f;
                fragments[n++]=Matrix4x4.TRS(spray,Quaternion.FromToRotation(Vector3.up,velocity),
                    new Vector3(r,r*(1+.17f*velocity.magnitude),r));
            }
            return n;
        }
        public void Dispose()
        {
            foreach(var part in monster)if(part)Object.Destroy(part);
            Object.Destroy(skin);Object.Destroy(spraySkin);Object.Destroy(foam);
        }
    }
}
