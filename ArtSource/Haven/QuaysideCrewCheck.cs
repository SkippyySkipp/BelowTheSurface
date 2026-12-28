#if UNITY_EDITOR
using System;
using BelowTheSurface.Inventory;
using UnityEngine;

public partial class HousingCheck
{
    void VerifyQuaysideCrew()
    {
     var book=new SaltLoft();
     for(int i=0;i<9;i++){
       book.edition++;book.lead=i/3;book.stat=i%3;book.figure=321+i;book.issueDay=2;
       Check(!book.Mail(2)&&book.Mail(3)&&!book.Mail(3)&&book.HasCourier,"delivery");
       Check(book.Interview(book.pressIssue,1)==null&&book.Interview(book.pressIssue-1,0)==null,"stale");
       Check(book.Interview(book.pressIssue,0)!=null&&book.Interview(book.pressIssue,0)==null,"meet");
       book.edition++;book.lead=(i+1)%3;book.stat=(i+2)%3;book.figure=42;
       book=JsonUtility.FromJson<SaltLoft>(JsonUtility.ToJson(book.Project(true)));
       Check(book.pressFigure==321+i&&book.PressIndex==i&&book.HasCourier,"freeze");
       Check(book.Interview(book.pressIssue,1)!=null&&!book.HasCourier&&book.PressPage(i)==i,"cargo");
       Check(book.Project(false).pressIssue==0&&book.Project(false).pressArchive==0,"privacy");
     }
     Check(book.pressArchive==511,"all nine");
     var legacy=new SaltLoft{edition=7,delivery=7,lead=1,stat=2,figure=18};
     Check(legacy.Mail(6)&&legacy.HasCourier&&!legacy.Mail(6),"old career");
     Check(QuayTour.Begin(legacy,1,default,0,35)==null,"no show");
     for(int i=0;i<27;i++)for(int d=0;d<3;d++)for(int side=0;side<2;side++)for(int a=0;a<2;a++){
       var h=new SaltLoft{visit=i+1,tourArrival=d};
       var r=QuayTour.Begin(h,1,default,90,24+(i%20));
       Check(r!=null&&!h.FileCircuit(r),"no shortcut");
       r.Press(4);Check(r.lights==0,"no false cue");
       if(a==1)r.Press(side==0?8:16);
       bool resumed=false;
       for(int n=0;n<2300&&!r.Complete;n++){
          if(r.Cue)r.Press(4);
          if(r.stage==1&&!resumed){
             r=JsonUtility.FromJson<QuayTour>(JsonUtility.ToJson(r));resumed=true;
          }
          if(r.stage==2&&a==1&&r.pilot==-1)r.Press(8);
          float steer=(r.stage==2?0:side==0?-3.6f:3.6f)-r.across;
          r.Advance(.05f,a==1?0:r.stage==0?1:-1,a==1?0:Math.Clamp(steer*2,-1,1),false);
       }
       Check(r.Valid&&r.Complete&&r.arrival==d+3*side&&r.assisted==(a==1)&&r.lights==7&&resumed,"docking "+i+","+d+","+side+","+a+" stage="+r.stage+" lights="+r.lights);
       h.visit=i+2;Check(!h.FileCircuit(r),"stale layout");
       h.visit=i+1;Check(h.FileCircuit(r)&&!h.FileCircuit(r),"file once");
       h=JsonUtility.FromJson<SaltLoft>(JsonUtility.ToJson(h.Project(true)));
       Check(h.circuitCount==1&&h.circuitAudience==1<<r.Plan.Group&&h.circuitLights==7<<(3*r.Plan.Group)&&h.circuitBest==r.Plan.Score+18+(a==1?0:4),"owner record");
       Check(h.Project(false).circuitCount==0&&h.Project(false).circuitLights==0,"private");
     }
     VerifyExhibitionJourneys();
    }

