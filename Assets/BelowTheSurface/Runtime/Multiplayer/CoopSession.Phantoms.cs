using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        SirenVisual singer;
        FalseDiver phantom;
        Diver impersonated,sourceDiver;
        float arrived,caught,fadeStart;
        bool spinning,cried;
        int knocks;
        Vector3 apparitionPoint;

        Diver Source(int id)
        {
            if(id==(school.Replica?myId:1)) return local;
            if(peers.TryGetValue(id,out var peer)) return peer.Diver;
            return avatars.TryGetValue(id,out var avatar)?avatar:null;
        }

        void ShowPhantoms(DiveState s,bool visible,Vector3 viewer)
        {
            bool active=visible && StormActor(s.hunter);
            bool mimic=active && s.hunter==Hunter.Mimic;
            bool locked=active && s.phase==Hunt.Hold;
            bool victim=active && IsPrey(s) && !local.Health.IsDead;
            local.Profile.Blackout=mimic && locked && victim;
            impersonated=null;
            if(singer!=null && (!active || mimic)) singer.root.gameObject.SetActive(false);
            if(phantom!=null && !mimic) { phantom.Dispose(); phantom=null; }
            if(spinning && (!locked || mimic || !victim)) { local.Motor.SnareRoll(0); spinning=false; }
            if(!active) return;
            if(previousHunt==Hunt.Away)
            {
                arrived=Time.time;
                knocks=0;
                apparitionPoint=s.shark;
                if(victim && !mimic && s.phase==Hunt.Circle) DiveAudio.Play("VeilSong",.32f);
            }
            if(locked && previousHunt!=Hunt.Hold)
            {
                caught=Time.time;
                cried=false;
                if(mimic) DiveAudio.Play("FalseVoice",.82f,s.shark);
            }
            float age=Time.time-arrived;
            bool fading=s.phase==Hunt.Retreat;
            if(fading && previousHunt!=Hunt.Retreat) fadeStart=Time.time;
            float opacity=fading?Mathf.Clamp01(1-(Time.time-fadeStart)/2.9f):Mathf.Clamp01(age*1.6f);
            apparitionPoint=Vector3.Lerp(apparitionPoint,s.shark,1-Mathf.Exp(-Time.deltaTime*(locked?55:15)));
            apparitionPoint=Boats.DivingBell.Outside(apparitionPoint,PredatorReach(s.hunter));
            if(mimic)
            {
                var source=Source(s.mimicId);
                if(source==null || !source.Visuals || !source.Visuals.Costume)
                {
                    if(phantom!=null) phantom.root.gameObject.SetActive(false);
                    return;
                }
                if(phantom==null || sourceDiver!=source || phantom.appearance!=source.Profile.Appearance ||
                    phantom.equipment!=source.Visuals.CarriedModel)
                {
                    phantom?.Dispose();
                    sourceDiver=source;
                    phantom=new FalseDiver(transform,source.Visuals,source.Profile.Appearance);
                }
                if(victim && !fading) impersonated=source;
                bool glass=victim && Boats.DivingBell.Dry(viewer);
                if(glass && !fading && knocks<3 && age>.48f+knocks*.52f)
                {
                    DiveAudio.Play("KeelKnock",.73f);
                    knocks++;
                }
                phantom.Pose(apparitionPoint,s.direction,age,opacity,locked,glass);
                return;
            }
            singer??=new SirenVisual(transform);
            singer.Pose(apparitionPoint,s.direction,Vector3.Distance(viewer,s.shark),opacity,
                locked || s.phase==Hunt.Rush,local.Profile.OpticOn);
            if(!victim || !locked) return;
            float elapsed=Time.time-caught;
            spinning=true;
            local.Motor.SnareRoll(PlayerPrefs.GetInt("BTS.Steady")==1 ? 0 : 128*elapsed*Mathf.Clamp01(elapsed*2));
            if(!cried && (elapsed>=captiveSeconds-1.15f || local.Profile.Fracture>.48f || local.Health.CurrentHealth<=20))
            {
                cried=true;
                DiveAudio.Play("VeilCry",.86f);
            }
        }

        void DrawImpostor()
        {
            if(impersonated==null || !diveCamera) return;
            var pos=diveCamera.WorldToScreenPoint(apparitionPoint+Vector3.up*.47f);
            if(pos.z<=0) return;
            string tag=local.Profile.Blackout ? (Time.frameCount%8<4?"# / / ? / #":"? # / ? #") : impersonated.Nickname;
            InteractionText.Draw(new Rect(pos.x-200,Screen.height-pos.y-30,400,30),tag);
        }

        void ClearPhantoms()
        {
            phantom?.Dispose();
            singer?.Dispose();
            if(local!=null && local.Profile) local.Profile.Blackout=false;
        }
    }
}
