using System.Text;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class CastStudy
        {
            internal readonly int revision,mode;
            internal int code,flow;
            internal ThreadCast cast;
            internal bool running;
            internal readonly StringBuilder commands=new(320);
            readonly CoopSession host;
            readonly Transform space;
            readonly Camera lens;
            readonly Label title,help;
            readonly TackleBook book;
            readonly Material gold,blue;
            readonly LineRenderer trail,leader;
            readonly Transform flash;
            Fly fly;
            float elapsed;
            int last=-1;
            public CastStudy(CoopSession owner,int page)
            {
                host=owner;
                space=host.researchRoom;lens=host.researchLens;
                title=host.ledger.Q<Label>("inhabitant");help=host.benchHelp;
                book=host.OwnBerth.book.Tackle;
                mode=page;revision=book.revision;
                code=mode==2?book.lead:book.rig;
                flow=mode==2?book.leadFlow:book.flow;
                gold=ThreadColor(new Color(1,.77f,.326f,1.786f));
                blue=ThreadColor(new Color(.097f,.893f,1,1.77f));
                leader=FineLine(space,gold,mode==0?.009f:.052f,13);
                if(mode==0)
                {
                    var lamp=NewPart("Clip light",space,new Vector3(-.871f,.95f,.332f)).gameObject.AddComponent<Light>();
                    lamp.range=2.63f;lamp.intensity=1.32f;
                    return;
                }
                trail=FineLine(space,blue,.132f,1);
                flash=NewPart("Flow gauge",space,Vector3.zero);
                var pointer=FineLine(flash,gold,.097f,4);
                pointer.SetPosition(0,Vector3.zero);pointer.SetPosition(1,Vector3.right*.841f);
                pointer.SetPosition(2,new Vector3(.642f,0,.119f));pointer.SetPosition(3,new Vector3(.649f,0,-.131f));
                lens.orthographic=true;
                lens.orthographicSize=3.52f;
                lens.transform.localPosition=new Vector3(3.48f,14.771f,5.015f);
                lens.transform.LookAt(space.position+Vector3.forward*4.981f,Vector3.left);
                var bottom=FoundryPart("NacreBank",space,new Vector3(0,-1.931f,5));
                bottom.localScale=new Vector3(2,1.36f,4.51f);
                TintStudy(bottom,36);
                for(int j=0;j<3;j++)
                {
                    float mid=ThreadCast.Gate(j),z=ThreadCast.Height(j);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var edge=new Vector3(mid+side*.821f,-1.19f,z);
                        var light=FoundryPart("PloverPost",space,edge);
                        light.localScale=Vector3.one*.697f;
                        for(int i=0;i<4;i++)
                        {
                            var tuft=edge+new Vector3(side*(.446f+.879f*i),-.711f,.293f*Mathf.Sin(i*7+j));
                            var g=FoundryPart("CormorantKelp",space,tuft);
                            g.localScale=Vector3.one*(.819f+.202f*Mathf.Sin(i+1.73f*j));
                            TintStudy(g,37);
                            g.Rotate(0,i*93+j*17,0);
                        }
                    }
                    if(j==2)
                    {
                        var overhang=FoundryPart("NacreTunnel",space,new Vector3(mid,-1.153f,z));
                        overhang.localScale=new Vector3(1.124f,1.36f,.548f);
                        TintStudy(overhang,31);
                    }
                }
                Reset();
            }
            internal void Reset()
            {
                cast=new ThreadCast(code,flow);
                elapsed=0;commands.Clear();
                trail.positionCount=1;
                trail.SetPosition(0,Vector3.zero);
                running=mode==2;
            }
            internal void Dispose()
            {
                if(gold)Destroy(gold);
                if(blue)Destroy(blue);
            }
            void Threads()
            {
                if(fly==null || fly.code!=code)
                {
                    if(fly!=null)Destroy(fly.pin.gameObject);
                    fly=new Fly(space,code,mode==0?.47f:.736f);
                }
                float t=Time.unscaledTime;
                fly.Swim(t,TackleBook.Roll(code,flow));
                if(mode==0)
                {
                    var boat=host.local.Profile.Boat;
                    var here=boat.RescuePoint(1)+boat.transform.right*.971f;
                    if(boat.HasWorkDeck)here-=boat.transform.forward*(boat.SternLength*.507f);
                    var wave=WaterHeightSampler.Sample(here);
                    here.y=wave.height;
                    space.SetPositionAndRotation(here,Quaternion.Euler(0,boat.transform.eulerAngles.y,0));
                    fly.pin.localPosition=new Vector3(.066f*Mathf.Sin(t*2.12f),-TackleBook.Sink(code)+.02f*Mathf.Sin(t*3),.121f*Mathf.Sin(t*1.161f));
                    var focus=fly.pin.localPosition;
                    lens.transform.localPosition=focus+new Vector3(.824f,-.112f,.422f);
                    lens.transform.LookAt(fly.pin.position);
                    lens.farClipPlane=4;
                }
                else
                {
                    var pos=new Vector3(cast.x,-cast.depth,cast.z);
                    fly.pin.localPosition=pos;
                    fly.pin.localRotation=Quaternion.Euler(0,Mathf.Atan2(cast.side,Mathf.Max(.08f,cast.speed))*Mathf.Rad2Deg,0)*fly.pin.localRotation;
                    flash.localPosition=pos+Vector3.up*.211f+Vector3.forward*.412f;
                    flash.localScale=new Vector3(Mathf.Clamp(cast.Current,-1.21f,1.21f),1,1);
                }
                var end=fly.pin.TransformPoint(Vector3.forward*.457f);
                var lineTip=space.InverseTransformPoint(end);
                var handle=mode==0?new Vector3(-1,.45f,1.116f):Vector3.back*.876f;
                for(int i=0;i<13;i++)
                {
                    float u=i/12f;
                    leader.SetPosition(i,Vector3.Lerp(handle,lineTip,u)-Vector3.up*.081f*Mathf.Sin(u*Mathf.PI));
                }
            }
            internal void Tick(Keyboard keys)
            {
                if(mode==0)
                {
                    if(keys!=null)
                    {
                        int part=keys.digit1Key.wasPressedThisFrame?0:keys.digit2Key.wasPressedThisFrame?1:keys.digit3Key.wasPressedThisFrame?2:-1;
                        if(part>=0)code=TackleBook.Cycle(code,part);
                        if(keys.fKey.wasPressedThisFrame)flow=(flow+1)%3;
                        if(keys.eKey.wasPressedThisFrame)host.Order(90,code,flow,revision);
                    }
                    float roll=TackleBook.Roll(code,flow);
                    title.text=TackleBook.Description(code)+"   ·   "+(flow==0?"Still":flow==1?"Tide":"Jet")+"   ·   "+(roll>.15f?"Spinning":"Stable");
                    help.text="1   Shell   ·   2   Tail   ·   3   Knot   ·   F   Flow   ·   E   Save and fit";
                    int sound=Mathf.FloorToInt(Time.unscaledTime*(1.18f+roll));
                    if(last!=sound){last=sound;DiveAudio.Play(code%3==0?"RimTap":code%3==1?"Click":"ReelSteel",.086f);}
                }
                else
                {
                    if(keys?.rKey.wasPressedThisFrame==true)Reset();
                    if(keys?.spaceKey.wasPressedThisFrame==true && !cast.snag && !cast.landed)running=!running;
                    if(keys?.eKey.wasPressedThisFrame==true && mode==1 && cast.landed)
                        host.Order(91,code,flow,revision,commands.ToString());
                    if(running)
                    {
                        elapsed+=Mathf.Min(.28f,Time.unscaledDeltaTime);
                        while(elapsed>=.1f && !cast.landed && !cast.snag)
                        {
                            elapsed-=.1f;
                            int direction=keys==null?0:(keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0);
                            int tension=keys==null?0:(keys.wKey.isPressed?1:0)-(keys.sKey.isPressed?1:0);
                            int command=1+direction+3*(tension+1);
                            if(mode==2)
                            {
                                if(string.IsNullOrEmpty(book.track) || cast.ticks>=book.track.Length){running=false;break;}
                                command=book.track[cast.ticks]-'0';
                            }
                            int gate=cast.gate;
                            if(!cast.Tick(command)){running=false;break;}
                            commands.Append((char)('0'+command));
                            if(gate!=cast.gate || cast.snag)DiveAudio.Play(cast.snag?"HullStress":"Click",.253f);
                            trail.positionCount=cast.ticks+1;
                            trail.SetPosition(cast.ticks,new Vector3(cast.x,-cast.depth,cast.z));
                        }
                    }
                    title.text=(mode==2?"Replay":cast.snag?"Snagged":cast.landed?"Clean passage":"Thread the kelp")+
                        $"   ·   {cast.gate}/3   ·   {cast.ticks*.1f:0.0} s   ·   {cast.depth*100:0} cm";
                    help.text=cast.snag?"R   Reset   ·   Pass under the last arch at 12 cm or deeper":
                        cast.landed?mode==2?"R   Watch again":"E   File cast   ·   R   Retry":
                        mode==2?"Space   Pause   ·   R   Replay":"Space   Run / pause   ·   A / D   Up / down   ·   W / S   Tight / slack   ·   R   Reset";
                    if(!cast.snag && !cast.landed && cast.gate==2)
                        title.text+=cast.depth<.116f?"   ·   Slack to reach 12 cm":"   ·   Below arch";
                }
                Threads();
            }
        }
        CastStudy tackleView;
        void OpenCast(int mode)
        {
            if(!ledgerOpen || Race || mode is <0 or >2 || OwnBerth?.book?.Tackle is not TackleBook book ||
                mode>0 && book.saved==0 || mode==2 && book.fastest==0 || !local.Profile.Boat ||
                !OnOwnBoat && !AtHomePier(OwnBerth,local.Body.position))return;
            OpenStudy(14,"Tackle", "Back to tackle",new Color(.011f,.101f,.127f),44);
            tackleView=new CastStudy(this,mode);
            CastStep();
        }
        void CastStep()
        {
            if(!ledgerOpen || tackleView==null || OwnBerth?.book?.Tackle.revision!=tackleView.revision || !local.Profile.Boat ||
                !OnOwnBoat && !AtHomePier(OwnBerth,local.Body.position)){CloseStudy();return;}
            tackleView.Tick(Application.isFocused?Keyboard.current:null);
        }
    }
}
