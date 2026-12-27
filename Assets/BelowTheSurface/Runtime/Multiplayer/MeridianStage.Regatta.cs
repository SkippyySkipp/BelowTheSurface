using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // The clock drives both the screening and the working model at the quay.
    // Nothing depends on a local physics step or a late spectator's arrival time.
    internal sealed class PondYachts
    {
        internal readonly Transform red,green;
        internal PondYachts(Transform pivot)
        {
            CoopSession.FoundryPart("RegattaPond",pivot,Vector3.zero);
            red=CoopSession.FoundryPart("RegattaRuby",pivot,Vector3.zero);
            green=CoopSession.FoundryPart("RegattaTeal",pivot,Vector3.zero);
            Sail(0,false);
        }
        internal void Sail(float t,bool joined)
        {
            float Start(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float voyage=joined?.29f*t:Start(1,10)*1.76f+Start(21,32)*2.44f;
            float left=joined?.29f*t:Start(9,18)*1.76f+Start(21,32)*2.44f;
            void Boat(Transform hull,float course,float phase)
            {
                var sway=t*2.03f+phase;
                var yaw=Quaternion.Euler(0,-course*Mathf.Rad2Deg,0);
                hull.localPosition=yaw*new Vector3(Mathf.Cos(phase)*.283f,.049f+.007f*Mathf.Sin(sway),0);
                hull.localRotation=yaw*Quaternion.Euler(2*Mathf.Sin(sway+.25f),phase==0?180:0,3.4f*Mathf.Sin(1.6f*t+phase));
            }
            Boat(red,voyage,0);Boat(green,left,Mathf.PI);
        }
    }

    internal sealed partial class MeridianStage
    {
        PondYachts diorama;
        void BuildPond()
        {
            var platform=Child("After the rescue",root.transform).transform;
            CoopSession.FoundryPart("ChartroomDeck",platform,Vector3.down*1.216f);
            CoopSession.FoundryPart("ChartroomRotunda",platform,Vector3.down*1.216f);
            CoopSession.FoundryPart("ChartroomTable",platform,Vector3.down*1.28f);
            diorama=new PondYachts(platform);
            foreach(var piece in platform.GetComponentsInChildren<Transform>())piece.gameObject.layer=Layer;
            var glow=Child("Lantern reflection",platform).AddComponent<Light>();
            glow.transform.localPosition=V(.44f,1.14f,-.92f);
            glow.color=new Color(1,.783f,.544f);glow.range=4;glow.intensity=2.16f;
            glow.cullingMask=1<<Layer;
            lens.backgroundColor=new Color(.033f,.107f,.165f);
            lens.enabled=true;
            bed.clip=Resources.Load<AudioClip>("DiveSounds/Swell");
        }
        void Afterword(float t)
        {
            Exposure=1;
            diorama.Sail(t,false);
            var red=SailCentre(diorama.red);
            var teal=SailCentre(diorama.green);
            Vector3 SailCentre(Transform item)=>item.localPosition+Vector3.up*.219f;
            Vector3 eye,look;
            if(t<7.1f)
            {
                eye=red+V(.37f,.188f,-.667f);
                look=red+V(-.05f,-.079f,-.06f);
                lens.fieldOfView=36;
            }
            else if(t<16.2f)
            {
                float u=(t-7.1f)/9.1f;
                eye=V(-1.05f+u*.27f,.881f+.41f*u,-1.36f);
                look=(red+teal)*.5f;
                lens.fieldOfView=36;
            }
            else
            {
                float u=(t-16.2f)/15.8f;
                eye=V(.767f+.15f*u,.62f+.91f*u,-.958f-u);
                look=Vector3.Lerp(teal,(red+teal)*.5f,Mathf.Clamp01(u*3.6f));
                lens.fieldOfView=38;
            }
            lens.transform.localPosition=eye;
            lens.transform.LookAt(root.transform.TransformPoint(look));
        }
    }
}
