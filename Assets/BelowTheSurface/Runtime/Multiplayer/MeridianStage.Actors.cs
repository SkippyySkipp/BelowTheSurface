using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class MeridianStage
    {
        // All pivots are in authored metres. Mesh batches keep their original bind space.
        Transform Pivot(string part,Transform parent,Vector3 center)
        {
            var pivot=Child(part+" pivot",parent).transform;
            pivot.position=root.transform.position+center;
            props[part].SetParent(pivot,true);
            return pivot;
        }

        sealed class Limb
        {
            public readonly Transform upper,lower,end;
            public Limb(Transform batch,Transform parent,Vector3 a,Vector3 b,Vector3 c)
            {
                Transform Joint(string label,Transform p,Vector3 at)
                {
                    var joint=Child(label,p).transform;
                    joint.position=batch.TransformPoint(at);
                    return joint;
                }
                upper=Joint("Proximal",parent,a);
                lower=Joint("Hinge",upper,b);
                end=Joint("Distal",lower,c);
                var bones=new[]{upper,lower,end};
                var direction=(c-a).normalized;
                float first=Vector3.Dot(b-a,direction),second=Vector3.Dot(c-a,direction);
                foreach(var filter in batch.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;
                    var old=filter.GetComponent<MeshRenderer>();
                    old.enabled=false;
                    var skin=Child(mesh.name,batch).AddComponent<SkinnedMeshRenderer>();
                    skin.sharedMaterial=old.sharedMaterial;
                    skin.bones=bones;
                    skin.rootBone=upper;
                    skin.updateWhenOffscreen=true;
                    if(mesh.bindposeCount==0)
                    {
                        var vertices=mesh.vertices;
                        var weights=new BoneWeight[vertices.Length];
                        for(int i=0;i<vertices.Length;i++)
                        {
                            float along=Vector3.Dot(vertices[i]-a,direction);
                            float elbow=SmoothStep(0,1,InverseLerp(first-.079f,first+.079f,along));
                            float wrist=SmoothStep(0,1,InverseLerp(second-.046f,second+.046f,along));
                            weights[i]=new BoneWeight {boneIndex0=0,boneIndex1=1,boneIndex2=2,
                                weight0=1-elbow,weight1=elbow-wrist,weight2=wrist};
                        }
                        mesh.boneWeights=weights;
                        mesh.bindposes=System.Array.ConvertAll(bones,j=>j.worldToLocalMatrix*batch.localToWorldMatrix);
                    }
                    skin.sharedMesh=mesh;
                }
            }

            public void Pose(float lift,float outwards,float curl,float wrist=0,float swing=0,float wrap=0)
            {
                upper.localRotation=Quaternion.Euler(lift,swing,outwards);
                lower.localRotation=Quaternion.Euler(curl,0,-wrap);
                end.localRotation=Quaternion.Euler(wrist,0,0);
            }
        }

        Transform father,spine,head,eyes,mouth,lip,diver;
        Limb left,right,footL,footR;
        FirstPersonBodyVisuals.SuitSide port,starboard;
        Transform harness,helmet;
        Renderer[] suitParts;
        int suitLight=-1;

        void Rig()
        {
            if(props.TryGetValue("Father",out var coat))
            {
                father=Child("Captain",root.transform).transform;
                spine=Pivot("Father",father,V(0,.98f,0));
                if(props.TryGetValue("Practice",out var practice))practice.SetParent(coat,false);
                head=Pivot("Head",spine,V(0,1.65f,0));
                eyes=Pivot("Eyes",head,V(0,1.898f,-.165f));
                mouth=Pivot("Mouth",head,V(0,1.782f,-.188f));
                lip=Pivot("Lip",head,V(0,1.77f,-.189f));
                var sleeve=props["Sleeve"];
                var twin=Object.Instantiate(sleeve,root.transform,false);
                Limb Arm(Transform batch,int side)
                {
                    var mount=Child("Shoulder",coat).transform;
                    mount.localPosition=V(side*.291f,1.422f,0);
                    mount.localScale=V(side,1,1);
                    batch.SetParent(mount,false);
                    return new Limb(batch,mount,default,V(0,-.34f,.01f),V(0,-.606f,-.058f));
                }
                right=Arm(sleeve,1);left=Arm(twin,-1);
                Limb Leg(string id,float x)
                {
                    var batch=props[id];
                    batch.SetParent(father,false);
                    return new Limb(batch,father,V(x,.925f,0),V(x,.531f,0),V(x,.136f,.015f));
                }
                footL=Leg("BootL",-.131f);footR=Leg("BootR",.131f);
            }
        }

        void DressDiver(int chapter,FirstPersonBodyVisuals wardrobe,SuitCatalog suits)
        {
            var starter=System.Array.Find(suits.suits,item=>item.tier==1);
            if(starter==null || !starter.model || !starter.finish)
                throw new System.IO.InvalidDataException("Missing starter dive suit");
            // Only the wardrobe creates the replica. No player controller, inventory or camera is cloned.
            if(chapter is 0 or 2 or 3 or 5)
            {
                diver=wardrobe.PreviewRig(root.transform,starter);
                diver.name=starter.displayName;
                port=new FirstPersonBodyVisuals.SuitSide(diver,"Left");
                starboard=new FirstPersonBodyVisuals.SuitSide(diver,"Right");
                harness=diver.Find("Harness");
                helmet=diver.Find("Hood");
                port.sleeve.SetParent(harness,true);
                starboard.sleeve.SetParent(harness,true);
                helmet.SetParent(harness,true);
                suitParts=diver.GetComponentsInChildren<Renderer>(true);
                foreach(var part in suitParts)
                {
                    part.gameObject.layer=Layer;
                    part.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if(chapter is 0 or 4)
            {
                // Keep only the two matching suit meshes in the album close-up.
                var grip=Child("Album hand",root.transform).transform;
                props.Add("Grip",grip);
                var deskTint=new MaterialPropertyBlock();
                deskTint.SetColor("_EmissionColor",Color.black);
                deskTint.SetColor("_BaseColor",new Color(.96f,.9f,.83f));
                var pieces=starter.model.GetComponentsInChildren<MeshFilter>(true);
                foreach(string joint in new[]{"LeftGlove","LeftForearm"})
                {
                    var source=System.Array.Find(pieces,m=>m.name.EndsWith("-"+joint,System.StringComparison.Ordinal));
                    var part=Child(joint,grip);
                    part.transform.localPosition=joint=="LeftGlove"?Vector3.zero:V(.019f,0,-.285f);
                    part.transform.localRotation=Quaternion.Euler(-90,0,0);
                    part.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                    var renderer=part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=starter.finish;
                    renderer.SetPropertyBlock(deskTint);
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                grip.localScale=Vector3.one*.78f;
            }
        }

        static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        static float Window(float t,float a,float b,float c,float d)=>Ease(t,a,b)*(1-Ease(t,c,d));

        void Captain(int chapter,float t,bool atSea)
        {
            if(!father)return;
            bool reunion=chapter==5 && t>=35 && t<125;
            bool memory=chapter==0 && t>=25 && t<55;
            bool home=chapter==5 && atSea;
            bool aboard=home || memory;
            father.gameObject.SetActive(aboard || reunion);
            bool lesson=memory && t<32;
            Place("Practice",lesson,V(0,1.083f+.017f*Sin(t*3),-.476f));
            if(!father.gameObject.activeSelf)return;
            float breath=Sin(t*1.72f),nod=Sin(t*2.8f)*.73f+Sin(t*1.13f);
            float wave=memory?Window(t,41,42,46,47.3f):0;
            float point=memory?Window(t,31,33,37,39):0;
            float reach=Window(t,66,69.5f,87,91);
            float embrace=Window(t,70,72,85,89);
            float explain=Window(t,98,101,117,121);
            float stride=Clamp01((t-68)/3.6f)*4;
            float walk=Window(t,67.95f,68.3f,71.35f,71.7f);
            float step=Sin(stride*PI)*walk;
            float turn=Ease(t,39,43);
            float tilt=memory?Window(t,25,26,29,31):home?Window(t,164,166,171,174):0;
            float heading=memory?Lerp(32,180,Ease(t,46.1f,48.5f)):home?125+11*tilt:
                159*(1-turn)+139*Ease(t,95,100)-28*Window(t,112,114,118,122);
            var mount=aboard?boat:root.transform;
            if(father.parent!=mount)father.SetParent(mount,false);
            father.localScale=Vector3.one*(aboard?.69f:1);
            father.localPosition=home?V(.495f,.048f,-.32f):aboard?Vector3.Lerp(V(-.11f,.048f,-.12f),V(0,.048f,.065f),Ease(t,46.4f,48.2f)):
                V(.033f*step,-.038f-.032f*walk*Abs(step),-.81f-1.51f*stride/4);
            father.localRotation=Quaternion.Euler(0,heading,0);
            spine.localRotation=Quaternion.Euler(-1.7f-.8f*breath-7*tilt-3*embrace,6*step+9*point,2*nod+2*step);
            float look=memory?29*point-25*wave+17*Ease(t,45,46):home?9-14*tilt:
                -42*Window(t,37.7f,39.9f,40.2f,43)+24*explain+19*Window(t,94,95,97,99);
            head.localRotation=Quaternion.Euler(2.3f*nod-16*tilt+7*point-8*embrace,look+4*Sin(t*1.2f),3*nod+10*embrace);
            float blink=Repeat(t+.21f*Sin(t*.71f),3.8f);
            eyes.localScale=V(1,1-.96f*Window(blink,0,.075f,.096f,.21f),1);
            float speech=Clamp01(.44f+.32f*Sin(t*16)+.23f*Sin(t*23.1f))*
                (memory?Window(t,25,26,44,45):home?Window(t,165,166,173,174):
                Window(t,41,42,51,52)+Window(t,55,56,65,66)+Window(t,75,76,83,84)+Window(t,93,94,123,124));
            mouth.localScale=V(1,.35f+1.34f*speech,1);
            lip.localPosition=V(0,.12f-.018f*speech,-.189f);

            // Four alternating steps. Feet hold world position during each stance.
            void Plant(Limb leg,int side)
            {
                float travelled=stride*.4f;
                float foot=side==1?.6f*Ease(stride,0,1)+.8f*Ease(stride,2,3)+.2f*Ease(stride,3,4):
                    1f*Ease(stride,1,2)+.6f*Ease(stride,3,4);
                float forward=(foot-travelled)*(1.51f/1.6f);
                float lift=.097f*Max(0,step*side);
                float angle=Atan2(forward,.79f-lift)*Rad2Deg;
                float bend=Acos(Clamp01(Sqrt(forward*forward+Pow(.79f-lift-.032f*walk*Abs(step),2))/.79f))*Rad2Deg;
                leg.Pose(angle+bend,0,-2*bend,bend-angle);
            }
            Plant(footL,-1);Plant(footR,1);
            float gesture=reunion?Window(t,53,55,59,61)+Window(t,106,107,110,112):0;
            float palm=Window(t,119,121,124,125);
            if(lesson)
            {
                float thread=Sin(t*3);
                right.Pose(24+3*thread,-1,65,9*thread,21);
                left.Pose(21-2*thread,-1,70+4*thread,8,19);
                return;
            }
            if(memory && t>=48)
            {
                float correction=steer*.41f;
                right.Pose(48-correction,1,54,9,5);
                left.Pose(48+correction,1,54,9,5);
                return;
            }
            float farewell=wave*Sin((t-42)*5);
            right.Pose(6+breath+point*75+wave*83+reach*83-22*embrace+57*explain+76*palm+gesture*19-13*step,
                7+point*18+wave*26+12*reach-13*embrace+16*explain,
                8+wave*66+gesture*88+tilt*51+embrace*22+explain*24,10*farewell,
                -21*reach+13*embrace+19*explain-12*point+farewell*18,54*embrace);
            left.Pose(7-breath+tilt*34+reach*79-18*embrace+step*13+32*gesture,8+reach*11-13*embrace+16*gesture,
                9+tilt*41+embrace*22+12*point+gesture*48,-6*embrace,-18*reach+10*embrace,54*embrace);
            right.end.localRotation*=Quaternion.Euler(0,74*embrace-18*wave,17*farewell);
            left.end.localRotation*=Quaternion.Euler(0,74*embrace,0);
        }

        void Swim(int chapter,float t,bool atSea)
        {
            if(!diver)return;
            bool wreck=chapter==2;
            bool reunion=chapter==5 && t>=35 && t<95;
            bool home=chapter==5 && atSea;
            bool pilot=chapter==0 && t>=115 && atSea;
            bool show=wreck && t<25 || chapter==5 && t<95 || home || pilot || chapter==3 && t<25;
            diver.gameObject.SetActive(show);
            if(!show)return;
            bool aboard=home || pilot;
            bool swimming=!aboard && !reunion;
            var mount=aboard?boat:root.transform;
            if(diver.parent!=mount)diver.SetParent(mount,false);

            int lighting=swimming?2:reunion?1:0;
            if(suitLight!=lighting)
            {
                suitLight=lighting;
                // Tint the film instance only, keeping the player's texture maps and finish.
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_BaseColor",swimming?new Color(.39f,.72f,.8f):reunion?new Color(.74f,.87f,.98f):Color.white);
                tint.SetColor("_EmissionColor",suitParts[0].sharedMaterial.GetColor("_EmissionColor")*(swimming?.37f:.58f));
                foreach(var part in suitParts)part.SetPropertyBlock(tint);
            }

            float kick=t*4.08f;
            float hug=Window(t,67,70,86,91);
            float glance=home?Window(t,164,166,173,175):0;
            float scale=aboard?.748f:1.08f;
            diver.localScale=Vector3.one*scale;
            var centre=wreck?V(-1.73f+.58f*Sin(t*.3f)+3.4f*Ease(t,6,18),1.6f+.1f*Sin(kick),-11+9*Ease(t,-5,24)):
                V(.22f*Sin(t*.6f),3.37f+.08f*Sin(kick),-21+18*Ease(t,-8,chapter==3?24:36));
            diver.localRotation=swimming?Quaternion.Euler(77+4*Sin(kick*.5f),0,6*Sin(kick*.5f)):Quaternion.identity;
            diver.localPosition=aboard?V(0,.049f,.08f):reunion?V(0,-.034f,-3.02f):
                centre-diver.localRotation*Vector3.up*(1.17f*scale);
            harness.localRotation=Quaternion.Euler(1.3f*Sin(t*1.9f)+(aboard?5:3*hug),
                swimming?7*Sin(kick*.41f):6*glance,2.5f*hug);
            helmet.localRotation=Quaternion.Euler(swimming?-33:reunion?-7+3*Sin(t*1.7f):2*Sin(t),48*glance,4*hug);

            void Pose(FirstPersonBodyVisuals.SuitSide limb,float side)
            {
                float stroke=kick*.41f+(side<0?PI:0);
                limb.thigh.localRotation=Quaternion.Euler(swimming?23*side*Sin(kick):0,0,side*3);
                limb.shin.localRotation=Quaternion.Euler(swimming?25+17*side*Sin(kick-.87f):0,0,0);
                limb.boot.localRotation=Quaternion.Euler(swimming?26:0,side*7,0);
                if(swimming)
                {
                    limb.sleeve.localRotation=Quaternion.Euler(-129-31*Sin(stroke),side*12,side*(29-16*Cos(stroke)));
                    limb.forearm.localRotation=Quaternion.Euler(-27-17*Cos(stroke),-side*18,-side*4);
                    limb.glove.localRotation=Quaternion.Euler(6,side*5,side*(29+16*Sin(stroke)));
                    return;
                }
                // Solve from rest on every sample. Replaying or pausing cannot accumulate joint rotation.
                limb.sleeve.localRotation=Quaternion.Euler(-6,0,side*8);
                limb.forearm.localRotation=Quaternion.Euler(-11,0,-side*4);
                limb.glove.localRotation=Quaternion.identity;
                if(aboard)
                {
                    var wheel=props["Wheel"];
                    var target=wheel.TransformPoint(V(.21f*side,.046f,-.059f));
                    FirstPersonBodyVisuals.Solve(limb.sleeve,limb.forearm,limb.glove,target,
                        diver.right*side*.58f-diver.up);
                    limb.glove.rotation=wheel.rotation*Quaternion.Euler(-53,0,-side*12);
                }
                else if(hug>0)
                {
                    var wrist=father.TransformPoint(V(.264f*side,1.42f,.024f));
                    var goal=Vector3.Lerp(limb.glove.position,wrist,hug);
                    FirstPersonBodyVisuals.Solve(limb.sleeve,limb.forearm,limb.glove,goal,
                        diver.right*side-diver.up*.48f);
                    limb.glove.localRotation=Quaternion.Euler(-12*hug,side*21*hug,0);
                }
            }
            Pose(port,-1);Pose(starboard,1);
        }
    }
}
