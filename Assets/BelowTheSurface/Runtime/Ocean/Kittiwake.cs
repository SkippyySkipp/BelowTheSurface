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
        internal void Draw(Vector3 point,Quaternion rot,float beat,float effort,float tuck,float scale,bool distant=false)
        {
            float flap=Sin(beat);
            props.SetVector("_Flight",new Vector4(.04f+.52f*flap*effort,.072f+.34f*Sin(beat-.9f)*effort,
                tuck,.039f*Sin(beat*.69f)));
            Graphics.DrawMesh(distant?glider:gull,Matrix4x4.TRS(point,rot,Vector3.one*scale),wings,0,null,0,props,
                ShadowCastingMode.On,false,null,LightProbeUsage.Off);
        }
        public void Dispose(){Object.Destroy(gull);Object.Destroy(glider);Object.Destroy(wings);}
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
        Transform prize;
        Kittiwake flock;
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
                return;
            }
            flock??=new Kittiwake();
            var home=sea.Vessel?sea.Vessel.transform.position:observer.position;
            home.y=sea.Settings.waterLevel;
            for(int i=0;i<5;i++)
            {
                float a=now*(.21f+.019f*i)+i*2.32f;
                var p=home+new Vector3(Cos(a)*(21+i*4),14+i*2+2*Sin(a*3),Sin(a)*(22+i*4));
                p.y = Max(p.y, sea.BirdClearance(p, now) + 1.6f);
                flock.Draw(p,Quaternion.Euler(-6*Cos(a*3),-a*Rad2Deg,-18+9*Sin(a*2)),now*9+i,
                    .12f+.84f*SmoothStep(0,1,Sin(a*3+i)),.07f,1.04f+i*.045f,true);
            }
            float dt=now-raid.contact;
            if(raid.id==0 || dt< -3.9f || dt>5.6f)return;
            float t=Clamp(dt,-3.9f,5.6f);
            Vector3 heading=Quaternion.Euler(0,(Abs(raid.id)*137)%360,0)*Vector3.forward;
            var center=raid.point+heading*(t*8.55f)+Vector3.up*(.38f+1.31f*t*t);
            center.y = Max(center.y, sea.BirdClearance(center, now, Lerp(4f, 14f, Clamp01(Abs(t)))) + .75f);
            var facing=Quaternion.LookRotation(heading*8.55f+Vector3.up*(2.62f*t));
            flock.Draw(center,facing,now*13,SmoothStep(.11f,1,(t+.82f)*2),SmoothStep(.69f,.08f,(t+.96f)*2),1.42f);
            if(!prize)return;
            prize.gameObject.SetActive(true);
            prize.SetPositionAndRotation(center+facing*new Vector3(0,-.31f,-.06f),facing*Quaternion.Euler(0,90,64));
        }
    }
}
