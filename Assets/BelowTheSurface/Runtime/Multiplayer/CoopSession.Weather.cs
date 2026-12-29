using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Header("Lightning")]
        [SerializeField,Range(0,1)] float strikeChance=2f/15;
        [SerializeField,Min(4)] float lightningCooldown=8;
        [SerializeField,Min(0)] float strikeDamage=65;
        int lightning,lastBolt;
        Vector3 bolt;
        float nextBolt,boltAt,litUntil,thunderAt,thunderGain;
        bool stormSelected;
        LineRenderer arc;
        Material arcMaterial;

        void SimulateWeather()
        {
            var sea=OceanRenderer.Active;
            if(!sea) return;
            if(sea.GaleCountdown>0)
            {
                stormSelected=false;
                return;
            }
            if(!stormSelected)
            {
                stormSelected=true;
                sea.RollFront();
                nextBolt=Time.time+8;
            }
            if(!OceanRenderer.Gale || sea.Front<2 || Time.time<nextBolt) return;
            nextBolt=Time.time+lightningCooldown*Random.Range(1f,1.8f);
            lightning++;
            boltAt=Time.time;
            bolt=primary.boat.transform.position+Quaternion.Euler(0,Random.Range(-75f,75f),0)*
                primary.boat.transform.forward*Random.Range(55f,108f);
            if(Random.value>=strikeChance) return;

            // Reservoir sample over exposed divers, hulls and deployed habitats.
            int count=0, victim=0;
            void Consider(Vector3 at,int id=0)
            {
                if(Random.Range(0,++count)!=0) return;
                bolt=at;
                victim=id;
            }
            void Vessel(BoatPrefab b)
            {
                Consider(b.transform.position+Vector3.up*2);
                if(b.HasBell && b.Bell.Ready && b.Bell.Out)
                    Consider(b.Bell.Point(b,Vector3.up*3));
            }
            Vessel(primary.boat);
            for(int n=1;n<=LastBoat;n++)Vessel(CrewFor(n).boat);
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d.Health.IsDead || Protected(d) || d.Vitals.HeadUnderwater || LightningShelter(d))continue;
                Consider(d.Motor.View.position,pair.Key);
            }
            if(victim!=0) Shock(victim,peers[victim].Diver);
        }

        bool LightningShelter(Diver d)
        {
            if(DivingBell.Sheltered(d.Motor.View.position))return true;
            // Shelter is physical, independent of ownership and the current pier.
            // Use the body so looking out a window can't expose the diver. Leave
            // headroom for jumping and stairs, but keep the pier and roof exposed.
            foreach(var plot in berths.Values)
                if(plot.planted && plot.book!=null && InLodge(plot,d.Body.position,3.1f))return true;
            return false;
        }

        void Shock(int id,Diver d)
        {
            if(d.Health.IsDead || LightningShelter(d))return;
            d.Health.ApplyDamage(strikeDamage);
            if(d.Health.IsDead) return;
            int n=d.Inventory.Electrify(Random.Range(6,13));
            Tell(id,$"Lightning strike!   {n} fish electrified   ·   +35% value");
        }

        void DisplayWeather()
        {
            var sea=OceanRenderer.Active;
            if(!sea) return;
            if(school.Replica && world!=null)
            {
                lightning=world.lightning;
                boltAt=world.boltAt;
                bolt=world.bolt;
            }
            if(lightning!=0 && lastBolt!=lightning)
            {
                lastBolt=lightning;
                if(!school.Replica || world.time-boltAt<.8f)
                {
                    float range=Vector3.Distance(local.Motor.View.position,bolt);
                    thunderAt=Time.time+Mathf.Clamp(range/165,.04f,2.4f);
                    thunderGain=Mathf.Lerp(.94f,.27f,range/140);
                    litUntil=Time.time+.27f;
                    if(!arc)
                    {
                        arc=new GameObject("Sheet lightning").AddComponent<LineRenderer>();
                        arc.transform.SetParent(transform,false);
                        arcMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                        arcMaterial.color=new Color(2.4f,2.8f,3.2f);
                        arc.sharedMaterial=arcMaterial;
                        arc.startWidth=.035f;
                        arc.endWidth=.17f;
                        arc.positionCount=36;
                    }
                    var rng=new System.Random(lightning);
                    for(int i=0;i<36;i++)
                        arc.SetPosition(i,bolt+new Vector3(i*.29f+Mathf.Sin(i*.56f)*2,i*1.8f,0)
                            +new Vector3((float)rng.NextDouble()-.5f,0,(float)rng.NextDouble()-.5f)*Mathf.Min(i,3));
                }
            }
            if(thunderAt>0 && Time.time>=thunderAt)
            {
                thunderAt=0;
                DiveAudio.Play("SurfThunder",thunderGain*(DivingBell.Sheltered(local.Motor.View.position)?.35f:1));
            }
            float left=litUntil-Time.time;
            sea.Flash=Mathf.Clamp01(left*4)*(left>.17f && left<.21f ? .22f : 1);
            if(arc) arc.enabled=sea.Flash>.2f;
        }

        void DisposeStorms()
        {
            if(arcMaterial) Destroy(arcMaterial);
            ClearPhantoms();
        }
    }
}
