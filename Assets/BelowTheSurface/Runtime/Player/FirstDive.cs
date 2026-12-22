using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Lesson = BelowTheSurface.Inventory.FishingProfile.Lesson;
using Station = BelowTheSurface.Inventory.FishingProfile.Station;

namespace BelowTheSurface.Player
{
    // Only the local interaction controller owns drawing state. No world materials are modified.
    [System.Serializable]
    internal sealed class FirstDive
    {
        [SerializeField] private Vector2 inset = new(25, 72);
        [SerializeField, Range(.7f,1.4f)] private float scale = 1;
        [SerializeField, Range(14,23)] private int bodySize = 18;
        [SerializeField, Range(18,27)] private int headingSize = 22;
        [SerializeField, Range(.08f,.6f)] private float fadeSeconds = .2f;
        [SerializeField] private Color ink = Color.white, gold = new(1,.76f,.4f);
        [SerializeField] private Color ocean = new(.018f,.094f,.16f,.91f);
        private static readonly string[] Titles = { "Explore the Boat", "Secure the Boat", "Attach Your Rescue Rope",
            "Enter the Ocean", "Take Your First Dive", "Catch Your First Fish", "Return to the Boat",
            "Sell Your Catch", "Explore the Upgrade Shop", "Open Your Journal" };
        private static readonly string[] Tips = {
            "Storm catches are worth more. Allow extra time to swim back through rough water.",
            "Predators can grab divers. Stay close and use your net to free a teammate.",
            "Your suit is near its limit. Ascend now, then upgrade your suit for deeper dives.",
            "Collect your vacuum from the equipment mount and connect it before diving.",
            "Explore the Crownfin’s larger hold and new equipment at the upgrade shop.",
            "Drop the anchor before deploying your underwater habitat."
        };
        private float opacity, hold, notice, delay, scan;
        private int displayed = -1;
        private string header, title, copy, counter, progress;
        private Camera camera;
        private Transform fish;
        private PassageBuoys buoys;
        private Vector3? waterMark;
        private Color signal;
        private string sailingCue;
        private int soundedFor;
        private bool urgent;
        private Vector3? mark;
        private Texture2D wash;
        private GUIStyle font;
        private bool visible;

        internal static void BindSettings(VisualElement root, FishingProfile owner)
        {
            var display = root.Q<Button>("display-tab");
            var audio = root.Q<Button>("audio-tab");
            var guide = new Button { text = "Tutorial" };
            display.parent.Add(guide);
            var options = new VisualElement();
            options.AddToClassList("hidden");
            display.parent.parent.Add(options);
            var tips = new Toggle("Contextual Tips") { value = owner.TipsEnabled };
            var status = new Label();
            void Action(string text, Lesson command, string confirmation)
            {
                options.Add(new Button(() => { owner.GuideRequest(command); status.text = confirmation; })
                    { text = text });
            }
            Action("Restart Tutorial", Lesson.Restart, "First Dive restarted");
            Action("Disable Tutorial", Lesson.Skip, "First Dive disabled");
            tips.RegisterValueChangedCallback(e => owner.GuideRequest(e.newValue ? Lesson.TipsOn : Lesson.TipsOff));
            options.Add(tips);
            var steady=new Toggle("Reduced motion · Siren spin"){value=PlayerPrefs.GetInt("BTS.Steady")==1};
            steady.RegisterValueChangedCallback(e=>{ PlayerPrefs.SetInt("BTS.Steady",e.newValue?1:0);PlayerPrefs.Save(); });
            options.Add(steady);
            options.Add(status);
            void Select(bool active)
            {
                guide.EnableInClassList("selected",active);
                options.EnableInClassList("hidden",!active);
                if (!active) return;
                tips.SetValueWithoutNotify(owner.TipsEnabled);
                display.RemoveFromClassList("selected");
                audio.RemoveFromClassList("selected");
                root.Q("display-options").AddToClassList("hidden");
                root.Q("audio-options").AddToClassList("hidden");
            }
            display.clicked += () => Select(false);
            audio.clicked += () => Select(false);
            guide.clicked += () => Select(true);
        }

        private static string Net(PlayerInventory inventory)
        {
            for (int i=0;i<inventory.Slots.Count;i++)
                if (inventory.Slots[i].Item?.ItemId == "fishing_net")
                    return i<9 ? $"Equip your net [{i+1}]" : $"Select the net in your pack [{inventory.ToggleKey}]";
            return $"Check your pack [{inventory.ToggleKey}] for your net";
        }

