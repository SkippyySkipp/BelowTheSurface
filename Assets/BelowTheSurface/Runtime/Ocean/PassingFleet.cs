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
        readonly Material[][] paint=new Material[Hulls.Length][];
        readonly MaterialPropertyBlock props=new();
        readonly Mesh[] monster=new Mesh[2];
        readonly Material skin=new(Resources.Load<Shader>("Legends"));
        readonly Material flecks=new(Resources.Load<Shader>("MarineEnamel")){enableInstancing=true};
        readonly Material spraySkin=new(Resources.Load<Shader>("BreachSpray")){enableInstancing=true};
        readonly Matrix4x4[] fragments=new Matrix4x4[384];
        readonly Mesh chip,foam;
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
            return true;
        }

        internal PassingFleet()
        {
            var m=new MarineSculpt();
            for(int j=0;j<6;j++)
            {
                float r=j==0 || j==5?.001f:j==1 || j==4?.8f:1;
                m.Ring(j==0,18,j*.2f,new Vector3(0,(j-2.5f)*.058f,0),Vector3.up,Vector3.right,r,.68f*r,
                    Color.Lerp(Paint(0x498da5),Paint(0xf5ffff),j*.2f),5,.137f,.04f*j);
            }
            chip=m.Finish("Broken blue ice");
            foam=new Mesh{name="Wake and spray",
                vertices=new[]{new Vector3(-1,-1),new Vector3(-1,1),new Vector3(1,1),new Vector3(1,-1)},
                triangles=new[]{0,1,2,2,3,0}};
            foam.bounds=new Bounds(Vector3.zero,Vector3.one*3);
        }
        void Burst(Mesh mesh,int count)
        {
            if(count==0)return;
            var material=mesh==chip?flecks:spraySkin;
            if(SystemInfo.supportsInstancing)
                Graphics.DrawMeshInstanced(mesh,0,material,fragments,count,null,ShadowCastingMode.Off,false,0,null,LightProbeUsage.Off);
            else for(int i=0;i<count;i+=4)Graphics.DrawMesh(mesh,fragments[i],material,0,null,0,null,ShadowCastingMode.Off,false);
        }
        internal void Brash(OceanRenderer sea,Vector3 eye,float winter)
        {
            int count=0;
            void Trail(Boats.BoatPrefab boat)
            {
                if(!boat || (boat.transform.position-eye).sqrMagnitude>75*75)return;
                float width=boat.HasWorkDeck?boat.HalfBeam:1.25f;
                float front=boat.HasWorkDeck?boat.BowLength:3.1f;
                float rear=boat.HasWorkDeck?boat.SternLength:3.1f;
                var tr=boat.transform;
                float length=front+rear+5;
                for(int i=0;i<64;i++)
                {
                    float seed=i*13.711f;
                    // World-fixed ice passes the bow at the hull's actual speed.
                    float offset=Repeat(tr.position.z+seed,length),t=offset/length;
                    float push=SmoothStep(0,1,t*5);
                    float x=Lerp(width*.32f,width+1.18f,push)+.9f*Sin(seed+t*2.3f);
                    float z=front+1.1f-offset;
                    var p=tr.TransformPoint(new Vector3((i%2==0?1:-1)*x,0,z));
                    float size=winter*(.071f+.167f*(.5f+.5f*Cos(seed*14)))*SmoothStep(0,1,t*16)*SmoothStep(0,1,(1-t)*8);
                    p.y=WaterHeightSampler.Sample(p).height+.018f*Sin(seed+sea.WaveTime*2);
                    fragments[count++]=Matrix4x4.TRS(p,Quaternion.Euler(24*Sin(t*6+seed),seed*88+t*210,7+30*Sin(seed+t*5)),
                        new Vector3(size,size*1.12f,size*.71f));
                }
            }
            Trail(sea.Vessel);Trail(sea.OtherVessel);Trail(sea.ThirdVessel);
            Trail(sea.FourthVessel);Trail(sea.FifthVessel);Trail(sea.SixthVessel);
            Burst(chip,count);
        }
        internal static int Fate(uint roll,bool storm)
        {
            if(storm)return roll%10<3?1:roll%10<6?2:roll%10<9?3:0;
            return roll%12==0 ? 2+(int)((roll>>8)&1) : 0;
        }
        void Breach(int id,Vector3 p,float t,float clock,float sign)
        {
            if(!monster[id])monster[id]=LegendSculpt.Make(id);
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
            Graphics.DrawMesh(monster[id],Matrix4x4.TRS(p,rot,Vector3.one*(id==0?1.39f:1.12f)),skin,0,null,0,props,ShadowCastingMode.Off,false);
        }
        readonly System.Collections.Generic.HashSet<(int target,bool traffic,float impact)> sounded=new();
        void OrderedBreach(BreachOrder order,Vector3 root,int side,Vector3 eye,float now)
        {
            float t=now-order.impact;
            if(t< -3.8f || t>=4.2f || (eye-root).sqrMagnitude>195*195)return;
            Breach(order.species,root,t,now,-side);
            if(t>=-.18f && t<.32f && sounded.Add((order.target,order.traffic,order.impact)))
                Player.DiveAudio.Play("JawClap",.78f*InverseLerp(158,36,(eye-root).magnitude),Vector3.MoveTowards(eye,root,7));
            if(t> -1 && t<4)Burst(foam,Spray(root,t,order.species+2,side,0));
        }

        internal void Draw(OceanRenderer sea,Vector3 eye,float cycle,float calm)
        {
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
                    var source=Resources.Load<GameObject>("Fleet/"+name);
                    var part=source.transform.Find(name+"_LOD0");
                    hull[model]=part.GetComponent<MeshFilter>().sharedMesh;
                    paint[model]=part.GetComponent<MeshRenderer>().sharedMaterials;
                }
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
                var matrix=Matrix4x4.TRS(p,q,Vector3.one*1.3f);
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
                Burst(foam,n);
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
            Object.Destroy(skin);Object.Destroy(flecks);Object.Destroy(spraySkin);Object.Destroy(foam);Object.Destroy(chip);
        }
    }
}
