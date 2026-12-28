using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Live direction belongs to the berth, never to a saved PackRun. A
        // guest can operate only the studio's generic suit. Each original scene
        // gets a three-bit motion preset, independent of the editor's cut order.
        [System.Serializable] internal struct StageRole
        {
            internal const int Join=30,Stop=31,Change=32;
            public int actor,marks;
            [System.NonSerialized] internal Berth source;
            internal static bool Open(PackRun film)=>film is {game:8,done:false,Cutting:false,Sane:true};
            internal int Cue(int scene)=>actor>0 && scene is >=0 and <6?(marks>>(scene*3))&7:0;
            internal bool SetCue(PackRun film,Berth guest,int action)
            {
                if(!Open(film) || guest==null || guest.id<=0 || guest.dock<=0 || guest.id==guest.dock)return false;
                if(action==Join)
                {
                    if(actor!=0)return false;
                    actor=guest.id;source=guest;marks=0;
                }
                else if(action!=Change || actor!=guest.id || source!=guest)return false;
                int move=1+Cue(film.leg)%4, shift=3*film.leg;
                marks=(marks&~(7<<shift))|(move<<shift);
                return true;
            }
            internal bool Matches(int seat,Berth who)=>actor>0 && actor==seat && source!=null && source==who;
            internal static string Name(int cue)=>cue switch
            {
                1=>"Cross",2=>"Surface",3=>"Dive",4=>"Salute",_=>"Stand by"
            };
        }
        void ClearRole(Berth house)
        {
            house.stunt=default;
            house.revision++;house.packSerial++;
            nextHarbor=0;
        }
        void WithdrawRole(int id,Berth card)
        {
            foreach(var home in berths.Values)
                if(home.stunt.Matches(id,card))ClearRole(home);
        }
        bool OnSet(Berth house)=>house.pack is {game:8} &&
            peers.TryGetValue(house.stunt.actor,out var peer) && peer.Harbor.arrived &&
            house.stunt.Matches(house.stunt.actor,peer.Harbor.card) &&
            peer.Harbor.card.dock==house.id && !peer.Diver.Health.IsDead &&
            MarketDesk(peer.Harbor.card,peer.Diver,out var here) && here==house;

        bool askedToAct;
        void LeaveRole()
        {
            if(!askedToAct)return;
            askedToAct=false;
            if(school!=null && local!=null)Order(121,StageRole.Stop,8);
        }
        void StageChoice(bool change)
        {
            if(observing!=20 || !ledgerOpen || production==null ||
                !MarketDesk(OwnBerth,local,out var home) || home.id==MyBerth ||
                home.pack is not {game:8} film)return;
            bool acting=home.stunt.actor==MyBerth;
            if(acting && !change){askedToAct=true;LeaveRole();return;}
            if(!StageRole.Open(film) || change!=acting || !acting && home.stunt.actor!=0)return;
            askedToAct=true;
            Order(121,change?StageRole.Change:StageRole.Join,8,home.packSerial);
        }
        void BindRole(PackRun film,Berth home,bool owner)
        {
            int seat=home.stunt.actor;
            bool acting=seat==MyBerth && !owner,open=StageRole.Open(film);
            walkBar.style.display=acting || !owner && open && seat==0?UnityEngine.UIElements.DisplayStyle.Flex:
                UnityEngine.UIElements.DisplayStyle.None;
            walkBar.text=acting?"Leave cast":"Act live";
            swimBar.style.display=acting && open?UnityEngine.UIElements.DisplayStyle.Flex:
                UnityEngine.UIElements.DisplayStyle.None;
            swimBar.text="Cue · "+StageRole.Name(home.stunt.Cue(film.leg));
        }
        internal sealed partial class PackVista
        {
            StageRole direction;
            internal void LiveStunt(StageRole actor)=>direction=actor;
            Transform balcony,standIn,truck,stageLens;
            float screening=-1;
            int changedSet=-1;
            internal void SyncFilm(PackRun run,float now)
            {
                screening=run.HasReel && run.premiere>0?Mathf.Max(0,now-run.premiere):-1;
            }
            void BuildFilm()
            {
                // Reuse the articulated field-guide rigs, never a live player.
                Fauna();
                chromatophores=players[0].GetComponentsInChildren<MeshRenderer>();
                calf=Pod(.321f);
                calfBody=calf.GetComponent<MeshRenderer>();
                strand=Fit("ChorusStrand",space,new Vector3(0,-1.186f,.359f));
                TintStudy(strand,32);
                banks[0]=Fit("ChorusClam",space,new Vector3(.588f,-1.156f,.393f),1.406f,-31);
                for(int j=0;j<shoal.Length;j++)
                    shoal[j]=Fit("ChorusShoal",space,Vector3.zero,.667f+.137f*Mathf.Sin(j*1.68f));
                Fit("ShearTrack",hero,Vector3.zero);
                truck=Fit("ShearDolly",hero,new Vector3(0,.209f,0));
                stageLens=Fit("MartenLens",hero,new Vector3(0,1.326f,0),.831f,56);
                hero.localPosition=new Vector3(-1.276f,-1.512f,-1.376f);
                hero.localRotation=Quaternion.Euler(0,-24,0);
                standIn=NewPart("Stunt diver",space,Vector3.zero);
                standIn.localScale=Vector3.one*.379f;
                FoundryPart("StillwaterKeeper",standIn,Vector3.zero);
                FoundryPart("StillwaterHelmet",standIn,Vector3.up*1.47f);
                for(int i=0;i<3;i++)
                {
                    var set=halls[i]=NewPart("Location",space,Vector3.zero);
                    for(int j=0;j<5;j++)
                    {
                        float x=(j-2)*1.615f;
                        float z=2.576f+.752f*Mathf.Sin(j);
                        Vector3 p=new Vector3(x,SandLevel(x,z)-.036f,z);
                        if(j!=2)Outcrop(set,x,z,j%2==0?1.274f:.873f,53*j+21,i==1 || j==3);
                        if(i<2)
                        {
                            float size=(j==2?.474f:1.047f)+.183f*Mathf.Cos(j*4.68f);
                            var plant=Fit(i==0?"NacreFan":"CormorantKelp",set,p,size,47*j);
                            TintStudy(plant,i==0?33:37);
                        }
                        else if(j%2==0)Fit("VesperArch",set,p,.877f,21+11*j);
                        else Fit("WayfarerSkiff",set,p+Vector3.up*.067f,.562f,j*29);
                    }
                }
                balcony=NewPart("Harbor picture house",space,Vector3.zero);
                Fit("ShearHouse",balcony,Vector3.zero);
                for(int i=0;i<9;i++)
                    TintStudy(Fit("ShearSeat",balcony,new Vector3((i-4)*.502f,-1.335f,-.596f),.743f),52);
                balcony.gameObject.SetActive(false);
            }
            void PositionCurtain()
            {
                if(!balcony || !balcony.gameObject.activeSelf)return;
                // Align with the actual render target. Vertical FOV remains
                // fixed when a host changes screen aspect during a screening.
                balcony.SetPositionAndRotation(lens.transform.TransformPoint(Vector3.forward*3.19f),lens.transform.rotation);
                balcony.localScale=new Vector3(lens.aspect*.448f,1,1);
            }
            void StageShot(PackRun run,float t,bool framed,bool screeningFilm,float shotTime,int scene)
            {
                if(changedSet!=run.Backlot)
                {
                    changedSet=run.Backlot;
                    for(int i=0;i<3;i++)halls[i].gameObject.SetActive(i==changedSet);
                }
                balcony.gameObject.SetActive(screeningFilm);
                int cue=direction.Cue(scene);
                standIn.gameObject.SetActive(run.doubleAct!=0 || cue is >=1 and <=4);
                if(!framed)
                {
                    float x=.834f*Mathf.Sin(.81f*t);
                    truck.localPosition=new Vector3(x,.209f,0);
                    stageLens.localPosition=new Vector3(x,1.326f,0);
                    stageLens.localRotation=Quaternion.Euler(0,244-21*Mathf.Sin(.81f*t),0);
                }
                float u=Mathf.Clamp01(shotTime);
                if(cue is >=1 and <=4)
                {
                    float beat=Mathf.SmoothStep(0,1,u);
                    float bow=Mathf.Sin(Mathf.PI*beat);
                    float climb=cue==2?1:cue==3?-1:0;
                    float x=cue==4?-1.19f:.98f-2.24f*beat;
                    float y=-.81f+climb*(beat-.5f)*1.11f+.079f*bow;
                    float lean=cue==4?7+22*bow:-52+climb*28*bow;
                    standIn.localPosition=new Vector3(x,y,-.706f-.163f*bow);
                    standIn.localRotation=Quaternion.Euler(5,78+17*bow,lean);
                    return;
                }
                if(run.doubleAct==0)return;
                var motion=run.doubleAct==3?run.Gesture(u):Vector2.zero;
                float left=run.doubleAct==2?-1.481f:2.348f*(u-.5f);
                standIn.localPosition=new Vector3(left+.374f*motion.x,-.772f+.417f*motion.y+.088f*Mathf.Sin(t*2.52f),-.638f);
                standIn.localRotation=Quaternion.Euler(5,run.doubleAct==2?-57:-74,run.doubleAct==2?11:-56+motion.y*17);
            }
            // Every action, including skin motion and camera travel, samples
            // the same take-relative clock. Reordering or seeking the reel
            // keeps the original animal performance attached to that cut.
            void Film(PackRun r,float dt,out Vector3 eye,out Vector3 focus)
            {
                if(reelVersion!=r.version)
                {
                    reelVersion=r.version;
                    lastCut=-1;playhead=0;
                    Subtitle=null;
                }
                const float duration=3.7f;
                playhead=r.HasReel?Mathf.Min(r.Span*duration,screening>=0?screening:playhead+dt):
                    Mathf.Repeat(playhead+dt,duration);
                int n=r.HasReel?Mathf.Min(r.Span-1,Mathf.FloorToInt(playhead/duration)):r.Cutting?r.edit:r.leg;
                int code=r.HasReel || r.Cutting?r.Shot(n):-1;
                bool roll=code>=0,framed=roll || r.phase>0;
                int size=roll?code%3:r.first;
                int hour=roll?code/3%3:r.second;
                int move=roll?r.CameraMove(n):r.choice;
                int scene=roll?r.SceneId(n):n;
                float u=Mathf.Clamp01(playhead/duration-(r.HasReel?n:0));
                float t=(scene+u)*duration;
                if(r.HasReel && lastCut!=n)
                {
                    lastCut=n;
                    Subtitle=(n+1)+" / "+r.Span+"    "+r.EditedCaption(n);
                }
                StageShot(r,t,framed,r.HasReel,u,scene);
                if(r.HasReel && playhead>=duration*r.Span)
                    Subtitle=(r.SilverCut?"Silver shoal"+(r.trial?"":"   "+r.SilverPrints+"/9"):r.FestivalCut?"Festival cut":"End credits")+
                        "    ·    "+r.Genre+"    /    Screen again to replay.";
                hero.gameObject.SetActive(!framed);
                keyLight.color=hour==0?new Color(1,.58f,.3f):hour==1?new Color(.83f,.977f,1):new Color(1,.367f,.202f);
                keyLight.intensity=(hour==0?46:hour==1?84:34)*(r.FilmKind==1?.718f:1);
                rimLight.color=hour==2?new Color(.227f,.41f,1):new Color(.243f,.801f,1);
                rimLight.intensity=(hour==1?31:56)*(r.FilmKind==1?1.34f:1);
                sky.SetFloat("_Grade",hour-1);
                int body=2-r.FilmSubject;
                for(int i=0;i<3;i++)players[i].gameObject.SetActive(i==body);
                calf.gameObject.SetActive(body==2);
                strand.gameObject.SetActive(body!=2);
                banks[0].gameObject.SetActive(body==1);
                bool silver=framed && (roll?r.ShoalShot(n):r.ShoalTake(scene,move,r.third));
                for(int i=0;i<shoal.Length;i++)shoal[i].gameObject.SetActive(body==0 || silver);
                float beat=Mathf.SmoothStep(0,1,u);
                Vector3 close=body==2?WhaleTake(scene,t,beat):body==1?RayTake(scene,t,beat):MantleTake(scene,t,beat);
                var lead=players[body].localPosition;
                if(!framed)
                {
                    eye=new Vector3(-1.79f,.731f,-6.49f);
                    focus=Vector3.zero;
                    return;
                }
                if(roll)spin=0;
                focus=size==0?new Vector3(0,body==1?-.331f:.081f,0):size==1?
                    lead+Vector3.down*(body==2?.196f:.055f):close;
                if(silver)
                {
                    // Use scene time so the live preview, edit and screening
                    // show the same encounter after a director moves a shot.
                    for(int j=0;j<shoal.Length;j++)
                    {
                        var fish=shoal[j];
                        var at=SilverFish(r.FilmSubject,scene,j,u);
                        var heading=SilverFish(r.FilmSubject,scene,j,u+.002f)-at;
                        fish.localPosition=at;
                        fish.localRotation=Quaternion.LookRotation(heading);
                    }
                    float attention=Mathf.SmoothStep(0,1,Mathf.Sin(u*Mathf.PI));
                    focus=Vector3.Lerp(focus,shoal[4].localPosition,attention*(size==2?.57f:.26f));
                }
                var offset=size==0?new Vector3(1.9f,1.087f,-7.471f):size==1?new Vector3(1.391f,.414f,-4.87f):
                    new Vector3(-.25f,.467f,-3.194f);
                if(body==1)offset=Quaternion.Euler(21,0,0)*offset;
                float travel=2*beat-1;
                float yaw=move<3?(move-1)*17:move==6?travel*32:move==7?-travel*32:0;
                if(move==3 || move==4)offset*=1+(move==3?-1:1)*travel*.196f;
                if(move==5)offset=Quaternion.Euler(10+travel*13,0,0)*offset;
                if(move==8)offset+=new Vector3(1.746f*travel,-.784f,0);
                eye=focus+Quaternion.Euler(0,yaw,0)*offset;
            }
            internal static Vector3 SilverFish(int subject,int scene,int i,float u)
            {
                float lag=(i/3-1)*.074f;
                float t=u-lag;
                float side=i%3-1;
                float wave=Mathf.Sin(t*Mathf.PI);
                float x=3.11f*(t-.5f);
                float y=.12f*side+.052f*Mathf.Sin(t*7+i);
                float z=-.826f+.13f*side+lag;
                if(subject==0)
                {
                    // Swim under the calf, split at the gap, ride the fluke.
                    float rise=scene is 2 or 3?.844f*wave:.229f*wave;
                    return new Vector3(x,y-.683f+rise+(scene==4?.439f*side*wave:0),z-.17f*wave);
                }
                if(subject==1)
                {
                    // Dip for sand on the search and shell shots. The ray
                    // banks into the school on the return leg.
                    float dive=scene is 1 or 4?-.35f*wave:scene is 2 or 5?.775f*wave:.117f*wave;
                    return new Vector3(scene==3?-x:x,y-.494f+dive,z+.24f*wave);
                }
                float a=t*4.78f+i*.764f;
                float radius=.861f+.141f*side+(scene is 2 or 4?.541f*wave:0);
                return new Vector3(radius*Mathf.Sin(a),y+.337f*Mathf.Sin(2*a)-(scene==5?.394f*t:0),
                    .117f+radius*Mathf.Cos(a));
            }
            Vector3 WhaleTake(int scene,float t,float u)
            {
                var cow=players[2];
                float rise=Mathf.Sin(u*Mathf.PI);
                float split=scene==4?u:scene==5?1-u:0;
                float x=scene==2?.596f:u*1.688f-.844f;
                var lead=new Vector3(x-.539f*split,.154f*Mathf.Cos(t*.792f),.573f);
                cow.localPosition=lead;
                cow.localRotation=Quaternion.Euler(4*Mathf.Cos(t),112+(scene==2?33*rise:6*Mathf.Sin(t*.718f)),3*Mathf.Cos(t*.686f));
                calf.localPosition=lead+new Vector3(.248f+split*1.964f,-.555f+(scene==3?1.244f*rise:.064f*Mathf.Sin(t*1.272f)),-.914f);
                calf.localRotation=Quaternion.Euler(scene==3?-17*Mathf.Cos(u*Mathf.PI):3*Mathf.Sin(t),113+5*Mathf.Sin(t*1.11f),3);
                skin.SetVector("_Pose",new Vector4(14,t*2.315f,.018f,.84f));
                skin.SetVector("_Bend",new Vector4(.18f*Mathf.Sin(t*.711f),.051f*Mathf.Cos(t*.824f),.25f,1));
                calfStroke.SetVector("_Pose",new Vector4(14,t*3.127f+.603f,.018f,.713f));
                calfStroke.SetVector("_Bend",new Vector4(.183f*Mathf.Cos(t),.033f*Mathf.Sin(t),0,1));
                calfBody.SetPropertyBlock(calfStroke);
                return scene==2?lead-(cow.localRotation*Vector3.forward)*1.41f:calf.localPosition;
            }
            Vector3 RayTake(int scene,float t,float u)
            {
                var ray=players[1];
                float fan=scene==2?37:24;
                for(int i=0;i<4;i++)
                    jointed[10+i].localRotation=Quaternion.Euler(0,0,(i<2?1:-1)*fan*Mathf.Sin(t*3.06f-i%2));
                float low=scene==1 || scene==4?Mathf.Sin(u*Mathf.PI):0;
                float bank=scene==3?Mathf.Sin(u*Mathf.PI):0;
                ray.localPosition=new Vector3(1.946f*(u-.5f),-.327f-.291f*low+(scene==5?.971f*u:0),.122f+.104f*Mathf.Cos(t));
                ray.localRotation=Quaternion.Euler(3*Mathf.Sin(t)-(scene==5?16:0),129+bank*47,23*bank);
                return ray.localPosition+new Vector3(scene==2?-.769f:.297f,-.116f,-.19f);
            }
            Vector3 MantleTake(int scene,float t,float u)
            {
                var squid=players[0];
                int pigment=scene==1?(u<.34f?0:u<.67f?1:2):scene==5 && u>.5f?2:scene%2;
                BlendSkin(pigment);
                float burst=scene==2?Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.43f)*3)):0;
                for(int i=0;i<10;i++)
                    jointed[i].localRotation=Quaternion.Euler((scene==3?23:12)*Mathf.Sin(t*4.1f+i),7*Mathf.Cos(t*3.11f+i),0);
                squid.localPosition=new Vector3((scene==2?.739f:scene==4?1.911f*(u-.5f):.19f*Mathf.Sin(t))-burst*1.71f,
                    .083f*Mathf.Sin(1.679f*t)-(scene==5?.644f*u:0),.114f+.417f*burst);
                squid.localRotation=Quaternion.Euler(4*Mathf.Cos(t),126+9*Mathf.Sin(.741f*t),8*Mathf.Cos(1.119f*t));
                for(int j=0;j<shoal.Length;j++)
                {
                    float a=t*.524f+j*2.399f;
                    float part=scene==4?1.071f*Mathf.Sin(u*Mathf.PI):0;
                    shoal[j].localPosition=new Vector3(1.571f*Mathf.Sin(a),(.412f+part)*Mathf.Sin(a*2),1.284f+.574f*Mathf.Cos(a));
                    shoal[j].localRotation=Quaternion.LookRotation(new Vector3(1.571f*Mathf.Cos(a),.824f*Mathf.Cos(2*a),-.574f*Mathf.Sin(a)));
                }
                return squid.localPosition+new Vector3(.291f,0,-.163f);
            }
        }
    }
}
