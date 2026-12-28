using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static string TourCaption(QuayTour r)
        {
            string pier=ExhibitionPlan.Piers[r.Plan.Group];
            if(r.Complete)return "Three piers   ·   "+HarborLog.Bits(r.shown)+"/9 exhibits demonstrated   ·   "+
                HarborLog.Bits(r.gifts)+" souvenirs   ·   K Recall";
            if(r.stage==0)return (r.leg+1)+"/3   "+pier+"   ·   "+(r.leg==1?"Right":"Left")+"   "+
                Mathf.CeilToInt(r.ToGo)+" m   ·   W Go   A / D Steer   B Brake   Q Tow   K Cancel";
            if(r.stage==4)
            {
                if(r.clock%10<3.5f)return r.Reaction+"   ·   "+(r.leg==2?"E Head home":"Q Clear   R First   E Keep");
                string times="Cases   "+r.Dwell(0)+"s / "+r.Dwell(1)+"s / "+r.Dwell(2)+"s";
                return times+"   ·   "+(r.leg==2?"E Head home":"Missed "+SaltLoft.Models[r.Missed]+
                    "   ·   Q Clear view   R Show first   E Keep");
            }
            string item=SaltLoft.Models[r.Showing];
            string title=SaltLoft.Audience[r.Plan.Group]+"   ·   "+item+"   ·   ";
            if(r.Watch<0)return title+"Requested   "+SaltLoft.Models[r.request]+"   ·   K Recall";
            if(r.Cue)return title+"E   "+ExhibitionPlan.Reveals[r.Showing]+(r.Requested?"   ·   Requested":"");
            if(r.Requested && r.Lit)
            {
                if(!r.answered)return title+(r.DetailKey==8?"Q":"R")+"   "+r.Detail;
                if(r.Gift)return ExhibitionPlan.Read(r.Plan.Group*3+r.request)+"   ·   Souvenir on return";
                return title+"The guests wanted a closer look. Try again next tour.";
            }
            return title+(r.Lit?"Demonstrated":"Watching")+"   ·   "+Mathf.FloorToInt(r.Watch)+" s   ·   K Recall";
        }

        sealed partial class CircuitView
        {
            readonly Transform[] piers=new Transform[3],wheels=new Transform[3],souvenirs=new Transform[9];
            readonly Transform[] festoons=new Transform[3],shoreFans=new Transform[5];
            readonly Transform[,] queues=new Transform[3,2];
            readonly LineRenderer[] berths=new LineRenderer[3];
            readonly Light[] beacons=new Light[3];
            readonly Material[] threads=new Material[3];
            static readonly Color[] Colors={new(1,.646f,.135f),new(1,.31f,.113f),new(.218f,.94f,.924f)};
            static Transform Fit(string id,Transform parent,Vector3 p,float scale=1,float yaw=0)
            {
                var piece=FoundryPart(id,parent,p);
                piece.localRotation=Quaternion.Euler(0,yaw,0);
                piece.localScale=Vector3.one*scale;
                return piece;
            }
            void PrepareLanding(int i,int group)
            {
                var pier=piers[i];
                for(int j=0;j<2;j++)
                {
                    var p=new Vector3((i==1?1:-1)*(2.29f+(j==0?-.449f:.449f)),0,.92f);
                    var body=queues[i,j]=NewPart("Waiting guest",pier,p);
                    float size=group==0?.684f:group==1?.933f:.856f;
                    body.localScale=Vector3.one*(size-.048f*j);
                    Fit("StillwaterKeeper",body,Vector3.zero);
                    Fit("StillwaterHelmet",body,Vector3.up*1.47f);
                }
                // The station strings brass lights above its miniature collection
                // after all three exhibits have earned a close inspection here.
                var trim=festoons[i]=NewPart("Honor lights",pier,Vector3.zero);
                for(int side=-1;side<=1;side+=2)
                    Fit("SemaphoreCord",trim,new Vector3(side*2.59f,0,-1.13f),1).localScale=new Vector3(3,2.71f,3);
                var wire=FineLine(trim,threads[i],.024f,25);
                for(int n=0;n<25;n++)
                {
                    float u=(n-12)/12f;
                    var p=new Vector3(2.59f*u,2.13f+.58f*u*u,-1.13f);
                    wire.SetPosition(n,p);
                    if(n%4==0)Fit("CurlewLamp",trim,p,.668f);
                }
            }
            void BuildTour(QuayTour trip)
            {
                for(int i=0;i<3;i++)
                {
                    int group=trip.GroupAt(i);
                    float sign=i==1?1:-1;
                    float at=trip.Station(i)-trip.length;
                    var pier=piers[i]=NewPart(ExhibitionPlan.Piers[group],root,new Vector3(sign*7.66f,0,at));
                    pier.localRotation=Quaternion.Euler(0,sign>0?-90:90,0);
                    Fit("StillwaterPontoon",pier,Vector3.zero).localScale=new Vector3(.974f,1,.578f);
                    if(group==0)
                    {
                        // Leave an aisle between the counter and the souvenir
                        // stands. The rear pair of posts must stay on the float.
                        Fit("StillwaterSail",pier,new Vector3(0,0,-.562f)).localScale=new Vector3(1.063f,1.063f,.937f);
                        Fit("GuillemotBench",pier,new Vector3(1.16f,0,-.577f),1.23f,90);
                        Fit("VellumFrame",pier,new Vector3(-.706f,.803f,-.986f),1.11f,180);
                        Fit("VellumSeal",pier,new Vector3(-.706f,.803f,-.87f),1.46f,180);
                    }
                    else if(group==1)
                    {
                        Fit("GuillemotWinch",pier,new Vector3(-1.66f,0,-.601f),1.98f,90);
                        Fit("GuillemotWinch",pier,new Vector3(1.66f,0,-.601f),1.98f,-90);
                        // Use the matching cast hatch and spindle. The flywheel
                        // turns on its axle instead of wobbling around the wheel rim.
                        // In this local frame +Z faces the visiting launch.
                        var pump=Fit("VaultDrum",pier,new Vector3(0,0,-.377f),1.04f);
                        var door=Fit("VaultHatch",pump,Vector3.up*1.02f);
                        wheels[i]=Fit("VaultWheel",door,Vector3.forward*.258f);
                    }
                    else
                    {
                        for(int k=-2;k<=2;k++)
                        {
                            var fan=shoreFans[k+2]=Fit((k&1)==0?"NacreFan":"CormorantKelp",pier,
                                new Vector3(k*.879f,0,-.847f+.12f*(k&1)),k==0?1.568f:.904f,k*23);
                            if((k&1)==0)TintStudy(fan,10);
                        }
                        Fit("GuillemotJar",pier,new Vector3(1.31f,0,-.123f),1.21f);
                    }
                    for(int item=0;item<3;item++)
                    {
                        var p=new Vector3((item-1)*.721f,0,group==0?1.239f:.711f);
                        Fit("VesperTile",pier,p,.701f);
                        var token=Fit(item==0?"SwallowFloat":item==1?"SwallowBird":"NacreFan",pier,
                            p+Vector3.up*(item==1?.338f:.171f),item==2?.43f:.73f,item==1?-92:180);
                        if(item==2)TintStudy(token,10);
                        souvenirs[group*3+item]=token;
                    }
                    var glow=beacons[i]=NewPart("Station lamp",pier,new Vector3(0,1.769f,1.153f)).gameObject.AddComponent<Light>();
                    glow.color=Colors[group];glow.range=4.51f;
                    threads[i]=ThreadColor(Colors[group]*1.67f);
                    PrepareLanding(i,group);
                    var mark=berths[i]=FineLine(root,threads[i],.115f,49);
                    for(int j=0;j<=48;j++)
                    {
                        float a=j*Mathf.PI/24;
                        mark.SetPosition(j,new Vector3(QuayTour.Berth(i)+Mathf.Cos(a)*1.22f,0,at+Mathf.Sin(a)*1.22f));
                    }
                }
            }
            void FloatTour(QuayTour trip)
            {
                int earned=trip.gifts|trip.displays;
                for(int i=0;i<3;i++)
                {
                    var p=piers[i].position;
                    p.y=WaterHeightSampler.Sample(p).height+.663f;
                    piers[i].position=p;
                    bool active=trip.leg==i && trip.stage is 0 or 1 or 4;
                    bool attending=trip.leg==i && trip.stage is 1 or 4;
                    bool complete=((earned>>(trip.GroupAt(i)*3))&7)==7;
                    festoons[i].gameObject.SetActive(complete);
                    for(int j=0;j<2;j++)
                    {
                        var guest=queues[i,j];
                        guest.gameObject.SetActive(!attending);
                        if(!attending)guest.localRotation=Quaternion.Euler(0,
                            180+(j==0?-1:1)*14+Mathf.Sin(Time.time*.87f+j)*12,0);
                    }
                    beacons[i].intensity=active?3.68f+.64f*Mathf.Sin(Time.time*2):.67f;
                    if(wheels[i])wheels[i].localRotation=Quaternion.AngleAxis(Time.time*18,Vector3.forward);
                    berths[i].gameObject.SetActive(active && trip.stage==0);
                    var goal=root.TransformPoint(new Vector3(QuayTour.Berth(i),0,trip.Station(i)-trip.length));
                    berths[i].transform.localPosition=Vector3.up*(WaterHeightSampler.Sample(goal).height+.101f-root.position.y);
                }
                for(int i=0;i<5;i++)
                    shoreFans[i].localRotation=Quaternion.Euler(0,(i-2)*23,Mathf.Sin(Time.time*1.49f+i)*3.18f);
                for(int i=0;i<9;i++)souvenirs[i].gameObject.SetActive((earned&1<<i)!=0);
            }
            void ReleaseTour()
            {
                foreach(var material in threads)if(material)Destroy(material);
            }
        }
    }
}
