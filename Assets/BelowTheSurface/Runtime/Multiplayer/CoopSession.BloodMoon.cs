using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Header("Blood Moon encounters")]
        [SerializeField, Min(15)] float lunarQuietSeconds=58;
        [SerializeField, Range(0,1)] float lunarRushChance=.65f;
        [SerializeField, Range(0,1)] float lunarDarkness=.78f;

        // The apparent stalker belongs to the listener. It never takes a slot
        // in the server's hunt, casts light into the world or inflicts damage.
        DeepPredatorVisual afterimage;
        bool moonListening, moonAnswered, moonRushing, moonSnapped, biteHeard;
        float moonWait=15, moonAge, moonSide;
        Vector3 moonBearing;

        void EndMoon()
        {
            if (afterimage) afterimage.gameObject.SetActive(false);
            if (anglerScare) anglerScare.LunarDread=0;
            DiveAudio.DampenWater(0);
            moonListening=false;
            moonWait=Between(lunarQuietSeconds,lunarQuietSeconds*1.52f);
            nextSign=Max(nextSign,Time.time+12);
        }

        void ListenForMoon(Transform eye,bool available,float dt)
        {
            bool bitten=Time.time<local.biteUntil;
            if (bitten && !biteHeard && !local.Health.IsDead)
            {
                DiveAudio.Play("LunarNip",.54f);
                if (anglerScare && PlayerPrefs.GetInt("BTS.Steady")==0) anglerScare.Startle(.31f);
                if (moonListening) EndMoon();
                moonWait=Max(7,moonWait);
            }
            biteHeard=bitten;
            if (!available || bitten || LocalTide.id==Passages.Eclipse || !OceanRenderer.BloodMoon || local.alarm!=0 ||
                Race || OceanRenderer.Gale || local.Motor.Hooked || local.Motor.Struggling ||
                !moonListening && OceanRenderer.Active.Climate.moon<.72f ||
                Protected(local) || Boats.DivingBell.Sheltered(eye.position))
            {
                if (moonListening) EndMoon();
                return;
            }
            if (!moonListening)
            {
                moonWait-=dt;
                if (moonWait>0 || Time.time<soundAfter) return;
                moonListening=true;
                moonAnswered=moonRushing=moonSnapped=false;
                moonSide=impressions.Next(2)==0 ? -1 : 1;
                moonAge=0;
                moonBearing=eye.forward;
                DiveAudio.Play("LunarTaps",.43f,eye.position-eye.forward*2.4f+eye.right*moonSide*1.9f);
            }
            moonAge+=dt;
            // Turning to investigate brings the answering breath closer,
            // on the other side. Some encounters go quiet at this point.
            if (!moonAnswered && (moonAge>=1.66f || moonAge>.75f && Vector3.Dot(eye.forward,moonBearing)<.45f))
            {
                moonAnswered=true;
                moonAge=1.66f;
                DiveAudio.Play("LunarInhale",.41f,eye.position-eye.right*moonSide*1.45f-eye.forward*.9f);
            }
            bool steady=PlayerPrefs.GetInt("BTS.Steady")!=0;
            float tension=SmoothStep(0,1,InverseLerp(.62f,3.4f,moonAge))*
                (1-SmoothStep(0,1,InverseLerp(4.02f,5.28f,moonAge)));
            DiveAudio.DampenWater(tension);
            if (anglerScare) anglerScare.LunarDread=lunarDarkness*tension*(steady?.34f:1);
            if (!moonRushing && moonAge>=3.31f)
            {
                moonRushing=true;
                // Commit to a bearing. Looking away can make it miss.
                moonBearing=eye.forward;
                if (steady || impressions.NextDouble()>=lunarRushChance ||
                    school.Obstructed(eye,moonBearing*7.5f) || Abs(moonBearing.y)>.66f)
                    moonSnapped=true;
            }
            if (moonRushing && !steady && (!moonSnapped || afterimage && afterimage.gameObject.activeSelf))
                ShowMoonRush(eye,moonAge-3.31f);
            if (moonAge>=5.28f || steady && afterimage && afterimage.gameObject.activeSelf) EndMoon();
        }

        void ShowMoonRush(Transform eye,float age)
        {
            float rush=SmoothStep(0,1,InverseLerp(.14f,.71f,age));
            float reveal=SmoothStep(0,1,age/.32f)*(1-SmoothStep(0,1,InverseLerp(.70f,1.04f,age)));
            Vector3 cross=Vector3.Cross(Vector3.up,moonBearing).normalized*moonSide;
            Vector3 delta=moonBearing*Lerp(6.3f,1.18f,rush)+cross*Lerp(1.2f,.06f,rush)-
                Vector3.up*Lerp(.86f,.045f,rush);
            var point=eye.position+delta;
            if (age>=1.04f || Vector3.Dot(eye.forward,moonBearing)<.4f ||
                point.y>OceanRenderer.Active.Settings.waterLevel-1.6f ||
                point.y<Seafloor.Height(point)+1.45f || Boats.DivingBell.Intersects(point,2.9f) ||
                school.Obstructed(eye,delta))
            {
                if(afterimage) afterimage.gameObject.SetActive(false);
                moonSnapped=true;
                return;
            }
            if(!afterimage)
            {
                afterimage=new GameObject("Blood Moon mirage").AddComponent<DeepPredatorVisual>();
                afterimage.transform.SetParent(transform,false);
                afterimage.transform.localScale=Vector3.one*.66f;
            }
            if (!afterimage.gameObject.activeSelf) afterimage.gameObject.SetActive(true);
            afterimage.transform.SetPositionAndRotation(point,Quaternion.LookRotation(-delta)*
                Quaternion.Euler(0,0,moonSide*Lerp(-14,6,rush)));
            afterimage.Pose(true,true,age>.22f,diveCamera,reveal);
            if (!moonSnapped && age>=.53f)
            {
                moonSnapped=true;
                DiveAudio.Play("LunarRush",.62f,point);
                if (anglerScare) anglerScare.Startle(.78f);
            }
        }
    }
}

