using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int signOp,signTicket,signRevision;
        void CharterOrder(int id,Peer peer,CoopInput input,FarSound site)
        {
            int op=input.slot;
            var d=peer.Diver;
            var h=d.Profile.Harbor;
            var r=h.Office;
            if(op is <3 or >9 || peer.Harbor.card.book!=h || Time.unscaledTime<peer.NextDiveAction ||
                input.revision!=r.revision || d.Health.IsDead || ReservedForMason(ActiveWatch,id))return;
            int target=op==8?-1:QuayFocus(d,site);
            if(op==9)
            {
                if(target!=32 || input.specimen!=32)return;
                peer.NextDiveAction=Time.unscaledTime+.43f;
                string picked=d.Profile.FitMeter(input.revision,true);
                if(picked!=null)
                {
                    nextHarbor=0;Tell(id,picked);
                    if(d==local){d.Interaction.PlayDiveAction(false);DiveAudio.Play("EchoBlip",.31f,site.quay+AtMeter);}
                }
                return;
            }
            if(op!=8 && (input.specimen!=target || target<0 || op!=6 && target!=31))return;
            peer.NextDiveAction=Time.unscaledTime+.43f;
            string outcome=op<=5?d.Profile.SignCharter(site,input.revision,op,input.aquarium,Now):
                d.Profile.ReviewCharter(site,Now,false,op,target,input.revision);
            if(outcome==null)return;
            nextHarbor=0;
            Tell(id,outcome,null);
            if(d==local && op==6)d.Interaction.PlayDiveAction(false);
        }

        sealed class ArchiveView
        {
            internal readonly WallChart sheets;
            readonly Transform globe,research,relief;
            readonly Light lamp;
            readonly Transform plinth;
            PondYachts pond;
            internal void Moment(Journal log,float t)
            {
                if(!plinth || log==null)return;
                pond??=new PondYachts(plinth);
                bool wound=log.Finished || log.recovered==RegattaId;
                pond.green.gameObject.SetActive(wound);
                pond.Sail(wound?t:0,wound);
            }
            readonly StarlingRig instrument;
            int style=-1;
            Transform cabinet;
            internal ArchiveView(Transform pier,bool server,bool story)
            {
                var room=NewPart("Deep Current Headquarters",pier,Charter.Hall);
                for(int i=-4;i<=4;i++)
                {
                    float w=Mathf.Sqrt(4.69f*4.69f-Mathf.Pow(Mathf.Abs(i)+.45f,2));
                    Block(room,new Vector3(0,-.173f,i*.997f),new Vector3(2*w,.346f,1.012f));
                }
                for(int i=0;i<16;i++)
                {
                    if(i==7 || i==8)continue;
                    var bay=NewPart("Window bay",room,Vector3.zero);
                    bay.localRotation=Quaternion.Euler(0,22.5f*(i+.5f),0);
                    Block(bay,new Vector3(0,.523f,4.48f),new Vector3(1.81f,1.046f,.237f));
                    Block(bay,new Vector3(.891f,1.571f,4.48f),new Vector3(.238f,3.15f,.238f));
                    if(i==9)Block(bay,new Vector3(-.891f,1.571f,4.48f),new Vector3(.238f,3.15f,.238f));
                }
                Block(room,Vector3.up*3.269f,new Vector3(7.56f,.311f,7.56f));
                for(int i=0;i<3;i++)
                {
                    var drum=NewPart("Map rim",room,Vector3.zero);
                    drum.localRotation=Quaternion.Euler(0,i*60,0);
                    Block(drum,Vector3.up*.461f,new Vector3(1.902f,.922f,.993f));
                }
                for(int i=-1;i<=1;i+=2)
                {
                    var shelf=NewPart("Collection",room,Vector3.right*3.54f*i);
                    shelf.localRotation=Quaternion.Euler(0,i*90,0);
                    Block(shelf,Vector3.up*.493f,new Vector3(2.16f,.986f,.979f));
                    if(server)continue;
                    FoundryPart("ChartroomShelf",shelf,Vector3.zero);
                    if(i<0)research=NewPart("Personal collection",shelf,Vector3.up*1.755f);
                    else
                    {
                        Haven("MarineScope",shelf,new Vector3(-.478f,.883f,0));
                        instrument=new StarlingRig(room);
                        instrument.root.localPosition=AtMeter-Charter.Hall+new Vector3(0,.033f,.296f);
                        var rest=FoundryPart("RegattaCradle",room,new Vector3(3.442f,.884f,-.167f));
                        rest.localRotation=Quaternion.identity;
                        instrument.root.localRotation=Quaternion.Euler(0,180,0);
                    }
                }
                sheets=new WallChart(room,server);
                if(story)
                {
                    var stand=NewPart("Old wharf",room,Vector3.forward*3.557f);
                    Block(stand,Vector3.up*.543f,new Vector3(2.16f,1.086f,1.108f));
                    if(!server)
                    {
                        FoundryPart("ChartroomShelf",stand,Vector3.zero);
                        plinth=NewPart("Practice knot",stand,Vector3.up*1.218f);
                    }
                }
                if(server)return;
                FoundryPart("ChartroomDeck",room,Vector3.zero);
                FoundryPart("ChartroomRotunda",room,Vector3.zero);
                FoundryPart("ChartroomTable",room,Vector3.zero);
                globe=FoundryPart("ChartroomSphere",room,Vector3.up*1.457f);
                relief=FoundryPart("ServiceRose",room,new Vector3(0,3.309f,-5.133f));
                relief.localScale=Vector3.one*1.83f;
                lamp=NewPart("Chart light",room,Vector3.up*2.24f).gameObject.AddComponent<Light>();
                lamp.range=5.2f;lamp.color=new Color(1,.694f,.294f);
                lamp.intensity=1.33f;
            }
            internal void Show(HarborLog log,float t)
            {
                if(!globe || log==null)return;
                sheets.Show(log.Atlas,t);
                instrument.Pose(log.Office.starling?.15f:.78f+.22f*Mathf.Sin(t*.99f),.48f+.35f*Mathf.Sin(t*2));
                globe.localRotation=Quaternion.Euler(0,t*(log.Office.licensed?21:5),0);
                lamp.intensity=log.Office.licensed?2.04f:1.33f;
                int current=log.Cabinet.DisplayKey;
                if(current==style)return;
                if(cabinet)RemoveWatchPart(cabinet);
                cabinet=BuildCabinet(research,log.Cabinet,log.Cabinet.pattern,false);
                style=current;
            }
        }
    }
}
