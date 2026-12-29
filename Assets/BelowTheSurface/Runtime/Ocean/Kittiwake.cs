using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static BelowTheSurface.Ocean.MarineSculpt;

namespace BelowTheSurface.Ocean
{
    // Local axes are +Z beak, +X starboard. The feather sheets pivot together
    // through the shoulder and wrist but retain their individual tapered tips.
    internal sealed class Kittiwake : System.IDisposable
    {
        internal static Mesh Sculpt(bool distant=false)
        {
            var m=new MarineSculpt(distant?2:1);
            var pearl=Paint(0xfffaf0);var fog=Paint(0xc8d5de);var lead=Paint(0x596d82);
            var black=Paint(0x151d31);var amber=Paint(0xffbc37);var ochre=Paint(0xbd571c);
            m.Oval(new(0,-.008f,-.01f),new(.109f,.114f,.275f),pearl,24,40);
            m.Oval(new(0,.042f,-.055f),new(.121f,.09f,.23f),lead,18,32);
            m.Sweep(new(0,.024f,.11f),new(0,.051f,.174f),new(0,.089f,.242f),.093f,.066f,fog,pearl,15,32,1,-.06f);
            m.Oval(new(0,.089f,.233f),new(.081f,.08f,.11f),pearl,24,32);
            m.Sweep(new(0,.084f,.293f),new(0,.112f,.407f),new(0,.067f,.437f),.034f,.002f,amber,ochre,18,18,.69f);
            m.Sweep(new(0,.063f,.296f),new(0,.048f,.365f),new(0,.066f,.424f),.029f,.002f,ochre,amber,15,16,.52f);
            for(int s=-1;s<=1;s+=2)
            {
                m.Oval(new(.069f*s,.102f,.266f),new(.012f,.018f,.019f),ochre);
                m.Oval(new(.073f*s,.102f,.267f),new(.011f,.014f,.015f),black);
                m.Oval(new(.083f*s,.107f,.269f),Vector3.one*.0038f,pearl,6,8);
                m.Oval(new(.021f*s,.089f,.36f),new(.002f,.004f,.01f),black,6,10);
                m.Sweep(new(.041f*s,-.068f,-.1f),new(.054f*s,-.09f,-.17f),new(.05f*s,-.063f,-.268f),.009f,.004f,ochre,amber);
                for(int d=-1;d<=1;d++)
                    m.Sweep(new(.05f*s,-.065f,-.233f),new(.05f*s+.008f*d,-.069f,-.27f),
                        new(.05f*s+.019f*d,-.062f,-.302f),.009f,.001f,amber,black,6,8,.45f);
                m.kind=2;
                for(int j=0;j<8;j++)
                {
                    float u=j/7f;
                    m.Sweep(new(.035f*s*u,.028f,-.14f),new(.094f*s*u,.015f,-.32f),
                        new(.15f*s*u,-.02f,-.429f+.057f*u*u),.027f,.002f,fog,pearl,12,10,.132f,.55f);
                }
                m.kind=1;m.joint=s;
                m.Sweep(new(.066f*s,.054f,-.012f),new(.294f*s,.16f,.008f),new(.531f*s,.119f,.109f),
                    .132f,.041f,lead,fog,22,18,.29f,.02f,Vector3.forward);
                for(int row=0;row<3;row++)
                for(int j=0;j<19;j++)
                {
                    float u=j/18f;
                    float fan=SmoothStep(0,1,InverseLerp(.37f,1,u));
                    var root=new Vector3(s*(.082f+.426f*u),.074f+.068f*Sin(1.84f*u)+.008f*row,
                        .104f-.09f*Sin(u*PI)+.054f*u);
                    var end=new Vector3(s*(.102f+.46f*u+.316f*fan),.046f+.09f*Sin(u*PI)-.11f*fan,
                        -.219f+.105f*u+.03f*Sin(u*6)+.137f*fan);
                    end=Vector3.Lerp(end,root,row*.22f);
                    var mid=Vector3.Lerp(root,end,.58f)+new Vector3(.045f*s*fan,.034f,-.04f);
                    Color baseC=row==0?lead:Color.Lerp(fog,lead,u*.69f);
                    Color tip=row==0 && j>11?black:row==2?lead:pearl;
                    var width=new Vector3(end.z-root.z,0,root.x-end.x).normalized;
                    m.Sweep(root,mid,end,.029f,.0008f,baseC,tip,14,10,.135f,.83f,width);
                    if(row==0 && j>=14)
                        m.Sweep(Vector3.Lerp(mid,end,.66f),Vector3.Lerp(mid,end,.85f),end,.013f,.001f,
                            black,pearl,7,9,.22f,.32f,width);
                }
                m.kind=0;m.joint=0;
            }
            return m.Finish("Kittiwake • primaries, coverts and tail fan",1.5f);
        }
        readonly Mesh gull=Sculpt(),glider=Sculpt(true);
        readonly Material wings=new(Resources.Load<Shader>("MarineEnamel"));
        readonly MaterialPropertyBlock props=new();
        internal void Draw(Vector3 point,Quaternion rot,float beat,float effort,float tuck,float scale,bool distant=false,float visible=1)
        {
            float flap=Sin(beat);
            props.SetFloat("_Reveal",visible);
            props.SetVector("_Flight",new Vector4(.04f+.52f*flap*effort,.072f+.34f*Sin(beat-.9f)*effort,
                tuck,.039f*Sin(beat*.69f)));
            Graphics.DrawMesh(distant?glider:gull,Matrix4x4.TRS(point,rot,Vector3.one*scale),wings,0,null,0,props,
                ShadowCastingMode.On,false,null,LightProbeUsage.Off);
        }
        readonly MarineSpray spray=new();
        internal void Splash(Vector3 point,float age)=>spray.Draw(point,age,false,.82f);
        public void Dispose(){spray.Dispose();Object.Destroy(gull);Object.Destroy(glider);Object.Destroy(wings);}
    }

