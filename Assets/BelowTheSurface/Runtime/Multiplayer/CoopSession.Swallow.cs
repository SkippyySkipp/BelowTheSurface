using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.Rendering.Universal;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Invitations are attached to the current connection. A returning seat has no inherited write access.
        readonly Peer[] loftGuests=new Peer[Capacity];
        static string NookOwner(Peer visitor)=>string.IsNullOrEmpty(visitor.Identity)?null:"guest."+visitor.Identity;
        void CloseNook(Berth home,int seat)
        {
            var guest=loftGuests[seat];
            if(guest!=null && guest.Harbor.card.dock==home.id)guest.Harbor.card.nookSlot=0;
            home.nookInvites&=~(1<<seat);
            loftGuests[seat]=null;
        }
        int RefreshNooks(Berth home)
        {
            int held=0;
            for(int i=0;i<Capacity;i++)
            {
                if((home.nookInvites&(1<<i))==0)continue;
                var visitor=loftGuests[i];
                if(visitor!=null && home.dock==home.id && peers.TryGetValue(visitor.Harbor.card.id,out var now) &&
                    now==visitor && now.Seat==i && visitor.Harbor.card.dock==home.id &&
                    visitor.Harbor.card.nookSlot is >=1 and <=Capacity)
                    held|=1<<(visitor.Harbor.card.nookSlot-1);
                else CloseNook(home,i);
            }
            if(home.id!=0 && home.dock==home.id)
                home.nookSlot=(home.book?.loft?.FindNook(SaltLoft.Keeper,home.seat,held)??home.seat)+1;
            return held;
        }
        bool InviteNook(Berth home,int slot,int revision)
        {
            if(slot is <0 or >=Capacity || home.id!=home.dock || home.book.Loft.revision!=revision)return false;
            int held=RefreshNooks(home);
            foreach(var p in peers.Values)
            {
                if(p.Seat!=slot || p.Harbor.card.id==home.id || p.Harbor.card.dock!=home.id)continue;
                if((home.nookInvites&(1<<slot))!=0)CloseNook(home,slot);
                else
                {
                    int keeper=home.nookSlot>0?1<<(home.nookSlot-1):0;
                    int nook=home.book.Loft.FindNook(NookOwner(p),slot,held|keeper);
                    if(nook<0)
                    {
                        Tell(home.id,"No free nook. Archive an arrangement before inviting another guest.");
                        return false;
                    }
                    p.Harbor.card.nookSlot=nook+1;
                    home.nookInvites|=1<<slot;
                    loftGuests[slot]=p;
                }
                home.book.Loft.revision++;
                return true;
            }
            return false;
        }
        bool ArrangeNook(Peer sitter,Berth b,int slot,int key,int revision,bool archive)
        {
            if(!peers.TryGetValue(b.dock,out var keeper) || keeper.Harbor.card is not Berth home ||
                home.dock!=b.dock || home.book==null || home.book.Loft.revision!=revision)return false;
            RefreshNooks(home);
            int seat=sitter.Seat;
            if(sitter!=keeper && (seat is <0 or >=Capacity || loftGuests[seat]!=sitter || (home.nookInvites&(1<<seat))==0))return false;
            if((sitter!=keeper || !archive) && b.nookSlot!=slot+1)return false;
            if(!home.book.Loft.Furnish(slot,key,archive,sitter==keeper?SaltLoft.Keeper:NookOwner(sitter)))return false;
            if(archive)
            {
                for(int i=0;i<Capacity;i++)
                    if((home.nookInvites&1<<i)!=0 && loftGuests[i]?.Harbor.card.nookSlot==slot+1)CloseNook(home,i);
                RefreshNooks(home);
            }
            keeper.Diver.Profile.SaveHarbor();
            home.revision++;
            return true;
        }

        // The unlit bollard on the original landing survives every pier upgrade.
        // Only the chosen mechanism is public. The sea clock drives it on each peer.
        // Reuse the winning basin recipe at sea. The floats launch from under
        // the edge of the pier and return under it before another heat starts.
        sealed class LanternCourse
        {
            internal static readonly int Area=Shader.PropertyToID("_BTS_Regatta");
            static readonly int Glints=Shader.PropertyToID("_BTS_RegattaLight");
            readonly Transform root;
            readonly Transform[] floats=new Transform[3];
            readonly Vector4[] lights=new Vector4[3];
            internal LanternCourse(Transform landing)
            {
                root=NewPart("Lantern regatta",landing,Vector3.zero);
                for(int i=0;i<floats.Length;i++)
                {
                    floats[i]=FoundryPart("SwallowFloat",root,Vector3.zero);
                    floats[i].localScale=Vector3.one*.83f;
                }
            }

            internal static Vector3 Lane(int key,float phase,int i)
            {
                float leg=Mathf.Clamp01((phase-.16f)/.65f);
                var lane=SaltLoft.Glow(leg,key%3,key/3%3,key/9,i);
                float release=Mathf.SmoothStep(0,1,phase/.16f);
                // The broad veranda ends at -11.64 m and the work deck starts
                // at -18.38 m. Launch parallel to the approach between them.
                float x=Mathf.Lerp(5.49f+(i-1)*1.44f,5.49f+lane.z*4.18f,release);
                float z=Mathf.Lerp(-10.62f,-15.01f-lane.x*2.97f,release);
                return new Vector3(x,0,z);
            }

            internal void Hide()
            {
                if(root.gameObject.activeSelf)root.gameObject.SetActive(false);
            }

            internal void Read(int key,float time)=>Show(key,time,Mathf.PingPong(time/(13+key/9),1));

            internal void Show(int key,float time,float phase)
            {
                var settings=OceanRenderer.Active.Settings;
                if(phase<.012f){Hide();return;}
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                var centre=root.TransformPoint(5.49f,0,-15.01f);
                for(int i=0;i<floats.Length;i++)
                {
                    Vector3 p=root.TransformPoint(Lane(key,phase,i));
                    var swell=OceanWaveMath.Sample(settings,p,time);
                    p.y=swell.height-.048f;
                    float spin=phase*360*(1+key%3)*(i==1?-1:1)+120*i;
                    floats[i].SetPositionAndRotation(p,Quaternion.FromToRotation(Vector3.up,swell.normal)*
                        root.rotation*Quaternion.Euler(0,spin,0));
                    lights[i]=new Vector4(p.x,p.z,Mathf.SmoothStep(0,1,(phase-.067f)/.05f),
                        Mathf.SmoothStep(0,1,(phase-.68f)/.14f));
                }
                Shader.SetGlobalVectorArray(Glints,lights);
                Shader.SetGlobalVector(Area,new Vector4(centre.x,centre.z,key%3+1,1));
            }
        }

        sealed class PierSwallow
        {
            public readonly Transform pin,ratchet,bird;
            public PierSwallow(Transform landing)
            {
                pin=NewPart("Clockwork swallow",landing,new Vector3(-1.71f,.805f,-15.134f));
                ratchet=FoundryPart("SwallowWheel",pin,Vector3.up*.034f);
                ratchet.localScale=Vector3.one*.528f;
                bird=FoundryPart("SwallowBird",pin,new Vector3(0,.249f,-.014f));
                bird.localScale=Vector3.one*.562f;
            }
            public void Hide(){if(pin.gameObject.activeSelf)pin.gameObject.SetActive(false);}
            public void Read(int key,float time)
            {
                if(!pin.gameObject.activeSelf)pin.gameObject.SetActive(true);
                var setting=OceanRenderer.Active.Settings;
                Vector2 wind=setting && setting.waves is {Length:>0}?setting.waves[0].direction:Vector2.right;
                float bearing=Mathf.Atan2(wind.x,wind.y)*Mathf.Rad2Deg;
                int gear=key%3,cam=key/3%3,link=key/9;
                var sample=OceanWaveMath.Sample(setting,pin.position,time);
                float lift=Mathf.Clamp01((sample.height-(setting?setting.waterLevel:0)+.21f)*2.4f);
                float rise=Mathf.Clamp01(sample.velocity.y*2.7f);
                float impulse=link==1?Mathf.SmoothStep(0,1,rise)*lift:lift*lift;
                float pitch=link==0?0:impulse*(16+3*gear);
                float yaw=link==0?bearing:-90+cam*8;
                // Rotate about the feet to keep them in contact with the wheel.
                var turn=Quaternion.Euler(pitch,yaw,0);
                bird.rotation=turn;
                bird.position=pin.position+Vector3.up*.067f+turn*new Vector3(0,.182f,-.039f);
                ratchet.rotation=Quaternion.Euler(0,yaw+(link==0?0:impulse*15*(1+cam)),0);
            }
        }

        sealed class SupperTable
        {
            readonly Transform[] courses=new Transform[3],finds=new Transform[3],visitors=new Transform[3],heads=new Transform[3];
            readonly Transform journal;
            readonly Transform[] markers=new Transform[3];
            int last=-1;
            float turn;
            internal SupperTable(Transform root,Camera lens,Light lamp)
            {
                lens.transform.localPosition=new Vector3(.057f,1.607f,-2.942f);
                lens.transform.LookAt(root.position+Vector3.up*.435f);
                lamp.color=new Color(1,.834f,.638f);
                lamp.intensity=2.428f;
                var coursesArt=new[]{"SupperChowder","SupperSmoke","SupperCrab"};
                var proofs=new[]{"SupperKey","SupperFluke","SupperBottle"};
                var tools=new[]{"SiskinCook","SiskinGuide","SiskinDiver"};
                journal=FoundryPart("SupperBook",root,new Vector3(.783f,.001f,-.133f));
                for(int i=0;i<3;i++)
                {
                    var meal=courses[i]=FoundryPart(coursesArt[i],root,new Vector3(0,.003f,-.243f));
                    meal.localScale=Vector3.one*1.152f;
                    var item=finds[i]=FoundryPart(proofs[i],root,new Vector3(-.816f,.002f,-.097f));
                    item.localScale=Vector3.one*1.219f;
                    var bookmark=markers[i]=NewPart("Log illustration",journal,Vector3.zero);
                    var token=FoundryPart(proofs[i],bookmark,Vector3.zero);
                    token.localScale=Vector3.one*.361f;
                    bookmark.localPosition=new Vector3(-.144f,.162f,-.065f);
                    bookmark.localRotation=Quaternion.Euler(90,0,0);
                    var visitor=visitors[i]=NewPart(SaltLoft.Guests[i],root,Vector3.zero);
                    FoundryPart("StillwaterKeeper",visitor,Vector3.zero);
                    heads[i]=FoundryPart("StillwaterHelmet",visitor,Vector3.up*1.47f);
                    FoundryPart(tools[i],visitor,Vector3.zero);
                    visitor.localScale=Vector3.one*.803f;
                    TintStudy(visitor,51+i);
                }
            }
            internal void Seat(int dish,int find,int page,int seat,float time)
            {
                int key=dish+find*3+page*9+seat*27;
                int guest=seat%3;
                bool pair=seat>=3;
                if(last!=key)
                {
                    last=key;turn=time;
                    for(int i=0;i<3;i++)
                    {
                        courses[i].gameObject.SetActive(i==dish);
                        finds[i].gameObject.SetActive(i==find);
                        markers[i].gameObject.SetActive(i==page);
                        bool main=i==guest;
                        var sitter=visitors[i];
                        sitter.gameObject.SetActive(main || pair && i==(guest+1)%3);
                        sitter.localPosition=new Vector3(pair?(main?-.463f:.463f):0,-.686f,1.247f);
                        sitter.localRotation=Quaternion.Euler(0,pair?(main?-28:28):0,0);
                    }
                    journal.localRotation=Quaternion.Euler(0,160+page*6,0);
                }
                for(int i=0;i<3;i++)
                {
                    if(!visitors[i].gameObject.activeSelf)continue;
                    float listening=Mathf.Exp(-2*(time-turn))*Mathf.Sin(8*(time-turn));
                    float nod=SaltLoft.Seating(dish,find,page,seat)==3?14:4;
                    heads[i].localRotation=Quaternion.Euler(0,180,0)*Quaternion.Euler(13+nod*listening,
                        (pair?(i==guest?-19:19):0)+9*Mathf.Sin(time*1.2f+i),0);
                }
            }
        }

        sealed class LoftRoom
        {
            internal readonly int station,seat,version;
            internal int draft,guest;
            internal readonly bool puzzle;
            internal float elapsed;
            internal bool testing,retrieved;
            internal BasinBoard basin;
            readonly SupperTable supper;
            internal ExhibitionLaunch tour;
            readonly Transform space,carriage,model;
            readonly Transform[] pieces=new Transform[3];
            readonly Light light;
            readonly Material glass,waterSkin;
            readonly Image illustration;
            Texture2D image;
            int showing=-1;
            readonly int existing;
            internal LoftRoom(int which,int nook,bool solve,HarborLog log,Transform room,Camera cam,Image pane)
            {
                station=which;seat=nook;puzzle=solve;
                space=room;
                var loft=log.Loft;
                version=loft.revision;
                existing=loft.Nook(nook);
                draft=which switch
                {
                    1=>TackleBook.Legal(log.Tackle.rig)?log.Tackle.rig:0,2=>Mathf.Max(0,loft.glass-1),3=>Mathf.Max(0,loft.meal-1),
                    4=>Mathf.Max(0,loft.wharf-1),5=>Mathf.Max(0,loft.visit-1),6=>Mathf.Max(0,loft.regatta-1),
                    7=>solve?(existing+8)%27:Mathf.Max(0,existing-1),8=>Mathf.Max(0,loft.cam-1),_=>0
                };
                if(which==3)guest=Mathf.Clamp(loft.lastSeat,0,5);
                mesh=NewPart("Exhibit",space,Vector3.zero);
                var table=FoundryPart("SwallowBasin",room,Vector3.zero);
                table.localScale=Vector3.one;
                carriage=NewPart("Course",mesh,Vector3.zero);
                model=NewPart("Model",mesh,Vector3.zero);
                if(which==5)
                {
                    table.gameObject.SetActive(false);
                    tour=new ExhibitionLaunch(room,cam,loft,draft);
                    return;
                }
                light=NewPart("Window",room,new Vector3(-.76f,1.84f,-1.19f)).gameObject.AddComponent<Light>();
                light.intensity=1.871f;light.range=5;
                cam.transform.localPosition=which is 4 or 6?new Vector3(0,3.652f,-.56f):new Vector3(.991f,1.658f,-2.62f);
                cam.transform.LookAt(room.position+Vector3.up*(which is 4 or 6?.028f:.273f));
                if(which==0)
                {
                    illustration=new Image{scaleMode=ScaleMode.ScaleToFit};
                    illustration.style.position=Position.Absolute;
                    illustration.style.width=Length.Percent(22);illustration.style.height=Length.Percent(41);
                    illustration.style.left=Length.Percent(4);illustration.style.top=Length.Percent(14);
                    pane.Add(illustration);
                    Piece("SwallowPress",mesh,new Vector3(-.237f,.072f,0),1.68f);
                    Piece("SwallowBird",mesh,new Vector3(.811f,.295f,.134f),.75f).localRotation=Quaternion.Euler(0,-91,0);
                }
                if(which==2)
                {
                    pieces[0]=Piece("SwallowDome",model,Vector3.zero,1.51f);
                    cam.GetUniversalAdditionalCameraData().requiresColorTexture=true;
                    cam.transform.localPosition=new Vector3(0,.789f,-2.39f);
                    cam.transform.LookAt(room.position+Vector3.up*.405f);
                    Piece("OpticalScale",mesh,new Vector3(0,.002f,.747f),.968f);
                    glass=new Material(Resources.Load<Shader>("Haven/BlownGlass"));
                    foreach(var renderer in pieces[0].GetComponentsInChildren<MeshRenderer>())
                    {
                        if(!renderer.name.Contains("Solid"))continue;
                        var slots=renderer.sharedMaterials;
                        for(int i=0;i<slots.Length;i++)slots[i]=glass;
                        renderer.sharedMaterials=slots;
                    }
                    for(int s=-1;s<=1;s+=2)
                    for(int i=0;i<3;i++)
                        Piece("VesperPlumb",mesh,new Vector3(s*(.862f+.191f*i),.017f,.218f-.116f*i),.942f-.18f*i);
                }
                if(which is 4 or 6)
                {
                    var water=GameObject.CreatePrimitive(PrimitiveType.Quad);
                    water.GetComponent<Collider>().enabled=false;
                    water.transform.SetParent(room,false);
                    water.transform.localPosition=Vector3.up*.122f;
                    water.transform.localRotation=Quaternion.Euler(90,0,0);
                    water.transform.localScale=new Vector3(3.573f,1.576f,1);
                    waterSkin=new Material(Resources.Load<Shader>("Haven/SlackWater"));
                    water.GetComponent<MeshRenderer>().sharedMaterial=waterSkin;
                    var shore=Piece("VesperTile",space,new Vector3(0,-.479f,0),1);
                    shore.localScale=new Vector3(3.41f,2.279f,2.063f);
                }
                if(which==8)
                {
                    pieces[0]=Piece("SwallowWheel",mesh,new Vector3(-.447f,.089f,0),1);
                    pieces[1]=Piece("SwallowWheel",mesh,new Vector3(.258f,.089f,0),.873f);
                    pieces[2]=Piece("SwallowBird",model,Vector3.zero,1);
                    model.localPosition=new Vector3(.25f,.477f,0);
                }
                if(which==3)supper=new SupperTable(mesh,cam,light);
                if(which is 6 or 7)
                {
                    for(int i=0;i<3;i++)
                    {
                        var basePoint=new Vector3((i-1)*.772f,0,0);
                        if(which!=6)Piece("VesperTile",mesh,basePoint,.752f);
                        pieces[i]=NewPart("Loan",carriage,basePoint);
                        var part=Piece(which==6 || i==0?"SwallowFloat":i==1?"SwallowBird":"NacreFan",pieces[i],Vector3.zero,
                            which==6?.39f:i==2?.533f:.765f);
                        if(i==1 && which!=6)part.localRotation=Quaternion.Euler(0,-114,0);
                    }

                }
            }
            readonly Transform mesh;
            int flyKey=-1;
            Fly fly;
            static Transform Piece(string name,Transform parent,Vector3 at,float size)
            {
                var t=FoundryPart(name,parent,at);
                t.localScale=Vector3.one*size;
                return t;
            }
            internal void Dispose()
            {
                basin?.Dispose();
                tour?.Dispose();
                if(glass)Destroy(glass);
                if(waterSkin)Destroy(waterSkin);
                illustration?.RemoveFromHierarchy();
                if(image)Destroy(image);
            }
            internal void Change(int index)
            {
                if(station==3 && index==4)guest=(guest+3)%6;
                else if(station==3 && index==3)guest=guest/3*3+(guest+1)%3;
                else if(index==3)guest=(guest+1)%(station==0?4:3);
                else draft=TackleBook.Cycle(draft,index);
                elapsed=0;retrieved=testing=false;
            }
            internal void NextFly(TackleBook book)
            {
                for(int n=1;n<=TackleBook.Patterns;n++)
                {
                    int next=(draft+n)%TackleBook.Patterns;
                    if((book.saved&(1<<next))==0)continue;
                    draft=next;return;
                }
            }
            internal int Key=>station==0?draft%9:draft;
            internal int Auxiliary=>station==7?seat:guest;
            internal bool Ready(HarborLog h)
            {
                var log=h.Loft;
                int a=draft%3,b=draft/3%3,c=draft/9;
                return station switch
                {
                    0=>image && SaltLoft.Fact(h,a)>0 && SaltLoft.Fact(h,b)>0 && log.edition==log.delivery,
                    1=>log.loaned==0 && (h.Tackle.saved&(1<<draft))!=0,
                    2=>SaltLoft.Fact(h,2)>0,
                    3=>SaltLoft.Fact(h,b)>0 && SaltLoft.Fact(h,c)>0,
                    4=>basin?.Finished==true,
                    5=>tour.Finished,
                    6=>retrieved,
                    7=>!puzzle,
                    _=>SaltLoft.Mesh(a,b,c)
                };
            }
            internal string Draw(HarborLog h)
            {
                var log=h.Loft;
                int a=draft%3,b=draft/3%3,c=draft/9;
                float t=Time.unscaledTime;
                if(testing)elapsed=Mathf.Min(1,elapsed+Mathf.Min(.15f,Time.unscaledDeltaTime)*.19f);
                switch(station)
                {
                    case 0:
                        if(showing!=guest)
                        {
                            if(image)Destroy(image);
                            showing=guest;
                            illustration.image=image=FieldAlbum.Read(guest);
                        }
                        return SaltLoft.Leads[a]+"   ·   "+SaltLoft.Leads[b]+" × "+SaltLoft.Fact(h,b)+"   ·   Photo "+(guest+1)+(image?"":" empty");
                    case 1:
                        if(flyKey!=draft)
                        {
                            if(fly!=null)RemoveWatchPart(fly.pin);
                            flyKey=draft;fly=new Fly(mesh,draft,2.37f);
                        }
                        fly.pin.localPosition=Vector3.up*(.508f+.093f*Mathf.Sin(2*t));
                        fly.Swim(t,TackleBook.Roll(draft,log.gig));
                        return SaltLoft.Captains[log.gig]+"   ·   "+TackleBook.Description(draft)+"   ·   "+(SaltLoft.Fits(log.gig,draft)?"Promising":"Poor fit");
                    case 2:
                        model.gameObject.SetActive(Keyboard.current?.spaceKey.isPressed!=true);
                        glass.SetFloat("_ErrorMM",SaltLoft.Blur(a,b,c));
                        model.localRotation=Quaternion.Euler(0,t*(b+1)*39,0);
                        model.localScale=new Vector3(.757f+.248f*c,.946f+.189f*a,.757f+.248f*c);
                        light.color=Color.Lerp(Color.white,new Color(1,.381f,.162f),a*.44f);
                        return "Heat "+(a+1)+"   ·   Turn "+(b+1)+"   ·   Air "+(c+1)+"   ·   Scale error "+SaltLoft.Blur(a,b,c)+" mm";
                    case 3:
                        supper.Seat(a,b,c,guest,t);
                        string head=SaltLoft.Guests[guest%3]+(guest>=3?" + "+SaltLoft.Guests[(guest+1)%3]:"");
                        return head+"   ·   "+SaltLoft.Dishes[a]+"   ·   "+SaltLoft.Keepsakes[b]+"   ·   "+SaltLoft.Logs[c]+"   ·   "+SaltLoft.Seating(a,b,c,guest)+"/3";
                    case 4:return basin.Caption;
                    case 5:return tour.Caption;
                    case 6:
                        for(int i=0;i<3;i++)
                        {
                            pieces[i].localPosition=SaltLoft.Glow(retrieved?0:elapsed,a,b,c,i);
                            pieces[i].localRotation=Quaternion.Euler(0,(a+1)*elapsed*306,0);
                        }
                        return (a==0?"Moon fins":a==1?"Compass fins":"Sun fins")+"   ·   Delay "+b+"   ·   Flow "+(c+1)+(retrieved?"   ·   All aboard":elapsed>=1?"   ·   Space to retrieve":"");
                    case 7:
                        light.color=b==0?new Color(1,.671f,.316f):b==1?new Color(.336f,.826f,1):new Color(1,.392f,.39f);
                        for(int i=0;i<3;i++)pieces[i].localPosition=new Vector3((i-1)*.772f,(i==1?.451f:.184f)+(i==a?.08f+.067f*Mathf.Sin((c+1)*t):0),0);
                        return SaltLoft.Models[a]+"   ·   "+SaltLoft.Lamps[b]+"   ·   Beat "+(c+1)+(puzzle?(existing==draft+1?"   ·   Welcome!":"   ·   Match the light and beat"):"");
                    default:
                        bool joined=SaltLoft.Mesh(a,b,c);
                        pieces[0].localRotation=Quaternion.Euler(0,t*41,0);
                        pieces[1].localRotation=Quaternion.Euler(0,joined?-t*41+7:7+b*24,0);
                        model.localRotation=Quaternion.Euler(joined && c!=0?12*Mathf.Sin(t*4):0,-104+(joined && c==0?34*Mathf.Sin(t):0),0);
                        return "Gear "+(a+1)+"   ·   Cam "+(b+1)+"   ·   "+(c==0?"Wind":c==1?"Pulse":"Tide")+(joined?"   ·   Engaged":"   ·   Slipping");
                }
            }
        }
        sealed class BasinBoard
        {
            readonly LoftRoom room;
            readonly Transform wall,ghost,helm,ship;
            readonly Transform[] boats=new Transform[3],lamps=new Transform[3],rings=new Transform[3],flow=new Transform[7];
            readonly Material gold,blue,faint;
            readonly LineRenderer route,previous;
            readonly BasinRun[] crossings=new BasinRun[81];
            internal BasinRun run;
            int hull,key,review;
            float delta,scrub;
            bool automatic,paused,borrowed;
            internal string Caption,Help;
            internal bool Finished=>run.Done;
            internal int SavedHull=>hull+1;
            int Index=>key*3+hull;
            BasinRun rival;

            internal BasinBoard(LoftRoom parent,Transform table,Camera lens,HarborLog coast,SaltLoft personal)
            {
                room=parent;
                lens.transform.localPosition=new Vector3(0,2.998f,-.78f);
                lens.transform.LookAt(table.position+Vector3.up*.077f);
                gold=ThreadColor(new Color(1,.576f,.186f,1.68f));
                blue=ThreadColor(new Color(.176f,.907f,1,1.67f));
                faint=ThreadColor(new Color(.331f,.786f,.839f,.66f));
                previous=FineLine(table,gold,.016f,0);
                route=FineLine(table,blue,.018f,0);
                Transform Ring(Vector3 at,float radius,int tint=40)
                {
                    var circle=FoundryPart("ChorusRipple",table,at);
                    circle.localScale=Vector3.one*radius;
                    TintStudy(circle,tint);
                    return circle;
                }
                // The landing faces west on the model. Use the host's actual residence,
                // including its built-in coast on the three larger island plans.
                var plan=coast.Plan;
                var home=NewPart("Home pier",table,new Vector3(1.179f,.137f,0));
                home.localRotation=Quaternion.Euler(0,90,0);
                home.localScale=Vector3.one*(.241f/Mathf.Max(14f,Mathf.Max(plan.back,plan.width)));
                if(plan.tier==1)Haven("Cove",home,Vector3.zero);
                Haven(plan.asset,home,Vector3.zero);
                Ring(BasinRun.Point(BasinRun.Dock,0),.112f);
                foreach(int side in new[]{-1,1})
                {
                    var rail=FineLine(table,faint,.014f,17);
                    for(int i=0;i<=16;i++)
                    {
                        int x=-1080+i*123;
                        rail.SetPosition(i,BasinRun.Point(x,BasinRun.Bank(x)*side));
                    }
                    var post=FoundryPart("SwallowFloat",table,BasinRun.Point(BasinRun.Dock,side*132));
                    post.localScale=Vector3.one*.097f;
                    var reef=FoundryPart("WayfarerIsland",table,new Vector3(side<0?-.582f:.453f,.142f,-side*.319f));
                    reef.localScale=new Vector3(.112f,.212f,.344f);
                    if(side<0)Haven("OldLight",reef,new Vector3(-.04f,.287f,.016f),.106f);
                    else FoundryPart("CormorantKelp",reef,new Vector3(.103f,.166f,.009f)).localScale=Vector3.one*.452f;
                }
                wall=FoundryPart("CinchWall",table,Vector3.zero);
                wall.localScale=new Vector3(.032f,.112f,.076f);
                TintStudy(wall,32);
                ship=NewPart("Steering trial",table,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    boats[i]=Haven(BasinRun.Hulls[i],ship,Vector3.zero,i==2?.034f:.029f);
                    lamps[i]=FoundryPart("SwallowFloat",table,Vector3.zero);
                    lamps[i].localScale=Vector3.one*.128f;
                    rings[i]=Ring(Vector3.zero,.082f,33);
                }
                for(int i=0;i<flow.Length;i++)flow[i]=Ring(Vector3.zero,.014f);
                ghost=Ring(Vector3.zero,.065f,33);
                helm=Ring(Vector3.zero,.077f);
                hull=Mathf.Clamp(personal.wharfHull-1,0,2);
                Reset();
            }
            internal void Dispose(){Destroy(gold);Destroy(blue);Destroy(faint);}
            void Reset()
            {
                key=room.draft;
                run=new BasinRun(key,hull);
                room.elapsed=delta=scrub=0;review=0;
                automatic=paused=room.testing=false;
                route.positionCount=1;route.SetPosition(0,run.line[0]);
                rival=crossings[Index];
                previous.positionCount=rival==null?0:rival.ticks+1;
                if(rival!=null)for(int i=0;i<=rival.ticks;i++)previous.SetPosition(i,rival.line[i]);
                wall.localPosition=BasinRun.Point(0,run.WallZ)+Vector3.up*.045f;
                for(int i=0;i<3;i++)
                {
                    boats[i].gameObject.SetActive(i==hull);
                    var at=BasinRun.Point(BasinRun.BeaconX(i),run.BeaconZ(i));
                    lamps[i].localPosition=rings[i].localPosition=at;
                }
            }
            void Pilot(int up,int power)
            {
                int held=run.lights;
                if(!run.Step(up,power))return;
                review=run.ticks;
                route.positionCount=review+1;
                route.SetPosition(review,run.line[review]);
                if(!run.Done)
                {
                    if(held!=run.lights)DiveAudio.Play("EchoBlip",.23f);
                    return;
                }
                room.testing=false;
                if(rival==null || run.Score>rival.Score || !rival.Home && run.x>rival.x)crossings[Index]=run;
                DiveAudio.Play(run.Home?"Bell":"HullStress",.24f);
            }
            internal void Update(Keyboard kb,SaltLoft host)
            {
                if(key!=room.draft)Reset();
                bool challenge=host.wharf is >=1 and <=27;
                if(kb!=null)
                {
                    if(kb.rKey.wasPressedThisFrame)Reset();
                    else if(room.testing)
                    {
                        if(kb.spaceKey.wasPressedThisFrame)paused=!paused;
                    }
                    else
                    {
                        int pick=kb.digit1Key.wasPressedThisFrame?0:kb.digit2Key.wasPressedThisFrame?1:
                            kb.digit3Key.wasPressedThisFrame?2:-1;
                        if(pick>=0 || kb.qKey.wasPressedThisFrame)
                        {
                            if(pick>=0)room.Change(pick);
                            else hull=(hull+1)%3;
                            borrowed=false;Reset();DiveAudio.Play("Click",.16f);
                        }
                        else if(challenge && kb.gKey.wasPressedThisFrame)
                        {
                            room.draft=host.wharf-1;hull=Mathf.Clamp(host.wharfHull-1,0,2);
                            borrowed=true;Reset();DiveAudio.Play("Click",.16f);
                        }
                        else if(kb.spaceKey.wasPressedThisFrame || kb.tKey.wasPressedThisFrame)
                        {
                            Reset();room.testing=true;automatic=kb.tKey.wasPressedThisFrame;
                        }
                        else if(run.Done)
                        {
                            scrub-=Time.unscaledDeltaTime;
                            int move=(kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0);
                            if(move!=0 && (scrub<=0 || kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame))
                            {
                                review=Mathf.Clamp(review+move*3,0,run.ticks);
                                scrub=.04f;
                            }
                        }
                    }
                    if(room.testing && !paused)
                    {
                        int up=automatic?0:(kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0);
                        int power=automatic?0:(kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0);
                        delta+=Mathf.Min(Time.unscaledDeltaTime,.21f);
                        while(delta>=.05f && room.testing){delta-=.05f;Pilot(up,power);}
                    }
                }
                Draw(challenge);
            }
            void Draw(bool challenge)
            {
                float t=Time.unscaledTime;
                var at=run.line[review];
                var direction=review<1?Vector3.right:at-run.line[review-1];
                ship.localPosition=at+Vector3.up*(.004f*Mathf.Sin(t*3));
                ship.localRotation=Quaternion.LookRotation(direction)*Quaternion.Euler(0,0,run.helm*.41f);
                helm.localPosition=at;
                helm.localScale=Vector3.one*(.089f+.006f*Mathf.Sin(t*4));
                ghost.gameObject.SetActive(rival!=null);
                if(rival!=null)ghost.localPosition=rival.line[Mathf.Min(review,rival.ticks)];
                for(int i=0;i<3;i++)
                {
                    bool loose=run.picked[i]==0 || run.picked[i]>review;
                    lamps[i].gameObject.SetActive(loose);
                    rings[i].gameObject.SetActive(loose);
                    rings[i].localScale=Vector3.one*(.083f+.008f*Mathf.Sin(t*3+i));
                }
                for(int i=0;i<flow.Length;i++)
                {
                    float f=Mathf.Repeat(i*.318f+t*(.09f+.026f*run.tide),1);
                    flow[i].localPosition=new Vector3(-.889f+i*.26f,.136f,Mathf.Sign(run.Drift)*(f-.5f)*.817f);
                    flow[i].localScale=Vector3.one*(.017f*Mathf.Sin(f*Mathf.PI));
                }
                string setup=$"{BasinRun.Hulls[hull]}   ·   Wind {(run.wind==1?"still":run.wind==0?"↓":"↑")}   ·   Tide {run.tide+1}   ·   Wall {run.wall+1}";
                if(room.testing)
                {
                    string drift=run.Drift==0?"Slack":run.Drift>0?"Set ↑":"Set ↓";
                    string approach=run.x<536?"Collect the lamps":run.drive>13?"A   Brake":Mathf.Abs(run.z)>112?"Line up with dock":"Dock ahead";
                    Caption=paused?"Paused   ·   "+setup:automatic?"Drift test   ·   "+setup:
                        $"{run.Count}/3 lamps   ·   {drift}   ·   {run.ticks*.05f:0.0} s   ·   {approach}";
                    Help=automatic?"Space   Pause / resume   ·   R   Reset":
                        "W / S   Steer   ·   A   Slow   ·   D   Power   ·   Space   Pause / resume   ·   R   Reset";
                }
                else if(Finished)
                {
                    string record=rival?.Home==true?"   ·   Best "+Mathf.Max(run.Score,rival.Score):"";
                    Caption=$"{run.Result}   ·   {run.Count}/3 lamps   ·   {review*.05f:0.00} s"+(run.Home?"   ·   "+run.Score:"")+record;
                    Help="A / D   Review   ·   Space   Helm   ·   R   Redesign   ·   E   Save puzzle";
                }
                else
                {
                    Caption=(borrowed?"Host   ·   ":"")+setup+(rival!=null?"   ·   Gold trail":"");
                    Help="1   Wind   2   Tide   3   Wall   ·   Q   Hull   ·   Space   Helm   ·   T   Drift"+(challenge?"   ·   G   Host puzzle":"");
                }
            }
        }
        LoftRoom loftScene;
        void OpenLoft(int station,int slot=-1)
        {
            if(!ledgerOpen || Race || station is <0 or >8 || OwnBerth is not Berth b || !AtHomePier(b,local.Body.position))return;
            var lodge=berths[b.dock];
            if(station==7 && b==lodge && peers.TryGetValue(b.id,out var owner) && owner.Harbor.card==b)RefreshNooks(b);
            if(station==7 && slot<0 && b!=lodge && (lodge.nookInvites&(1<<b.seat))==0)
            {HarborNotice("Ask the lodge keeper for a nook invitation.");return;}
            if(station==7 && slot<0 && b.nookSlot==0)
            {HarborNotice("No free nook. The keeper can archive an arrangement first.");return;}
            var h=station==7?lodge.book:b.book;
            OpenStudy(17,"Swallow","Leave the loft",new Color(.022f,.087f,.097f));
            int nook=slot>=0?slot:station==7?b.nookSlot-1:b.seat;
            loftScene=new LoftRoom(station,nook,slot>=0,h,researchRoom,researchLens,ledger.Q<Image>("basin"));
            if(station==4)loftScene.basin=new BasinBoard(loftScene,researchRoom,researchLens,lodge.book,h.Loft);
            LoftTick();
        }
        void LoftTick()
        {
            var view=loftScene;
            if(view==null || !ledgerOpen || OwnBerth is not Berth b || Race || b.dock!=observedPlot ||
                !AtHomePier(b,local.Body.position)){CloseStudy();return;}
            var h=view.station==7?berths[b.dock].book:b.book;
            if(h.Loft.revision!=view.version){CloseStudy();return;}
            var kb=Application.isFocused?Keyboard.current:null;
            if(view.station==5)
            {
                var tour=view.tour;
                tour.Tick(kb);
                ledger.Q<Label>("inhabitant").text=tour.Caption;
                benchHelp.text=tour.Help;
                if(tour.Finished && kb?.eKey.wasPressedThisFrame==true)
                    Order(117,tour.Key+27*tour.Arrival,5,view.version);
                return;
            }
            if(view.station==4)
            {
                var basin=view.basin;
                basin.Update(kb,berths[b.dock].book.Loft);
                ledger.Q<Label>("inhabitant").text=basin.Caption;
                benchHelp.text=basin.Help;
                if(basin.Finished && kb?.eKey.wasPressedThisFrame==true)
                    Order(117,view.Key+basin.SavedHull*27,4,view.version);
                return;
            }
            if(kb!=null)
            {
                int pick=kb.digit1Key.wasPressedThisFrame?0:kb.digit2Key.wasPressedThisFrame?1:kb.digit3Key.wasPressedThisFrame?2:kb.digit4Key.wasPressedThisFrame?3:-1;
                if(pick==3 && view.station==1)
                {
                    view.NextFly(h.Tackle);DiveAudio.Play("Click",.23f);
                }
                else if(pick>=0 && (pick!=3 || view.station==3))
                {
                    if(view.station==0 && pick==2)pick=3;
                    view.Change(pick);DiveAudio.Play("Click",.23f);
                }
                if(kb.spaceKey.wasPressedThisFrame)
                {
                    if(view.station==3){view.Change(4);DiveAudio.Play("Click",.23f);}
                    else if(view.station==6 && view.elapsed>=1)view.retrieved=true;
                    else{view.testing=true;view.elapsed=0;view.retrieved=false;}
                }
            }
            ledger.Q<Label>("inhabitant").text=view.Draw(h);
            bool ready=view.Ready(h);
            benchHelp.text=(view.station==1?"1 – 3   Adjust   ·   4   Next saved rig   ·   ":
                (view.station==3?"1 – 4":"1 – 3")+"   Adjust   ·   ")+
                (view.station==2?"Hold Space   See scale   ·   ":view.station is 4 or 5 or 6?"Space   Run   ·   ":"")+(ready?"E   "+(view.station==0?"Print":view.station==1?"Lend":view.station==2?"Pinch rim":"Save"):
                    view.station is 4 or 5 or 6?"Finish the trial":view.puzzle?"Find the welcome sequence":view.station==1?"Tie and save this fly first":"Check your materials and settings");
            if(view.station==3)
            {
                int course=view.draft%3,find=view.draft/3%3,page=view.draft/9;
                string reply=ready?SaltLoft.DinnerClue(course,find,page,view.guest):
                    "Need "+SaltLoft.Leads[SaltLoft.Fact(h,find)<1?find:page];
                benchHelp.text="1–3  Set table   ·   4  Host   ·   Space  "+(view.guest<3?"Rivals":"Solo")+
                    (ready?"   ·   E  Serve":"")+"     /     "+reply;
            }
            if(ready && kb?.eKey.wasPressedThisFrame==true)Order(117,view.Key+view.Auxiliary*27,view.station,view.version);
        }
    }
}