        private static Lesson? Tip(FishingProfile p)
        {
            if (p.Stress>.35f && p.Unseen(Lesson.Pressure)) return Lesson.Pressure;
            if (p.PredatorNearby && p.Unseen(Lesson.Predator)) return Lesson.Predator;
            if (OceanRenderer.Gale && p.Unseen(Lesson.Storm)) return Lesson.Storm;
            if (p.HasVacuum && p.Unseen(Lesson.Vacuum)) return Lesson.Vacuum;
            if (p.Boat.HasBell && p.Unseen(Lesson.Habitat)) return Lesson.Habitat;
            if (p.Boat.HasCrownfin && p.Unseen(Lesson.Ship)) return Lesson.Ship;
            return null;
        }

        internal bool SkipHeld(bool pressed, float seconds)
        {
            float before = hold;
            hold = pressed ? hold+seconds : 0;
            return before < 2 && hold >= 2;
        }

        internal void Tick(bool active, FishingProfile p, PlayerInventory bag, PlayerVitals vitals,
            FishSchool school, Transform eye, Key interact, Key journal)
        {
            mark = waterMark = null;
            visible = active && p && p.GuideReady && p.Boat;
            if (!visible) { hold = opacity = 0; return; }
            float dt = Time.unscaledDeltaTime;
            if (p.Learning)
            {
                notice = 0;
                if (SkipHeld(Keyboard.current?.f10Key.isPressed == true,dt)) p.GuideRequest(Lesson.Skip);
            }
            if (p.Destination == 0) soundedFor = 0;
            if (p.OnDeck && !p.PredatorNearby)
            {
                var boat = p.Boat;
                bool route = p.TryPassage(out var site, out int distance);
                bool lowering = boat.WinchDirection > 0;
                bool raising = boat.AnchorDown >= 1 || boat.WinchDirection < 0;
                bool arriving = route && distance <= FishingProfile.DropLead && !raising;
                int remaining = Mathf.Max(0, distance - FishingProfile.DropLead);
                bool ready = route && !raising && remaining <= Mathf.CeilToInt(boat.SpeedAt(boat.Installed)*3);
                if (route)
                {
                    if (!camera) camera = Camera.main;
                    urgent = arriving || ready;
                    signal = urgent ? gold : new Color(.28f,1,.89f);
                    if (camera)
                    {
                        waterMark = site;
                        buoys ??= new PassageBuoys();
                        buoys.Show(camera,site,PassageBuoys.Clearance(boat),signal);
                    }
                    sailingCue = lowering ? $"LOWERING   {Mathf.RoundToInt(100*boat.AnchorDown)}%" :
                        arriving ? "DROP ANCHOR NOW" : raising ? $"DIVE SITE   {distance} m" : $"ANCHOR IN   {remaining} m";
                    if (arriving && !lowering && soundedFor != p.Destination)
                    {
                        soundedFor = p.Destination;
                        DiveAudio.Play("Bell",.55f);
                    }
                }
                if (route || (p.TipsEnabled && boat.AnchorDown < 1 && !p.CelebrateDive))
                {
                    header = boat.Bell.Out ? "RETRIEVE THE BELL" : lowering ? "LOWERING ANCHOR" :
                        raising ? "SAIL TO DEEPER WATER" : arriving ? "DROP ANCHOR NOW" :
                        ready ? "GET READY TO ANCHOR" : "UNDER WAY";
                    copy = boat.Bell.Out ? "Bring the diving bell back up before raising the anchor." :
                        lowering ? "Keep holding [E] until the anchor is fully down." :
                        raising ? "Hold [E] at the winch to raise anchor. With everyone aboard, you’ll sail toward the red buoys." :
                        arriving ? "Face the anchor winch and hold [E] to stop here." :
                        ready ? "Face the anchor winch. Hold [E] when the countdown hits zero." :
                        route ? "Stay by the anchor winch. Watch for the gold lights and listen for the bell." :
                        "Hold [E] at the winch to drop anchor before diving. The boat waits for everyone to board.";
                    if (!boat.Bell.Out && (raising || lowering || arriving || ready))
                    {
                        mark = p.StationPoint(Station.Anchor);
                        if (!camera) camera = Camera.main;
                    }
                    opacity = Mathf.MoveTowards(opacity,1,dt/fadeSeconds);
                    notice = 0;
                    displayed = -1;
                    return;
                }
            }
            if (!p.Learning)
            {
                if (p.CelebrateDive)
                {
                    p.CelebrateDive = false;
                    notice = 3;
                    header = "FIRST DIVE COMPLETE";
                    copy = "The ocean is yours to explore.";
                    DiveAudio.Play("Bell",.65f);
                    opacity = 0;
                }
                else if (notice<=0 && opacity<=0 && delay<=0 && p.TipsEnabled && Tip(p) is Lesson tip)
                {
                    p.GuideRequest(tip);
                    notice = 6;
                    header = "DIVER TIP";
                    copy = Tips[(int)tip-14];
                }
                if (!p.TipsEnabled && header=="DIVER TIP") notice = 0;
                delay -= dt;
                if (notice>0)
                {
                    notice -= dt;
                    delay = 2;
                    displayed = -1;
                    hold = 0;
                }
                opacity = Mathf.MoveTowards(opacity,notice>0 ? 1 : 0,dt/fadeSeconds);
                return;
            }

            Lesson step = p.NextLesson;
            if (displayed != (int)step)
            {
                displayed = (int)step;
                opacity = scan = 0;
                header = "FIRST DIVE";
                title = Titles[displayed];
                counter = $"{displayed+1} / 10";
                fish = null;
            }
            opacity = Mathf.MoveTowards(opacity,1,dt/fadeSeconds);
            bool lost = step == Lesson.Sell && bag.FishCount+p.CargoCount == 0;
            if (lost || step == Lesson.Fish)
            {
                if (school && Time.unscaledTime >= scan)
                {
                    fish = school.GuideFish(eye,p);
                    scan = Time.unscaledTime + .25f;
                }
                if (fish && fish.gameObject.activeInHierarchy) mark = fish.position;
            }
            else switch (step)
            {
                case Lesson.Anchor: mark = p.StationPoint(Station.Anchor); break;
                case Lesson.Rope: mark = p.StationPoint(Station.Rope); break;
                case Lesson.Board:
                    float side = Mathf.Sign(p.Boat.transform.InverseTransformPoint(eye.position).x);
                    mark = p.Boat.transform.TransformPoint(new Vector3(side * (p.Boat.HasWorkDeck ? p.Boat.HalfBeam : 1.08f),.1f,0));
                    break;
                case Lesson.Sell: mark = p.StationPoint(Station.Market); break;
                case Lesson.Gear: mark = p.StationPoint(Station.Gear); break;
            }
            if (mark.HasValue && !camera) camera = Camera.main;
            progress = step switch {
                Lesson.Walk => $"{p.QuarterMetres*.25f:0.##} / 3 m",
                Lesson.Depth => $"Depth   {Mathf.FloorToInt(vitals.DepthMeters)} / 5 m",
                Lesson.Anchor => $"{Mathf.FloorToInt(p.Boat.AnchorDown*100)}%",
                _ => "0 / 1"
            };
            copy = step switch {
                Lesson.Walk => "Your boat starts anchored. Use [WASD] to explore the deck.",
                Lesson.Anchor => "Hold [E] at the bow to lower the anchor before diving.",
                Lesson.Rope => "Press [T] at the rope station to attach your safety rope.",
                Lesson.Swim => "Jump off the boat and enter the water.",
                Lesson.Depth => "Swim down to 5 meters. Keep an eye on your oxygen.",
                Lesson.Fish => $"{Net(bag)} and press [{interact}] near a fish to catch it.",
                Lesson.Board => "Swim to the side of the boat and hold [Space] to climb aboard.",
                Lesson.Sell when lost => $"Your pack is empty. {Net(bag)} and catch another fish [{interact}].",
                Lesson.Sell => $"Open the fish market [{interact}] and sell your catch.",
                Lesson.Gear => $"Visit the upgrade shop [{interact}] to improve your diving equipment.",
                _ => $"Press [{journal}] to see your discoveries and exploration progress."
            };
        }

