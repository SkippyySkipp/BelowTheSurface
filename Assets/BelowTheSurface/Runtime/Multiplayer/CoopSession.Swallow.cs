using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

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

        sealed class LoftRoom
        {
            internal readonly int station,seat,version;
            internal int draft,guest;
            internal readonly bool puzzle;
            internal float elapsed;
            internal bool testing,retrieved;
            internal BasinBoard basin;
            readonly Transform space,carriage,model;
            readonly Transform[] pieces=new Transform[3],toys=new Transform[3];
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
                    1=>log.Tackle.rig,2=>Mathf.Max(0,loft.glass-1),3=>Mathf.Max(0,loft.meal-1),
                    4=>Mathf.Max(0,loft.wharf-1),5=>Mathf.Max(0,loft.visit-1),6=>Mathf.Max(0,loft.regatta-1),
                    7=>solve?(existing+8)%27:Mathf.Max(0,existing-1),8=>Mathf.Max(0,loft.cam-1),_=>0
                };
                mesh=NewPart("Exhibit",space,Vector3.zero);
                var table=FoundryPart("SwallowBasin",room,Vector3.zero);
                table.localScale=Vector3.one;
                carriage=NewPart("Course",mesh,Vector3.zero);
                model=NewPart("Model",mesh,Vector3.zero);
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
                    glass=new Material(Resources.Load<Shader>("Haven/Glazing"));
                    foreach(var renderer in pieces[0].GetComponentsInChildren<MeshRenderer>())
                    {
                        if(!renderer.name.Contains("Solid"))continue;
                        var slots=renderer.sharedMaterials;
                        for(int i=0;i<slots.Length;i++)slots[i]=glass;
                        renderer.sharedMaterials=slots;
                    }
                    for(int i=0;i<9;i++)Piece("VesperPlumb",mesh,new Vector3(.154f*(i-4),.021f,.409f),i%2==0?.933f:.673f);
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
                if(which is 3 or 5 or 6 or 7)
                {
                    for(int i=0;i<3;i++)
                    {
                        var basePoint=new Vector3((i-1)*.772f,0,0);
                        if(which!=6)Piece("VesperTile",mesh,basePoint,.752f);
                        if(which==3)
                        {
                            pieces[i]=Piece("SwallowDome",mesh,basePoint+Vector3.up*.17f,.782f);
                            toys[i]=Piece("VesperPlumb",mesh,basePoint+Vector3.up*.297f,.457f);
                        }
                        else
                        {
                            pieces[i]=NewPart("Loan",carriage,basePoint);
                            var part=Piece(which==6 || i==0?"SwallowFloat":i==1?"SwallowBird":"NacreFan",pieces[i],Vector3.zero,
                                which==6?.39f:i==2?.533f:.765f);
                            if(i==1 && which!=6)part.localRotation=Quaternion.Euler(0,-114,0);
                        }
                    }
                    if(which==5)Haven("Clipper",model,Vector3.zero,.049f);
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
                if(glass)Destroy(glass);
                if(waterSkin)Destroy(waterSkin);
                illustration?.RemoveFromHierarchy();
                if(image)Destroy(image);
            }
            internal void Change(int index)
            {
                if(index==3)guest=(guest+1)%(station==0?4:3);
                else draft=TackleBook.Cycle(draft,index);
                elapsed=0;retrieved=testing=false;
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
                    5=>elapsed>=1,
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
                        model.localRotation=Quaternion.Euler(0,t*(b+1)*39,0);
                        model.localScale=new Vector3(.757f+.248f*c,.946f+.189f*a,.757f+.248f*c);
                        light.color=Color.Lerp(Color.white,new Color(1,.381f,.162f),a*.44f);
                        return "Heat "+(a+1)+"   ·   Turn "+(b+1)+"   ·   Air "+(c+1)+"   ·   Scale error "+SaltLoft.Blur(a,b,c)+" mm";
                    case 3:
                        for(int i=0;i<3;i++)toys[i].localScale=Vector3.one*(i==guest?.821f:.408f);
                        return SaltLoft.Dishes[a]+"   ·   "+SaltLoft.Leads[b]+"   ·   "+SaltLoft.Leads[c]+"   ·   "+SaltLoft.Guests[guest]+"   ·   "+SaltLoft.Seating(a,b,c,guest)+" / 3";
                    case 4:return basin.Caption;
                    case 5:
                        int turn=Mathf.Min(2,(int)(elapsed*3));
                        model.localPosition=new Vector3((turn-1)*.772f,.039f,-.536f);
                        for(int i=0;i<3;i++)
                        {
                            int which=(i+b)%3;
                            pieces[which].localPosition=new Vector3((i-1)*.772f,which==1?.451f:.183f,(i-c)*.174f);
                        }
                        return SaltLoft.Audience[a]+"   ·   First "+SaltLoft.Models[b]+"   ·   Screen "+(c+1)+"   ·   Stop "+(turn+1)+" for "+SaltLoft.Dwell(a,b,c,turn)+" s";
                    case 6:
                        for(int i=0;i<3;i++)
                        {
                            pieces[i].localPosition=SaltLoft.Glow(retrieved?0:elapsed,a,b,c,i);
                            pieces[i].localRotation=Quaternion.Euler(0,(a+1)*elapsed*306,0);
                        }
                        return "Fins "+(a+1)+"   ·   Delay "+b+"   ·   Flow "+(c+1)+(retrieved?"   ·   All aboard":elapsed>=1?"   ·   Space to retrieve":"");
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
                if(pick>=0 && (pick!=3 || view.station==3))
                {
                    if(view.station==0 && pick==2)pick=3;
                    view.Change(pick);DiveAudio.Play("Click",.23f);
                }
                if(kb.spaceKey.wasPressedThisFrame)
                {
                    if(view.station==6 && view.elapsed>=1)view.retrieved=true;
                    else{view.testing=true;view.elapsed=0;view.retrieved=false;}
                }
            }
            ledger.Q<Label>("inhabitant").text=view.Draw(h);
            bool ready=view.Ready(h);
            benchHelp.text=(view.station==3?"1 – 4": "1 – 3")+"   Adjust   ·   "+
                (view.station is 4 or 5 or 6?"Space   Run   ·   ":"")+(ready?"E   "+(view.station==0?"Print":view.station==1?"Lend":view.station==2?"Pinch rim":"Save"):
                    view.station is 4 or 5 or 6?"Finish the trial":view.puzzle?"Find the welcome sequence":view.station==1?"Tie and save this fly first":"Check your materials and settings");
            if(ready && kb?.eKey.wasPressedThisFrame==true)Order(117,view.Key+view.Auxiliary*27,view.station,view.version);
        }
    }
}
