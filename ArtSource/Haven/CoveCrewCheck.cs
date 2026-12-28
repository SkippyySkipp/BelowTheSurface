#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// Hook in CoveTrial after AtDial();tinker.planted=tideAt-380;Use(45,3);
// VerifyCoveCrew(sailor,plot,view);AtDial();
// Only the running disposable editor fixture supplies the controllers and world.
public partial class HousingCheck
{
    void VerifyCoveCrew(object sailor,DivePlot plot,object view)
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated cove fixture only");
        VerifyCodeFork(plot);
        var players=(IDictionary)Get(session,"peers");
        if(players.Contains(2))throw new InvalidOperationException("Expected a spare local QA seat");
        var owner=motor.GetComponent<CharacterController>();
        var before=owner.transform.position;
        var direction=owner.transform.rotation;
        var guest=Activator.CreateInstance(sailor.GetType(),true);
        var diver=Call(session,"SpawnDiver",1,true);
        var profile=(FishingProfile)Get(diver,"<Profile>k__BackingField");
        var other=profile.GetComponent<BoatTestPlayer>();
        var visitor=other.GetComponent<CharacterController>();
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var works=plot.Workshop;
        long planted=works.planted,preview=works.preview;
        float growth=works.growth;
        object replica=null;
        Vector3 Centre(CharacterController c)=>c.transform.TransformPoint(c.center);
        void Place(CharacterController c,Vector3 point)
        {
            c.enabled=false;
            c.transform.position+=point-Centre(c);
            c.enabled=true;
            Physics.SyncTransforms();
        }
        bool Traverse(CharacterController c,Vector3 point)
        {
            for(int j=0;j<300;j++)
            {
                Vector3 left=point-Centre(c);
                if(left.sqrMagnitude<.0036f)return true;
                c.Move(Vector3.ClampMagnitude(left,.078f));
            }
            return false;
        }
        bool Safe(DivePlot site)=>(bool)Call(session,"SafeWorks",site,false);
        bool Clear(Vector3 centre)=>(bool)Call(session,"KeepClear",centre);
        try
        {
            profile.Load(null);
            profile.EquipSuit(profile.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
            Set(guest,"Diver",diver);Set(guest,"Seat",1);Set(guest,"Id",2);
            Set(Get(guest,"Harbor"),"arrived",true);
            players.Add(2,guest);
            Place(owner,plot.Post+Vector3.back*2);
            // Aim a real second diver at the console with a current quote.
            var eye=other.View;
            var lookout=plot.Console+Vector3.back*1.856f+Vector3.up*.237f;
            Place(visitor,Centre(visitor)+lookout-eye.position);
            other.SetNetworkState(true,false,0);
            eye.LookAt(plot.Console);
            other.GetComponent<PlayerVitals>().ApplyNetworkState(88,profile.SeaLevel-eye.position.y);
            Physics.SyncTransforms();
            Check((int)Call(session,"FieldFocus",diver,plot)==6,"visitor actually faces the receiving console");
            int rev=plot.revision;
            foreach(int op in new[]{52,51,47,40})
            {
                Set(guest,"NextDiveAction",0f);
                Call(session,"PlotOrder",2,guest,new CoopInput{type="cove",rescueTarget=1,slot=op,
                    specimen=op==52?100000000:0,revision=rev,cargoRevision=plot.seed,aquarium=0});
            }
            Check(plot.revision==rev && plot.Workshop==works,"visitor cannot replace, save, clear or edit the host's plan");
            // The real nursery uses timed growth, not the temporary preview.
            works.preview=0;works.planted=now-600;works.growth=0;
            Set(view,"stroke",900f);
            Set(view,"outputs",4);
            Call(view,"ShowWorks",plot,0f,0f,session,(1,0));
            var bellPose=((Transform)Get(view,"bell")).localRotation;
            Check((float)Get(view,"stroke")<0 && Quaternion.Angle(bellPose,Quaternion.identity)<.01f,
                "a clock rewind retires the old bell stroke without a nonfinite swing");
            var live=Get(view,"frames");
            Check(live!=null && works.shape==3 && works.Growth(now)==1 && (float)Get(live,"lastSize")>.99f,
                "mature Lacewing growth reached the real host view without a preview");
            var path=plot.bed+TideWorks.Reef+Vector3.up*1.24f;
            Place(visitor,path);
            Check(!Safe(plot),"nursery protects the visitor");
            Place(visitor,path+Vector3.up*13);
            Check(Safe(plot),"overhead swimmer does not hold nursery fitting");
            Vector3 aft=path+Vector3.back*3.72f,fore=path+Vector3.forward*3.72f;
            Place(owner,aft);
            Check(Traverse(owner,fore) && Traverse(owner,aft),"owner controller crosses the mature tunnel in both directions");
            Place(owner,plot.Post+Vector3.back*2);
            Place(visitor,fore);
            Check(Traverse(visitor,aft) && Traverse(visitor,fore),"visitor controller crosses the mature tunnel in both directions");
            Check(Safe(plot),"visitor exits leave construction clear");
            VerifyWindowCrew(plot,view);
            // Use the production server colliders far above the fixture. The
            // vertical offset isolates the rotational geometry from the seabed.
            var isolated=plot.bed+Vector3.up*270;
            var hullSite=new DivePlot{kind=1,bed=isolated,revision=1,seed=444};
            replica=Activator.CreateInstance(view.GetType(),flags,null,new object[]{hullSite,session.transform,true},null);
            void Sync(DivePlot r)
            {
                Call(replica,"Show",r,0f,0f);
                Physics.SyncTransforms();
            }
            Sync(hullSite);
            var hull=(Transform)Get(replica,"hull");
            var shell=hull.GetComponentsInChildren<Collider>(true);
            Check(shell.Length>10 && shell.All(c=>!c.enabled),"floating hull has no solid shell");
            Place(visitor,hull.TransformPoint(Vector3.left*4.67f));
            Check(Traverse(visitor,hull.TransformPoint(Vector3.right*4.67f)),"floating uncut belt really permits a crossing");
            int revision=1;
            var rolls=new HashSet<int>();
            for(int trim=-1;trim<=1;trim++)for(int first=0;first<3;first++)for(int reverse=0;reverse<2;reverse++)
            {
                var r=new DivePlot{kind=1,seed=444,bed=isolated,revision=++revision};
                if(trim!=0)r.Wheel(2,trim,now);
                bool valid=r.Wheel(3,first,now) && !r.Wheel(3,first,now) &&
                    r.Wheel(3,(first+1+reverse)%3,now) && r.Wheel(3,(first+2-reverse)%3,now);
                int expected=trim==0?(first-1)*7:trim*(78+5*first);
                r.revision=++revision;Sync(r);
                valid&=r.Moving && !r.Wheel(1,0,now) && r.roll==expected && shell.All(c=>!c.enabled);
                rolls.Add(r.roll);
                Place(visitor,r.Pivot);
                valid&=!Clear(r.Pivot);
                Place(visitor,r.Pivot+Vector3.up*11);
                valid&=Clear(r.Pivot);
                VerifyShipyardCrew(r,visitor,Place,now);
                r.revision=++revision;Sync(r);
                valid&=r.Landed && Quaternion.Angle(hull.rotation,r.Angle)<.1f && shell.All(c=>c.enabled);
                var axis=r.Angle*Vector3.right;
                valid&=Physics.Raycast(r.Point(new Vector3(-4.61f,-.13f,0)),axis,2,BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore);
                for(int bay=0;bay<3;bay++)valid&=r.Wheel(1,bay,now);
                r.revision=++revision;Sync(r);
                {
                    for(int bay=0;bay<3;bay++)
                    {
                        float z=(bay-1)*3.981f;
                        var a=r.Point(new Vector3(-4.66f,-.13f,z));
                        var b=r.Point(new Vector3(4.66f,-.13f,z));
                        Place(visitor,reverse==0?a:b);
                        bool cross=Traverse(visitor,reverse==0?b:a);
                        Check(cross,"cut belt crossing, roll "+expected+", bay "+bay+", stopped "+hull.InverseTransformPoint(Centre(visitor)));
                        valid&=cross;
                    }
                }
                Place(visitor,r.Point(new Vector3(0,-.13f,reverse==0?-7.9f:7.9f)));
                valid&=Traverse(visitor,r.Point(new Vector3(0,-.13f,reverse==0?7.9f:-7.9f)));
                Check(valid,"sinking, occupancy, solid roll and longitudinal entrance "+expected+" / order "+reverse);
                if(reverse==0)
                {
                    var entrance=r.Point(DivePlot.Panel+Vector3.back*1.27f);
                    var pocket=r.Point(DivePlot.Panel+Vector3.forward*.39f);
                    Place(visitor,entrance);
                    Check(!Traverse(visitor,pocket),"sealed iris blocks the viewing recess at "+expected);
                    Place(visitor,entrance);
                    for(int i=0;i<3;i++)for(int n=0;n<r.Required(i);n++)r.Wheel(4,i,now);
                    for(int i=0;i<r.Pigment;i++)r.Wheel(5,0,now);
                    Check(r.Wheel(8,0,now) && !r.Wheel(8,0,now),"a single release per sun iris");
                    r.revision=++revision;Sync(r);
                    Check(Traverse(visitor,pocket) && Traverse(visitor,entrance),"visitor can enter and leave the server iris at "+expected);
                    Check(Physics.Raycast(entrance,Vector3.forward,out var back,3,BoatTestPlayer.EnvironmentMask,
                        QueryTriggerInteraction.Ignore) && back.distance>2,"fixed mural stays solid at "+expected);
                }
            }
            Check(rolls.Count==9,"all nine Plover attitudes and eighteen valve sequences");
            bool traversed=true;
            for(int form=1;form<=3;form++)for(int cut=0;cut<4;cut++)
            {
                hullSite.flood=7;hullSite.dropped=0;
                hullSite.works=new TideWorks{shape=form,pattern=cut,shade=cut%3,planted=now-601,growth=1};
                Call(replica,"ShowWorks",hullSite,0f,0f,session,(1,0));Physics.SyncTransforms();
                var centre=isolated+TideWorks.Reef+Vector3.up*1.25f;
                Place(visitor,centre+Vector3.back*3.52f);
                for(int step=0;step<=16;step++)
                {
                    float z=-3.52f+step*.44f;
                    float y=form==2?1.584f*Mathf.Clamp01((z+2.22f)/4.44f):0;
                    traversed&=Traverse(visitor,centre+new Vector3(0,y,z));
                }
            }
            Check(traversed,"arch, stair and tunnel with every pruning pattern");
            VerifyFulmarVisitors(owner,visitor,isolated+Vector3.up*107,Place,Traverse);
        }
        finally
        {
            if(replica!=null)Call(replica,"Remove");
            players.Remove(2);
            works.planted=planted;works.preview=preview;works.growth=growth;
            owner.enabled=false;
            owner.transform.SetPositionAndRotation(before,direction);
            owner.enabled=true;
            if(other){other.gameObject.SetActive(false);Destroy(other.gameObject);}
            Physics.SyncTransforms();
        }
    }
    void VerifyFulmarVisitors(CharacterController host,CharacterController guest,Vector3 at,
        Action<CharacterController,Vector3> place,Func<CharacterController,Vector3,bool> cross)
    {
        var line=new FulmarLine{at=at,revision=1,marks=7,links=3,arrived=3};
        var type=typeof(CoopSession).GetNestedType("FulmarView",flags);
        var view=Activator.CreateInstance(type,flags,null,new object[]{session.transform,line,true},null);
        void Refresh()
        {
            Call(view,"Show",line,0f,0f);
            Physics.SyncTransforms();
        }
        Vector3 Body(CharacterController c)=>c.transform.TransformPoint(c.center);
        bool Blocks(int op,int n)=>line.ConstructionBlocked(op,n,guest.transform.position,
            guest.GetComponent<BoatTestPlayer>().View.position);
        try
        {
            bool clear=true;
            for(int leg=0;leg<=1;leg++)
            {
                var atWheel=line.Fairlead(leg);
                int slot=leg*2+1;
                foreach(float depth in new[]{1.1f,7f,25f,57f})
                {
                    place(guest,atWheel+Vector3.down*depth);
                    clear&=Blocks(29,slot) && !Blocks(29,3-slot+1);
                }
                place(guest,atWheel+Vector3.back*3+Vector3.down*12);
                clear&=!Blocks(29,slot) && line.Action(29,slot,leg,1200);
                Refresh();
                clear&=!cross(guest,atWheel+Vector3.forward*3+Vector3.down*12);
            }
            Check(clear,"both switchbacks protect a visitor down to the base of each physical fairlead");
            bool walk=true;
            for(int route=0;route<2;route++)
            {
                line=new FulmarLine{at=at,revision=19+route,marks=7,links=3,safe=3,arrived=3,
                    pillars=31,route=route,bay=route+1,loads=12,mouldings=9};
                Refresh();
                var aisle=line.Aisle+Vector3.up*1.14f;
                place(guest,aisle);
                walk&=Blocks(38,0) && line.Action(37,0,0,3000);
                place(guest,aisle+Vector3.right*19.7f+Vector3.forward*.51f);
                place(host,aisle+Vector3.left*19.7f+Vector3.back*.51f);
                walk&=!Blocks(38,0) && line.Action(38,0,0,3100);
                line=JsonUtility.FromJson<FulmarLine>(JsonUtility.ToJson(line));
                Refresh();
                var span=(Transform)Get(view,"span");
                walk&=span && span.gameObject.activeSelf && span.position==line.Aisle;
                walk&=cross(host,aisle+Vector3.back*.51f) && cross(guest,aisle+Vector3.forward*.51f);
                walk&=line.Inside(Body(host)) && line.Inside(Body(guest));
                walk&=cross(host,aisle+Vector3.right*19.7f+Vector3.back*.51f) &&
                    cross(guest,aisle+Vector3.left*19.7f+Vector3.forward*.51f);
                walk&=!line.Inside(Body(host)) && !line.Inside(Body(guest));
                // A snapshot from before assembly must retire the same-anchor
                // span synchronously, including all four physical barriers.
                line.open=false;
                Refresh();
                walk&=span && !span.gameObject.activeSelf && Get(view,"span")==null;
                place(guest,aisle+Vector3.back*2.74f);
                walk&=cross(guest,aisle+Vector3.forward*2.74f);
            }
            Check(walk,"two controllers can pass, leave opposite ends and swim across a restored unbuilt gallery on both routes");
        }
        finally{Call(view,"Remove");}
    }
    void VerifyCodeFork(DivePlot site)
    {
        bool malformed=true;
        foreach(string s in new[]{null,"","12345678","1000000000","100000000x"," 12345678","10000x000","77777 777","-12345678","١٠٠٠٠٠٠٠٠","099999999","779477248","999999999"})
            malformed&=!TideWorks.TryCode(s,out int bad) && bad==0;
        Check(malformed,"reject incomplete, overflowing, mixed, signed and out-of-range plans");
        var random=new System.Random(1091);
        bool wire=true;
        const long at=20000;
        for(int j=0;j<1024;j++)
        {
            int original=j==0?100000000:j==1?779477247:random.Next(100000000,779477248);
            string digits=Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(original.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if(!TideWorks.TryCode(digits,out int key) || original!=key ||
               !TideWorks.Unpack(key,out var w,out int cuts,out int trim,out int first)){wire=false;break;}
            var donor=new DivePlot{kind=1,seed=528,trim=trim,holes=cuts,first=first,flood=7,opened=true,reports=23,works=w};
            w.inspected=3;w.growth=1;w.preview=w.tracing=at+40;
            var peer=new DivePlot{kind=1,seed=907,bed=site.bed+Vector3.down*9};
            var received=JsonUtility.FromJson<CoopInput>(JsonUtility.ToJson(new CoopInput{type="cove",slot=52,specimen=key}));
            if(received.specimen!=key || !TideWorks.Apply(received.specimen,peer,at)){wire=false;break;}
            wire&=peer.seed==907 && peer.flood==0 && !peer.opened && peer.reports==0 && peer.planFirst==first+1 &&
                peer.holes==cuts && peer.trim==trim && peer.Workshop.inspected==0 && peer.Workshop.tracing==0 &&
                peer.Workshop.preview==0 && peer.Workshop.Growth(at)==0;
            for(int i=0;i<3;i++)wire&=peer.Wheel(3,(first+i)%3,at);
            wire&=peer.Moving && !TideWorks.Apply(key,peer,at);
            peer.dropped=0;
            wire&=peer.Workshop.Plan(peer)==key && peer.Workshop.Adjust(40,j%3,at+1) &&
                peer.Workshop.Plan(peer)!=key && w.Plan(donor)==key && donor.opened && donor.reports==23;
            peer.holes=7;peer.reports=14;peer.opened=true;
            int oldRoll=peer.roll;
            wire&=TideWorks.Apply(key,peer,at+4) && peer.roll==oldRoll && peer.holes==7 && peer.reports==14 && peer.opened;
        }
        Check(wire,"1,024 UTF-8 plans through command serialization, fresh placement, manual flooding, fork and settled fit");
        var blocked=new DivePlot{kind=1,bed=site.bed+Vector3.up*12};
        var stair=new TideWorks{shape=2};
        int code=stair.Plan(blocked);
        Check(!TideWorks.Apply(code,blocked,at) && blocked.works==null && blocked.holes==0 &&
            !TideWorks.Apply(code,null,at),"overlong supports and missing receiver leave no partial workshop");
    }
}
#endif
