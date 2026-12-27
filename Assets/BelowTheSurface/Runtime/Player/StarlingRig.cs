using BelowTheSurface.Multiplayer;
using UnityEngine;

namespace BelowTheSurface.Player
{
    internal sealed class StarlingRig
    {
        internal readonly Transform root;
        readonly Transform pointer,port,starboard;

        internal StarlingRig(Transform parent)
        {
            root=new GameObject("Starling").transform;
            root.SetParent(parent,false);
            CoopSession.FoundryPart("StarlingMeter",root,Vector3.zero);
            Transform Pivot(string name,Vector3 p)
            {
                var t=new GameObject(name).transform;
                t.SetParent(root,false);
                t.localPosition=p;
                CoopSession.FoundryPart("Starling"+(name=="Index"?"Index":"Wing"),t,Vector3.zero);
                return t;
            }
            pointer=Pivot("Index",new Vector3(0,.151f,-.058f));
            port=Pivot("Port hinge",new Vector3(-.017f,-.152f,.552f));
            starboard=Pivot("Starboard hinge",new Vector3(.017f,-.152f,.552f));
        }
        internal void Pose(float extension,float reading)
        {
            float bank=Mathf.SmoothStep(79,5,extension);
            port.localRotation=Quaternion.Euler(0,180,-bank);
            starboard.localRotation=Quaternion.Euler(0,0,bank);
            pointer.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(73,-73,reading));
        }
    }
}