    [System.Serializable] internal struct Swoop
    {
        // Positive IDs mark a live attempt. Negative IDs confirm the host took
        // the fish, so the departing bird can carry its model on every client.
        public int id;
        public float contact;
        public Vector3 point;
    }

    public sealed partial class FishSchool
    {
        [SerializeField,Min(4)] float gullDelay=9;
        internal Swoop raid;
        float nextGull;
        Transform prize, baitfish;
        Kittiwake flock;
        [SerializeField,Range(22,90)] float feedingInterval=38;
        int lastPlunge=int.MinValue;
        Vector3 impact;
        float wetSince;
        bool surfaced;

        // Anchor the grip between the tips of both mandibles, in bird space.
        internal static Vector3 Bill(Vector3 centre,Quaternion facing,float size) =>
            centre+facing*new Vector3(0,.062f,.403f)*size;

        static void Carry(Transform fish,Vector3 centre,Quaternion facing,float size,float clock)
        {
            var wriggle=Quaternion.Euler(0,90,0)*Quaternion.Euler(13+Sin(clock*16)*9,0,13*Sin(clock*11));
            fish.SetPositionAndRotation(Bill(centre,facing,size)-facing*Vector3.up*.035f,facing*wriggle);
        }

        // Flight corridors belong to the ocean. Moving the camera or sailing past a
        // cell only changes visibility, never the trajectory of a bird already there.
        internal readonly struct GullPass
        {
            internal const float Cell=112, Radius=112;
            internal readonly Vector3 origin,forward,right;
            internal readonly float time,half,phase,rate,speed,arc,height,scale;
            internal readonly bool paired;

            internal GullPass(int seed,int x,int z,int lane,float now)
            {
                int region=unchecked((int)PelagicClimate.Hash(seed^x*397,z));
                uint clock=PelagicClimate.Hash(region,lane+31);
                half=10+(clock&7)*.44f;
                float cycle=now+((clock>>8)&1023)*.028f;
                int trip=FloorToInt(cycle/(2*half));
                time=cycle-(trip*2+1)*half;
                uint roll=PelagicClimate.Hash(region,unchecked(trip*7+lane));
                float bearing=(roll&1023)*(2*PI/1024);
                forward=new Vector3(Sin(bearing),0,Cos(bearing));
                right=new Vector3(forward.z,0,-forward.x);
                origin=new Vector3(x*Cell,0,z*Cell)+right*(((roll>>10)&255)-127f)*.23f;
                speed=7.4f+((roll>>18)&31)*.136f;
                phase=((roll>>23)&255)*.02464f;
                uint style=PelagicClimate.Hash((int)roll,97);
                rate=8.9f+(style&31)*.12f;
                scale=.99f+((style>>6)&15)*.019f;
                paired=((style>>10)&7)==0;
                // Low skimmers, long glides, sweeping banks and high crossings.
                (arc,height)=((style>>13)&3) switch
                {
                    0=>(5f,6f),
                    1=>(2f,18f),
                    2=>(14f,15f),
                    _=>(9f,29f)
                };
            }

            internal Vector3 Position(float t)
            {
                float sweep=arc*(Sin(t*.34f+phase)+.18f*Sin(t*.61f-phase));
                float level=height+Min(4,height*.34f)*Sin(t*.47f+phase)+.66f*Sin(t*.87f-phase);
                return origin+forward*(t*speed)+right*sweep+Vector3.up*level;
            }

            internal Quaternion Facing(float t)
            {
                float drift=arc*(.34f*Cos(t*.34f+phase)+.1098f*Cos(t*.61f-phase));
                float bend=-arc*(.1156f*Sin(t*.34f+phase)+.066978f*Sin(t*.61f-phase));
                float rise=Min(4,height*.34f)*.47f*Cos(t*.47f+phase)+.5742f*Cos(t*.87f-phase);
                var direction=forward*speed+right*drift+Vector3.up*rise;
                return Quaternion.LookRotation(direction)*Quaternion.AngleAxis(-Atan2(bend,9.81f)*Rad2Deg,Vector3.forward);
            }

            internal float Visibility(float distance)=>SmoothStep(0,1,InverseLerp(Radius,90,distance))*
                SmoothStep(0,1,Clamp01((half-Abs(time))/2.4f));
        }

