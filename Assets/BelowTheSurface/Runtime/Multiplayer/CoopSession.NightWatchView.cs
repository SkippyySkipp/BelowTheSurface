using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using NightSign=BelowTheSurface.Ocean.NightWatch.Sign;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        Transform tallyBase,tallyHand,tallyMount,mirage,glow;
        Light lantern;
        float spareDive;
        readonly Transform[] valves=new Transform[8], feelers=new Transform[8];
        AbyssFigure underpass;
        int watchShown,lastHands=-1;
        bool audibleReveal;

        static Vector3 DialPosition(BoatPrefab v)
        {
            // Count hands by the aft port rail, at the inner shoulder of the
            // generator on work decks. The anchor, swim steps and rescue
            // winch each get a clear approach. The roll-call cue uses this too.
            var mount=v.HasWorkDeck?new Vector3(.869f-v.HalfBeam,.06f,-1.067f):
                new Vector3(-.681f,.159f,-1.199f);
            return v.transform.TransformPoint(mount+Vector3.up*.592f);
        }
        static void RemoveWatchPart(Transform t)
        {
            if(!t)return;
            t.gameObject.SetActive(false);
            Destroy(t.gameObject);
        }
        void EndWatchView(bool dial)
        {
            if(dial)
            {
                RemoveWatchPart(tallyBase);
                RemoveWatchPart(tallyMount);
                tallyBase=tallyHand=tallyMount=null;
                lastHands=-1;
            }
            if(watchShown==0)return;
            RetireMoult();
            RemoveWatchPart(mirage);
            if(lantern)Shader.SetGlobalVector("_BTS_Phantom",Vector4.zero);
            lantern=null;
            underpass?.Dispose();
            underpass=null;
            mirage=glow=null;
            spareDive=0;
            watchShown=0;
            audibleReveal=false;
        }
        void CountHands(BoatPrefab v,int actual,NightWatch w,float clock)
        {
            if(!tallyBase)
            {
                tallyMount=Haven("LagoonCounter",v.transform,Vector3.zero);
                tallyBase=NewPart("Hands aboard",v.transform,Vector3.zero);
                FoundryPart("NightwatchCounter",tallyBase,Vector3.zero);
                tallyHand=NewPart("Aboard",tallyBase,Vector3.up*.052f);
                FoundryPart("NightwatchHand",tallyHand,Vector3.zero);
            }
            tallyBase.position=DialPosition(v);
            tallyMount.localPosition=tallyBase.localPosition-Vector3.up*.592f;
            tallyMount.localRotation=Quaternion.Euler(0,90,0);
            tallyBase.localRotation=Quaternion.Euler(-49,-90,0);
            int amount=Clamp(w?.Dial(clock,actual)??actual,0,7);
            var target=Quaternion.Euler(0,90-180*(1.18f-.194f*amount),0);
            tallyHand.localRotation=lastHands<0?target:Quaternion.RotateTowards(tallyHand.localRotation,target,Time.deltaTime*94);
            if(amount!=lastHands && lastHands>=0 && !Interrupted)
            {
                DiveAudio.Play("Click",.24f,tallyHand.position);
                if(w is {sign:NightSign.Roll} && amount>actual)
                {
                    DiveAudio.Play("Flop",.48f,tallyBase.position);
                    if(MeridianDialogue.Subtitles)local.Interaction.ReceiveFeedback("Wet footsteps   ·   By the brass counter");
                }
            }
            lastHands=amount;
        }

        // Mirror only the mesh and its render settings, never the vessel or the prefab.
        void SecondHull(BoatPrefab vessel)
        {
            var skin=vessel.RiggingSource;
            if(!skin || !skin.TryGetComponent<MeshFilter>(out var source))return;
            var copy=NewPart("Reflected paint",mirage,Vector3.zero);
            copy.localPosition=vessel.transform.InverseTransformPoint(skin.transform.position);
            copy.localRotation=Quaternion.Inverse(vessel.transform.rotation)*skin.transform.rotation;
            copy.localScale=skin.transform.lossyScale;
            copy.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var r=copy.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials=skin.sharedMaterials;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var appearance=new MaterialPropertyBlock();
            skin.GetPropertyBlock(appearance);
            // Preserve the owner's paint but extinguish the ordinary running lights.
            // The only light on the copy is the inverted storm glass.
            appearance.SetFloat("_Power",0);
            r.SetPropertyBlock(appearance);
            // Course supplies the canonical keel trajectory. A tall sail or an
            // aft wheel must clear the trough before its renderer is retired.
            Bounds span=r.bounds;
            float top=span.max.y-mirage.position.y;
            float bank=span.extents.x*.053f+span.extents.z*.032f;
            spareDive=Max(0,top+bank+1.28f-5.9f);
            float length=vessel.HasWorkDeck?vessel.BowLength:2.85f;
            var lamp=NewPart("Inverted rider",mirage,Vector3.Scale(new Vector3(0,1.38f,length-.34f),vessel.transform.lossyScale));
            glow=FoundryPart("NightwatchWick",lamp,Vector3.zero);
            lamp.localRotation=Quaternion.Euler(180,0,0);
            glow.localScale=Vector3.one*(vessel.HasWorkDeck?3.18f:2.55f);
            var glass=new MaterialPropertyBlock();
            foreach(var pane in glow.GetComponentsInChildren<MeshRenderer>())
            {
                pane.GetPropertyBlock(glass);
                glass.SetVector("_Petrel",new Vector4(0,0,0,16));
                SaltglassFinish.Apply(pane,glass);
            }
            var point=lamp.gameObject.AddComponent<Light>();
            point.type=LightType.Point;
            point.range=3.7f;point.intensity=4.5f;
            point.color=new Color(.45f,.91f,1);
        }
        void SpawnWatch(NightWatch w,BoatPrefab vessel)
        {
            watchShown=w.version;
            mirage=NewPart(w.sign.ToString(),transform,Vector3.zero);
            switch(w.sign)
            {
                case NightSign.Underpass:
                    underpass=new AbyssFigure(mirage,OceanSign.Keel,w.version+134);
                    break;
                case NightSign.Beacon:
                    // Same tidal ledge and level socket as the harbour towers.
                    // A false landmark has no landing marker or physical colliders.
                    const float ledge=.756f;
                    var foot=Haven("TideKey",mirage,Vector3.down*.09f,ledge);
                    foot.localRotation=Quaternion.Euler(0,202f,0);
                    float crown=1.068f*ledge-.09f;
                    Haven("OldLight",mirage,Vector3.up*crown);
                    glow=NewPart("Prism",mirage,new Vector3(0,7.42f+crown,-.86f));
                    lantern=glow.gameObject.AddComponent<Light>();
                    lantern.type=LightType.Point;lantern.range=6.8f;lantern.color=new Color(.91f,.55f,.25f);
                    break;
                case NightSign.Twin:
                    SecondHull(vessel);
                    break;
                case NightSign.Pearl:
                    FoundryPart("NightwatchPearl",mirage,Vector3.zero);
                    for(int i=0;i<8;i++)
                    {
                        Vector3 d=Quaternion.Euler(0,45*i+22.5f,0)*Vector3.forward;
                        valves[i]=NewPart("Valve",mirage,d*.18f-Vector3.up*.078f);
                        FoundryPart("NightwatchMantle",valves[i],Vector3.zero);
                        feelers[i]=NewPart("Arm",mirage,d*.119f-Vector3.up*.123f);
                        FoundryPart("NightwatchTendril",feelers[i],Vector3.zero);
                    }
                    break;
            }
        }
        void DrawWatch(NightWatch w,BoatPrefab vessel,float now)
        {
            if(w==null || !w.Live(now)){EndWatchView(false);return;}
            if(watchShown!=w.version)
            {
                EndWatchView(false);
                SpawnWatch(w,vessel);
            }
            float t=w.Age(now),left=w.finish-now;
            Vector3 pos=w.Course(now);
            if(w.sign is NightSign.Louse or NightSign.Limpet or NightSign.Mason)
            {
                DrawMoult(w,vessel,now);
                return;
            }
            mirage.position=pos;
            float dissolve=SmoothStep(0,1,left/1.95f)*SmoothStep(0,1,t/1.6f);
            if(w.reveal>0 && !audibleReveal)
            {
                audibleReveal=true;
                if(now-w.reveal<.37f && !Interrupted)
                    DiveAudio.Play(w.sign==NightSign.Pearl?"ReelSteel":"KeelKnock",.42f,
                        Vector3.MoveTowards(local.Motor.View.position,pos,6));
            }
            switch(w.sign)
            {
                case NightSign.Underpass:
                    mirage.rotation=Quaternion.LookRotation(w.Course(now+.06f)-pos);
                    underpass.Draw(now,dissolve,.42f+.18f*Sin(t*1.73f));
                    break;
                case NightSign.Twin:
                    mirage.position-=Vector3.up*(spareDive*w.Submerge(now));
                    mirage.rotation=Quaternion.Euler(1.8f*Sin(t*1.24f),180-62*Sign(w.escape.x)*w.Opening(now),3*Sin(t*.94f));
                    break;
                case NightSign.Beacon:
                    float flash=w.Signal(now);
                    lantern.intensity=flash*8.1f;
                    Shader.SetGlobalVector("_BTS_Phantom",new Vector4(pos.x,pos.z,flash,dissolve));
                    break;
                case NightSign.Pearl:
                    float wide=w.Opening(now);
                    mirage.localScale=Vector3.one*(1.12f+.024f*Sin(2.7f*t));
                    mirage.localRotation=Quaternion.Euler(11*wide,4*Sin(t*.83f)+90*wide,5*Sin(t));
                    for(int i=0;i<8;i++)
                    {
                        float breath=Sin(t*2.7f-i*.17f);
                        valves[i].localRotation=Quaternion.Euler(0,45*i+22.5f,0)*
                            Quaternion.Euler(4+3*breath+wide*(92+8*breath),0,0);
                        float undulation=Sin(6*t-i*1.32f);
                        feelers[i].localRotation=Quaternion.Euler(0,45*i+22.5f,0)*
                            Quaternion.Euler(Lerp(59,-15+19*undulation,wide),8*wide*breath,0);
                        feelers[i].localScale=new Vector3(1,1,.12f+.88f*wide);
                    }
                    break;
            }
        }
        void SeeWatch()
        {
            if(Race || local?.Profile==null || !local.Profile.Boat || local.Profile.AtHarbor ||
                !berths.TryGetValue(1,out var b))
            {EndWatchView(true);return;}
            var v=local.Profile.Boat;
            var w=ActiveWatch;
            if(w!=null && (v.HullTier!=w.tier || school.Replica && Time.unscaledTime-lastWorldAt>.8f))w=null;
            if(brushingWatch!=0 && (w==null || brushingWatch!=w.version || Interrupted || !HandleRange(MyBerth,local,w) ||
                UnityEngine.InputSystem.Keyboard.current==null || !UnityEngine.InputSystem.Keyboard.current[local.Interaction.InteractKey].isPressed))EndBrush();
            if(tallyBase && tallyBase.parent!=v.transform)EndWatchView(true);
            CountHands(v,b.heads,w,TideClock);
            DrawWatch(w,v,TideClock);
        }
    }
}
