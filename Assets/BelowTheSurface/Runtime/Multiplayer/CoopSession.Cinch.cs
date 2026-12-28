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
        static bool AtBellControls(Diver d)
        {
            var boat=d.Profile.Boat;
            if(!boat || !boat.HasBell || !boat.Bell.Ready || d.Profile.AtHarbor || d.Health.IsDead || d.Motor.IsSwimming ||
                d.Motor.VisitingDeck || d.Motor.Hooked || d.Motor.Pulling || d.Motor.Carried || d.Motor.InGuardianAttack ||
                d.Motor.Carrying || d.Motor.HaulingRam || d.Motor.Struggling || PairStationBusy(d.Motor))return false;
            // A transfer lock can be within reach of the instrument but the
            // controls are available only on the deck or in the dry cabin.
            return d.Motor.OnDeck || Boats.DivingBell.Room(boat.Bell.Local(boat,d.Body.position));
        }

        sealed class Cinch
        {
            internal readonly int revision;
            internal readonly bool live;
            internal readonly StringBuilder tape=new(480);
            readonly Transform basket;
            readonly LineRenderer[] lines=new LineRenderer[3];
            readonly Material pale,red;
            readonly Vector3[] points={new(0,4.95f,0),new(-4.38f,4.1f,0),new(4.38f,4.1f,0)};
            internal BellCrane rig;
            internal float elapsed;
            internal bool running;
            internal Cinch(Transform room,Camera eye,int serial,bool loaded)
            {
                revision=serial;live=loaded;
                Reset();
                FoundryPart("VesperDerrick",room,Vector3.zero);
                var bed=new Vector3(rig.Target,0,0);
                var ledge=FoundryPart("CinchWall",room,bed-Vector3.up*.13f);
                TintStudy(ledge,21);
                FoundryPart("CinchShoe",room,bed);
                for(int j=0;j<9;j++)
                {
                    var branch=FoundryPart(j%2==0?"NacreFan":"CormorantKelp",room,new Vector3(-2.4f+.562f*j,-.291f,1.42f+.12f*Mathf.Sin(j)));
                    branch.localScale=Vector3.one*(.42f+.24f*Mathf.Sin(j*3.93f));
                    TintStudy(branch,j%2==0?33:37);
                }
                basket=FoundryPart("CinchBasket",room,Vector3.zero);
                if(loaded)FoundryPart("PipitSponge",basket,new Vector3(0,.389f,0)).localScale=Vector3.one*.43f;
                else FoundryPart("PipitCoir",basket,new Vector3(0,.396f,0)).localScale=Vector3.one*.431f;
                pale=ThreadColor(new Color(.38f,.754f,1,1.73f));
                red=ThreadColor(new Color(1,.371f,.153f,1.88f));
                for(int j=0;j<3;j++)
                {
                    lines[j]=FineLine(room,pale,.061f,21);
                    FoundryPart("GuillemotWinch",room,points[j]-Vector3.up*.75f);
                }
                eye.transform.localPosition=new Vector3(1.37f,4.26f,-11.74f);
                eye.transform.LookAt(room.position+Vector3.up*2.241f);
            }
            internal void Dispose(){if(pale)Destroy(pale);if(red)Destroy(red);}
            internal void Reset()
            {
                rig=new BellCrane(live,revision);
                elapsed=0;tape.Clear();running=false;
            }
            internal void Draw()
            {
                basket.localPosition=new Vector3(rig.Position,rig.Height,0);
                basket.localRotation=Quaternion.Euler(0,0,rig.angle*Mathf.Rad2Deg);
                for(int i=0;i<3;i++)
                {
                    float tension=i==0?1:Mathf.Max(0,i==1?-rig.lead:rig.lead);
                    var connection=basket.localPosition+basket.localRotation*(i==0?Vector3.up*.913f:new Vector3(i==1?-.327f:.327f,.521f,0));
                    lines[i].sharedMaterial=i>0 && tension>.28f?red:pale;
                    for(int k=0;k<21;k++)
                    {
                        float u=k/20f;
                        lines[i].SetPosition(k,Vector3.Lerp(points[i],connection,u)-Vector3.up*(.387f*(1-tension)*Mathf.Sin(u*Mathf.PI)));
                    }
                }
            }
        }
        Cinch rigView;
        void OpenCrane(bool live)
        {
            if(!ledgerOpen || Race || OwnBerth?.book==null || (live?!AtBellControls(local) || OwnBerth.book.Crane.trials<1:
                !AtHomePier(OwnBerth,local.Body.position) && !OnOwnBoat))return;
            OpenStudy(16,"Bell crane","Back to courses",new Color(.016f,.115f,.141f),34);
            rigView=new Cinch(researchRoom,researchLens,OwnBerth.book.Crane.revision,live);
            CraneTick();
        }
        void CraneTick()
        {
            var view=rigView;
            if(view==null || Race || !ledgerOpen || OwnBerth?.book?.Crane.revision!=view.revision ||
                (view.live?!AtBellControls(local):!AtHomePier(OwnBerth,local.Body.position) && !OnOwnBoat))
            {CloseStudy();return;}
            var keys=Application.isFocused?Keyboard.current:null;
            if(keys?.rKey.wasPressedThisFrame==true)view.Reset();
            var rig=view.rig;
            if(keys?.spaceKey.wasPressedThisFrame==true && !rig.snag && !rig.landed)view.running=!view.running;
            if(view.running && keys!=null)
            {
                view.elapsed+=Mathf.Min(Time.unscaledDeltaTime,.32f);
                while(view.elapsed>=.1f)
                {
                    view.elapsed-=.1f;
                    int guide=(keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0);
                    int drum=(keys.sKey.isPressed?1:0)-(keys.wKey.isPressed?1:0);
                    int step=guide+4+drum*3;
                    if(!rig.Tick(step))break;
                    view.tape.Append((char)('0'+step));
                    if(rig.snag || rig.landed)
                    {
                        view.running=false;
                        DiveAudio.Play(rig.snag?"HullStress":"Click",.361f);
                        break;
                    }
                }
            }
            if(keys?.eKey.wasPressedThisFrame==true && rig.landed)Order(116,view.live?1:0,0,view.revision,view.tape.ToString());
            view.Draw();
            string status=rig.snag?"Contact too hard":rig.landed?"Basket seated":view.live?"Loaded   ·   "+local.Profile.Boat.Bell.Depth.ToString("0")+" m":"Practice";
            string wind=rig.Pull>0?"→":"←";
            ledger.Q<Label>("inhabitant").text=$"{status}   ·   Flow {wind} {Mathf.Abs(rig.Pull):0.0}   ·   Offset {rig.Position-rig.Target:+0.00;-0.00;0} m   ·   {Mathf.Abs(rig.Speed):0.00} m/s";
            benchHelp.text=rig.landed?"E   Log docking   ·   R   Repeat":rig.snag?"R   Retry   ·   Settle above the posts before lowering":
                "Space   Run / pause   ·   A / D   Lines   ·   W / S   Lift / lower   ·   R   Reset";
        }
    }
}
