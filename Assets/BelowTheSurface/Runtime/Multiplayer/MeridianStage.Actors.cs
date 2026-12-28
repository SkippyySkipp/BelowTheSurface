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
                eyeRest=eyes.localPosition;
                inkRest=mouth.localPosition;
                lipRest=lip.localPosition;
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

        void Captain(int chapter,float t,bool atSea,Reaction reaction)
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
            // Reaction beats lead the shoulders. Look at the diver first, then commit to the turn.
            float breath=Sin(t*1.5f+.34f*Sin(.66f*t));
            float nod=memory ? Window(t,28,28.4f,28.55f,29)+Window(t,35,35.32f,35.55f,36) :
                home ? Window(t,170,170.5f,170.72f,171.3f) :
                Window(t,43,43.35f,43.54f,44)+Window(t,57.2f,57.48f,57.64f,58)+
                Window(t,90,90.5f,91,92);
            float lead=memory ? 32*Window(t,45.42f,46.26f,46.5f,48.3f) :
                home ? 21*Window(t,163,164.5f,169,171) :
                -48*Window(t,38.1f,39,39.6f,41.6f)+43*Window(t,94,95,96,99);
            float brace=aboard ? -boat.localEulerAngles.z : 0;
            brace=DeltaAngle(0,brace)*.53f;
            float offer=memory?Window(t,40.48f,41.87f,44.94f,46.59f):0;
            float point=memory?Window(t,32,33.35f,37,39):0;
            float reach=Window(t,68.6f,71.1f,86.4f,90);
            float embrace=Window(t,71,72.25f,84.6f,88);
            float explain=Window(t,98,101,117,121);
            // Four planted steps. Spend the first fifth of each transferring weight.
            float stride=Clamp01((t-68.3f)/3.1f)*4;
            float walk=Window(t,68.05f,68.55f,71.05f,71.53f);
            float step=Sin((stride-.12f)*PI)*walk;
            // Use a short closing step so the back leg never overextends.
            float advance=.3775f*(stride-.31f*Sin(PI*stride*.5f));
            float Foot(int side)=>side>0 ?
                .49f*Ease(stride,.08f,.85f)+1.02f*Ease(stride,1.97f,2.84f) :
                1.0f*Ease(stride,1.02f,1.84f)+.51f*Ease(stride,3.01f,3.96f);
            float Swing(int side)=>Sin(PI*Ease(Repeat(stride+(side<0?1:0),2),.17f,1));
            float Lift(int side)=>.107f*Swing(side);
            float Reach(int side)=>Sqrt(Max(0,.789f*.789f-Pow(Foot(side)-advance,2)))+Lift(side);
            float drop=.789f-Min(.789f,Min(Reach(1),Reach(-1)));
            float turn=Ease(t,39,43);
            float tilt=memory?Window(t,25,26,29,31):home?Window(t,164,166,171,174):0;
            float heading=memory?Lerp(32,180,Ease(t,46.1f,48.5f)):home?125+11*tilt:
                159*(1-turn)+139*Ease(t,95,100)-28*Window(t,112,114,118,122);
            var mount=aboard?boat:root.transform;
            if(father.parent!=mount)father.SetParent(mount,false);
            father.localScale=Vector3.one*(aboard?.69f:1);
            father.localPosition=home?V(.495f,.048f,-.32f):aboard?Vector3.Lerp(V(-.11f,.048f,-.12f),V(0,.048f,.065f),Ease(t,46.4f,48.2f)):
                V(-.042f*step+.052f*embrace,-.038f-drop,-.81f-advance-.128f*embrace);
            father.localRotation=Quaternion.Euler(0,heading,0);
            float lean=Window(t,67.3f,68.4f,69.7f,71.9f);
            spine.localRotation=Quaternion.Euler(-1.7f-.64f*breath-7*tilt-5*embrace-5*lean+reaction.lean,
                4*step+9*point+.28f*lead,brace+2*step-4*embrace);
            float look=memory?29*point-25*offer+17*Ease(t,45,46):home?9-14*tilt:
                24*explain-19*Window(t,71,72,84,88);
            head.localRotation=Quaternion.Euler(-6*nod-16*tilt+7*point-6*embrace+breath+reaction.chin,
                look+lead+1.8f*Sin(t*.86f),-2*nod+10*embrace+.3f*brace+reaction.cant);
            // Whites, lash line and irises share one batch. Keep the whole
            // assembly inside the sockets, reducing the offset as lids close.
            eyes.localScale=V(1,1-.96f*reaction.lids,1);
            eyes.localPosition=eyeRest+(1-reaction.lids)*V(.0024f*reaction.across,-.0018f*reaction.down,0);
            Articulate(Speech);

            // Roll off the toe and catch the heel just before contact. Solve from the
            // same bind pose for every sample, including seeks and paused frames.
            void Plant(Limb leg,int side)
            {
                float swing=Swing(side);
                float phase=Repeat(stride+(side<0?1:0),2);
                float roll=-14*Window(phase,.10f,.27f,.32f,.51f)+8*Window(phase,.61f,.86f,.92f,1);
                leg.Pose(0,0,0);
                var ankle=father.TransformPoint(V(.131f*side+.042f*step,.136f+drop+Lift(side),.015f+advance-Foot(side)));
                FirstPersonBodyVisuals.Solve(leg.upper,leg.lower,leg.end,ankle,-father.forward+father.right*(side*.09f));
                leg.end.rotation=father.rotation*Quaternion.Euler(roll,side*(-4-3*swing),0);
            }
            Plant(footL,-1);Plant(footR,1);
            // Replay the childhood knot in empty hands. The left holds the
            // bight, the right threads once and lets it go before the reply.
            float hold=reunion?Window(t,51.17f,52.67f,56.28f,58.32f):0;
            float gesture=reunion?Window(t,51.79f,53.02f,55.84f,57.92f):0;
            float loop=Window(t,53.14f,53.97f,54.18f,55.32f);
            float palm=Window(t,119,121,124,125);
            float soften=memory?Window(t,41.14f,42.29f,44.78f,46.04f):0;
            // Keep both wrists anchored until the cut hides the rope.
            float thread=Sin(t*3),knot=memory?1-Ease(t,32,32.64f):0;
            float helm=memory?Ease(t,46.7f,48.3f):0;
            float correction=steer*.41f;
            right.Pose(6+breath+point*8+offer*27+reach*83-22*embrace+57*explain+76*palm+gesture*19-9*step+helm*(42-correction)+knot*(18+3*thread),
                7-8*knot-6*helm+offer*5+12*reach-13*embrace+16*explain,
                8+57*knot+46*helm+point*34+offer*65+gesture*88+tilt*(1-knot)*51+embrace*22+explain*24,-9*soften+9*knot*thread+9*helm,
                -21*reach+13*embrace+19*explain-12*point+offer*11+21*knot+5*helm,54*embrace);
            // Unfold the mirrored sleeve toward the distant light, with the wrist following the elbow.
            float indicate=memory?Window(t,32.29f,33.58f,36.85f,38.59f):0;
            left.Pose(7-breath+knot*(14-2*thread)-tilt*knot*34+helm*(41+correction)+tilt*34+reach*79-18*embrace+step*13+32*hold,
                8-9*knot-7*helm+reach*11-13*embrace+point*(123+1.3f*breath),
                9+knot*(61+4*thread-tilt*41)+45*helm+tilt*41+embrace*22+20*point-22*indicate+hold*48,
                8*knot+9*helm-6*embrace-4*indicate,19*knot+5*helm-18*reach+10*embrace-9*point,54*embrace-7*indicate);
            left.lower.localRotation*=Quaternion.Euler(0,0,32*indicate);
            left.end.localRotation*=Quaternion.Euler(0,0,7*indicate);
            right.end.localRotation*=Quaternion.Euler(0,74*embrace-21*soften,26*soften+24*gesture*loop);
            left.end.localRotation*=Quaternion.Euler(0,74*embrace,13*hold);

            // Solve on the positive shoulder, reflecting the target for the mirrored sleeve.
            // A world-space quaternion solve directly on a negative scale reverses the bend.
            void Contact(Limb arm,Vector3 target,float amount,Vector3 pole)
            {
                if(amount<=0)return;
                var mount=arm.upper.parent;
                var localTarget=mount.InverseTransformPoint(target);
                var mirror=mount.localScale;
                mount.localScale=Vector3.one;
                var goal=Vector3.Lerp(arm.end.position,mount.TransformPoint(localTarget),amount);
                FirstPersonBodyVisuals.Solve(arm.upper,arm.lower,arm.end,goal,mount.rotation*pole);
                mount.localScale=mirror;
            }
            void Hands(Limb arm,int side)
            {
                float echo=side>0?gesture:hold;
                if(echo>0)
                {
                    var wrist=side>0?CoatPoint(.172f-.09f*loop,1.29f+.069f*loop,-.391f-.042f*loop):
                        CoatPoint(-.139f,1.221f+.014f*loop,-.378f);
                    Contact(arm,wrist,echo,V(1,-1,0));
                }
                if(knot>0)
                {
                    var tie=CoatPoint(.16f*side,1.14f+.018f*Sin(t*3+side),-.38f+.03f*side*thread);
                    Contact(arm,tie,knot,V(1,-1,0));
                }
                if(helm>0)
                {
                    var rim=boat.TransformPoint(V(.21f*side,.81f+.046f-.21f*side*Sin(steer*Deg2Rad),.416f));
                    Contact(arm,rim,helm,V(1,-1,0));
                }
                if(embrace>0)
                {
                    float pat=side>0 ? Window(t,76.2f,76.56f,76.62f,76.88f)+Window(t,76.89f,77.18f,77.22f,77.49f) : 0;
                    var back=root.transform.TransformPoint(V(.277f*side,1.21f+.084f*side+.025f*breath,-3.05f-.063f*pat));
                    Contact(arm,back,embrace,V(1,-.56f,0));
                }
            }
            Vector3 CoatPoint(float x,float y,float z)=>spine.TransformPoint(V(x,y-.98f,z));
            Hands(right,1);Hands(left,-1);
        }

        void Swim(int chapter,float t,bool atSea,Reaction reaction)
        {
            if(!diver)return;
            bool wreck=chapter==2;
            bool reunion=chapter==5 && t>=35 && t<125;
            bool home=chapter==5 && atSea;
            bool pilot=chapter==0 && t>=115 && atSea;
            bool show=wreck && t<25 || chapter==5 && t<125 || home || pilot || chapter==3 && t<25;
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

            // A compact frog kick: fold, turn the fins out, push, then coast.
            float cycle=t/(wreck?3.7f:3.24f);
            float kick=Repeat(cycle,1);
            float load=Window(kick,.04f,.32f,.41f,.65f);
            float spread=Window(kick,.18f,.42f,.48f,.69f);
            float thrust=Window(kick,.38f,.54f,.56f,.73f);
            float glide=.094f*(Ease(kick,.39f,.73f)-kick);
            float search=Window(t,6,8,10,12)-.8f*Window(t,13,15,17,20);
            float breath=Sin(t*1.24f);
            float hug=Window(t,69.64f,71.87f,85.4f,88.92f);
            float glance=home?Window(t,164,166,173,175):0;
            float scale=aboard?.748f:1.08f;
            diver.localScale=Vector3.one*scale;
            var centre=wreck?V(-1.73f+.58f*Sin(t*.3f)+3.4f*Ease(t,6,18),1.6f+.052f*breath,-11+glide+9*Ease(t,-5,24)):
                V(.22f*Sin(t*.6f),3.37f+.052f*breath,-21+glide+18*Ease(t,-8,chapter==3?24:36));
            diver.localRotation=swimming?Quaternion.Euler(84+1.3f*breath-2*load,wreck?31*Window(t,4,8,15,19):4*search,3*search):Quaternion.identity;
            diver.localPosition=aboard?V(0,.049f,.08f):reunion?V(0,-.034f,-3.02f):
                centre-diver.localRotation*Vector3.up*(1.17f*scale);
            harness.localRotation=Quaternion.Euler(1.2f*breath+(aboard?5:6*hug)+1.42f*reaction.answer,
                swimming?5*search:6*glance,aboard?DeltaAngle(0,-boat.localEulerAngles.z)*.5f:4*hug);
            float pitch=swimming?-45+3*breath:reunion?-7+2*breath-25*Ease(t,100,104):2*Sin(t);
            helmet.localRotation=Quaternion.Euler(pitch+(home?6.6f:2.7f)*reaction.answer,
                swimming?14*search:48*glance+18*hug-23*Window(t,96,98,101,105),
                4*hug+(home?-1.4f:4.6f)*reaction.answer);

            void Pose(FirstPersonBodyVisuals.SuitSide limb,float side)
            {
                float trim=Sin(t*.93f+.63f*side);
                limb.thigh.localRotation=Quaternion.Euler(swimming?-6-14*load:0,0,side*(swimming?4+14*spread:3));
                limb.shin.localRotation=Quaternion.Euler(swimming?12+65*load:0,swimming?-side*19*spread:0,0);
                limb.boot.localRotation=Quaternion.Euler(swimming?39-45*load+13*thrust:0,side*(7+32*spread),-side*18*spread);
                if(swimming)
                {
                    limb.sleeve.localRotation=Quaternion.Euler(-68+4*trim,side*7,side*(27+3*trim));
                    limb.forearm.localRotation=Quaternion.Euler(-67+4*breath,-side*24,-side*12);
                    limb.glove.localRotation=Quaternion.Euler(3+6*trim,side*5,side*12);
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
