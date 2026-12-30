using UnityEngine;
using UnityEngine.UI;
using BelowTheSurface.Ocean;
using static BelowTheSurface.Ocean.MarineFixture;

namespace BelowTheSurface.Boats
{
    internal sealed partial class DivingBell
    {
        Transform station, dial;
        MarineFixture pilot;
        Text depthLabel, targetLabel, limitLabel, crewLabel, lockLabel, statusLabel, moveLabel;
        float nextRefresh;
        int previousHull;
        internal bool AtPanel(BoatPrefab boat, Player.BoatTestPlayer motor)
        {
            if (!station || !motor.OnDeck || !boat.HasBell) return false;
            // Aim anywhere on the face, including the two raised keys. Keep the
            // space beneath it open for the separate upgrade crate interaction.
            Vector3 eye=motor.StationEye;
            if ((station.position-eye).sqrMagnitude >= 4) return false;
            var ray=new Ray(station.InverseTransformPoint(eye),station.InverseTransformDirection(motor.View.forward));
            return new Bounds(new(0,0,-.09f),new(.91f,.49f,.11f)).IntersectRay(ray);
        }

        internal string Status(BoatPrefab boat)
        {
            if (Wreck) return Pumping ? "Pumping" : boat.Condition.Job;
            if (Repairer!=0) return "Servicing";
            if (!boat.AtRest) return BoatPrefab.AnchorsEnabled ? "Drop anchor first" : "Let go of the helm first";
            if (Lock.pump != 0) return Lock.pump > 0 ? "Flooding" : "Draining";
            if (Lock.Busy) return "Airlock occupied";
            if (Occupants > 0) return "Divers inside";
            if (Blocked) return "Clear lift path";
            if (Direction != 0) return Direction == 1 ? "Lowering" : "Raising";
            if (shallow) return "Insufficient clearance";
            return Ready ? $"Glass   {100-boat.Condition.Worst}%" : Out ? "Partly folded" : "Stowed";
        }

        internal float SetPoint => !Out ? Mathf.Max(Deployed,Target) : Target;
        internal string ActionHint => SetPoint>Depth ? $"Lower cabin to {SetPoint:0} m" :
            SetPoint<Depth && SetPoint>=Deployed ? $"Raise cabin to {SetPoint:0} m" : "Bring cabin home";
        internal bool Dial(BoatPrefab boat, int delta)
        {
            if (!boat.HasBell || Wreck || Direction != 0 || (delta != 1 && delta != -1)) return false;
            Target = Mathf.Clamp(Mathf.Round(SetPoint/5)*5+delta*5,Deployed,boat.PressureRating);
            return true;
        }

