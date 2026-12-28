using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            readonly Transform[] grilles=new Transform[3],neighbors=new Transform[3],tokens=new Transform[3];
            readonly Transform[] veil=new Transform[3],houses=new Transform[3],seals=new Transform[3];
            readonly Transform[] crossStreets=new Transform[6],streetLights=new Transform[3],streetMarks=new Transform[3];
            readonly Transform[] streetClues=new Transform[18];
            Transform sideStreet,relicShelf,plinth;
            Transform cityWitness,lastSkiff;
            Light trailLamp;
            bool encrusted;
            Vector2 boots,footSpeed;
            float streetBob,streetLook;
            int streetLeg,streetRevision,streetPlan=-1;
            static readonly string[] KeepsakeClues={
                "TernFloat","CormorantKelp","GuillemotWinch","VesperTile","GuillemotJar","WindwatchClock","GalleyLid","SluiceBasket","DovecoteKey",
                "WayfarerSkiff","DovecoteSeeds","TrestleBellhouse","DovecoteChart","SepiaSlate","MatchbookBell","TrestleCover","CalderaStove","DovecoteChart"
            };
            internal bool WalkingCity { get; private set; }
            static float Junction(int n)=>(n-1)*4.6f;
            int NearStreet=>Mathf.Clamp(Mathf.RoundToInt(boots.x/4.6f)+1,0,2);
            static bool ReachArch(Vector2 p,int street)=>Mathf.Abs(p.x-Junction(street))<.868f && p.y> -2.431f && p.y<-.44f;
            internal static float SideStreet(PackRun r,int street,int side)=>r.WestFirst(street)==(side==0)?1.87f:4.98f;
            const float Parade=-1.837f;
            static bool OnStreet(PackRun r,Vector2 at)
            {
                if(at.y< -3.08f || at.y>7.38f)return false;
                if(at.y<=Parade)return Mathf.Abs(at.x)<=5.99f;
                float local=at.x-Junction(r.first);
                if(Mathf.Abs(local)<=.647f)return true;
                if(Mathf.Abs(local)>1.65f)return false;
                return Mathf.Abs(at.y-SideStreet(r,r.first,local<0?0:1))<=.523f;
            }
            // The owner may change gates while another player is behind one.
            // Put that observer on the same quay rather than in a closed grille.
            internal static Vector2 AdvanceStreet(PackRun r,Vector2 at,Vector2 stride)
            {
                if(!OnStreet(r,at))at=new Vector2(Mathf.Clamp(at.x,-5.99f,5.99f),-2.13f);
                var parts=Mathf.Max(1,Mathf.CeilToInt(stride.magnitude/.087f));
                stride/=parts;
                for(int n=0;n<parts;n++)
                {
                    var sideways=new Vector2(at.x+stride.x,at.y);
                    if(OnStreet(r,sideways))at=sideways;
                    var along=new Vector2(at.x,at.y+stride.y);
                    if(OnStreet(r,along))at=along;
                }
                return at;
            }
            internal static bool StreetSpot(PackRun r,int key,Vector2 at)
            {
                if(r.done || r.phase>=2 || key==3)return true;
                float x=at.x-Junction(r.first);
                if(r.Meeting)
                {
                    if(key==4)return true;
                    if(key==1)return r.plan>1 && at.y>=6.24f && Mathf.Abs(x)<.67f;
                    return (key==0?x<-.91f:x>.91f) && Mathf.Abs(at.y-SideStreet(r,r.first,key==0?0:1))<.57f;
                }
                if(r.phase==1 && key==4)return r.second==1 && at.y>.58f && Mathf.Abs(x)<1.79f;
                return ReachArch(at,key==4?1:key);
            }
            internal bool CityReach(PackRun r,int key)
            {
                return !WalkingCity || StreetSpot(r,key,boots);
            }
            internal string StreetGuide(PackRun r)
            {
                if(r.done || r.phase>1)return r.Guide();
                if(r.Meeting)
                {
                    if(r.plan>1)
                    {
                        if(CityReach(r,1))return "At the landing   ·   "+r.TrailTask+" for "+r.Resident;
                        return Mathf.Abs(boots.x-Junction(r.first))>.64f?"Return to the centre, then head to the far lamp.":"Go forward to the far lamp for "+r.Resident+".";
                    }
                    if(CityReach(r,0) || CityReach(r,2))return r.FindStreet();
                    if(Mathf.Abs(boots.y-1.87f)<.48f || Mathf.Abs(boots.y-4.98f)<.48f)
                        return ((boots.y<3)==r.WestFirst(r.first)?"Turn left for ":"Turn right for ")+r.Resident+"’s clue.";
                    return (boots.y>4.98f?"Back to the lamps. ":"Follow the lamps. ")+(r.WestFirst(r.first)?"Left first, then right.":"Right first, then left.");
                }
                if(boots.y>Parade)
                    return r.phase==0?"Cross tide here, or back up to the quay.":r.second==0?"Rewind to leave a keepsake.":
                        boots.y>.58f?"Find "+r.Resident+" to follow the two clues.":"Swim through the arch to the lantern.";
                if(ReachArch(boots,NearStreet))return PackRun.StreetName(NearStreet)+"   ·   "+r.FindStreet();
                int need=r.phase==0 && r.second==0?1:r.first;
                float dx=Junction(need)-boots.x;
                string move=Mathf.Abs(dx)<.84f?"Go forward":dx>0?"Follow the quay right":"Follow the quay left";
                return move+" to "+PackRun.StreetName(need)+"   ·   Approach the lamps";
            }
            internal void Street(PackRun run,bool enabled)
            {
                if(game!=3)return;
                WalkingCity=enabled && !run.done && run.phase<2;
                spin=0;
                streetLeg=run.leg;
                boots=new Vector2(0,-2.783f);
                streetBob=streetLook=0;
                footSpeed=Vector2.zero;
            }
            internal void ReadStreet(PackRun r,float dt)
            {
                if(game!=3)return;
                if(r.done || r.phase>=2 || streetLeg!=r.leg)
                {
                    if(WalkingCity)Street(r,false);
                    streetLeg=r.leg;
                    return;
                }
                var keyboard=Application.isFocused?Keyboard.current:null;
                if(keyboard?.oKey.wasPressedThisFrame==true)Street(r,!WalkingCity);
                if(!WalkingCity || keyboard==null)return;
                var input=new Vector2((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed?1:0)-
                    (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed?1:0),
                    (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed?1:0)-
                    (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed?1:0));
                Wander(r,input,dt);
            }
            internal void Wander(PackRun r,Vector2 axis,float dt)
            {
                if(!WalkingCity || r.phase>1 || r.done)return;
                dt=Mathf.Clamp(dt,0,.1f);
                footSpeed=Vector2.MoveTowards(footSpeed,Vector2.ClampMagnitude(axis,1)*(r.phase==1?2.13f:2.576f),dt*(r.phase==1?6.19f:13.03f));
                var next=AdvanceStreet(r,boots,footSpeed*dt);
                streetBob+=(next-boots).magnitude*6.56f;
                streetLook=Mathf.Lerp(streetLook,footSpeed.x*.661f,1-Mathf.Exp(-dt*5));
                boots=next;
            }

            // The main street runs through the operating arch. The two
            // side lanes fall between the houses and end at a workbench.
            void BuildLanes(Transform at,int street,Transform mist)
            {
                for(int j=0;j<3;j++)
                {
                    Fit("DovecoteQuay",at,Vector3.forward*(1.586f+3.269f*j));
                    for(int side=-1;side<=1;side+=2)
                    {
                        var door=new Vector3(1.53f*side,0,.44f+3.1f*j);
                        Fit("CirrusHome",at,door,.827f+.05f*((j+street)%2),-side*9);
                        if(street==2 && j>0)
                            Fit("TrestleCover",at,door+new Vector3(-side*.596f,1.385f,.02f),.843f,90);
                        var plant=Fit(j==0?"NacreFan":"CormorantKelp",mist,door+new Vector3(-side*.712f,0,.42f),.566f,39*side);
                        TintStudy(plant,j==0?33:37);
                    }
                }
                for(int side=0;side<2;side++)
                {
                    var stall=crossStreets[street*2+side]=NewPart(side==0?"West lane":"East lane",at,Vector3.zero);
                    Fit("WindwatchBase",stall,Vector3.down*.599f,1.16f);
                    Fit("VesperTile",stall,Vector3.down*.067f,1.082f);
                    var marker=Fit("TrestleBellhouse",stall,new Vector3(side==0?-.355f:.355f,-.599f,.386f),1.172f);
                    marker.localRotation=Quaternion.Euler(0,side==0?71:-71,0);
                }
                var destination=streetLights[street]=NewPart("Far landing",at,new Vector3(0,0,8.09f));
                if(street==0)Fit("WayfarerSkiff",destination,Vector3.up*.089f,1.85f,74);
                if(street==1)Fit("TrestleBellhouse",destination,Vector3.zero,2.29f);
                if(street==2)
                {
                    Fit("TrestleStall",destination,Vector3.zero);
                    Fit("TrestleCover",destination,Vector3.up*1.359f);
                }
                for(int i=-1;i<=1;i+=2)Fit("CirrusHome",at,new Vector3(1.59f*i,0,8.922f),.827f,i*17);
            }
            // Reuse actual foundry props, fitting each one's authored bounds
            // once. Instruments stay upright and never sink through the tile.
            Transform StreetClue(int index)
            {
                if(streetClues[index])return streetClues[index];
                var shelf=streetClues[index]=NewPart("Resident evidence",hero,Vector3.zero);
                var specimen=Fit(KeepsakeClues[index],shelf,Vector3.zero);
                var extents=new Bounds();
                bool firstPoint=true;
                foreach(var renderer in specimen.GetComponentsInChildren<MeshRenderer>())
                {
                    var b=renderer.localBounds;
                    var local=shelf.worldToLocalMatrix*renderer.localToWorldMatrix;
                    for(int n=0;n<8;n++)
                    {
                        var q=new Vector3((n&1)==0?b.min.x:b.max.x,(n&2)==0?b.min.y:b.max.y,(n&4)==0?b.min.z:b.max.z);
                        q=local.MultiplyPoint3x4(q);
                        if(firstPoint){extents=new Bounds(q,Vector3.zero);firstPoint=false;}
                        else extents.Encapsulate(q);
                    }
                }
                specimen.localPosition=new Vector3(-extents.center.x,-extents.min.y,-extents.center.z);
                float width=Mathf.Max(extents.size.x,Mathf.Max(extents.size.y,extents.size.z));
                shelf.localScale=Vector3.one*(.494f/Mathf.Max(.01f,width));
                return shelf;
            }
            void ShowLanes(PackRun r,bool archive,float t)
            {
                int order=r.WestFirst(0)?1:0;
                if(order!=streetPlan)
                {
                    streetPlan=order;
                    for(int n=0;n<6;n++)crossStreets[n].localPosition=new Vector3(n%2==0?-1.581f:1.581f,
                        .599f,SideStreet(r,n/2,n%2)+.587f);
                }
                int area=r.FutureSeen/3;
                float x=Junction(area);
                bool search=r.phase==1 && r.second==1 && !archive;
                bool evidence=archive && r.StreetAccount!=0;
                int left=r.FutureSeen,right=left+9;
                for(int j=0;j<streetClues.Length;j++)
                {
                    bool live=search && (j==left || j==right) || evidence && j==(r.StreetAccount==1?left:right);
                    if(!live){if(streetClues[j])streetClues[j].gameObject.SetActive(false);continue;}
                    var clue=StreetClue(j);
                    clue.gameObject.SetActive(true);
                    int side=j<9?0:1;
                    clue.localPosition=archive?relicShelf.localPosition+new Vector3(.632f,.282f,.091f):
                        new Vector3(x,0,0)+crossStreets[2*area+side].localPosition+Vector3.up*.204f;
                    clue.localRotation=Quaternion.Euler(0,(side==0?34:-34)+Mathf.Sin(t*.861f)*5,0);
                }
                for(int j=0;j<3;j++)
                {
                    var ring=streetMarks[j];
                    bool active=search && (r.plan==0?j==0:r.plan==1?j>0:j==0);
                    ring.gameObject.SetActive(active);
                    if(!active)continue;
                    var point=j==0?new Vector3(x,0,r.plan==0?1.06f:6.98f):
                        new Vector3(x+(j==1?-1.19f:1.19f),0,SideStreet(r,area,j-1));
                    ring.localPosition=point+Vector3.up*(.098f+.031f*Mathf.Sin(t*3));
                    ring.localRotation=Quaternion.Euler(0,t*42,0);
                }
                // A resident's position in the dry city matches their trail
                // in the ruins. The original ferrymen stay at their gates.
                cityWitness.gameObject.SetActive(!archive && shift<.53f && r.second==1);
                cityWitness.localPosition=new Vector3(x+(r.third==1?-1.03f:1.03f),.01f,1.15f);
                cityWitness.localRotation=Quaternion.Euler(0,r.third==1?33:-33,0);
                trailLamp.enabled=search;
                if(search)
                {
                    int target=r.plan==1?((boots.y<3.54f)==r.WestFirst(area)?1:2):0;
                    trailLamp.transform.localPosition=streetMarks[target].localPosition+Vector3.up*.946f;
                }
            }
            void BuildCity(PackRun run)
            {
                Sea(-.68f);
                streetLeg=run.leg;
                streetRevision=run.version;
                shift=run.phase==0 && !run.done?0:1;
                sideStreet=NewPart("The last night",blocks,Vector3.zero);
                for(int j=0;j<3;j++)
                {
                    var pos=new Vector3(Junction(j),0,0);
                    var at=halls[j]=NewPart(PackRun.StreetName(j),blocks,pos);
                    Fit("DovecoteQuay",at,Vector3.back*1.683f);
                    Fit("DovecoteArch",at,Vector3.back*.493f);
                    grilles[j]=Fit("DovecoteGrille",at,Vector3.back*.468f);
                    houses[j]=NewPart("Street",at,new Vector3(0,-.337f,10.984f));
                    var home=houses[j];
                    Fit("WayfarerIsland",home,Vector3.down*.541f,3.238f);
                    Fit("CirrusTower",home,Vector3.up*.339f,j==1?1.328f:.927f);
                    for(int side=-1;side<=1;side+=2)
                    {
                        Fit("CirrusHome",home,new Vector3(side*1.471f,.341f,.11f*j-.557f),.884f,side*25);
                        Fit("CirrusHome",home,new Vector3(side*1.127f,.593f,1.651f),1.022f,side*38);
                    }
                    var mist=veil[j]=NewPart("The drowned years",at,Vector3.zero);
                    BuildLanes(at,j,mist);
                    for(int n=0;n<7;n++)
                    {
                        int dir=n%2==0?1:-1;
                        var basePoint=new Vector3(dir*(.976f+n*.137f),-.069f,-.421f-.113f*n);
                        var fan=Fit(n%3==0?"NacreFan":"CormorantKelp",mist,basePoint,.452f+.46f*Mathf.Sin(n*1.6f)*.634f,24*n);
                        TintStudy(fan,n%3==0?33:37);
                    }
                    var keeper=neighbors[j]=NewPart("Last ferryman",sideStreet,pos+new Vector3(-1.55f,0,-1.17f));
                    keeper.localScale=Vector3.one*.613f;
                    FoundryPart("StillwaterKeeper",keeper,Vector3.zero);
                    FoundryPart("StillwaterHelmet",keeper,Vector3.up*1.47f);
                    seals[j]=Fit("ChorusRipple",at,new Vector3(0,.076f,-1.157f),.693f);
                    TintStudy(seals[j],40);
                }
                for(int j=0;j<3;j++)
                {
                    streetMarks[j]=Fit("ChorusRipple",hero,Vector3.zero,.792f);
                    TintStudy(streetMarks[j],40);
                }
                cityWitness=NewPart("Keeper of the trail",sideStreet,Vector3.zero);
                cityWitness.localScale=Vector3.one*.769f;
                FoundryPart("StillwaterKeeper",cityWitness,Vector3.zero);
                FoundryPart("StillwaterHelmet",cityWitness,Vector3.up*1.47f);
                trailLamp=NewPart("Lantern on the tide",hero,Vector3.zero).gameObject.AddComponent<Light>();
                trailLamp.intensity=5.21f;trailLamp.range=2.74f;trailLamp.color=new Color(1,.71f,.316f);
                lastSkiff=Fit("WayfarerSkiff",sideStreet,new Vector3(-3.612f,-.68f,-4.946f),1.175f,66);
                Fit("TrestleStall",sideStreet,new Vector3(6.214f,-.033f,-1.277f),.554f,-21);
                Fit("TrestleBellhouse",sideStreet,new Vector3(1.603f,.008f,-1.18f),1.442f);
                for(int step=0;step<7;step++)
                {
                    float x=(step-3)*3.376f;
                    var pier=new Vector3(x,-.767f,15.4f+Mathf.Sin(step*.962f));
                    Fit("WayfarerIsland",blocks,pier,3.351f,step*81);
                    Fit("CirrusHome",blocks,pier+Vector3.up*.306f,.852f+.526f*(step%3),step*64);
                }
                relicShelf=NewPart("Behind the bell",hero,Vector3.zero);
                Fit("WindwatchBase",relicShelf,Vector3.down*.464f);
                plinth=Fit("VesperTile",relicShelf,Vector3.down*.043f,1.41f);
                tokens[0]=Fit("DovecoteChart",relicShelf,Vector3.up*.321f,1.13f,16);
                tokens[1]=Fit("DovecoteSeeds",relicShelf,Vector3.up*.302f,.962f,-22);
                tokens[2]=Fit("DovecoteKey",relicShelf,Vector3.up*.304f,1.216f,48);
                lamp=NewPart("Niche lamp",relicShelf,new Vector3(-.591f,.764f,-.49f)).gameObject.AddComponent<Light>();
                lamp.intensity=3.64f;lamp.color=new Color(.981f,.603f,.324f);lamp.range=2.38f;
            }
            void ShowCity(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                bool archive=r.phase>=2 || r.done;
                if(archive && WalkingCity)Street(r,false);
                if(WalkingCity)boots=AdvanceStreet(r,boots,Vector2.zero);
                int page=r.FutureSeen;
                int protectedStreet=page/3;
                int token=page%3;
                float rate=dt==0?1:1-Mathf.Exp(-dt*4.929f);
                float flooded=r.FerryOpen || r.phase==0 && !r.done?0:1;
                shift=Mathf.Lerp(shift,flooded,rate);
                // Once the street opens, the overhead camera is submerged too.
                // The old surface plane covered the clues and the far landing.
                bool below=!r.FerryOpen && (WalkingCity || archive || r.Meeting);
                filter.localPosition=Vector3.up*Mathf.Lerp(-.68f,below?3.87f:1.628f,shift);
                filter.gameObject.SetActive(!below || shift<.63f);
                sideStreet.gameObject.SetActive(shift<.53f);
                if(encrusted!=(shift>.51f))
                {
                    encrusted=shift>.51f;
                    foreach(var street in halls)TintStudy(street,encrusted?44:3);
                    foreach(var seal in seals)TintStudy(seal,40);
                }
                sky.SetFloat("_Salt",shift<.52f?1:below?0:2);
                keyLight.intensity=Mathf.Lerp(64,24,shift);
                rimLight.intensity=Mathf.Lerp(26,57,shift);
                if(streetRevision!=r.version)
                {
                    if(streetRevision+1==r.version)
                        BelowTheSurface.Player.DiveAudio.Play(archive?"Bell":r.phase==1?"KeelKnock":"LiftRatchet",.183f);
                    streetRevision=r.version;
                    spin=0;
                }
                for(int i=0;i<3;i++)
                {
                    bool selected=i==protectedStreet;
                    float sink=selected?0:shift;
                    grilles[i].localPosition=Vector3.Lerp(grilles[i].localPosition,new Vector3(0,selected?-2.117f:0,-.468f),rate);
                    houses[i].localRotation=Quaternion.Euler(sink*9,0,(i==1?-13:14)*sink);
                    houses[i].localPosition=new Vector3(0,-.337f-sink*1.32f,10.984f);
                    veil[i].gameObject.SetActive(shift>.392f);
                    neighbors[i].localRotation=Quaternion.Euler(0,13+17*Mathf.Sin(.531f*t+i),0);
                    seals[i].gameObject.SetActive(selected && !archive);
                    seals[i].localRotation=Quaternion.Euler(0,t*34,0);
                    tokens[i].gameObject.SetActive(i==token);
                }
                relicShelf.gameObject.SetActive(!r.FerryOpen && (r.second==1 || archive));
                relicShelf.localPosition=archive?new Vector3(Junction(protectedStreet),.512f,-1.46f):new Vector3(.692f,.488f,-.932f);
                ShowLanes(r,archive,t);
                if(r.FerryOpen)
                {
                    var ride=r.BoatNight;
                    var pier=new Vector3(Junction(ride.pier),-.68f+.042f*Mathf.Sin(t*1.7f),-4.617f);
                    lastSkiff.localPosition=Vector3.Lerp(lastSkiff.localPosition,pier,rate);
                    lastSkiff.localRotation=Quaternion.Euler(0,81,1.5f*Mathf.Sin(t*1.3f));
                    lastSkiff.localScale=Vector3.one*1.673f;
                    for(int i=0;i<3;i++)
                    {
                        bool waiting=(ride.safe&(1<<i))==0 && ride.aboard!=i+1;
                        neighbors[i].gameObject.SetActive(waiting);
                        seals[i].gameObject.SetActive(waiting);
                    }
                    cityWitness.gameObject.SetActive(ride.aboard!=0);
                    cityWitness.localScale=Vector3.one*.566f;
                    cityWitness.localPosition=lastSkiff.localPosition+Vector3.up*.12f;
                    trailLamp.enabled=ride.aboard!=0;
                    if(ride.aboard!=0)trailLamp.transform.localPosition=new Vector3(Junction(r.FloodShelter(ride.aboard-1)),.86f,-1.67f);
                    focus=new Vector3(0,0,-2.412f);
                    eye=focus+new Vector3(0,8.87f,-11.86f);
                    return;
                }
                foreach(var dock in neighbors)if(!dock.gameObject.activeSelf)dock.gameObject.SetActive(true);
                cityWitness.localScale=Vector3.one*.769f;
                lastSkiff.localScale=Vector3.one*1.175f;
                lastSkiff.localPosition=new Vector3(-3.612f,-.68f,-4.946f);
                lastSkiff.localRotation=Quaternion.Euler(0,66,0);
                if(archive)
                {
                    focus=relicShelf.localPosition+Vector3.up*(token==1?.441f:.369f);
                    eye=focus+new Vector3(-.384f,1.174f,-1.116f);
                    if(r.StreetAccount!=0){focus+=Vector3.right*.267f;eye+=new Vector3(.471f,.183f,-.497f);}
                }
                else if(WalkingCity)
                {
                    float height=1.296f+.028f*Mathf.Sin(streetBob)+shift*(.21f+.097f*Mathf.Sin(t*1.739f));
                    eye=new Vector3(boots.x,height,boots.y-.451f);
                    focus=eye+new Vector3(streetLook,-.293f,1.865f);
                    float side=boots.x-Junction(r.first);
                    if(boots.y>.94f && Mathf.Abs(side)>.61f)
                    {
                        float lean=Mathf.SmoothStep(0,1,(Mathf.Abs(side)-.61f)*1.38f);
                        var desk=crossStreets[2*r.first+(side<0?0:1)].localPosition;
                        focus=Vector3.Lerp(focus,desk+new Vector3(Junction(r.first),.311f,0),lean);
                    }
                }
                else if(r.Meeting)
                {
                    focus=new Vector3(Junction(r.first),.487f,3.974f);
                    eye=focus+new Vector3(.027f,10.63f,-6.07f);
                }
                else
                {
                    eye=new Vector3(.891f+layout*.51f,4.881f,-12.51f);
                    focus=new Vector3(0,1.464f+shift*.542f,.627f);
                }
            }
        }
    }
}
