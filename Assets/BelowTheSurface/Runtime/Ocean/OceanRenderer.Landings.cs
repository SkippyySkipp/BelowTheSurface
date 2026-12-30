using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        // A headless host and a client with no view of the island still need
        // solid ground for a travelling diver. Share static pairs amongst all
        // nearby players, with a grace period when leaving the shallows.
        sealed class Landing
        {
            internal GameObject root;
            internal float seen;
        }
        readonly Dictionary<Vector3,Landing> landings=new();
        readonly List<Vector3> expiredLand=new();
        float checkLand;

        // The shore material and wild plants use the same registered plots
        // even during a lodge upgrade, independently of the active camera.
        internal float BeachGap(Vector3 point)
        {
            float gap=float.PositiveInfinity;
            for(int i=0;i<lodgeCount;i++)
            {
                ref readonly var lodge=ref lodges[i];
                var offset=point-lodge.origin;
                if(Mathf.Abs(offset.x)>65 || Mathf.Abs(offset.z)>65)continue;
                var p=lodge.toLocal*offset;
                gap=Mathf.Min(gap,Tidebank.DistanceToShore(p.x,p.z));
            }
            return gap;
        }

        internal void TouchLand(Vector3 feet)
        {
            if(!HasFloor || feet.y<Settings.waterLevel-24)return;
            var group=PassageAtlas.Candidates(feet.x,feet.z);
            if(group!=null)for(int k=0;k<group.Count;k++)
            {
                ref readonly var isle=ref PassageAtlas.Islands[group[k]];
                if(isle.Distance(feet.x,feet.z)>35)continue;
                if(!Refresh(isle.centre))Seat(isle.centre,isle.Rotation,isle.id,isle.Summit,isle.SummitScale);
            }
            var bank=OffshoreBank.At(FloorSeed,feet);
            if(bank.Exposed && bank.BeachDistance(feet)<35 && !Refresh(bank.centre))
                Seat(bank.centre,Quaternion.Euler(0,bank.turn,0),PassageAtlas.BankOffset+bank.shape,
                    "Skerry"+bank.shape,Vector3.one);
        }
        bool Refresh(Vector3 centre)
        {
            if(!landings.TryGetValue(centre,out var shore))return false;
            shore.seen=Time.unscaledTime;
            return true;
        }
        void Seat(Vector3 centre,Quaternion spin,int index,string name,Vector3 size)
        {
            var terrain=new GameObject("Landing "+index);
            terrain.SetActive(false);
            terrain.transform.SetPositionAndRotation(centre+Vector3.up*Settings.waterLevel,spin);
            terrain.AddComponent<MeshCollider>().sharedMesh=CoastMesh.Load("Cay"+index.ToString("00"));
            var rock=new GameObject(name);
            rock.transform.SetParent(terrain.transform,false);
            rock.transform.localScale=size;
            rock.AddComponent<MeshCollider>().sharedMesh=CoastMesh.Load(name);
            terrain.SetActive(true);
            landings.Add(centre,new Landing {root=terrain,seen=Time.unscaledTime});
        }
        void TrimLand(bool all)
        {
            if(!all && Time.unscaledTime<checkLand)return;
            checkLand=Time.unscaledTime+1;
            foreach(var item in landings)
            {
                if(!all && Time.unscaledTime-item.Value.seen<4)continue;
                if(item.Value.root)
                {
                    item.Value.root.SetActive(false);
                    Destroy(item.Value.root);
                }
                expiredLand.Add(item.Key);
            }
            foreach(var key in expiredLand)landings.Remove(key);
            expiredLand.Clear();
        }
    }
}
