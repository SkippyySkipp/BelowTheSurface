using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static readonly Vector3 AtMeter=Charter.Hall+new Vector3(3.442f,1.102f,-.377f);
        StarlingRig turnMeter;
        void InspectStarling()
        {
            if(!ledgerOpen || Race || OwnBerth?.book==null)return;
            StopViewing();observing=10;
            researchRoom=NewPart("Instrument inspection",transform,Vector3.up*3600);
            turnMeter=new StarlingRig(researchRoom);
            ShowStarling();
            researchLens=NewPart("Instrument lens",researchRoom,new Vector3(-.31f,.389f,-.898f)).gameObject.AddComponent<Camera>();
            researchLens.transform.LookAt(researchRoom);
            researchLens.nearClipPlane=.02f;researchLens.farClipPlane=4;
            researchLens.fieldOfView=31;
            researchLens.clearFlags=CameraClearFlags.SolidColor;
            researchLens.backgroundColor=new Color(.016f,.058f,.094f);
            researchImage=new RenderTexture(1280,560,24);
            researchLens.targetTexture=researchImage;
            var key=NewPart("Key light",researchRoom,new Vector3(.15f,.768f,-.42f)).gameObject.AddComponent<Light>();
            key.range=1.9f;key.intensity=1.373f;key.color=new Color(1,.91f,.787f);
            ledger.Q<Image>("basin").image=researchImage;
            ledger.Q("observatory").style.display=DisplayStyle.Flex;
            ledger.Q("house-shop").style.display=DisplayStyle.None;
            ledger.Q<Label>("inhabitant").text="Starling   /   Folding induction coils   ·   Condition readout in a narrow cone";
            ledger.Q<Button>("leave-pool").text="Back to HQ";
        }

        void ShowStarling()
        {
            if(turnMeter==null || !turnMeter.root)return;
            float t=Time.unscaledTime;
            turnMeter.root.localRotation=Quaternion.Euler(-18,56+26*Mathf.Sin(.754f*t),-17);
            turnMeter.root.localPosition=turnMeter.root.localRotation*new Vector3(0,.021f,-.293f);
            turnMeter.Pose(Mathf.Clamp01(.75f+.689f*Mathf.Cos(t*1.35f)),.5f+.44f*Mathf.Sin(1.86f*t));
        }
    }
}
