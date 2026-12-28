using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class TableView
        {
            readonly Transform[] curtains=new Transform[3],boats=new Transform[3],reflections=new Transform[3];
            readonly Transform[,] rigs=new Transform[3,3];
            readonly Light[] footlights=new Light[3];
            Transform inspector,extra;

            void BuildHaunting(Camera camera)
            {
                Transform Fit(string model,Transform parent,Vector3 p,float size)
                {
                    var t=FoundryPart(model,parent,p);
                    t.localScale=Vector3.one*size;
                    return t;
                }
                Transform Actor(string title,Vector3 p)
                {
                    var t=NewPart(title,table,p);
                    Fit("StillwaterKeeper",t,Vector3.zero,1);
                    Fit("StillwaterHelmet",t,Vector3.up*1.47f,1);
                    t.localScale=Vector3.one*.39f;
                    return t;
                }
                table.name="The fourth guest";
                Fit("VoluteFloor",table,new Vector3(0,-.41f,0),1.15f);
                Fit("RedstartBoard",table,Vector3.zero,1.19f);
                var wall=Fit("RedstartBoard",table,new Vector3(0,.69f,.639f),1.28f);
                wall.localRotation=Quaternion.Euler(-90,0,0);
                for(int i=0;i<3;i++)
                {
                    float x=(i-1)*.924f;
                    var bay=NewPart("Wing "+(i+1),table,new Vector3(x,.064f,0));
                    curtains[i]=Fit("RedstartBlind",bay,new Vector3(0,0,-.025f),3.31f);
                    rigs[i,0]=Fit("MatchbookLens",bay,new Vector3(0,0,.252f),6.56f);
                    rigs[i,1]=Fit("RedstartBlind",bay,new Vector3(0,0,.254f),2.34f);
                    rigs[i,2]=Fit("SemaphoreBell",bay,new Vector3(0,.748f,.214f),1.09f);
                    Fit("SemaphoreCord",bay,new Vector3(0,.755f,.214f),.49f);
                    boats[i]=Fit("SwallowFloat",bay,new Vector3(0,.119f,-.297f),.25f);
                    reflections[i]=Fit("SwallowFloat",bay,new Vector3(0,.121f,-.495f),.184f);
                    Fit("RedstartPin",bay,new Vector3(-.333f,0,-.452f),1.12f);
                    var lamp=NewPart("Footlight",bay,new Vector3(-.272f,.213f,-.472f)).gameObject.AddComponent<Light>();
                    lamp.range=1.45f;lamp.color=new Color(1,.66f,.32f);footlights[i]=lamp;
                }
                inspector=Actor("Inspector",new Vector3(-1.481f,.049f,-.122f));
                extra=Actor("Unlisted guest",new Vector3(1.454f,.057f,.051f));
                var fill=NewPart("Moonlight",table,new Vector3(1.07f,1.89f,-1.59f)).gameObject.AddComponent<Light>();
                fill.color=new Color(.47f,.746f,1);fill.range=5;fill.intensity=2.74f;
                camera.fieldOfView=38;
                camera.transform.localPosition=new Vector3(0,1.13f,-3.43f);
                camera.transform.LookAt(table.position+Vector3.up*.492f);
            }

            internal static string HauntHelp(SignalTable t,int seat)
            {
                if(t.End)return "Return to the lodge to rig another show";
                string action=t.turn!=seat?"Seat "+(t.turn+1)+" inspects":"1 Mirror   2 Shutter   3 Bell";
                if(t.Count==1)action+="   ·   Space to fool inspector";
                return action+"   ·   N  "+((t.hauntVotes&1<<seat)==0?"Allow anomaly":"Opt out")+
                    "  "+HarborLog.Bits(t.hauntVotes)+"/"+t.Count;
            }

            string ShowHaunting(SignalTable t,int seat)
            {
                long now=FulmarLine.Clock;
                bool safe=t.BlindSpot(now);
                float phase=t.Pulse(now)*(.002f*Mathf.PI/3.5f);
                inspector.gameObject.SetActive(t.Count==1);
                inspector.localRotation=Quaternion.Euler(0,safe?-84:86,0);
                extra.gameObject.SetActive(t.FourthGuest);
                extra.localRotation=Quaternion.Euler(0,188+12*Mathf.Sin(phase),0);
                for(int i=0;i<3;i++)
                {
                    bool active=i==t.step && !t.End,shown=i<t.step;
                    int trick=SignalTable.Digit(t.layout,i);
                    curtains[i].localPosition=Vector3.MoveTowards(curtains[i].localPosition,
                        new Vector3(0,shown?.845f:0,-.025f),Time.unscaledDeltaTime*1.66f);
                    for(int j=0;j<3;j++)rigs[i,j].gameObject.SetActive(shown && j==trick);
                    float wave=Mathf.Sin(phase+i*1.7f);
                    rigs[i,0].localRotation=Quaternion.Euler(0,180+wave*35,0);
                    rigs[i,1].localRotation=Quaternion.Euler(0,wave*86,0);
                    rigs[i,2].localRotation=Quaternion.Euler(0,0,33*wave);
                    boats[i].gameObject.SetActive(active||shown);
                    boats[i].localPosition=new Vector3(.174f*wave,.106f+(trick==2?.13f*Mathf.Abs(wave):0),-.299f);
                    reflections[i].gameObject.SetActive((active||shown) && trick==0);
                    reflections[i].localPosition=new Vector3(-.174f*wave,.097f,-.512f);
                    footlights[i].intensity=!(active||shown)?.16f:trick==1 && wave<-.3f?.03f:active?1.85f:.79f;
                }
                if(t.End)return t.won?"All three rigs exposed   ·   Inspector fooled "+t.fooled+" / 3   ·   "+t.tilt+" misses":"Curtain down";
                return "Wing "+(t.step+1)+"   ·   "+SignalTable.Symptoms[SignalTable.Digit(t.layout,t.step)]+
                    (t.FourthGuest?"   ·   E   Record fourth guest":t.witness && t.hauntVotes==t.crew?"   ·   Fourth guest noted":
                    t.Count==1?(safe?"   ·   Looking away!":"   ·   Watching"):"   ·   "+t.tilt+" misses");
            }
        }
    }
}