        internal void Dispose()
        {
            buoys?.Dispose();
            if (wash) Object.Destroy(wash);
        }

        internal void Draw()
        {
            if (!visible || opacity<=0 || Event.current.type != EventType.Repaint) return;
            if (!wash)
            {
                wash = new Texture2D(64,1,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
                for(int i=0;i<64;i++) wash.SetPixel(i,0,new Color(1,1,1,.65f+.35f*Mathf.SmoothStep(0,1,i/63f)));
                wash.Apply(false,true);
                font = new GUIStyle { font = Resources.Load<Font>("FredokaOne-Regular"), wordWrap = true };
            }
            var old = GUI.matrix;
            var tint = GUI.color;
            float s = Mathf.Min(Screen.width/1380f,Screen.height/870f)*scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s,s,1));
            float w = Screen.width/s, h = Screen.height/s;
            float x = w-inset.x-356, y = inset.y;
            void Box(Rect rect,Color color,bool gradient=false)
            {
                color.a *= opacity;
                GUI.color = color;
                GUI.DrawTexture(rect,gradient ? wash : Texture2D.whiteTexture);
            }
            void Label(float a,float b,float width,string text,int size,Color color,TextAnchor align=TextAnchor.UpperLeft)
            {
                GUI.color = new Color(1,1,1,opacity);
                font.fontSize = size;
                font.alignment = align;
                font.normal.textColor = color;
                GUI.Label(new Rect(a,b,width,120),text,font);
            }
            if (waterMark.HasValue && camera)
            {
                // Keep the stop call readable when looking down to operate the winch.
                var aim = camera.WorldToScreenPoint(waterMark.Value+Vector3.up*2.88f);
                bool ahead = aim.z>0 && aim.x>0 && aim.x<Screen.width;
                float cx = ahead ? Mathf.Clamp(aim.x/s,135,w-135) : w*.5f;
                float cy = ahead ? Mathf.Clamp(h-aim.y/s-82,115,h*.5f-90) : 124;
                if (cx+125>x && cy<y+204) cx=x-135;
                float width = 244;
                Box(new(cx-width*.5f,cy,width,39),ocean);
                Box(new(cx-width*.5f,cy+37,width,2),signal);
                Label(cx-width*.5f,cy+7,width,sailingCue,20,signal,TextAnchor.UpperCenter);
                if (ahead && !urgent)
                {
                    var pivot = new Vector2(cx,cy+51+2*Mathf.Sin(Time.unscaledTime*3));
                    var saved = GUI.matrix;
                    GUIUtility.RotateAroundPivot(45,pivot);
                    Box(new(pivot.x-7,pivot.y-7,14,14),signal);
                    Box(new(pivot.x-4,pivot.y-4,8,8),ocean);
                    GUI.matrix = saved;
                }
            }
            if (mark.HasValue && camera)
            {
                Vector3 p = camera.WorldToScreenPoint(mark.Value);
                Vector2 d = new Vector2(p.x-Screen.width*.5f,Screen.height*.5f-p.y)/s;
                if (p.z<=0) d = d.sqrMagnitude<1 ? Vector2.up*h : -d.normalized*w;
                float ratio = Mathf.Max(1, Mathf.Abs(d.x)/(w*.5f-65),Mathf.Abs(d.y)/(h*.5f-110));
                Vector2 center = new Vector2(w,h)*.5f+d/ratio;
                if (center.x>x-40 && center.y<y+260) center.y = y+260;
                float radius = 17+2*Mathf.Sin(Time.unscaledTime*4);
                var baseMatrix = GUI.matrix;
                for (int i=0;i<4;i++)
                {
                    GUI.matrix = baseMatrix;
                    GUIUtility.RotateAroundPivot(i*90,center);
                    Box(new(center.x-radius,center.y-radius,10,2),gold);
                    Box(new(center.x-radius,center.y-radius,2,10),gold);
                }
                GUI.matrix = baseMatrix;
                if (ratio>1)
                {
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,center);
                    Label(center.x-9,center.y-16,28,">",25,gold);
                    GUI.matrix = baseMatrix;
                }
                int m = Mathf.RoundToInt(Vector3.Distance(camera.transform.position,mark.Value));
                Box(new(center.x-32,center.y+22,64,22),ocean);
                Label(center.x-32,center.y+23,64,$"{m} m",15,ink,TextAnchor.UpperCenter);
            }
            bool lesson = displayed >= 0;
            font.fontSize = bodySize;
            float body = Mathf.Ceil(font.CalcHeight(new GUIContent(copy),316));
            float height = (lesson ? 150 : 68)+body;
            Box(new(x,y,356,height),ocean,true);
            Label(x+20,y+12,310,header,17,gold);
            Box(new(x+20,y+40,316,1.4f),gold,true);
            if (lesson)
            {
                Label(x+250,y+12,86,counter,17,ink,TextAnchor.UpperRight);
                Label(x+20,y+52,322,title,headingSize,ink);
                Label(x+20,y+height-60,316,progress,16,gold,TextAnchor.UpperRight);
                Label(x+20,y+height-34,316,"Hold [F10] to skip tutorial",15,ink,TextAnchor.UpperRight);
                Box(new(x,y+height-3,356*Mathf.Clamp01(hold*.5f),3),gold);
            }
            Label(x+20,y+(lesson?86:50),316,copy,bodySize,ink);
            GUI.color = tint;
            GUI.matrix = old;
        }
    }
}
