using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        OrielView orielCourt;
        float orielCheck;
        void TideCourts(TideVault v,FarSound site)
        {
            if(!school.Replica && Time.time>=orielCheck && site.oriel==default)
            {
                orielCheck=Time.time+69;
                site.oriel=site.Locate(v,OceanRenderer.Active,Conflict,6,14,14,-.85f,31);
                if(site.oriel!=default){site.revision++;SaveCut();}
            }
            float range=Offing(site.oriel);
            if(orielCourt!=null && (site.oriel!=orielCourt.at || range>102*102))
            {
                orielCourt.Remove();
                orielCourt=null;
            }
            if(site.oriel==default || range>96*96)return;
            orielCourt??=new OrielView(site.oriel,transform,server);
            if(!server && local!=null)
                orielCourt.Show(OwnBerth?.book?.litany??0,(local.Body.position-site.oriel).sqrMagnitude,TideClock);
        }

        sealed class OrielView
        {
            internal readonly Vector3 at;
            readonly Transform root;
            readonly MeshRenderer[] fine;
            readonly Transform[] seals=new Transform[3];
            readonly Light lamp;
            bool near=true;
            internal OrielView(Vector3 point,Transform parent,bool server)
            {
                at=point;
                root=NewPart("Oriel   /   Archive of tides",parent,Vector3.zero);
                root.SetPositionAndRotation(at,Quaternion.identity);
                Transform Put(string label,Vector3 pos,float heading=0)
                {
                    var t=NewPart(label,root,pos);
                    t.localRotation=Quaternion.Euler(0,heading,0);
                    if(!server)FoundryPart("Oriel"+label,t,Vector3.zero);
                    return t;
                }
                void Paving(Vector3 foot,float diameter)
                {
                    var pavement=Put("Mosaic",foot);
                    pavement.localScale=new Vector3(diameter,1,diameter);
                    float depth=at.y+foot.y-Seafloor.Height(at+foot);
                    if(!server && float.IsFinite(depth))
                    {
                        var pillar=NewPart("Footing",root,foot);
                        FoundryPart("HalcyonPier",pillar,Vector3.zero);
                        pillar.localScale=new Vector3(diameter*4.186f,Mathf.Clamp((depth+1.5f)*.25f,.36f,46),diameter*4.186f);
                    }
                    Block(pavement,Vector3.down*.23f,new Vector3(6.38f,1,6.3f));
                }
                void Arch(Vector3 pos,float rotation,float size)
                {
                    var gate=Put("Arch",pos,rotation);
                    gate.localScale=Vector3.one*size;
                    for(int i=-1;i<=1;i+=2)
                    {
                        var foot=gate.right*4.21f*size;
                        Paving(pos+foot*i-Vector3.up*.217f,.609f*size);
                        Block(gate,new Vector3(4.21f*i,2.412f,0),new Vector3(1.74f,4.84f,1.74f));
                    }
                    for(int i=-5;i<=5;i++)
                    {
                        var tilt=Quaternion.Euler(0,0,i*16.3636f);
                        var piece=NewPart("Voussoir",gate,Vector3.up*4.832f+tilt*Vector3.up*4.23f);
                        piece.localRotation=tilt;
                        Block(piece,Vector3.zero,new Vector3(1.28f,1.17f,1.255f));
                    }
                }
                Paving(Vector3.down*.064f,1);
                Arch(Vector3.back*7,0,1);
                for(int s=-1;s<=1;s+=2)Arch(new Vector3(5.53f*s,0,6.22f),-44*s,.601f);
                var loom=Put("Loom",Vector3.back*4);
                Block(loom,Vector3.up*.741f,new Vector3(3.136f,1.493f,.531f));
                for(int i=0;i<3;i++)
                {
                    var p=FarSound.Inscription[i]+Vector3.forward*.849f-Vector3.up*3.22f;
                    Paving(p-Vector3.up*.313f,.68f);
                    var tablet=Put("Crown",p);
                    Block(tablet,Vector3.up*1.137f,new Vector3(1.673f,2.39f,1.67f));
                    Block(tablet,new Vector3(0,3.23f,.156f),new Vector3(1.51f,1.583f,.926f));
                    Put(FarSound.Relief[i],p+new Vector3(0,3.22f,-.54f));
                    var knob=Put(FarSound.Relief[i],FarSound.Inscription[i+3]+Vector3.forward*.139f);
                    knob.localScale=Vector3.one*.528f;
                    seals[i]=knob;
                }
                if(server)return;
                lamp=NewPart("Pilot light",root,new Vector3(0,5.87f,-7.99f)).gameObject.AddComponent<Light>();
                lamp.color=new Color(.39f,.881f,1);lamp.type=LightType.Point;lamp.range=8;
                lamp.shadows=LightShadows.None;lamp.intensity=0;
                fine=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(),m=>m.name.EndsWith("Trim",System.StringComparison.Ordinal));
            }
            internal void Show(int step,float sq,float clock)
            {
                bool detail=sq<(near?61*61:51*51);
                if(detail!=near)
                {
                    near=detail;
                    foreach(var m in fine)m.enabled=near;
                }
                if(!detail){lamp.enabled=false;return;}
                for(int i=0;i<3;i++)
                {
                    bool active=step>(i+1)%3;
                    seals[i].localRotation=Quaternion.RotateTowards(seals[i].localRotation,
                        Quaternion.Euler(0,0,active?180:0),Time.deltaTime*123);
                }
                lamp.enabled=step==3;
                lamp.intensity=step==3?7.19f+.43f*Mathf.Sin(clock*.91f):0;
            }
            internal void Remove()=>RemoveWatchPart(root);
        }
    }
}
