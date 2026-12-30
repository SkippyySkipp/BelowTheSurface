using BelowTheSurface.Ocean;
using UnityEngine;
using static BelowTheSurface.Ocean.FarSound;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        KestrelView derrickView;
        RigChannel rigChannel;
        float soundingAt;
        bool SurfaceConflict(Vector3 point,float clearance)
        {
            foreach(var port in berths.Values)
                if(port.planted && port.approach.Near(point,clearance))return true;
            return Conflict(point);
        }
        bool Conflict(Vector3 point)
        {
            foreach(var port in berths.Values)
                if(port.planted && (port.coast-point).sqrMagnitude<62*62)return true;
            foreach(var p in peers.Values)
                if((p.Diver.Body.position-point).sqrMagnitude<28*28)return true;
            return false;
        }
        float Offing(Vector3 point)
        {
            float d=server || local==null?float.MaxValue:(local.Body.position-point).sqrMagnitude;
            if(!school.Replica)foreach(var pair in peers)
                d=Mathf.Min(d,(pair.Value.Diver.Body.position-point).sqrMagnitude);
            return d;
        }
        void OuterBanks(TideVault v,FarSound site)
        {
            if(!school.Replica && Time.time>=soundingAt && site.derrick==default)
            {
                soundingAt=Time.time+55;
                site.derrick=site.Locate(v,OceanRenderer.Active,p=>SurfaceConflict(p,RigClearance),3,9,10,6,6);
                if(site.derrick!=default){site.revision++;SaveCut();}
            }
            BrineEnd(v,site);
            float range=Offing(site.derrick);
            bool full=site.derrick!=default && range<=(derrickView!=null && derrickView.at==site.derrick?100*100:88*88);
            Horizon(ref distantRig,"HorizonRig",site.derrick,
                site.derrick!=default && !full && range<=(distantRig?238*238:231*231));
            bool coastal=full || distantRig;
            if(rigChannel && (!coastal || rigChannel.transform.position!=site.derrick-Vector3.up*6))
            {
                RemoveWatchPart(rigChannel.transform);
                rigChannel=null;
            }
            if(coastal && !rigChannel && StartScenery(site.derrick,48))
                rigChannel=RigChannel.Spawn(transform,site.derrick,server);
            if(derrickView!=null && (!full || site.derrick!=derrickView.at))
            {
                derrickView.Remove();
                derrickView=null;
            }
            if(!full)return;
            derrickView??=new KestrelView(site.derrick,transform,server);
            if(!server && local!=null)derrickView.Show((local.Body.position-site.derrick).sqrMagnitude,TideClock,OwnBerth?.book?.recorder??0);
        }
        int Instrument(Transform eye,Vector3 home,Vector3[] stops,int offset,float span)
        {
            int best=-1;
            float alignment=.931f;
            for(int i=0;i<stops.Length;i++)
            {
                Vector3 diff=home+stops[i]-eye.position;
                if(diff.sqrMagnitude>span*span)continue;
                float gaze=Vector3.Dot(diff.normalized,eye.forward);
                if(gaze<=alignment || school.Obstructed(eye,diff*.95f))continue;
                alignment=gaze;best=offset+i;
            }
            return best;
        }
        sealed class KestrelView
        {
            internal readonly Vector3 at;
            readonly Transform root,cups;
            readonly Transform[] wheels=new Transform[3];
            readonly MeshRenderer[] fine;
            bool close=true;
            internal KestrelView(Vector3 point,Transform parent,bool server)
            {
                at=point;
                root=NewPart("Kestrel 09",parent,Vector3.zero);
                root.SetPositionAndRotation(at,Quaternion.identity);
                Transform Put(string label,Vector3 pos,float angle=0)
                {
                    var bay=NewPart(label,root,pos);
                    bay.localRotation=Quaternion.Euler(0,angle,0);
                    if(!server)FoundryPart("Kestrel"+label,bay,Vector3.zero);
                    return bay;
                }
                var top=Put("Deck",Vector3.zero);
                Block(top,Vector3.down*.12f,new Vector3(14,.24f,14));
                for(int s=-1;s<=1;s+=2)
                {
                    for(int end=-1;end<=1;end+=2)
                    {
                        Vector3 foot=new(5*s,0,5*end);
                        float bed=Seafloor.Height(at+foot);
                        float height=float.IsFinite(bed)?Mathf.Clamp(at.y-bed+.72f,10,720):70;
                        var column=NewPart("Standpipe",root,foot);
                        var body=column.gameObject.AddComponent<CapsuleCollider>();
                        body.radius=.81f;body.height=height+.77f;body.center=Vector3.down*(height*.5f+.21f);
                        if(!server)
                        {
                            // Extend the same fourteen sections to the actual
                            // bed on a deep shelf without multiplying draws.
                            int joints=Mathf.Min(14,Mathf.CeilToInt(height/5));
                            for(int i=0;i<joints;i++)
                            {
                                var leg=Put("Leg",foot+Vector3.down*(height*i/joints));
                                leg.localScale=new Vector3(1,height/(5*joints),1);
                            }
                        }
                    }
                    Put("Ladder",new Vector3(3.6f*s,0,-7.25f));
                    var pump=Put("Pump",new Vector3(4*s,-9,-3.6f));
                    Block(pump,new Vector3(0,.54f,0),new Vector3(1.83f,2.31f,1.12f));
                    Block(pump,new Vector3(0,.21f,-.584f),new Vector3(1.07f,1.14f,.32f));
                    var frame=Put("Truss",new Vector3(5*s,-.52f,0),90);
                    var rail=Put("Truss",new Vector3(0,-.52f,5*s));
                    foreach(var beam in new[]{rail,frame})
                        Block(beam,new Vector3(0,-1.2f,0),new Vector3(10,2.71f,.41f));
                    Block(top,new Vector3(6.76f*s,.51f,0),new Vector3(.118f,1.04f,13.48f));
                    Block(top,new Vector3(3.88f*s,.51f,6.76f),new Vector3(5.76f,1.04f,.118f));
                    Block(top,new Vector3(5.58f*s,.51f,-6.76f),new Vector3(2.36f,1.04f,.118f));
                }
                Block(top,new Vector3(0,.51f,-6.76f),new Vector3(5.72f,1.04f,.118f));
                var mast=Put("Mast",new Vector3(3.6f,0,-2.38f));
                Block(mast,Vector3.up*2.38f,new Vector3(4.12f,4.76f,4.15f));
                var booth=Put("Cab",new Vector3(0,0,3.6f));
                Block(booth,new Vector3(0,3.17f,0),new Vector3(6.58f,.19f,4.63f));
                Block(booth,new Vector3(0,1.48f,2),new Vector3(6,3.11f,.174f));
                Block(booth,new Vector3(0,.63f,.996f),new Vector3(4.1f,1.26f,.91f));
                for(int s=-1;s<=1;s+=2)
                {
                    Block(booth,new Vector3(3*s,1.49f,0),new Vector3(.173f,3.1f,4));
                    Block(booth,new Vector3(2.04f*s,1.51f,-2),new Vector3(1.925f,3.1f,.174f));
                }
                if(server)return;
                cups=Put("Gauge",new Vector3(2,5.19f,4.6f));
                for(int i=0;i<3;i++)
                {
                    var knob=NewPart("Recorder dial",root,PumpTargets[i+2]+Vector3.down*.562f);
                    var dial=SoundingPart("Valve",knob,Vector3.zero);
                    dial.localScale=Vector3.one*1.253f;
                    dial.localRotation=Quaternion.Euler(-90,0,0);
                    wheels[i]=knob;
                }
                fine=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(),m=>m.name.EndsWith("Trim",System.StringComparison.Ordinal));
            }
            internal void Show(float range,float clock,int done)
            {
                if(close!=(range<(close?87*87:77*77)))
                {
                    close=!close;
                    foreach(var m in fine)m.enabled=close;
                }
                if(!close)return;
                cups.localRotation=Quaternion.Euler(0,clock*143+26*Mathf.Sin(clock*1.67f),0);
                for(int i=0;i<3;i++)
                    wheels[i].localRotation=Quaternion.RotateTowards(wheels[i].localRotation,
                        Quaternion.Euler(0,0,done>i?108:0),Time.deltaTime*117);
            }
            internal void Remove()=>RemoveWatchPart(root);
        }
    }
}