        void Crossings(OceanRenderer sea,Vector3 eye,float now)
        {
            int cx=RoundToInt(eye.x/GullPass.Cell),cz=RoundToInt(eye.z/GullPass.Cell);
            // Even the longest route plus the view radius fits within two cells each way.
            for(int x=cx-2;x<=cx+2;x++)
            for(int z=cz-2;z<=cz+2;z++)
            for(int lane=0;lane<2;lane++)
            {
                var pass=new GullPass(sea.FloorSeed,x,z,lane,now);
                for(int member=0;member<=(pass.paired?1:0);member++)
                {
                    float t=pass.time-member*.46f;
                    var point=pass.Position(t)+member*(pass.right*4.2f+Vector3.up*1.4f);
                    point.y+=sea.Settings.waterLevel;
                    float range=(point-eye).sqrMagnitude;
                    if(range>=GullPass.Radius*GullPass.Radius)continue;
                    float visible=pass.Visibility(Sqrt(range));
                    if(visible<.005f)continue;
                    point.y=Max(point.y,sea.BirdClearance(point,now,32)+1.65f);
                    float phase=pass.phase+member*1.84f;
                    float effort=.055f+.91f*SmoothStep(0,1,InverseLerp(-.15f,.68f,Sin(t*1.31f+phase)));
                    flock.Draw(point,pass.Facing(t),t*pass.rate+phase,effort,.045f,pass.scale,
                        range>26*26,visible);
                }
            }
        }

        int feedingTrip=int.MinValue;
        Vector3 feedingPoint,feedingHeading;

        internal static float PlungeHeight(float t,float altitude)
        {
            float u=Clamp01(Abs(t)/(t<0?3.25f:4.8f));
            return Lerp(-.79f,altitude,SmoothStep(0,1,u));
        }

