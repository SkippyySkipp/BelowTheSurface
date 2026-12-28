using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class MeridianStage
    {
        Vector3 eyeRest,inkRest,lipRest;

        // The voice player supplies a checked aperture, including its authored stops.
        // No time, caption or interpolated history belongs in this calculation.
        internal static float Aperture(float sample)
        {
            if(float.IsNaN(sample) || float.IsInfinity(sample))return 0;
            float u=Clamp01(sample);
            return Lerp(u,SmoothStep(0,1,u),.37f);
        }

        void Articulate(float sample)
        {
            float open=Aperture(sample);
            // The ink oval is 15 mm tall, centred 7 mm below the artist's hinge.
            // Pin the upper edge to the painted lip. Roll the lower lip
            // forward to clear the beard as the jaw drops.
            float stretch=1.34f*open;
            mouth.localScale=V(1-.085f*open,.35f+stretch,1+.06f*open);
            mouth.localPosition=inkRest+V(0,-.0005f*stretch,0);
            lip.localPosition=lipRest+V(.0011f*open,-.015f*open,-.0065f*open*open);
            lip.localRotation=Quaternion.Euler(4*open,0,-.85f*open);
            lip.localScale=V(1-.06f*open,1-.05f*open,1);
        }

        // Shot source time, not playback time. Pauses and arbitrary seeks sample
        // the same poses. No expression below can animate the mouth.
        internal struct Reaction
        {
            internal float lids,across,down,chin,cant,lean,answer;
        }

        static float Blink(float t,float start,float hold=0)
            =>Window(t,start,start+.072f,start+.098f+hold,start+.235f+hold);

        internal static Reaction ActingAt(int chapter,float t)
        {
            Reaction r=default;
            if(chapter==0 && t>=25 && t<55)
            {
                // Follow the line up from the knot, then check the boy has
                // followed the pointing hand. Listen before offering a palm.
                float line=Window(t,24,25,27.7f,29.3f);
                float light=Window(t,31.6f,31.81f,36.65f,36.94f);
                float listen=Window(t,37.25f,38.4f,40.38f,42.2f);
                r.across=-light+.8f*Window(t,36.97f,37.12f,39.3f,39.63f);
                r.down=line+.48f*listen;
                r.cant=2.3f*line-4.4f*listen;
                r.lean=-2.6f*listen;
                r.lids=Blink(t,27.56f)+Blink(t,31.22f)+Blink(t,36.64f)+
                    Blink(t,40.19f,.051f)+Blink(t,45.82f)+Blink(t,51.1f);
            }
            else if(chapter==5 && t>=35 && t<125)
            {
                // From the glare to recognition. Leave his eyes open across
                // 'It's you', then let his shoulders settle on the out-breath.
                float glare=Window(t,36.4f,37.65f,41.8f,43.07f);
                float relief=Window(t,45.95f,47.38f,49.4f,51.32f);
                float hands=Window(t,51.71f,51.92f,53.67f,54.02f);
                float fond=Window(t,54.29f,55.51f,58.38f,60.45f);
                float regret=Window(t,78.59f,80.37f,83.57f,86.86f);
                float proud=Window(t,87.21f,89.51f,92.6f,94.31f);
                r.lids=.37f*glare+.12f*fond+.095f*proud+
                    Blink(t,43.59f)+Blink(t,49.23f,.083f)+Blink(t,54.03f)+
                    Blink(t,59.14f)+Blink(t,68.12f)+Window(t,72,72.48f,77.61f,78.54f)+
                    Blink(t,83.13f,.143f)+Blink(t,88.62f)+Blink(t,94.21f)+
                    Blink(t,100.23f)+Blink(t,118.06f)+Blink(t,123.13f);
                r.across=Window(t,38,38.16f,40.02f,41.04f)-.61f*hands-
                    Window(t,93.68f,93.91f,95.1f,96.43f);
                r.down=hands+.81f*regret-.58f*Window(t,99.72f,100.13f,103,104);
                r.chin=-3.6f*relief-6.4f*Window(t,51.89f,52.47f,53.84f,54.86f)
                    -3.2f*regret+2.5f*proud;
                r.cant=3.7f*relief-4.8f*fond+2.7f*proud;
                r.lean=-2.2f*relief-1.74f*proud;
                r.answer=Window(t,58.64f,59.58f,60.12f,60.93f);
            }
            else if(chapter==5 && t>=155 && t<183)
            {
                // The helm exchange. Wait for the son's small nod before
                // letting the look go and facing the crossing.
                float ask=Window(t,169.62f,170.63f,173.15f,174.81f);
                r.across=Window(t,163.24f,163.39f,173.33f,173.62f);
                r.cant=-4.3f*ask;
                r.lean=-1.72f*ask;
                r.lids=.13f*ask+Blink(t,160.96f)+Blink(t,166.19f)+Blink(t,173.69f);
                r.answer=Window(t,172.72f,173.06f,173.2f,173.72f);
            }
            r.lids=Clamp01(r.lids);
            return r;
        }
    }
}
