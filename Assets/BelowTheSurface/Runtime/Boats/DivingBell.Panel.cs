using UnityEngine;
using UnityEngine.UI;

namespace BelowTheSurface.Boats
{
    internal sealed partial class DivingBell
    {
        Transform station, dial;
        Text display;
        float nextRefresh;
        int previousHull;
        internal bool AtPanel(BoatPrefab boat, Player.BoatTestPlayer motor)
        {
            if (!station || !motor.OnDeck || !boat.HasBell) return false;
            var delta = station.position - motor.StationEye;
            return delta.sqrMagnitude < 4 && Vector3.Dot(motor.View.forward, delta.normalized) > .971f;
        }

        internal string Status(BoatPrefab boat)
        {
            if (Wreck) return Pumping ? "Pumping" : boat.Condition.Job;
            if (Repairer!=0) return "Servicing";
            if (boat.AnchorDown < 1) return "Drop anchor first";
            if (Lock.pump != 0) return Lock.pump > 0 ? "Flooding" : "Draining";
            if (Lock.Busy) return "Airlock occupied";
            if (Occupants > 0) return "Divers inside";
            if (Blocked) return "Clear lift path";
            if (Direction != 0) return Direction == 1 ? "Lowering" : "Raising";
            if (shallow) return "Insufficient clearance";
            return Ready ? $"Glass   {100-boat.Condition.Worst}%" : Out ? "Partly folded" : "Stowed";
        }

        internal bool Dial(BoatPrefab boat, int delta)
        {
            if (!boat.HasBell || Wreck || Direction != 0 || (delta != 1 && delta != -1)) return false;
            Target = Mathf.Clamp(Mathf.Round(Target/5)*5+delta*5,Deployed,boat.PressureRating);
            return true;
        }

        void Panel(BoatPrefab boat)
        {
            if (!station)
            {
                station = new GameObject("Nautilus • lift controls").transform;
                station.SetParent(boat.transform,false);
                void Part(Vector3 at, Vector3 size, string mat, bool round=false)
                {
                    var o = Fitting("Console",round ? PrimitiveType.Cylinder : PrimitiveType.Cube,at,size,mat);
                    o.transform.SetParent(station,false);
                    if (round) o.transform.localRotation=Quaternion.Euler(90,0,0);
                }
                Part(Vector3.zero,new(.83f,.435f,.127f),"Gear_152B39");
                Part(new(0,0,-.067f),new(.785f,.396f,.027f),"Gear_526B77");
                Part(new(-.094f,.012f,-.086f),new(.55f,.334f,.025f),"Gear_071420");
                Part(new(-.094f,.17f,-.1f),new(.53f,.008f,.01f),"Glow_42FFEC");
                foreach (int x in new[]{-1,1})
                {
                    Part(new(.34f*x,-.38f,.02f),new(.049f,.42f,.062f),"Gear_1A3546");
                    foreach (int y in new[]{-1,1}) Part(new(.394f*x,.194f*y,-.071f),new(.019f,.009f,.019f),"Gear_FFBD39",true);
                }
                for(int i=0;i<12;i++)
                {
                    float a = i*Mathf.PI/6;
                    Part(new(.28f+.084f*Mathf.Sin(a),.066f+.084f*Mathf.Cos(a),-.083f),new(.009f,.006f,.009f),"Gear_FFF2BA",true);
                }
                Part(new(.28f,.066f,-.103f),new(.141f,.03f,.141f),"Gear_0B1824",true);
                dial = Fitting("Depth dial", PrimitiveType.Cube,new(.28f,.066f,-.136f),new(.012f,.114f,.01f),"Glow_FFBD39").transform;
                dial.SetParent(station,false);
                for(int i=0;i<4;i++)
                    Part(new(.235f+.087f*(i%2),-.067f-.061f*(i/2),-.094f),new(.068f,.045f,.028f),
                        new[]{"Gear_42FFEC","Gear_FFBD39","Gear_F43536","Gear_F4F4E9"}[i]);
                var canvas=new GameObject("Depth telemetry",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode=RenderMode.WorldSpace;
                canvas.transform.SetParent(station,false);
                canvas.transform.localPosition=new(-.092f,.005f,-.101f);
                canvas.transform.localScale=Vector3.one*.001f;
                display=new GameObject("Readout",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                display.transform.SetParent(canvas.transform,false);
                display.rectTransform.sizeDelta=new Vector2(500,290);
                display.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                display.fontSize=36;
                display.alignment=TextAnchor.MiddleLeft;
                display.color=new Color(.79f,1,1);
                display.raycastTarget=false;
            }
            if (previousHull != boat.HullTier)
            {
                var mount=boat.transform.Find("Deck and hull/Stores");
                station.localPosition=boat.transform.InverseTransformPoint(mount.position)+new Vector3(0,.79f,.024f);
                station.localRotation=Quaternion.Euler(0,158,0);
                previousHull=boat.HullTier;
            }
            if (Time.time < nextRefresh) return;
            nextRefresh = Time.time + .2f;
            dial.localRotation=Quaternion.Euler(0,0,132-264*Target/boat.PressureRating);
            display.text=$"<b>NAUTILUS   /   {Depth:0.0} m</b>\nTarget  {Target:0}    Max  {boat.PressureRating:0} m\nCrew  {Occupants}/4    Lock  {(Lock.Busy ? "Busy" : "Free")}\n<color=#FFCD57>{Status(boat)}</color>";
        }
    }
}