        // One foraging pass per local flock. The small wild catch is purely visual.
        // The independent host-owned raid below is the only path that removes a drop.
        void Forage(OceanRenderer sea,Vector3 home,float now)
        {
            float period=Max(22,feedingInterval);
            float clock=now+(sea.FloorSeed&255);
            int trip=FloorToInt((clock+period*.5f)/period);
            float t=clock-period*trip;
            if(baitfish && baitfish.gameObject.activeSelf && (t<0 || t>5 || lastPlunge!=trip))baitfish.gameObject.SetActive(false);
            if(Abs(t)>=10.5f)
            {
                if(baitfish && baitfish.gameObject.activeSelf)baitfish.gameObject.SetActive(false);
                return;
            }
            // Commit to a patch of open water. Once the gull starts its run, the
            // ship can sail away from it without pulling the dive along behind it.
            if(feedingTrip!=trip)
            {
                feedingTrip=trip;
                uint roll=PelagicClimate.Hash(sea.FloorSeed^431,trip);
                float angle=(roll&1023)*(PI*2/1024);
                feedingHeading=new Vector3(Sin(angle),0,Cos(angle));
                var offset=new Vector3(((roll&1024)==0?1:-1)*(15+((roll>>11)&7)),0,((roll>>14)&31)-15f);
                // Commit to a clear diving lane before the flock becomes
                // visible. The final height check still protects moving craft.
                for(int i=0;i<8;i++)
                {
                    feedingPoint=home+offset;
                    if(sea.BirdClearance(feedingPoint,now)<=home.y+.01f &&
                       WinterLead.Edge(sea.packIce,feedingPoint)>5)break;
                    offset=Quaternion.Euler(0,45,0)*offset;
                }
            }
            float blend=SmoothStep(0,1,InverseLerp(-4,-1,t))*(1-SmoothStep(0,1,InverseLerp(1,5,t)));
            float altitude=15+2*Sin(trip*2.7f);
            var centre=feedingPoint+feedingHeading*(t*8.4f);
            float wave=blend>0 ? WaterHeightSampler.Sample(centre).height : home.y;
            float obstacle=sea.BirdClearance(centre,now,14)-home.y;
            if(sea.packIce.y>0)obstacle=Max(obstacle,3*SmoothStep(0,1,InverseLerp(4,0,WinterLead.Edge(sea.packIce,centre))));
            centre.y=Max(Lerp(home.y,wave,blend)+PlungeHeight(t,altitude),
                Max(home.y,wave)-.79f+1.75f*obstacle);
            float slope=(PlungeHeight(t+.035f,altitude)-PlungeHeight(t-.035f,altitude))/.07f;
            var facing=Quaternion.LookRotation(feedingHeading*8.4f+Vector3.up*slope);
            float tuck=SmoothStep(0,1,InverseLerp(-1.82f,-.58f,t))*(1-SmoothStep(0,1,InverseLerp(.38f,1.15f,t)));
            float scale=Lerp(1.04f,1.32f,blend);
            float visible=SmoothStep(0,1,InverseLerp(10.5f,8,Abs(t)));
            float effort=Lerp(.18f,1,InverseLerp(-1,1,t))*(1-tuck);
            flock.Draw(centre,facing,now*11,effort,.07f+1.14f*tuck,scale,Abs(t)>5,visible);
            if(t< -1 || t>5)return;

            var bill=Bill(centre,facing,scale);
            if(sea.HasSnowSurface && obstacle<.05f)
                sea.TouchSnow(flock,Abs(bill.y-wave)<Abs(centre.y-wave)?bill:centre,.39f,.29f);
            if(lastPlunge!=trip && Abs(t)<.85f && obstacle<.05f && bill.y<wave-.12f)
            {
                lastPlunge=trip;
                surfaced=false;
                wetSince=now;
                impact=new Vector3(bill.x,wave,bill.z);
            }
            if(lastPlunge!=trip)return;
            if(!surfaced && t>0 && centre.y>=wave)
            {
                surfaced=true;
                wetSince=now;
                impact=new Vector3(centre.x,wave,centre.z);
            }
            flock.Splash(impact,now-wetSince);
            if(t<0)return;
            if(!baitfish)
            {
                baitfish=CreateDropBody(PelagicCatalog.All[5],.39f);
                baitfish.name="Gull catch";
                baitfish.SetParent(transform,true);
            }
            float swallow=SmoothStep(0,1,InverseLerp(4.37f,5,t));
            baitfish.gameObject.SetActive(swallow<1);
            baitfish.localScale=Vector3.one*(1-swallow);
            Carry(baitfish,centre,facing,scale,now);
            baitfish.position-=facing*Vector3.forward*(.16f*swallow);
        }
        bool Exposed(Vector3 p,float sea)
        {
            return p.y>sea-.55f && p.y<sea+4 && !Boats.DivingBell.Sheltered(p) &&
                !Physics.Raycast(p+Vector3.up*.21f,Vector3.up,9,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
        }
        internal void HostBird(float time,float sea)
        {
            if(Replica)return;
            if(raid.id<0)
            {
                if(time > raid.contact + 5.5f)
                {
                    raid = default;
                    if (prize) Destroy(prize.gameObject);
                    prize = null;
                }
                return;
            }
            if(raid.id==0 || time<raid.contact-3.9f)return;
            for(int i=0;i<drops.Count;i++)
            {
                var d=drops[i];
                if(d.id!=raid.id || !d.body || !d.stack.Item.IsFish || d.stack.Catches.Count!=1)continue;
                raid.point=d.body.position;
                if(time<raid.contact)return;
                if(!Exposed(raid.point,sea))break;
                var ocean = OceanRenderer.Active;
                if (ocean && ocean.BirdClearance(raid.point, time, 4f) > raid.point.y + .35f)
                    break;
                prize=d.body;
                prize.SetParent(transform,true);
                raid.id=-d.id;
                drops.RemoveAt(i);
                return;
            }
            raid=default; // diver picked it up, predator ate it or cover was reached
        }
        internal void ReceiveBird(Swoop state)
        {
            if(state.id<0 && raid.id!=state.id && mirroredDrops.TryGetValue(-state.id,out var d))
            {
                prize=d.body;
                mirroredDrops.Remove(-state.id);
            }
            raid=state;
        }
        void DrawBirds()
        {
            var sea=OceanRenderer.Active;
            if(!sea || !sea.HasFloor)return;
            float now=sea.WaveTime;
            if(raid.id>=0 && prize){Destroy(prize.gameObject);prize=null;}
            if(!observer || observer.position.y<sea.Settings.waterLevel-4)
            {
                if(prize)prize.gameObject.SetActive(false);
                if(baitfish)baitfish.gameObject.SetActive(false);
                return;
            }
            flock??=new Kittiwake();
            var home=sea.Vessel?sea.Vessel.transform.position:observer.position;
            home.y=sea.Settings.waterLevel;
            Crossings(sea,observer.position,now);
            Forage(sea,home,now);
            float dt=now-raid.contact;
            if(raid.id==0 || dt< -3.9f || dt>5.6f)
            {
                if(prize)prize.gameObject.SetActive(false);
                return;
            }
            float t=Clamp(dt,-3.9f,5.6f);
            Vector3 heading=Quaternion.Euler(0,(Abs(raid.id)*137)%360,0)*Vector3.forward;
            var facing=Quaternion.LookRotation(heading*8.55f+Vector3.up*(2.62f*t));
            var center=raid.point+heading*(t*8.55f)+Vector3.up*(1.31f*t*t)-Bill(Vector3.zero,facing,1.42f);
            float clearance=sea.BirdClearance(center,now,Lerp(4f,14f,Clamp01(Abs(t))));
            center.y=Max(center.y,clearance+Lerp(-.65f,.75f,InverseLerp(0,.5f,clearance-home.y)));
            if(sea.HasSnowSurface)sea.TouchSnow(this,Bill(center,facing,1.42f),.34f,.19f);
            flock.Draw(center,facing,now*13,SmoothStep(.11f,1,(t+.82f)*2),SmoothStep(.69f,.08f,(t+.96f)*2),1.42f);
            if(!prize)return;
            prize.gameObject.SetActive(true);
            if(prize.childCount>0)
                prize.localScale=Vector3.one/Max(1,prize.GetChild(0).localScale.x);
            Carry(prize,center,facing,1.42f,now);
        }
    }
}
