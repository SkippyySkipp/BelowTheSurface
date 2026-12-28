using UnityEngine;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        BrineView brineView;
        float railCheck;
        // The track and its coaches can enter draw range on a final approach
        // to another island. Stream one asset at a time before the 96 m switch.
        readonly ApproachLoad brineKit=new("BrineTrack","BrinePlatform","KestrelLeg","BrineCoach",
            "BrineClock","BrineTwo","BrineSeven","BrineBore","BrineGate","SpratStay");

        void BrineEnd(TideVault v,FarSound site)
        {
            if(!school.Replica && Time.time>=railCheck && site.railway==default)
            {
                railCheck=Time.time+52;
                site.railway=site.Locate(v,OceanRenderer.Active,Conflict,4,7,19,-.846f,10);
                if(site.railway!=default){site.revision++;SaveCut();}
            }
            float range=Offing(site.railway);
            if(brineView!=null && (site.railway!=brineView.at || range>101*101))
            {
                brineView.Remove();
                brineView=null;
            }
            if(site.railway==default)return;
            if(range>96*96)
            {
                if(!server && brineView==null && local!=null && !local.Profile.AtHarbor &&
                    (local.Body.position-site.railway).sqrMagnitude<144*144)brineKit.Read();
                return;
            }
            brineView??=new BrineView(site,transform,server);
            brineView.Show(site,Time.deltaTime,server || local==null?float.MaxValue:(local.Body.position-site.railway).sqrMagnitude);
        }

        sealed class BrineView
        {
            internal readonly Vector3 at;
            readonly Transform root,gate;
            readonly MeshRenderer[] fine;
            float rise;
            bool close=true;
            internal BrineView(FarSound site,Transform parent,bool server)
            {
                at=site.railway;
                root=NewPart("Brine End",parent,Vector3.zero);
                root.SetPositionAndRotation(at,Quaternion.identity);
                Transform Put(string name,Vector3 point,float angle=0)
                {
                    var bay=NewPart(name,root,point);
                    bay.localRotation=Quaternion.Euler(0,angle,0);
                    if(!server)FoundryPart("Brine"+name,bay,Vector3.zero);
                    return bay;
                }
                // Pile foundations adapt to the local bed. Topside and tunnel
                // colliders are identical on dedicated servers and replicas.
                void Foot(Vector3 pos,float width,float top)
                {
                    if(server)return;
                    float h=pos.y+top-Seafloor.Height(pos);
                    if(h<.1f)return;
                    var pile=NewPart("Piling",root,pos-at+Vector3.up*top);
                    FoundryPart("KestrelLeg",pile,Vector3.zero);
                    pile.localScale=new Vector3(width,Mathf.Clamp((h+.28f)/5,.03f,24),width);
                }
                for(int i=0;i<6;i++)
                {
                    var section=Put("Track",Vector3.forward*(-15+i*6));
                    Block(section,Vector3.up*.234f,new Vector3(2.81f,.468f,6));
                    if(!server)for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 pos=section.position+Vector3.right*(1.1f*s);
                        Foot(pos,.413f,-.241f);
                        if(i>=3)Foot(pos+Vector3.right*1.886f*s,.485f,.114f);
                    }
                }
                for(int i=0;i<3;i++)
                {
                    var pier=Put("Platform",new Vector3(4.32f,0,-11.24f+6*i));
                    for(int s=-1;s<=1;s+=2)for(int k=-1;k<=1;k+=2)
                        Foot(pier.position+new Vector3(s*1.58f,0,k*2),.312f,.565f);
                    Block(pier,Vector3.up*.814f,new Vector3(3.994f,.611f,5.99f));
                    Block(pier,Vector3.up*3,new Vector3(.358f,3.97f,.36f));
                    Block(pier,Vector3.up*4.964f,new Vector3(4.89f,.29f,6));
                }
                Put("Clock",new Vector3(4.32f,3.17f,-5.451f));
                for(int c=0;c<2;c++)
                {
                    float z=-1.5f-c*7.4f;
                    var car=Put("Coach",new Vector3(0,0,z));
                    Block(car,Vector3.up*.839f,new Vector3(3.178f,.527f,7.178f));
                    Block(car,Vector3.up*3.664f,new Vector3(3.19f,.368f,7.219f));
                    for(int s=-1;s<=1;s+=2)for(int t=-1;t<=1;t+=2)
                    {
                        Block(car,new Vector3(1.502f*s,2.269f,t*2.295f),new Vector3(.144f,2.394f,2.606f));
                        Block(car,new Vector3(1.181f*s,1.358f,t*2.313f),new Vector3(.55f,.491f,2.24f));
                        Block(car,new Vector3(1.211f*s,2.173f,t*3.541f),new Vector3(.704f,2.198f,.15f));
                    }
                    Put(c==0?"Two":"Seven",FarSound.SaltStops[c+1]-Vector3.right*.179f,-90);
                }
                for(int j=0;j<2;j++)
                {
                    var bore=Put("Bore",Vector3.forward*(6+6*j));
                    for(int s=-1;s<=1;s+=2)
                        Block(bore,new Vector3(s*2.922f,1.029f,0),new Vector3(.639f,2.21f,6));
                    for(int i=-4;i<=4;i++)
                    {
                        var spin=Quaternion.Euler(0,0,20*i);
                        var piece=NewPart("Ring",bore,Vector3.up*2.068f+spin*(Vector3.up*2.948f));
                        piece.localRotation=spin;
                        Block(piece,Vector3.zero,new Vector3(1.113f,.514f,6));
                    }
                }
                gate=Put("Gate",Vector3.forward*9);
                Block(gate,Vector3.up*2.386f,new Vector3(5.31f,4.28f,.195f));
                rise=site.LiftAt(FulmarLine.Clock);
                gate.localPosition=new Vector3(0,Mathf.SmoothStep(0,4.084f,rise),9);
                if(!server)
                {
                    var wheel=SoundingPart("Valve",root,FarSound.SaltStops[3]);
                    wheel.localScale=Vector3.one*2.107f;
                    wheel.localRotation=Quaternion.Euler(0,0,-90);
                    var stem=NewPart("Wall spindle",root,FarSound.SaltStops[3]);
                    FoundryPart("SpratStay",stem,Vector3.zero);
                    stem.localRotation=Quaternion.Euler(0,0,90);
                    stem.localScale=new Vector3(9,.692f,9);
                    fine=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(),m=>m.name.EndsWith("Trim",System.StringComparison.Ordinal));
                }
            }
            internal void Show(FarSound site,float dt,float d)
            {
                // An open grille is permanent on this railway. Catch up to
                // a late snapshot without ever closing on an exiting diver.
                if(site.lifted && rise<1)
                    rise=Mathf.Max(site.LiftAt(FulmarLine.Clock),Mathf.MoveTowards(rise,1,Mathf.Max(0,dt)*.691f));
                gate.localPosition=new Vector3(0,Mathf.SmoothStep(0,4.084f,rise),9);
                if(fine==null)return;
                bool show=d<(close?59*59:52*52);
                if(close==show)return;
                close=show;
                foreach(var m in fine)m.enabled=close;
            }
            internal void Remove()=>RemoveWatchPart(root);
        }
    }
}
