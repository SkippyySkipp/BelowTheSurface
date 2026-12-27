using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        AbyssFigure soundBody;
        Hunter shownHunter;
        float soundFade,finTime,lureGape,scanStart=-10,scanRange,whisperAt,phantomAt,falseAt,blipUntil,nextGiant;
        Vector3 scanOrigin;
        static readonly int EchoOrigin=Shader.PropertyToID("_BTS_EchoOrigin");
        static readonly int EchoWave=Shader.PropertyToID("_BTS_EchoWave");

        void ClearSoundings()
        {
            soundBody?.Dispose();
            soundBody=null;
            Shader.SetGlobalVector(EchoWave,Vector4.zero);
            if(local?.Interaction) local.Interaction.SoundPing=null;
        }

        void ReceiveSounding(string cue)
        {
            if(local==null || !local.Profile || !local.Motor.View || local.Health.IsDead) return;
            switch(cue)
            {
                case "ping":
                    scanOrigin=local.Motor.View.position;
                    scanStart=Time.time;
                    local.Profile.nextPing=Time.time+pingInterval;
                    scanRange=local.Profile.PingRange;
                    Shader.SetGlobalVector(EchoOrigin,scanOrigin);
                    DiveAudio.Play("Sounding",.46f);
                    break;
                case "emp":
                    local.Profile.Disrupt(disruptionSeconds);
                    DiveAudio.Play("ShortCircuit",.65f);
                    break;
                case "lure":
                    DiveAudio.Play("LunarRush",.66f);
                    break;
                case "scream":
                    DiveAudio.Play("Distress",.51f);
                    break;
                default: return;
            }
            if(cue!="ping" && anglerScare && PlayerPrefs.GetInt("BTS.Steady")==0)
                anglerScare.Startle(cue=="scream"?.26f:.68f);
        }

        void ShowSoundHunter(DiveState state,bool visible,float clock)
        {
            if(!visible || !SoundHunter(state.hunter))
            {
                if(soundBody!=null) soundBody.root.gameObject.SetActive(false);
                soundFade=0;
                return;
            }
            if(soundBody==null || shownHunter!=state.hunter)
            {
                soundBody?.Dispose();
                shownHunter=state.hunter;
                var form=shownHunter switch {
                    Hunter.Dynamo=>OceanSign.Dynamo, Hunter.Sentry=>OceanSign.Sentry,
                    Hunter.Lure=>OceanSign.Lure, _=>OceanSign.Listener };
                soundBody=new AbyssFigure(transform,form,531);
                soundFade=0;
            }
            var root=soundBody.root;
            root.gameObject.SetActive(true);
            var point=school.Replica && renderedWorld?.dive?.hunter==state.hunter &&
                (predatorPoint-state.shark).sqrMagnitude<16 ? predatorPoint : state.shark;
            if(soundFade==0)
            {
                finTime=clock;
                lureGape=.15f;
                if(shownHunter==Hunter.Listener && IsPrey(state) && state.phase==Hunt.Circle)
                {
                    var pos=local.Motor.View.position;
                    DiveAudio.Play("DeepCall",.88f,pos+(point-pos).normalized*5);
                }
            }
            var heading=state.direction.sqrMagnitude>.001f ? Quaternion.LookRotation(state.direction) : root.rotation;
            if(shownHunter!=Hunter.Sentry || (point-root.position).sqrMagnitude>.00001f) finTime+=Time.deltaTime;
            root.SetPositionAndRotation(point,soundFade<=0?heading:Quaternion.Slerp(root.rotation,heading,1-Exp(-12*Time.deltaTime)));
            soundFade=MoveTowards(soundFade,1,Time.deltaTime*(shownHunter==Hunter.Lure?10:1.72f));
            float gape=state.phase==Hunt.Rush?1:state.phase==Hunt.Warn?.82f:.26f;
            if(shownHunter==Hunter.Lure)
            {
                lureGape=MoveTowards(lureGape,gape,Time.deltaTime*(gape>lureGape?4.7f:2.8f));
                gape=lureGape;
            }
            soundBody.Draw(finTime,soundFade*InverseLerp(28,16,Vector3.Distance(point,local.Motor.View.position)),gape);
            if(previousHunt!=state.phase && state.phase==Hunt.Rush) DiveAudio.Play("AnglerRush",.53f,point);
        }

        void ObserveSoundings()
        {
            if(local==null || !local.Profile || !local.Motor.View) return;
            var p=local.Profile;
            var eye=local.Motor.View;
            float dt=Min(.15f,Time.deltaTime), now=Time.time;
            bool wet=InOpenWater(local) && local.alarm!=Hidden;
            bool quiet=!panel && !local.Inventory.IsOpen && !local.Motor.MenuOpen;
            bool steady=PlayerPrefs.GetInt("BTS.Steady")!=0;
            bool dark=local.Vitals.DepthMeters>15 && p.AmbientLight<.16f && !p.OpticOn;
            if(quiet || !wet) p.Nerves(wet,dark,p.PredatorNearby,dt);
            float panic=quiet ? p.Panic : 0;
            if(!Diving(local) || p.Jammed || Boats.DivingBell.Sheltered(eye.position)) scanStart=-10;
            float age=now-scanStart;
            bool scanning=age<3.25f;
            var wave=scanning ? new Vector4(scanRange*Clamp01(age/1.43f),scanRange,
                1-SmoothStep(0,1,InverseLerp(1.68f,3.25f,age)),1) : Vector4.zero;
            Shader.SetGlobalVector(EchoWave,wave);
            float ghost=Peripheral(local,quiet && wet && !Race,steady,now,dt);
            if(anglerScare) anglerScare.Perception=new Vector4(panic,steady?0:1,
                p.Jammed?InverseLerp(0,disruptionSeconds,p.empUntil-now):0,ghost);
            if(AtWatch || rimAt>=0 || Interrupted || InCut || local.Vitals.OxygenNormalized<.29f || LocalTide.Active(TideClock) ||
                !wet || !quiet || p.Jammed || p.OverLimit || p.PredatorNearby || moonListening || local.alarm!=0) return;
            if(panic>.32f && now>=whisperAt)
            {
                DiveAudio.Play("Whisper",Lerp(.12f,.31f,panic),eye.position-eye.forward+eye.right*(impressions.Next(2)==1?1:-1));
                whisperAt=now+Between(9,19);
            }
            if(panic>.47f && now>=falseAt && (scanning && age>.48f || p.Expedition.sonar>0))
            {
                DiveAudio.Play("EchoBlip",.23f);
                falseAt=now+Between(8,16);
                blipUntil=now+1.62f;
            }
            if(now<blipUntil) p.StrangeEcho="SONAR   ·   Closing fast   ·   4 m";
            if(apparition!=null || landmark!=null || awakeFor<10 || now<quietUntil) return;
            if(panic>.56f && now>=phantomAt)
            {
                BeginSign(OceanSign.Crag,eye);
                phantomAt=now+Between(29,48);
            }
            else if(local.Vitals.DepthMeters>=65 && awakeFor>17 && now>=nextGiant)
            {
                BeginSign(OceanSign.Wake,eye);
                nextGiant=now+Between(115,196);
            }
        }
    }
}