    void VerifyExhibitionJourneys()
    {
        for(int key=0;key<27;key++)
        {
            var book=new SaltLoft{visit=key+1,tourArrival=key%6};
            int original=book.tourArrival;
            for(int pass=0;pass<3;pass++)
            {
                bool tow=pass!=1;
                var route=QuayTour.Begin(book,1,Vector3.zero,141,pass==0?30:48,true);
                Check(route.Valid&&route.journey&&route.displays==book.circuitGifts,"display previous gifts on the correct pier");
                int stops=0;
                for(int frame=0;frame<3400&&!route.Complete;frame++)
                {
                    if(route.stage==4)
                    {
                        int prior=route.leg;
                        int missed=route.Missed;
                        Check(prior==stops++&&route.Plan.Group==(key+prior)%3&&
                            Math.Abs(route.distance-route.Station(prior))<.17f&&
                            Math.Abs(route.across-QuayTour.Berth(prior))<.54f,"stop at the actual invitation berth");
                        Check(route.ApplauseCount==stops&&route.Gift&&route.lights==7&&!book.FileCircuit(route),
                            "each audience reacts once, without premature filing");
                        if(key==0)route=JsonUtility.FromJson<QuayTour>(JsonUtility.ToJson(route));
                        route.Press(pass==0?4:pass==1?8:16);
                        if(prior==2)Check(route.stage==2,"all three groups before the return");
                        else if(pass==1)Check(route.Plan.Item(route.Plan.Clear)==missed,"move the screen away from the missed piece");
                        else if(pass==2)Check(route.Plan.Item(route.Plan.Stop(0))==missed,"first reveal depends on the boarding side");
                    }
                    if(route.Cue)
                    {
                        route.Press(4);
                        if(route.Requested)
                        {
                            int before=route.Dwell(route.Active);
                            route.Press(route.DetailKey);
                            Check(route.Gift&&route.Dwell(route.Active)==before+3,"an individual follow-up earns time and a souvenir");
                        }
                    }
                    if(tow&&route.pilot<0&&route.stage is 0 or 2)route.Press(8);
                    float target=route.stage==2?0:QuayTour.Berth(route.leg);
                    route.Advance(.05f,tow?0:route.stage==2?-1:1,tow?0:Math.Clamp((target-route.across)*2,-1,1),false);
                }
                Check(stops==3&&route.Complete&&route.Valid&&route.served==7&&route.shown==511&&
                    route.assisted==tow&&book.FileCircuit(route)&&!book.FileCircuit(route),"three piers then home, one receipt");
                if(key==0&&pass==0)
                {
                    var forged=JsonUtility.FromJson<QuayTour>(JsonUtility.ToJson(route));
                    forged.filed=false;forged.distance=forged.length;
                    Check(!book.FileCircuit(forged),"a forged stage cannot file before the launch reaches port");
                    forged.distance=0;forged.applause=7;
                    Check(!book.FileCircuit(forged),"three responses from one audience cannot stand in for the other piers");
                }
                book=JsonUtility.FromJson<SaltLoft>(JsonUtility.ToJson(book.Project(true)));
                Check(book.visit==key+1&&book.tourArrival==original&&book.circuitLast==route.applause&&
                    book.circuitJourneys==pass+1&&HarborLog.Bits(book.circuitGifts)==3*(pass+1),
                    "save guest reactions and rotate invitations without rewriting the loft");
                var other=book.Project(false);
                Check(other.circuitGifts==0&&other.circuitLast==0&&other.circuitJourneys==0,"visitor copy omits private archive");
            }
            Check(book.circuitGifts==511&&book.circuitLights==511,"all nine combinations can be collected");
        }
        var log=new SaltLoft{visit=1};
        var mistake=QuayTour.Begin(log,1,Vector3.zero,0,30,true);
        mistake.Press(8);
        for(int i=0;i<770&&!mistake.answered;i++)
        {
            if(mistake.Cue&&mistake.Requested)
            {
                mistake.Press(4);
                mistake.Press(mistake.DetailKey==8?16:8);
                mistake.Press(mistake.DetailKey);
            }
            mistake.Advance(.05f,0,0,false);
        }
        Check(mistake.answered&&!mistake.Gift&&!log.FileCircuit(mistake)&&log.circuitCount==0,
            "a missed cue cannot be retried by sending both inputs, abandoning grants nothing");
    }
}
#endif