        // Local dimensions below are millimetres, facing -Z. Bake the stationary
        // metalwork into a single vertex-painted mesh, including the engraved scale.
        void BuildConsole(BoatPrefab boat)
        {
            station = new GameObject("Nautilus • lift controls").transform;
            station.SetParent(boat.transform,false);
            var panel = MarineFixture.At(station,"Nautilus • cast housing",Vector3.zero);
            panel.transform.localScale = Vector3.one*.001f;
            Color lacquer = Color.Lerp(boat.DockPaint,Slate,.32f);
            Color gold = Color.Lerp(Brass,boat.DockTrim,.43f);
            Color bronze = new Color32(138,73,40,255);
            Color deep = new Color32(14,35,49,255);
            Color sea = new Color32(28,74,82,255);
            Color lit = new Color32(68,210,196,110);
            Color ivory = new Color32(252,223,151,170);
            void Plate(float x,float y,float z,float w,float h,float d,float clip,float bevel, Color tint)
                => panel.Bezel(new(x,y,z),new(w,h),d,clip,bevel,tint);
            void Cap(float x,float y,float z,float radius,float d,Color tint,int sides=24)
                => panel.Disc(new(x,y,z+d*.5f),radius,d,tint,sides);
            void Screw(float x,float y,float z)
            {
                Cap(x,y,z,11,4,bronze,10);
                Cap(x,y,z-3,8,4,Edge,8);
                panel.Inlay(new(x-4,y-2,z-4),new(x+4,y+2,z-4),2.6f,bronze);
            }

            // Banded struts, walnut back, rolled brass lip and hull-coloured enamel.
            for (int side=-1;side<=1;side+=2)
            {
                int x=side*198;
                Plate(x,-382,-13,56,355,67,11,8,Slate);
                Plate(x,-376,-16,23,222,6,5,2,bronze);
                foreach (int y in new[]{-251,-473})
                {
                    Plate(x,y,-22,78,58,83,9,5,bronze);
                    Plate(x,y,-26,82,37,88,8,4,gold);
                    Screw(x,y,-30);
                }
            }
            Plate(0,0,-44,884,458,121,49,15,new Color32(101,52,38,255));
            Plate(0,0,-56,894,464,73,52,10,bronze);
            Plate(0,0,-65,896,470,30,53,8,gold);
            Plate(0,0,-73,869,445,14,46,6,Rubber);
            Plate(0,0,-79,856,432,11,40,5,lacquer);
            foreach (int x in new[]{-409,409})
                foreach (int y in new[]{-164,164}) Screw(x,y,-84);
            foreach (int x in new[]{-305,303})
            {
                Plate(x,230,-66,66,19,126,5,3,bronze);
                Plate(x,232,-69,36,22,132,6,3,gold);
            }

            // Recessed glass, nameplate, split readout and annunciator window.
            Plate(-126,0,-86,548,398,12,31,5,bronze);
            Plate(-126,0,-91,543,393,9,29,4,Edge);
            Plate(-126,0,-96,531,381,9,26,4,Rubber);
            Plate(-126,0,-98,517,367,5,22,2,deep);
            Plate(-126,136,-101,506,80,5,20,2,sea);
            panel.Inlay(new(-343,96,-102),new(91,96,-102),3,gold);
            panel.Inlay(new(-121,0,-101),new(-121,82,-101),3,sea);
            panel.Inlay(new(-354,-10,-101),new(102,-10,-101),3,sea);
            Plate(-126,-127,-102,490,78,7,18,3,sea);
            Plate(-126,-127,-105,484,71,5,16,2,Slate);
            Cap(-333,-127,-109,22,5,bronze);
            Cap(-333,-127,-112,19,4,Edge);
            Cap(-333,-127,-115,16,4,Rubber);
            pilot = MarineFixture.At(station,"Lift status jewel",new(-.333f,-.127f,-.116f));
            pilot.Disc(Vector3.zero,.013f,.005f,new Color(.1f,.15f,.16f,0),16);
            pilot.Finish();

            // A coiled shell stamp with gilt ribs and two stepped pinstripes.
            Vector3 Shell(float t)
            {
                float a=1.45f + t*10.4f;
                return new Vector3(-273,137,-104)+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(3+24*t);
            }
            for (int j=0;j<48;j++)
            {
                panel.Inlay(Shell(j/48f),Shell((j+1)/48f),4,ivory);
                if (j>22 && j%3==0) panel.Inlay(Shell(j/48f),Shell(j/48f-.55f),2.1f,ivory);
            }
            for (int i=0;i<2;i++)
            {
                panel.Inlay(new(-359+13*i,140-i*9,-104),new(-312,140-i*9,-104),3,ivory);
                panel.Inlay(new(38,140-i*9,-104),new(107-13*i,140-i*9,-104),3,ivory);
            }

            // Concentric pressure gauge. The needle points at the selected depth.
            const int cx=279, cy=60;
            Cap(cx,cy,-88,125,12,Rubber,36);
            Cap(cx,cy,-99,121,14,bronze,36);
            Cap(cx,cy,-106,118,10,gold,36);
            Cap(cx,cy,-110,110,5,Edge,36);
            Cap(cx,cy,-112,105,4,bronze,36);
            Cap(cx,cy,-114,100,4,deep,36);
            Cap(cx,cy,-116,71,3,sea,36);
            Cap(cx,cy,-118,67,3,Slate,36);
            for(int i=0;i<=32;i++)
            {
                bool major=i%4==0;
                float a = Mathf.Deg2Rad*(-132+264*i/32f);
                var dir = new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                var p = new Vector3(cx,cy,-117);
                var tint = i>=28 ? (Color)new Color32(255,98,70,205) : major ? ivory : lit;
                panel.Inlay(p+dir*(major ? 74 : 83),p+dir*94,major ? 6 : 3,tint);
            }
            var pointer=MarineFixture.At(station,"Depth dial",new(.279f,.060f,-.123f));
            pointer.Inlay(new(0,-.031f,0),new(0,.079f,0),.009f,Edge);
            pointer.Inlay(new(0,.042f,-.001f),new(0,.083f,-.001f),.005f,new Color(1,.71f,.22f,0));
            pointer.Disc(new(0,-.029f,0),.011f,.004f,Brass);
            pointer.Disc(new(0,0,-.002f),.020f,.007f,bronze,16);
            pointer.Disc(new(0,0,-.006f),.015f,.004f,Edge,16);
            pointer.Disc(new(0,0,-.009f),.008f,.004f,Rubber,10);
            pointer.Finish();
            pointer.Illuminate(new(1,.64f,.21f),1.3f);
            dial=pointer.transform;
            for(int i=0;i<2;i++)
            {
                int x=220+117*i;
                Cap(x,-119,-87,46,10,Rubber);
                Cap(x,-119,-96,42,12,gold);
                Cap(x,-119,-100,36,5,bronze);
                Cap(x,-119,-105,33,6,Rubber);
                Cap(x,-119,-115,29,12,i==0 ? sea : bronze);
                Cap(x,-119,-119,26,5,i==0 ? new Color32(38,173,157,255) : new Color32(199,69,51,255));
            }
            panel.Finish();
            panel.Illuminate(new(1,.91f,.70f),.65f);
            BuildLabels();
        }

