using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Course geometry is local to a specific launch and retired with the radio link.
        sealed partial class PilotStage
        {
            internal readonly Transform room;
            internal readonly int course,option;
            readonly Transform[] signals=new Transform[3],beads=new Transform[3],pennants=new Transform[3];
            readonly Transform barge,visitor;
            readonly Transform[] locks=new Transform[6];
            readonly Material panes,hemp,trail;
            readonly LineRenderer tow,foam;
            readonly Vector3 origin;
            Transform borrowed;
            internal Transform hull;
            Vector3 priorScale;
            internal void Bind(Transform vessel)
            {
                hull=vessel;priorScale=vessel.localScale;
                if(course==3)vessel.localScale=priorScale*.293f;
            }
            int moored;
            internal bool Same(Channel route)=>course==route.course && option==route.option && origin==route.home &&
                (course!=5 || bill==route.manifest) && (course is not (5 or 6) || room.rotation==route.Frame);
            internal PilotStage(Channel r,Transform parent)
            {
                course=r.course;option=r.option;origin=r.home;
                room=NewPart("Pilot station",parent,Vector3.zero);
                room.SetPositionAndRotation(origin,r.Frame);
                for(int i=0;i<3;i++)
                {
                    var center=r.Gate(i);
                    var buoy=signals[i]=NewPart("Approach "+(i+1),room,center);
                    if(course==3)
                    {
                        FoundryPart("OspreyTube",buoy,Vector3.zero);
                        var wheel=beads[i]=NewPart("Signal",buoy,new Vector3(0,-.81f,-1.46f));
                        for(int k=0;k<=r.Code(i);k++)
                        {
                            var dot=FoundryPart("StormbirdFloat",wheel,new Vector3((k-.5f*r.Code(i))*.318f,0,0));
                            dot.localScale=Vector3.one*.74f;
                        }
                        for(int side=0;side<=1;side++)
                        {
                            var door=locks[i*2+side]=NewPart("Valve",buoy,Vector3.forward*.92f);
                            door.localScale=new Vector3(side==0?-1:1,1,1);
                            FoundryPart("CinchLock",door,Vector3.zero);
                        }
                        if(i==2)FoundryPart("GuillemotJar",wheel,Vector3.forward*.89f-Vector3.up*.21f);
                        continue;
                    }
                    for(int side=-1;side<=1;side+=2)
                    {
                        var location=new Vector3(side*(r.Width+.349f),0,0);
                        var post=FoundryPart("OspreyMark",buoy,location);
                        if(side==1)pennants[i]=post;
                        if(course is 2 or 4)
                        {
                            var wall=FoundryPart("OspreyStack",room,center+location+side*Vector3.right*1.21f);
                            wall.Rotate(0,side*79+i*43,0);
                            wall.localScale=new Vector3(1,course==4 && r.option==0?1.76f:.91f,1);
                            TintStudy(wall,21);
                        }
                    }
                    if(course==4)
                    {
                        beads[i]=FoundryPart("OspreyMark",room,center);
                        if(option<2)
                        {
                            var rock=FoundryPart("CinchWall",room,center+new Vector3(option==0?3.27f:-3.27f,option==0?4.42f:-.56f,0));
                            rock.localScale=new Vector3(1,.59f,.75f);TintStudy(rock,21);
                        }
                    }
                }
                if(course==1)
                {
                    trail=ThreadColor(new Color(.64f,.958f,1,1.74f));
                    foam=FineLine(room,trail,.52f,48);
                }
                if(course==2)
                {
                    barge=NewPart("Floating conservatory",room,Vector3.zero);
                    FoundryPart("OspreyBarge",barge,Vector3.zero);
                    var glass=FoundryPart("OspreyGlass",barge,Vector3.zero);
                    panes=new Material(Resources.Load<Shader>("Haven/Glazing"));
                    var finish=new MaterialPropertyBlock();finish.SetFloat("_DryGlass",2);
                    foreach(var part in glass.GetComponentsInChildren<MeshRenderer>()){part.sharedMaterial=panes;part.SetPropertyBlock(finish);}
                    for(int j=0;j<5;j++)
                    {
                        var garden=FoundryPart(j%2==0?"PipitCrown":"CormorantKelp",barge,new Vector3(.357f*Mathf.Sin(j*5),.51f,-1.211f+.571f*j));
                        garden.localScale=Vector3.one*(j%2==0?.836f:.748f);
                        TintStudy(garden,j%2==0?33:37);
                    }
                    if(option==1)FoundryPart("OspreyMast",barge,new Vector3(-.914f,1.287f,-2.037f));
                    if(option==2)FoundryPart("GuillemotSled",barge,new Vector3(.566f,.443f,-1.946f)).localScale=Vector3.one*.583f;
                    hemp=ThreadColor(new Color(.94f,.732f,.282f,1.73f));
                    tow=FineLine(room,hemp,.168f,13);
                }
                if(course==4)visitor=Haven(option==0?"Corsair":option==1?"Icebow":"Survey",room,Vector3.zero);
                if(course==5)RigRelay(r);
            }
            internal void Release()
            {
                if(hull)
                {
                    if(course==3)hull.localScale=priorScale;
                    if(course==5)hull.gameObject.SetActive(true);
                }
                RemoveWatchPart(room);
                if(panes)Destroy(panes);
                if(hemp)Destroy(hemp);
                if(trail)Destroy(trail);
                if(banks)Destroy(banks);
                if(whitecaps)Destroy(whitecaps);
                if(binding)Destroy(binding);
            }
            internal void Sample(Launch launch,HarborLog h,Transform ship)
            {
                var r=launch.test;
                for(int j=0;j<3;j++)
                {
                    var mark=signals[j];
                    if(course==3)
                    {
                        beads[j].gameObject.SetActive(j>=r.gate);
                        for(int k=0;k<=1;k++)
                        {
                            var leaf=locks[2*j+k];
                            var target=Vector3.forward*.92f+(k==0?-1:1)*(j<r.gate?1.78f:0)*Vector3.right;
                            leaf.localPosition=Vector3.MoveTowards(leaf.localPosition,target,Time.deltaTime*4.1f);
                        }
                        continue;
                    }
                    var p=mark.position;
                    p.y=WaterHeightSampler.Sample(p).height;
                    mark.position=p;
                    mark.localRotation=Quaternion.Euler(1.21f*Mathf.Cos(r.timer),0,2.43f*Mathf.Sin(r.timer+j));
                    pennants[j].localScale=Vector3.one*(j<r.gate?.52f:j==r.gate?1.52f:.91f);
                    if(course==4)
                    {
                        beads[j].localPosition=r.Buoy(j);
                        beads[j].gameObject.SetActive(j<r.gate && j>=r.leg);
                    }
                }
                if(course==1)
                {
                    for(int j=0;j<48;j++)
                    {
                        var note=r.Gate(j/16);
                        note.x+=((j%16)-7.5f)*.67f;
                        note.z+=.462f*Mathf.Sin(r.timer*2.11f+j*.27f);
                        note.y=WaterHeightSampler.Sample(r.World(note)).height-r.home.y+.087f;
                        foam.SetPosition(j,note);
                    }
                }
                if(barge)
                {
                    var spot=r.World(r.barge);
                    var wave=WaterHeightSampler.Sample(spot);spot.y=wave.height;
                    barge.SetPositionAndRotation(spot,Quaternion.LookRotation(r.Frame*r.heading,wave.normal)*Quaternion.Euler(0,0,option==2?-6:0));
                    Vector3 bow=barge.TransformPoint(new Vector3(.57f*r.hitch,.576f,2.973f));
                    Vector3 stern=ship.TransformPoint(new Vector3(0,.564f,2.027f));
                    for(int i=0;i<13;i++)
                    {
                        float t=i/12f;
                        tow.SetPosition(i,r.Spot(Vector3.Lerp(bow,stern,t)-Vector3.up*(.316f*Mathf.Sin(t*Mathf.PI))));
                    }
                }
                if(visitor)
                {
                    var spot=r.World(r.guest);
                    spot.y=WaterHeightSampler.Sample(spot).height-.081f;
                    visitor.SetPositionAndRotation(spot,r.Frame*Quaternion.Euler(0,180+r.visitorYaw,0));
                }
                if(course!=5)return;
                int hull=r.Boat(h.Pilot);
                if(hull is <1 or >5)return;
                ship.gameObject.SetActive(hull==r.first);
                if(hull!=moored)
                {
                    RemoveWatchPart(borrowed);borrowed=null;moored=hull;
                    if(hull!=r.first)borrowed=Haven(HarborLog.fleetNames[hull-1],room,Vector3.zero);
                }
                if(borrowed)borrowed.SetPositionAndRotation(ship.position,ship.rotation);
                SampleRelay(r,ship,hull);
            }
        }
        readonly System.Collections.Generic.Dictionary<int,PilotStage> trialsAtSea=new();
        readonly System.Collections.Generic.List<int> endedTrials=new();
        void TrimTrials()
        {
            // DrawTrial is no longer reached when a guest leaves or the
            // ship model disappears. Retire its private course as well.
            if(trialsAtSea.Count==0)return;
            endedTrials.Clear();
            foreach(var pair in trialsAtSea)
                if(!ViewingHarbor || !pair.Value.hull || !berths.TryGetValue(pair.Key,out var card) ||
                    !card.pilot || !launches.TryGetValue(pair.Key,out var launch) || launch.test==null)
                    endedTrials.Add(pair.Key);
            foreach(int id in endedTrials)
            {
                trialsAtSea[id].Release();
                trialsAtSea.Remove(id);
            }
        }
        void EndTrials()
        {
            foreach(var stage in trialsAtSea.Values)stage.Release();
            trialsAtSea.Clear();endedTrials.Clear();
        }
        void DrawTrial(Berth b,Launch launch,Transform ship)
        {
            var r=launch?.test;
            bool live=!Race && r is {course:>=1 and <=6};
            if(trialsAtSea.TryGetValue(b.id,out var old) && (!live || old.hull!=ship || !old.Same(r)))
            {
                old.Release();trialsAtSea.Remove(b.id);old=null;
            }
            if(!live)return;
            if(old==null)
            {
                trialsAtSea[b.id]=old=new PilotStage(r,transform);
                old.Bind(ship);
            }
            old.Sample(launch,b.book,ship);
        }
        static string Instructions(Channel r)
        {
            if(r.course==5)return r.RelayNote();
            if(r.course==6)
            {
                if(r.foul)return (r.error==8?"Missed the gate":"Channel limit reached")+"   ·   K   Recall";
                if(r.done)return $"Fuel {r.Used}   ·   Predicted {r.Forecast}   ·   {r.Used-r.Forecast:+0;-0;0}   ·   K   Moor";
                int leg=Mathf.Clamp(r.gate,0,2);
                return $"{leg+1}/3   {SignalTable.Lanes[r.Part(leg)]}   ·   Shelter {SignalTable.Lanes[SignalTable.Digit(r.lee,leg)]}   ·   Fuel {Mathf.RoundToInt(r.fuel)} / {r.Forecast}   ·   K   Recall";
            }
            if(r.done)return $"Passage complete   ·   {r.timer:0.0} s   ·   K   Moor";
            if(r.foul)return (r.error switch{1=>"Tow or course limit exceeded",2=>"Missed the turn",3=>"Rock contact",_=>"Missed the lock"})+"   ·   K   Moor and retry";
            if(r.error==7)return r.option==0?"Low overhang   ·   Keep left":"Shallow ledge   ·   Keep right";
            if(r.error==6)return "B   Brake below 1.2 m/s, then press E again.    K   Recall";
            if(r.error==9)return r.course==3?"Center the tube at the valve. Q sets signal, E opens.    K   Recall":
                "Steer between the posts before setting a buoy.    E   Set    K   Recall";
            string act=r.course switch
            {
                1=>"Cross the foam at an angle   ·   "+(r.rush>0?"Riding   ·   B   Brake":"Turn through the crest"),
                2=>"Q / R   Tow eye   "+(r.hitch<0?"Port":r.hitch>0?"Starboard":"Centre")+"    E   Drogue "+(r.drogue?"out":"in"),
                3=>"Ctrl / Space  Depth    B  Brake    Q  Signal "+(r.symbol+1)+"    E  "+(r.error==5?"Try again":"Open"),
                4=>r.gate>r.leg?"Stand clear of the marked turn":"E   Set buoy in channel",
                _=>"E   Moor at low speed   ·   Manifest "+r.manifest.ToString("0000")
            };
            return r.gate+"/3   ·   "+act+"    K   Recall";
        }
        void WakeSheet(PilotBook pages)
        {
            if(!ledgerOpen || pages.trace==null || pages.trace.Length<2)return;
            StopViewing();inspection=new SurveyDrawing().Wake(pages.trace);
            observing=9;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text="Wake trace   /   Red turns   ·   Blue crests";
            ledger.Q<Button>("leave-pool").text="Back to courses";
            var pane=ledger.Q<Image>("basin");
            pane.scaleMode=ScaleMode.ScaleToFit;pane.image=inspection;
        }
    }
}
