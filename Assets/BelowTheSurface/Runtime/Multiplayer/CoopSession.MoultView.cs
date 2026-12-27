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
        Transform carapace,rackSpecimen,midden,contactShell;
        readonly Transform[] tarsi=new Transform[8],pincers=new Transform[2];
        float scrape;
        Material stream;
        void RetireMoult()
        {
            if(stream)Destroy(stream);
            stream=null;
            carapace=rackSpecimen=midden=contactShell=null;
            brushingWatch=0;scrape=0;
        }
        void SpawnMoult(NightWatch w)
        {
            bool small=w.sign==NightSign.Louse;
            bool crab=w.sign==NightSign.Mason;
            carapace=NewPart("Carapace",mirage,Vector3.zero);
            contactShell=FoundryPart("Moult"+w.sign,carapace,Vector3.zero);
            for(int i=0;i<8;i++)
            {
                int side=i<4?1:-1;
                float row=i%4-1.5f;
                var q=new Vector3(side*(small?.033f:crab?.154f:.207f),small?.018f:.135f,(small?.046f:crab?.095f:.198f)*row);
                tarsi[i]=NewPart("Dactyl",carapace,q);
                FoundryPart("MoultLeg",tarsi[i],Vector3.zero);
                var size=small?.126f:crab?.76f:.98f;
                tarsi[i].localScale=Vector3.one*size;
            }
            if(crab)
            {
                for(int i=0;i<2;i++)
                {
                    pincers[i]=NewPart("Carrying claw",carapace,new Vector3(0,.109f,.102f));
                    FoundryPart("MoultPincer",pincers[i],Vector3.zero);
                }
                midden=FoundryPart("MoultNest",mirage,w.escape);
                rackSpecimen=SoundingPart(PetrelSurvey.Parts[w.part],mirage,w.point);
            }
            if(w.sign!=NightSign.Limpet)return;
            var bubbles=NewPart("Aerated water",carapace,Vector3.up*.23f).gameObject.AddComponent<ParticleSystem>();
            bubbles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=bubbles.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=43;
            main.startSpeed=.11f;main.startLifetime=.97f;
            main.startSize=new ParticleSystem.MinMaxCurve(.018f,.075f);
            var velocity=bubbles.velocityOverLifetime;
            velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.y=.63f;
            var shape=bubbles.shape;
            shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.19f;
            var emit=bubbles.emission;emit.rateOverTime=24;
            stream=new Material(Resources.Load<Shader>("DiveBubbles"));
            bubbles.GetComponent<ParticleSystemRenderer>().sharedMaterial=stream;
            bubbles.Play();
        }
        void DrawMoult(NightWatch w,BoatPrefab v,float now)
        {
            if(!carapace)SpawnMoult(w);
            float age=w.Age(now),free=w.reveal>0?Clamp01((now-w.reveal)/2.2f):0;
            bool small=w.sign==NightSign.Louse, crab=w.sign==NightSign.Mason;
            float step=age*(small?8.2f:3.9f);
            if(crab)
            {
                float travel=w.reveal>0?now-w.reveal:0;
                bool moving=travel is >0 and <19.44f;
                float carrying=SmoothStep(0,1,(travel-9)/1.44f)*SmoothStep(0,1,(20-travel)/1.4f);
                if(moving)step=age*9.8f;
                var towards=Vector3.ProjectOnPlane(w.point-w.escape,Vector3.up).normalized;
                var rot=Quaternion.LookRotation(towards)*Quaternion.Euler(0,180*SmoothStep(0,1,(travel-9)/1.41f),0);
                var spot=Crawl(w,now);
                float settle=SmoothStep(0,1,(travel-19.1f)/1.15f);
                spot+=Vector3.forward*.233f*settle;
                spot.y=Seafloor.Height(spot)+.051f+(moving?.018f:.004f)*Cos(step*2);
                carapace.SetPositionAndRotation(spot,rot*Quaternion.Euler(0,0,(moving?4:1)*Sin(step)));
                for(int i=0;i<2;i++)
                    pincers[i].localRotation=Quaternion.Euler(-6+4*Sin(step),i==0?12-9*carrying:-12+9*carrying,i==0?0:180);
                rackSpecimen.position=MasonPart(w,now);
                rackSpecimen.localRotation=Quaternion.Euler(14*carrying,180+32*carrying,4*Sin(step)*carrying);
            }
            else
            {
                if(small)
                {
                    var target=Source(w.observer);
                    var suit=target?.Visuals;
                    if(!suit || !suit.Cuff){carapace.gameObject.SetActive(false);return;}
                    if(!carapace.gameObject.activeSelf)carapace.gameObject.SetActive(true);
                    if(free<.02f)suit.OfferCuff();
                    var wrist=suit.Cuff;
                    var seat=wrist.TransformPoint(FirstPersonBodyVisuals.CuffPoint);
                    carapace.SetPositionAndRotation(seat+wrist.forward*(-.27f*free)+Vector3.down*(free*free*1.67f),
                        wrist.rotation*Quaternion.Euler(-90,0,0)*Quaternion.Euler(0,0,-36*free));
                    carapace.localScale=Vector3.one*(.71f*(1-SmoothStep(0,1,(free-.62f)/.38f)));
                }
                else
                {
                    var pos=v.transform.TransformPoint(w.point);
                    carapace.SetPositionAndRotation(pos+v.transform.right*(free*free*5.2f)+Vector3.down*(free*3.1f),
                        v.transform.rotation*Quaternion.Euler(0,0,(v.HasWorkDeck?-90:-127)+free*123)*Quaternion.Euler(0,free*41,0));
                }
                if(now>scrape && !Interrupted && free<=0)
                {
                    scrape=now+(small?5.3f:3.86f);
                    DiveAudio.Play(small?"Click":"HullStress",small?.15f:.41f,carapace.position);
                }
                if(w.helper>0 && free<=0)
                {
                    var hand=Source(w.helper)?.Visuals;
                    if(hand)hand.Brush(contactShell);
                }
                if(free>0 && !audibleReveal)
                {
                    if(!Interrupted)DiveAudio.Play("Bubbles",.21f,carapace.position);
                    audibleReveal=true;
                }
            }
            for(int i=0;i<8;i++)
            {
                float beat=step+2.36f*i;
                int side=i<4?1:-1;
                float swing=crab?21:small?11:7;
                tarsi[i].localRotation=Quaternion.Euler(0,(side<0?180:0)+side*((1.5f-i%4)*12+swing*Sin(beat)),0)*
                    Quaternion.Euler(0,0,5+7*Cos(beat)+12*free);
            }
            contactShell.localScale=new Vector3(1,1+.042f*Sin(age*3.87f),1);
        }
    }
}