        void BuildLabels()
        {
            var canvas = new GameObject("Depth telemetry",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.transform.SetParent(station,false);
            canvas.transform.localScale=Vector3.one*.0005f;
            ((RectTransform)canvas.transform).sizeDelta=new(1800,960);
            var face=Resources.Load<Font>("FredokaOne-Regular");
            Color cream = new Color32(255,235,182,255);
            Color mint = new Color32(118,233,220,255);
            Color ice = new Color32(226,248,249,255);
            Text Label(string name,float x,float y,float width,int size,Color tint,float z=-105)
            {
                var label=new GameObject(name,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(canvas.transform,false);
                label.rectTransform.sizeDelta=new Vector2(width*2,size*3);
                label.rectTransform.localPosition=new Vector3(x,y,z)*2;
                label.font=face;
                label.fontSize=size*2;
                label.alignment=TextAnchor.MiddleCenter;
                label.color=tint;
                label.raycastTarget=false;
                label.horizontalOverflow=HorizontalWrapMode.Overflow;
                label.verticalOverflow=VerticalWrapMode.Overflow;
                label.text=name;
                return label;
            }
            Label("NAUTILUS",-110,138,252,46,cream);
            depthLabel=Label("Depth",-250,43,245,72,ice);
            Label("TARGET",-54,65,105,25,mint);
            Label("LIMIT",-54,20,103,25,mint);
            targetLabel=Label("Set point",63,66,122,33,cream);
            limitLabel=Label("Rating",63,21,122,31,ice);
            crewLabel=Label("Crew",-254,-47,218,35,ice);
            lockLabel=Label("Lock",-4,-47,231,35,ice);
            statusLabel=Label("Status",-101,-125,392,36,cream,-109);
            statusLabel.horizontalOverflow=HorizontalWrapMode.Wrap;
            statusLabel.verticalOverflow=VerticalWrapMode.Truncate;
            statusLabel.resizeTextForBestFit=true;
            statusLabel.resizeTextMinSize=42;
            statusLabel.resizeTextMaxSize=72;
            Label("SET",279,-4,83,24,cream,-120);
            Label("E",220,-117,56,34,ice,-121);
            Label("R",337,-117,56,34,ice,-121);
            moveLabel=Label("MOVE",220,-184,112,24,cream,-86);
            Label("HOME",337,-184,108,24,cream,-86);
        }

        void Panel(BoatPrefab boat)
        {
            if (!station || previousHull != boat.HullTier)
            {
                if (station) Object.Destroy(station.gameObject);
                if (Headless)
                {
                    station = new GameObject("Nautilus lift control target").transform;
                    station.SetParent(boat.transform, false);
                }
                else BuildConsole(boat);
                var mount=boat.transform.Find("Deck and hull/Stores");
                station.localPosition=boat.transform.InverseTransformPoint(mount.position)+new Vector3(0,.79f,.024f);
                station.localRotation=Quaternion.Euler(0,158,0);
                previousHull=boat.HullTier;
                nextRefresh=0;
            }
            if (Headless || Time.time < nextRefresh) return;
            nextRefresh=Time.time+.2f;
            float rating=boat.PressureRating;
            dial.localRotation=Quaternion.Euler(0,0,132-264*Mathf.Clamp01(SetPoint/rating));
            // Leave space for all three digits, including 99.95 rounding up to 100.0.
            depthLabel.fontSize=Depth>=99.95f ? 118 : 144;
            depthLabel.text=$"{Depth:0.0} m";
            targetLabel.text=$"{SetPoint:0} m";
            limitLabel.text=$"{rating:0} m";
            crewLabel.text=Occupants==1 ? "1 diver" : $"{Occupants} divers";
            lockLabel.text=Lock.Busy ? "Lock busy" : "Lock free";
            moveLabel.text=Direction!=0 ? "STOP" : SetPoint>Depth ? "LOWER" : "RAISE";
            statusLabel.text=Status(boat);
            bool wait=!boat.AtRest || Lock.Busy || Occupants>0 || shallow || Repairer!=0;
            Color signal=Wreck || Blocked ? new Color32(255,123,98,255) :
                wait ? new Color32(255,202,93,255) : new Color32(109,246,201,255);
            statusLabel.color=signal;
            pilot.Illuminate(signal,1.45f);
        }
    }
}
