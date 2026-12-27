using System;
using System.Linq;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public const int PoolLimit=3;
        public int poolStage,stationStage;
        public int pet,petRevision;
        public string hermit,fiddler;
        internal int Outside=>tank.Count(e=>e.outdoors);
        internal bool PondCandidate(Exhibit e,ItemDefinition item)
        {
            return poolStage==2 && item && item.IsFish && item.HasModel && e!=null && !e.replica &&
                e.aquarium>0 && e.fish.exhibitId>0 && !string.IsNullOrEmpty(e.fish.specimenId) &&
                !e.fish.corrupted && e.fish.length is >0 and <=.68f && !Lab.Nursing(e.fish.exhibitId);
        }
    }

    public sealed partial class FishingProfile
    {
        // A garden fish keeps a reserved indoor place. Neither direction changes its history.
        internal string MoveToGarden(int id,string identity,int direction,Func<string,ItemDefinition> resolve)
        {
            var h=Harbor;
            var jar=h.tank.Find(e=>e.fish.exhibitId==id);
            if(jar==null || jar.replica || jar.fish.specimenId!=identity || direction is not (0 or 1) ||
               jar.outdoors==(direction==1) || h.Lab.Nursing(id))return "Display changed. Check your fish.";
            if(direction==1)
            {
                if(h.Outside>=HarborLog.PoolLimit)return "The garden has three residents.";
                if(!h.PondCandidate(jar,resolve(jar.species)))return "Choose a real tank fish up to 68 cm.";
            }
            bool was=jar.outdoors;
            jar.outdoors=!was;
            try{Save();}
            catch(Exception e)
            {
                jar.outdoors=was;
                Debug.LogWarning("Pond move reverted. "+e.Message);
                return "Could not save. Fish left in place.";
            }
            return was?"Back in the aquarium.":"Swimming in the pool. Indoor place reserved.";
        }

        internal string RestoreHarbor(int project,int stage,int ticket)
        {
            var h=Harbor;
            if(project is not (1 or 2) || stage is <0 or >1 || stage!=(project==1?h.poolStage:h.stationStage))
                return "The site has changed.";
            if(h.haul.Count==0 || h.haul[0].ticket!=ticket || ticket<=0)return "Materials changed. Review the cost.";
            if(h.Bound(ticket))return "This part is sealed for your expedition.";
            var part=h.haul[0];
            h.haul.RemoveAt(0);
            if(project==1)h.poolStage++;else h.stationStage++;
            try{Save();}
            catch(Exception e)
            {
                h.haul.Insert(0,part);
                if(project==1)h.poolStage=stage;else h.stationStage=stage;
                Debug.LogWarning("Restoration reverted. "+e.Message);
                return "Could not save. Part returned.";
            }
            return project==1?(stage==0?"Hoops fitted. Install the reed filter next.":"Tidepool filled. Choose a resident in In tanks."):
                stage==0?"Mast raised. Fit the instruments next.":"Weather station online.";
        }
    }
}
