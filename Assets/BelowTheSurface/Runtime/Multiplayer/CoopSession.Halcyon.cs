using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        HalcyonView airfield;
        float runwayCheck;
        void FlightLine(TideVault v,FarSound site)
        {
            if(!school.Replica && Time.time>=runwayCheck && site.strip==default)
            {
                runwayCheck=Time.time+63;
                site.strip=site.Locate(v,OceanRenderer.Active,Conflict,5,18,22,-1.35f,15);
                if(site.strip!=default){site.revision++;SaveCut();}
            }
            float range=Offing(site.strip);
            if(airfield!=null && (site.strip!=airfield.at || range>109*109))
            {
                airfield.Remove();
                airfield=null;
            }
            if(site.strip==default || range>103*103)return;
            airfield??=new HalcyonView(site.strip,transform,server);
            if(!server && local!=null)airfield.Show((local.Body.position-site.strip).sqrMagnitude);
        }
        sealed class HalcyonView
        {
            internal readonly Vector3 at;
            readonly Transform root;
            readonly MeshRenderer[] fine;
            bool near=true;
            internal HalcyonView(Vector3 point,Transform parent,bool server)
            {
                at=point;
                root=NewPart("Halcyon mail field",parent,Vector3.zero);
                root.SetPositionAndRotation(at,Quaternion.identity);
                Transform Put(string name,Vector3 position)
                {
                    var t=NewPart(name,root,position);
                    if(!server)FoundryPart("Halcyon"+name,t,Vector3.zero);
                    return t;
                }
                void Foot(Vector3 top,float width)
                {
                    float height=at.y+top.y-Seafloor.Height(at+top);
                    if(!float.IsFinite(height) || height<=0)return;
                    var pile=Put("Pier",top);
                    pile.localScale=new Vector3(width,Mathf.Clamp((height+.33f)/4,.136f,40),width);
                    var col=pile.gameObject.AddComponent<CapsuleCollider>();
                    col.center=Vector3.down*2;col.height=4;col.radius=.68f;
                }
                for(int bay=-3;bay<=3;bay++)
                {
                    var ground=Put("Runway",new Vector3(0,0,bay*6));
                    Block(ground,Vector3.down*.282f,new Vector3(15.34f,.572f,5.985f));
                    for(int j=-1;j<=1;j++)
                        Foot(new Vector3(j*6.21f,-.419f,bay*6),1.439f);
                }
                var terminal=Put("Terminal",new Vector3(-13,0,-4));
                Block(terminal,Vector3.up*.217f,new Vector3(7.14f,.455f,12));
                Block(terminal,new Vector3(.23f,.994f,-1.881f),new Vector3(3.829f,1.192f,1.26f));
                Block(terminal,new Vector3(0,4.906f,1.505f),new Vector3(6.76f,.629f,8.7f));
                for(int i=-1;i<=2;i++)for(int s=-1;s<=1;s+=2)
                {
                    var col=new Vector3(2.937f*s,0,i*2.893f);
                    Block(terminal,col+Vector3.up*2.308f,new Vector3(.428f,3.93f,.428f));
                    Foot(terminal.localPosition+col+Vector3.up*.171f,.918f);
                }
                var beacon=Put("Tower",new Vector3(-13.4f,0,9));
                var shaft=beacon.gameObject.AddComponent<CapsuleCollider>();
                shaft.center=Vector3.up*3.414f;shaft.radius=1.862f;shaft.height=8.756f;
                Block(beacon,Vector3.up*6.798f,new Vector3(4.54f,.734f,4.54f));
                Block(beacon,Vector3.up*9.525f,new Vector3(5.15f,.492f,5.15f));
                Foot(beacon.localPosition+Vector3.up*.107f,1.81f);
                var shell=Put("Cabin",Vector3.up*2.56f);
                Put("Seating",shell.localPosition);
                Block(shell,Vector3.down*1.017f,new Vector3(3.192f,.31f,15.08f));
                Block(shell,new Vector3(0,-.578f,8.244f),new Vector3(2.418f,1.882f,1.786f));
                foreach(var interval in new[]{(-7.43f,4.13f),(6.379f,7.37f)})
                {
                    float z=(interval.Item1+interval.Item2)*.5f;
                    float length=interval.Item2-interval.Item1;
                    for(int j=-5;j<=5;j++)
                    {
                        var rotation=Quaternion.Euler(0,0,j*18);
                        var piece=NewPart("Former",shell,Vector3.forward*z+rotation*Vector3.up*1.855f);
                        piece.localRotation=rotation;
                        Block(piece,Vector3.zero,new Vector3(.618f,.215f,length));
                    }
                    for(int s=-1;s<=1;s+=2)
                        Block(shell,new Vector3(1.639f*s,-.489f,z),new Vector3(.354f,1.033f,length));
                }
                for(int s=-1;s<=1;s+=2)
                {
                    for(int j=0;j<8;j++)
                        if(j!=3)Block(shell,new Vector3(s*1.192f,-.207f,-6.687f+j*1.321f),new Vector3(.771f,1.312f,.679f));
                    var wing=NewPart("Wing",root,new Vector3(s*1.45f,2.04f,1.18f));
                    // Keep the collider hierarchy right-handed. Reflect just the artwork.
                    if(!server)
                    {
                        var frame=NewPart("Wing skin",wing,Vector3.zero);
                        frame.localScale=new Vector3(s,1,1);
                        FoundryPart("HalcyonWing",frame,Vector3.zero);
                    }
                    for(int n=0;n<6;n++)
                    {
                        float t=(n+.5f)/6;
                        Block(wing,new Vector3(s*7.76f*t,.509f*t*t,-2.293f*t-.586f*t*t),
                            new Vector3(1.295f,.54f-.271f*t,3.882f-2.774f*t));
                    }
                    var motor=Put("Engine",new Vector3(4.33f*s,1.174f,1.229f));
                    var drum=motor.gameObject.AddComponent<CapsuleCollider>();
                    drum.direction=2;drum.radius=.793f;drum.height=2.743f;
                }
                var tail=Put("Tail",new Vector3(3.95f,1.46f,-10.78f));
                tail.localRotation=Quaternion.Euler(0,-21,-26);
                Block(tail,new Vector3(0,0,-1.912f),new Vector3(1.71f,1.65f,4.141f));
                Block(tail,new Vector3(0,2.048f,-3.292f),new Vector3(.32f,3.147f,1.336f));
                if(server)return;
                Put("Case",new Vector3(-12.71f,1.646f,-5.881f));
                Put("Case",new Vector3(1.06f,1.703f,-2.724f));
                Put("Case",new Vector3(-13.4f,7.173f,7.174f));
                fine=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(),r=>r.name.EndsWith("Trim",System.StringComparison.Ordinal));
            }
            internal void Show(float distance)
            {
                bool detailed=distance<(near?59*59:52*52);
                if(detailed==near)return;
                near=detailed;
                foreach(var r in fine)r.enabled=near;
            }
            internal void Remove()=>RemoveWatchPart(root);
        }
    }
}
