using System;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class FishSchool
    {
        // A tag identifies one migrating fish. The same item may be recovered while
        // visible. Only a swimmer that escapes can reach another part of the map.
        internal int TagRelease(PlayerInventory bag,Transform eye,Action<PlayerInventory> recovered)
        {
            if(!Drop(bag,eye,true))return 0;
            var loose=drops[^1];
            loose.tagged=recovered;
            return loose.id;
        }
        internal int PassThrough(ItemDefinition kind,FishCatch specimen,Transform eye,Action<PlayerInventory> recovered)
        {
            if(Replica || !kind || !kind.HasModel || drops.Count>=VoluntaryDropLimit)return 0;
            var forward=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            var origin=eye.position+forward*3-eye.right*1.7f;
            if(Boats.DivingBell.Sheltered(origin) || Obstructed(eye,origin-eye.position))return 0;
            var loose=SpawnDrop(new InventorySlot(kind,1,specimen),ClearWater(origin,specimen.length),
                Quaternion.LookRotation(eye.right),transform);
            loose.swimming=true;
            loose.course=Quaternion.AngleAxis(76,Vector3.up)*forward;
            loose.tail=loose.body.GetChild(0).Find("Tail");
            loose.tagged=recovered;
            return loose.id;
        }
        internal void ForgetTag(int id)
        {
            for(int j=drops.Count-1;j>=0;j--)
            {
                if(drops[j].id!=id || drops[j].tagged==null)continue;
                if(drops[j].body)Destroy(drops[j].body.gameObject);
                drops.RemoveAt(j);
                break;
            }
        }
    }
}
