using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int radio=-1,radioArt=-1;
        float radioReady;
        Vector3 contact;
        Material ghost;
        Transform watchArt;
        readonly List<Transform> phantomsAtSea=new();

        void RadioWatch(OceanRenderer sea)
        {
            if(Race)return;
            if(radio!=front)
            {
                radio=front;contact=default;radioReady=Time.time+3;
                foreach(var pair in peers)
                    if(!pair.Value.Diver.Profile.Learning)Tell(pair.Key,forecasts[radio]+" · "+tasks[radio]);
            }
            if(Time.time<radioReady || contact!=Vector3.zero)return;
            radioReady=Time.time+12;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d.Health.IsDead || d.Profile.Learning)continue;
                if(front==1 || front==5)
                {
                    // Respect the event director's single active school and rest period.
                    if(!Diving(d) || tide.serial!=0 || !string.IsNullOrEmpty(migration.id) || Time.time<nextTide)continue;
                    var run=tides?.Find(front==1?"run":"bloom");
                    if(run!=null && BeginTide(run,d,Time.time))radioReady=Time.time+170;
                    continue;
                }
                if(front==2)
                {
                    if(d.Profile.Suit.tier<9 || !Diving(d) || VisitingKind!=0 || d.Vitals.DepthMeters<18)continue;
                    var site=d.Body.position+Vector3.ProjectOnPlane(d.Motor.View.forward,Vector3.up).normalized*29;
                    site.y=sea.Settings.waterLevel-10;
                    Visit((int)Legend.Leviathan,site);
                    if(VisitingKind==(int)Legend.Leviathan+1)
                    {
                        radioReady=Time.time+220;
                        Tell(pair.Key,"Leviathan rising · break line of sight!");
                        return;
                    }
                    continue;
                }
                if(front!=3 && front!=4)return;
                var boat=d.Profile.Boat.transform;
                for(int j=0;j<18;j++)
                {
                    var q=(d.Profile.Boat.PassagePoint??boat.position)+Quaternion.Euler(0,j*137.5f,0)*boat.forward*(36+j);
                    q.y=sea.Settings.waterLevel;
                    if(Seafloor.Height(q)>q.y-11 || sea.ReefAt(q,12,out _) || OnIsland(q) ||
                        Physics.CheckSphere(q,10,Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))continue;
                    contact=q;
                    return;
                }
            }
        }
        void RadioReward(Peer peer)
        {
            var b=peer.Harbor.card;
            var d=peer.Diver;
            b.contact=contact;
            if(front==6)
            {
                foreach(var mark in landmarks.Values)
                {
                    if(mark.seal==null || !MermaidCourt.IsCastle(mark.site) || !d.Profile.CourtOpen(mark.key))continue;
                    b.contact=mark.site.position+Vector3.up*(MermaidCourt.VaultY+1);
                    break;
                }
            }
            if(!Diving(d) || b.contact==default || (d.Profile.Harbor.events&(1<<front))!=0)return;
            var center=b.contact;
            if(front is 3 or 4)center.y-=4.45f;
            if((d.Motor.View.position-center).sqrMagnitude<2.55f*2.55f && d.Profile.CanReach(center))
            {
                d.Profile.eventProgress=goals[front];
                d.Profile.Harbor.treasures++;
            }
        }
        void WatchScenery(Berth b)
        {
            var pos=b?.contact??default;
            int signal=b?.front??-1;
            if(watchArt && (radioArt!=signal || watchArt.position!=pos))
            {
                watchArt.gameObject.SetActive(false);
                Destroy(watchArt.gameObject);watchArt=null;phantomsAtSea.Clear();
            }
            if(pos==default || signal is not (3 or 4 or 6))return;
            if(!watchArt)
            {
                radioArt=signal;
                watchArt=NewPart(forecasts[signal],transform,pos);
                if(signal==4)
                {
                    var floe=Haven("Floes",watchArt,Vector3.zero,1,true);
                    var color=new MaterialPropertyBlock();
                    color.SetColor("_BaseColor",new Color(.68f,.93f,1));
                    color.SetColor("_EmissionColor",new Color(.025f,.105f,.14f));
                    foreach(var r in floe.GetComponentsInChildren<MeshRenderer>())r.SetPropertyBlock(color);
                }
                if(!server && signal==3)
                {
                    if(!ghost)ghost=new Material(Resources.Load<Shader>("Haven/Apparition"));
                    for(int j=0;j<3;j++)
                    {
                        var ship=Haven("Corsair",watchArt,Vector3.zero,j==0?1.35f:1);
                        foreach(var r in ship.GetComponentsInChildren<MeshRenderer>())
                        {
                            var mats=r.sharedMaterials;
                            for(int k=0;k<mats.Length;k++)mats[k]=ghost;
                            r.sharedMaterials=mats;
                        }
                        phantomsAtSea.Add(ship);
                    }
                }
                if(!server)
                {
                    var cache=MermaidCourt.Create("Hoard",watchArt);
                    cache.transform.localPosition=Vector3.down*(signal==6?.35f:4.85f);
                    cache.name="Signal chest";
                }
            }
            if(server)return;
            var chest=watchArt.Find("Signal chest");
            if(chest)chest.gameObject.SetActive((b.book.events&(1<<signal))==0);
            for(int j=0;j<phantomsAtSea.Count;j++)
            {
                float t=OceanRenderer.Active.WaveTime*.128f+j*2.0944f;
                var p=pos+LegendGrounds.Radial(t)*13;
                p.y=WaterHeightSampler.Sample(p).height+.37f+.24f*Mathf.Sin(t*6);
                phantomsAtSea[j].SetPositionAndRotation(p,Quaternion.Euler(0,t*Mathf.Rad2Deg-90,5*Mathf.Sin(t*4)));
            }
        }
    }
}
