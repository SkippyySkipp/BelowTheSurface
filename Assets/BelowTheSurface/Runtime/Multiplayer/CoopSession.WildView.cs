using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal sealed partial class PackVista
        {
            readonly Transform[] shoal=new Transform[9],banks=new Transform[3],waveFront=new Transform[3];
            Transform inlet,meadow,strand,calf;
            MeshRenderer calfBody;
            readonly MaterialPropertyBlock calfStroke=new();
            float dart=-1;
            Vector3 jetOrigin;
            Quaternion jetPose;
            MeshRenderer[] chromatophores;
            readonly MeshRenderer[][] mimicSchool=new MeshRenderer[3][];
            readonly Transform[] reefBays=new Transform[3];
            Transform reefModel;
            readonly MaterialPropertyBlock colour=new();
            int pattern=-1,schoolPattern=-2,sounded,heard=-1,wildVersion,reefStamp=-1;
            float soundTime;
            internal int leaf=-1;
            internal bool Reading=>game==1 && leaf>=0;
            internal void Fieldbook(PackRun r,bool open)
            {
                if(game!=1)return;
                dart=-1;
                if(open)Swim(r,false);
                leaf=open?0:-1;
                if(open && r.WildCount!=0)
                    while(leaf<8 && !r.WildPage(leaf))leaf++;
                heard=-1;
            }
            internal void Page(int direction)
            {
                if(Reading)leaf=(leaf+9+(direction<0?-1:1))%9;
            }
            void BuildTrail()
            {
                chromatophores=players[0].GetComponentsInChildren<MeshRenderer>();
                calf=Pod(.374f);
                calf.name="Humpback calf";
                calfBody=calf.GetComponent<MeshRenderer>();
                calf.gameObject.SetActive(false);
                strand=Fit("ChorusStrand",space,new Vector3(0,-1.164f,-.47f));
                TintStudy(strand,32);
                inlet=Fit("ChorusScuttle",space,new Vector3(-2.236f,-.071f,1.683f),.992f,17);
                meadow=NewPart("Kelp pass",space,new Vector3(0,-1.643f,1.664f));
                for(int j=0;j<5;j++)
                {
                    var kelp=Fit("CormorantKelp",meadow,new Vector3((j-2)*.613f,0,.413f*Mathf.Sin(j)),.762f+.242f*Mathf.Cos(j*3.63f),j*37);
                    TintStudy(kelp,37);
                }
                for(int i=0;i<3;i++)
                {
                    banks[i]=Fit("ChorusClam",space,new Vector3((i-1)*1.824f,-1.164f,-.47f),1.41f,i*41);
                    waveFront[i]=Fit("ChorusRipple",space,Vector3.zero);
                    TintStudy(waveFront[i],40);
                }
                for(int i=0;i<shoal.Length;i++)shoal[i]=Fit("ChorusShoal",space,Vector3.zero,.591f+.228f*Mathf.Sin(i*2.423f),71);
                for(int i=0;i<3;i++)mimicSchool[i]=shoal[i].GetComponentsInChildren<MeshRenderer>();
            }
            // A distant, camera-only version of the crew's settled hull.
            // Preserve the open bays and roll without creating a live cove.
            void ReefBackdrop(PackRun r,bool visible)
            {
                if(visible && !reefModel)
                {
                    reefModel=NewPart("Plover across the channel",space,new Vector3(-.51f,.12f,5.59f));
                    reefModel.localScale=Vector3.one*.337f;
                    foreach(string piece in new[]{"CutwaterProw","CutwaterStern","PloverRibs","PloverKeel","PloverMain","PloverUpper"})
                        FoundryPart(piece,reefModel,Vector3.zero);
                    for(int i=0;i<3;i++)
                    {
                        var at=Vector3.forward*((i-1)*3.981f);
                        reefBays[i]=NewPart("Opening",reefModel,at);
                        for(int side=0;side<2;side++)
                        {
                            var q=Quaternion.Euler(0,180*side,0);
                            FoundryPart("PloverBelt",reefBays[i],Vector3.zero).localRotation=q;
                            FoundryPart("PloverRail",reefModel,at).localRotation=q;
                            FoundryPart("PloverBilge",reefModel,at).localRotation=q;
                        }
                    }
                }
                if(!reefModel)return;
                reefModel.gameObject.SetActive(visible);
                if(!visible || reefStamp==r.wildReef)return;
                reefStamp=r.wildReef;
                reefModel.localRotation=Quaternion.Euler(0,81,0)*Quaternion.Euler(0,0,r.ReefRoll);
                for(int i=0;i<3;i++)reefBays[i].gameObject.SetActive((r.ReefHoles&(1<<i))==0);
            }
            void Pigment(MeshRenderer[] parts,int id)
            {
                // Negative values request local, body-locked pigmentation.
                // The separate field observation still uses paired patterns.
                int seed=id==0?1:id==1?2:0;
                foreach(var part in parts)
                {
                    part.GetPropertyBlock(colour);
                    colour.SetVector("_Petrel",id<0?new Vector4(0,0,0,3):new Vector4(0,-1-seed,0,34));
                    SaltglassFinish.Apply(part,colour);
                }
            }
            void BlendSkin(int id)
            {
                if(pattern==id)return;
                pattern=id;
                Pigment(chromatophores,id);
            }
            void ShowMigration(PackRun r,float t,float dt,out Vector3 eye,out Vector3 focus)
            {
                if(Swimming && r.done)Swim(r,false);
                int body=Reading?leaf/3:r.done?2:r.Nature;
                // The escape is visible to all observers of a live transition.
                // A new input or a journal visit can cut straight to the ray.
                if(!Swimming && !Reading && dart<0 && body==1 && heard==0 && r.phase==0 && wildVersion+1==r.version)
                {
                    dart=0;
                    jetOrigin=players[0].localPosition;
                    jetPose=players[0].localRotation;
                }
                if(Reading || body!=1 || r.phase!=0 || dart>=0 && wildVersion!=r.version && dart>0)dart=-1;
                if(dart>=0)
                {
                    dart+=dt;
                    if(dart<1.34f)
                    {
                        for(int i=0;i<3;i++){banks[i].gameObject.SetActive(false);waveFront[i].gameObject.SetActive(false);}
                        strand.gameObject.SetActive(false);
                        float u=Mathf.Clamp01(dart/1.34f);
                        var q=r.wakeRoute==0?inlet.localPosition:new Vector3((r.wakeRoute-1)*1.67f,.236f,1.377f);
                        var course=Quaternion.Euler(0,r.wakeRoute==0?17:0,0);
                        var end=q+course*Vector3.forward*1.56f;
                        var smooth=Mathf.SmoothStep(0,1,u);
                        var bend=q-course*Vector3.forward*.236f;
                        players[0].localPosition=Vector3.Lerp(Vector3.Lerp(jetOrigin,bend,smooth),Vector3.Lerp(bend,end,smooth),smooth);
                        players[0].localRotation=Quaternion.Slerp(jetPose,course,Mathf.Min(1,u*2.7f));
                        for(int j=0;j<10;j++)jointed[j].localRotation=Quaternion.Euler(7*Mathf.Sin(t*8+j),3*Mathf.Cos(t*7+j),0);
                        focus=Vector3.Lerp(jetOrigin*.78f,q,smooth);
                        eye=focus+new Vector3(1.31f,1.091f,-5.51f);
                        wildVersion=r.version;
                        return;
                    }
                    dart=-1;
                }
                int lane=Reading?leaf%3:body==0?r.second:body==1?r.first:r.shoalWake;
                int route=Reading && body==0?lane:body==0?r.second:r.wakeRoute;
                float drift=1-Mathf.Exp(-dt*3.477f);
                bool pulse=Reading?r.WildPage(leaf):r.phase==1 && !r.done;
                bool sketch=Reading && r.HasStudy(leaf);
                bool rim=body==2 && (Reading?sketch:!r.done && (r.SideSignal || r.calfPass==2));
                bool divided=body==2 && !Reading && r.SplitCall;
                ReefBackdrop(r,route==0 && body!=2);
                keyLight.color=r.ReefTint==0?new Color(1,.79f,.56f):r.ReefTint==1?new Color(.47f,.95f,1):new Color(.87f,.68f,1);
                // A moving target, visible in both overview and swim view.
                // Pigment updates only at the turn of a school, not per frame.
                int marking=body!=0?-1:Reading?lane:r.Good;
                if(marking!=schoolPattern)
                {
                    schoolPattern=marking;
                    foreach(var patch in mimicSchool)Pigment(patch,marking);
                }
                if(heard!=body || wildVersion!=r.version && r.phase==1 && r.Report.Length>0)
                {
                    sounded=0;soundTime=t;
                    if(heard==body && !Reading && pulse && body==2)DiveAudio.Play("Bell",.17f);
                }
                if(body==2 && heard!=body)calf.localPosition=new Vector3(2.94f,.71f,1.122f);
                heard=body;wildVersion=r.version;
                for(int i=0;i<3;i++)
                {
                    players[i].gameObject.SetActive(i==body);
                    banks[i].gameObject.SetActive(body==1);
                }
                strand.gameObject.SetActive(body==1);
                calf.gameObject.SetActive(body==2);
                inlet.gameObject.SetActive(route==0 && body!=2);
                meadow.gameObject.SetActive(route==1 && body!=2);
                // The school opens around the animal. Individual bodies keep
                // their length. Only the heading and the path through water vary.
                for(int i=0;i<shoal.Length;i++)
                {
                    float split=(route==2 || divided)?(i%2==0?1:-1)*.518f:0;
                    var fish=shoal[i];
                    float a=t*.71f+i*.476f;
                    if(body==0 && i<3)
                    {
                        float turn=(!Reading && r.third==1?-1:1);
                        float arc=t*1.13f*turn+i*.68f;
                        fish.localPosition=new Vector3((lane-1)*1.72f+.88f*Mathf.Sin(arc),
                            .591f+i*.184f+.121f*Mathf.Cos(arc),.51f+.411f*Mathf.Cos(arc));
                        fish.localRotation=Quaternion.LookRotation(turn*new Vector3(.88f*Mathf.Cos(arc),-.121f*Mathf.Sin(arc),-.411f*Mathf.Sin(arc)));
                        fish.localScale=Vector3.one*(.96f+.073f*i);
                        continue;
                    }
                    if(i<3)fish.localScale=Vector3.one*(.591f+.228f*Mathf.Sin(i*2.423f));
                    fish.localPosition=new Vector3(1.4f+1.676f*Mathf.Sin(a),.428f+.182f*Mathf.Cos(2*a)+split+(i%3)*.136f,
                        2.104f+.826f*Mathf.Cos(a)+.224f*(i%3));
                    if(divided)fish.localPosition+=new Vector3(-.37f,.016f,-1.51f);
                    fish.localRotation=Quaternion.LookRotation(new Vector3(1.676f*Mathf.Cos(a),-.364f*Mathf.Sin(2*a),-.826f*Mathf.Sin(a)))*
                        Quaternion.Euler(0,6*Mathf.Cos(9*t+i),0);
                }
                var wildlife=players[body];
                float clock=t-soundTime;
                float beat=Mathf.Repeat(clock,3.84f);
                int beats=Reading?lane+1:r.Good+1;
                int origin=Reading?lane:body==1?r.Good:lane;
                for(int i=0;i<3;i++)
                {
                    var band=waveFront[i];
                    float u=(beat-.48f*i)/1.75f;
                    bool live=pulse && body>0 && (body==1 || i<beats) && u>=0 && u<1;
                    band.gameObject.SetActive(live);
                    if(!live)continue;
                    float path=rim?1-u:u;
                    band.localPosition=body==1?banks[origin].localPosition+Vector3.up*(.102f+.121f*u):
                        Swimming?new Vector3(position.x,.56f,position.y+2.06f+1.62f*path):
                        new Vector3(.94f+1.17f*path,.137f+(rim?.54f:0),.084f);
                    band.localRotation=body==1?Quaternion.identity:Swimming?Quaternion.Euler(52,0,0):Quaternion.Euler(84,61,0);
                    band.localScale=Vector3.one*((body==1?.981f:.791f)*u+.114f);
                    if(!Reading && body==2 && i>=sounded)
                    {
                        sounded=i+1;
                        DiveAudio.Play("Click",.184f);
                    }
                }
                if(body==0)
                {
                    for(int j=0;j<10;j++)jointed[j].localRotation=Quaternion.Euler(14*Mathf.Sin(t*3+j),6*Mathf.Cos(t*3.123f+j),0);
                    BlendSkin(Reading?lane:r.first);
                    float course=(lane-1)*1.521f;
                    var target=new Vector3(course+.337f*Mathf.Sin(.737f*t),.136f*Mathf.Sin(t*1.63f),-.347f+.117f*Mathf.Sin(t));
                    wildlife.localPosition=dt>0?Vector3.Lerp(wildlife.localPosition,target,drift):target;
                    wildlife.localRotation=Quaternion.Euler(7*Mathf.Cos(t),121+17*Mathf.Sin(.576f*t),7*Mathf.Cos(t*1.16f));
                    focus=wildlife.localPosition*.78f;
                    eye=focus+new Vector3(1.31f,1.091f,-5.51f);
                }
                else if(body==1)
                {
                    bool fanning=Reading?sketch:r.SideSignal;
                    float strokeRate=fanning?5.11f:2.73f;
                    for(int j=0;j<4;j++)jointed[10+j].localRotation=Quaternion.Euler(0,0,(j<2?1:-1)*(fanning?32:23)*Mathf.Sin(t*strokeRate-j%2));
                    for(int j=0;j<3;j++)
                    {
                        var point=banks[j].localPosition;
                        point.y=-1.164f+(pulse && origin==j?.051f*(1+Mathf.Sin(t*8)):0);
                        banks[j].localPosition=point;
                    }
                    float steer=lane-1;
                    wildlife.localPosition=Vector3.Lerp(wildlife.localPosition,new Vector3(steer*1.524f,
                        -.111f+.196f*Mathf.Sin(t*1.63f),.234f+.203f*Mathf.Sin(t)),drift);
                    wildlife.localRotation=Quaternion.Euler(7*Mathf.Cos(t),143+steer*27,-11*steer);
                    focus=new Vector3(wildlife.localPosition.x*.5f,-.557f,-.143f);
                    eye=focus+new Vector3(1.328f,4.421f,-5.86f);
                }
                else
                {
                    wildlife.localPosition=new Vector3(-.64f+.227f*Mathf.Sin(.741f*t),.038f+.183f*Mathf.Sin(1.34f*t),-.12f);
                    wildlife.localRotation=Quaternion.Euler(6*Mathf.Cos(t),112+15*Mathf.Sin(.562f*t),5*Mathf.Cos(t*1.02f));
                    // On each reply the calf moves out of the lee of the
                    // far bank. Keep a clear lane behind the adult's flukes.
                    float home=r.done || Reading || r.CalfLocated?1:divided?.06f:pulse?.52f:0;
                    float pull=Mathf.Lerp(2.94f,1.985f,home);
                    var follow=new Vector3(pull+.19f*Mathf.Sin(1.147f*t),
                        .71f+.133f*Mathf.Sin(1.529f*t+.947f),.932f+.346f*Mathf.Cos(.726f*t));
                    if(rim)follow+=new Vector3(-.22f,.49f,-.63f);
                    if(!Reading && r.TrackingCalf)
                    {
                        if(!r.CalfLocated)follow=new Vector3((r.CalfTarget-1)*1.93f,.671f+.123f*Mathf.Sin(t),2.823f);
                        else if(r.calfPass==1)follow+=new Vector3(-.39f,-.38f,.37f);
                        else if(rim)follow+=new Vector3(.417f,.13f,.12f);
                    }
                    calf.localPosition=dt>0?Vector3.Lerp(calf.localPosition,follow,drift):follow;
                    calf.localRotation=Quaternion.Euler(-6*Mathf.Cos(t*1.39f),Mathf.Lerp(212,131,home)+11*Mathf.Sin(.773f*t),9*Mathf.Sin(t));
                    calfStroke.SetVector("_Pose",new Vector4(14,1.354f+t*3.27f,.02f,.631f));
                    calfStroke.SetVector("_Bend",new Vector4(.207f*Mathf.Cos(t),.028f*Mathf.Sin(1.033f*t),0,1));
                    calfBody.SetPropertyBlock(calfStroke);
                    focus=new Vector3(.195f,.23f,0);
                    eye=focus+new Vector3(1.109f,1.109f,-6.728f);
                }
                if(Swimming && !Reading)
                {
                    FollowPod(r,t,wildlife,out eye,out focus);
                    if(divided)calf.localPosition+=new Vector3(.62f,0,1.56f);
                    if(rim)calf.localPosition+=new Vector3(-.41f,.48f,.43f);
                }
            }
        }
    }
}
