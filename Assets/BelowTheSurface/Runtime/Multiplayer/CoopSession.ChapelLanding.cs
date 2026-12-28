using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Command 106 is already reserved for a physical evidence pickup.
        // A diver must return to the real site after filing the prediction.
        bool ReadOutcome(Transform eye,DivePlot site,int key)
        {
            var file=site.chapel;
            if(file==null || !site.Landed || !site.Station || !site.opened || key==0 || file.RecordKey!=key)
                return false;
            var point=LowChapel.Base(site)+file.LogSpot;
            return Aimed(eye,point,2.42f,.925f) && !school.Obstructed(eye,(point-eye.position)*.86f);
        }

        sealed partial class CoveView
        {
            Transform balance,stoneWeight,hoist,bankBook,portBank;
            Transform slip,spar,smallWhale;
            Mesh slipWhale;
            Material slipSkin;
            int bankSide,priorFlow;

            void CloseSlip()
            {
                RemoveWatchPart(slip);
                if(slipWhale)Destroy(slipWhale);
                if(slipSkin)Destroy(slipSkin);
                slip=smallWhale=spar=null;
                slipWhale=null;
                slipSkin=null;
                priorFlow=0;
            }

            // Leg pivots are at the upper flange. Sink the foot into the local
            // bed, including the steep drop on the seaward side of the chapel.
            void Riser(Transform parent,Vector3 at,float width)
            {
                Vector3 world=parent.TransformPoint(at);
                float deep=world.y-Seafloor.Height(world);
                if(!float.IsFinite(deep) || deep<.01f)return;
                var leg=Relic("KestrelLeg",parent,at,1);
                leg.localScale=new Vector3(width,Mathf.Clamp((deep+.5f)/5f,.08f,24f),width);
            }
            void ReadingStand(Transform parent,Vector3 page)
            {
                // The book pivot is just below the pages. Its two curved
                // brackets fasten to the right side of the reading stand.
                Relic("SmewRegister",parent,page-Vector3.up*.1f,1);
                Relic("GannetClaim",parent,page+new Vector3(.48f,.2f,.05f),.752f);
                for(int s=-1;s<=1;s+=2)
                    Riser(parent,page+new Vector3(.358f,-.158f,.274f*s),.076f);
            }

            void BuildSlip(DivePlot site)
            {
                slip=NewPart("The nursery slip",root,LowChapel.Base(site)-site.bed+LowChapel.Jetty);
                // A submerged boat caught on the same reef as the wreck. The
                // stone has a deep skirt to accommodate the sloping permit bed.
                Relic("HarpShelf",slip,new Vector3(0,-.34f,0),.88f);
                Relic("TidepoolReeds",slip,new Vector3(.28f,.04f,.38f),.77f);
                // The slip follows the local drop instead of balancing on a post.
                // The rock's long root is hidden inside the bank.
                var rock=Relic("FulmarCrag",slip,new Vector3(-.23f,-.29f,.11f),1);
                float fall=rock.position.y-Seafloor.Height(rock.position);
                rock.localScale=new Vector3(.809f,Mathf.Clamp((fall+1.3f)/65f,.324f,1.6f),.642f);
                rock.localRotation=Quaternion.Euler(0,21,0);
                var fan=Relic("NacreFan",slip,new Vector3(-1.32f,-.431f,-.643f),.54f);
                TintStudy(fan,33);
                var skiff=NewPart("Spliced spar",slip,new Vector3(-.75f,.19f,.25f));
                skiff.localRotation=Quaternion.Euler(-6,31,-14);
                Relic("WayfarerSkiff",skiff,Vector3.zero,1.92f);
                spar=Relic("WayfarerSail",skiff,Vector3.up*.132f,1.84f);
                ReadingStand(slip,site.chapel.LogSpot-LowChapel.Jetty);
            }
            void ShowSlip(DivePlot site,float range,float t)
            {
                if(server)return;
                var file=site.chapel;
                if(!site.Landed || !site.Station || !site.opened || file==null || file.Landing==0 || range>58*58)
                {
                    if(slip)CloseSlip();
                    return;
                }
                if(!slip)BuildSlip(site);
                if(priorFlow!=file.Landing)
                {
                    priorFlow=file.Landing;
                    spar.localRotation=Quaternion.Euler(0,180,priorFlow==1?-68:0);
                    if(!smallWhale && priorFlow!=2)
                    {
                        slipWhale=Cetaceans.Read("Humpback",14);
                        slipWhale.UploadMeshData(true);
                        slipSkin=new Material(Resources.Load<Shader>("Cetaceans/Skin"));
                        foreach(var map in new[]{"Skin","Normal","Finish"})
                            slipSkin.SetTexture("_"+map,Resources.Load<Texture2D>("Cetaceans/Humpback"+map));
                        smallWhale=NewPart("Returning calf",slip,Vector3.zero);
                        smallWhale.localScale=Vector3.one*.286f;
                        smallWhale.gameObject.AddComponent<MeshFilter>().sharedMesh=slipWhale;
                        smallWhale.gameObject.AddComponent<MeshRenderer>().sharedMaterial=slipSkin;
                    }
                    if(smallWhale)smallWhale.gameObject.SetActive(priorFlow!=2);
                }
                if(priorFlow==2)return;
                float phase=.23f*t+site.seed%137;
                smallWhale.localPosition=new Vector3(3.3f*Mathf.Cos(phase),2.05f+.27f*Mathf.Sin(t*.59f),3.89f+1.65f*Mathf.Sin(phase));
                smallWhale.localRotation=Quaternion.LookRotation(new Vector3(-3.3f*Mathf.Sin(phase),.08f,1.65f*Mathf.Cos(phase)));
                slipSkin.SetVector("_Pose",new Vector4(14,t*1.44f,.13f,.19f));
                slipSkin.SetVector("_Bend",new Vector4(.037f*Mathf.Sin(t*.5f),.012f,.53f,1));
            }

            // Collision is present on the dedicated server too. The rising
            // edge never closes a doorway. There is no overhead volume or
            // moving shutter that could lock a swimmer in on a reset.
            void WeightFloor(DivePlot site,float range)
            {
                var file=site.chapel;
                if(!site.Station || !site.Landed || file?.page!=5 || range>70*70)
                {
                    if(balance)RemoveWatchPart(balance);
                    if(portBank)RemoveWatchPart(portBank);
                    balance=portBank=stoneWeight=hoist=bankBook=null;
                    bankSide=0;
                    return;
                }
                var pivot=LowChapel.Base(site)-site.bed;
                if(!balance)
                {
                    balance=NewPart("Chapel rocker",root,pivot);
                    Block(balance,new Vector3(0,-.091f,-1.58f),new Vector3(6.74f,.166f,3.21f));
                    portBank=NewPart("Counterweight gallery",root,pivot);
                    // Independent left and right passages remain open above the rock.
                    for(int side=-1;side<=1;side+=2)
                    {
                        Block(portBank,new Vector3(side*1.67f,-.092f,3.04f),new Vector3(3.12f,.176f,5.93f));
                        if(server)continue;
                        var floor=Relic("PloverKeel",portBank,new Vector3(side*1.67f,2.07f,3.04f),1);
                        floor.localScale=new Vector3(.607f,.55f,.5f);
                        foreach(float bay in new[]{2.15f,5.19f})
                        {
                            Relic("VesperArch",portBank,new Vector3(1.67f*side,-.04f,bay),.835f);
                            Riser(portBank,new Vector3(2.91f*side,-.043f,bay),.368f);
                        }
                        Riser(portBank,new Vector3(3.18f*side,2.33f,.34f),.283f);
                        Relic("NacreFan",portBank,new Vector3(2.92f*side,-.09f,4.94f),.493f);
                    }
                    if(!server)
                    {
                        // Plover's keel is 3.78 metres below its model pivot.
                        var board=Relic("PloverKeel",balance,new Vector3(0,2.07f,-1.58f),1);
                        board.localRotation=Quaternion.Euler(0,90,0);
                        board.localScale=new Vector3(.626f,.55f,.576f);
                        Relic("VesperDerrick",portBank,new Vector3(0,-.18f,.71f),.743f);
                        stoneWeight=Relic("SemaphoreWeight",portBank,new Vector3(2.62f,2.38f,.506f),1.69f);
                        hoist=Relic("SemaphoreCord",portBank,Vector3.zero,1);
                    }
                }
                float z=Mathf.MoveTowardsAngle(balance.localEulerAngles.z,file.ListDegrees,Time.deltaTime*9.5f);
                balance.localRotation=Quaternion.Euler(0,0,z);
                if(server)return;
                var movement=stoneWeight.localPosition;
                movement.y=2.38f+Mathf.DeltaAngle(0,z)*.207f;
                stoneWeight.localPosition=movement;
                hoist.localPosition=movement+Vector3.up*.176f;
                hoist.localScale=new Vector3(1.4f,3.84f-hoist.localPosition.y,1.4f);
                if(bankSide==file.Alcove)return;
                bankSide=file.Alcove;
                if(bankSide==0)
                {
                    if(bankBook)bankBook.gameObject.SetActive(false);
                    return;
                }
                if(!bankBook)
                {
                    bankBook=NewPart("Founder's register",portBank,LowChapel.Register(bankSide));
                    ReadingStand(bankBook,Vector3.zero);
                }
                bankBook.localPosition=LowChapel.Register(bankSide);
                bankBook.gameObject.SetActive(true);
            }
        }
    }
}
