using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        HalcyonView airfield;
        readonly ApproachLoad runwayKit=new("HalcyonRunway","HalcyonPier","HalcyonTerminal","HalcyonTower",
            "HalcyonCabin","HalcyonSeating","HalcyonWing","HalcyonEngine","HalcyonTail","HalcyonCase");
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
            // The runway and Morrow Cut can share the same approach. Keep the
            // original 103/109 m visibility band while preparing outside it.
            if(airfield!=null && (site.strip!=airfield.at || range>(server?109*109:184*184)))
            {
                airfield.Remove();
                airfield=null;
            }
            if(site.strip==default)return;
            if(range>174*174){airfield?.WithinRange(range);return;}
            if(!server)runwayKit.Read();
            if(airfield==null)
            {
                if(server && range>103*103 || !StartScenery(site.strip,46))return;
                airfield=new HalcyonView(site.strip,transform,server,true);
            }
            if(!airfield.Prepare(server || range<=46*46))return;
            if(!airfield.WithinRange(range))return;
            if(!server && local!=null)airfield.Show((local.Body.position-site.strip).sqrMagnitude);
        }
        sealed class HalcyonView
        {
            internal readonly Vector3 at;
            readonly Transform root;
            MeshRenderer[] fine;
            bool near=true;
            System.Collections.Generic.IEnumerator<int> building;
            internal HalcyonView(Vector3 point,Transform parent,bool server):this(point,parent,server,false){}
            internal HalcyonView(Vector3 point,Transform parent,bool server,bool staged)
            {
                at=point;
                root=NewPart("Halcyon mail field",parent,Vector3.zero);
                root.SetPositionAndRotation(at,Quaternion.identity);
                root.gameObject.SetActive(false);
                building=Build(server);
                if(!staged){Prepare(true);WithinRange(0);}
            }
            internal bool WithinRange(float range)
            {
                bool visible=range<=(root.gameObject.activeSelf?109*109:103*103);
                if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
                return visible;
            }
            internal bool Prepare(bool immediate)
            {
                if(building==null)return true;
                double deadline=Time.realtimeSinceStartupAsDouble+.0015;
                while(building.MoveNext())
                    if(!immediate && Time.realtimeSinceStartupAsDouble>=deadline)return false;
                building.Dispose();
                building=null;
                return true;
            }
            System.Collections.Generic.IEnumerator<int> Build(bool server)
            {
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
                    yield return 0;
                    var ground=Put("Runway",new Vector3(0,0,bay*6));
                    Block(ground,Vector3.down*.282f,new Vector3(15.34f,.572f,5.985f));
                    for(int j=-1;j<=1;j++)
                        Foot(new Vector3(j*6.21f,-.419f,bay*6),1.439f);
                }
                yield return 0;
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
                yield return 0;
                var beacon=Put("Tower",new Vector3(-13.4f,0,9));
                var shaft=beacon.gameObject.AddComponent<CapsuleCollider>();
                shaft.center=Vector3.up*3.414f;shaft.radius=1.862f;shaft.height=8.756f;
                Block(beacon,Vector3.up*6.798f,new Vector3(4.54f,.734f,4.54f));
                Block(beacon,Vector3.up*9.525f,new Vector3(5.15f,.492f,5.15f));
                Foot(beacon.localPosition+Vector3.up*.107f,1.81f);
                yield return 0;
                var shell=Put("Cabin",Vector3.up*2.56f);
                yield return 0;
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
                    yield return 0;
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
                    yield return 0;
                    var motor=Put("Engine",new Vector3(4.33f*s,1.174f,1.229f));
                    var drum=motor.gameObject.AddComponent<CapsuleCollider>();
                    drum.direction=2;drum.radius=.793f;drum.height=2.743f;
                }
                yield return 0;
                var tail=Put("Tail",new Vector3(3.95f,1.46f,-10.78f));
                tail.localRotation=Quaternion.Euler(0,-21,-26);
                Block(tail,new Vector3(0,0,-1.912f),new Vector3(1.71f,1.65f,4.141f));
                Block(tail,new Vector3(0,2.048f,-3.292f),new Vector3(.32f,3.147f,1.336f));
                if(server)yield break;
                yield return 0;
                Put("Case",new Vector3(-12.71f,1.646f,-5.881f));
                Put("Case",new Vector3(1.06f,1.703f,-2.724f));
                Put("Case",new Vector3(-13.4f,7.173f,7.174f));
                fine=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(true),r=>r.name.EndsWith("Trim",System.StringComparison.Ordinal));
            }
            internal void Show(float distance)
            {
                bool detailed=distance<(near?59*59:52*52);
                if(detailed==near)return;
                near=detailed;
                foreach(var r in fine)r.enabled=near;
            }
            internal void Remove(){building?.Dispose();RemoveWatchPart(root);}
        }
    }
}
