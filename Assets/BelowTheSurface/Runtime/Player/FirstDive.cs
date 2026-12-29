using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using ReefRun = BelowTheSurface.Inventory.FishingProfile.ReefRun;
using Lesson = BelowTheSurface.Inventory.FishingProfile.Lesson;
using Station = BelowTheSurface.Inventory.FishingProfile.Station;

namespace BelowTheSurface.Player
{
    // Only the local interaction controller owns drawing state. No world materials are modified.
    [System.Serializable]
    internal sealed partial class FirstDive
    {
        [SerializeField] private Vector2 inset = new(25, 72);
        [SerializeField, Range(.7f,1.4f)] private float scale = 1;
        [SerializeField, Range(14,23)] private int bodySize = 18;
        [SerializeField, Range(18,27)] private int headingSize = 22;
        [SerializeField, Range(.08f,.6f)] private float fadeSeconds = .2f;
        [SerializeField] private Color ink = Color.white, gold = new(1,.76f,.4f);
        [SerializeField] private Color ocean = new(.018f,.094f,.16f,.91f);
        private static readonly string[] Titles = { "Find the winch", "Stop the Boat", "Attach Your Rescue Rope",
            "Enter the Ocean", "Take Your First Dive", "Catch Your First Fish", "Return to the Boat",
            "Sell Your Catch", "Explore the Upgrade Shop", "Open Your Journal" };
        private static readonly string[] Tips = {
            "Storm fish sell for more. Leave extra time to swim back.",
            "If a monster grabs a friend, use your net to help.",
            "Too deep! Swim up until the warning goes away.",
            "Collect your vacuum from the equipment mount and connect it before diving.",
            "Explore the Crownfin’s larger hold and new equipment at the upgrade shop.",
            "Drop the anchor before deploying your underwater habitat."
        };
        private float opacity, hold, notice, delay, scan;
        private int displayed = -1;
        private string header, title, copy, counter, progress;
        private Camera camera;
        private DiveInstruments instruments;
        private Transform fish;
        private int guideFish = -1;
        private PassageBuoys buoys;
        private int soundedFor;
        private string markerLabel;
        private bool kelpMarker;
        private Vector3? mark;
        private Vector3 localMark;
        private Transform markerParent;

        private void Pin(Transform parent, Vector3 point)
        {
            mark = point;
            markerParent = parent;
            localMark = parent.InverseTransformPoint(point);
        }
        private VoyageOverlay panel;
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
            var tips = new Toggle("Show tips") { value = owner.TipsEnabled };
            var status = new Label();
            void Action(string text, Lesson command, string confirmation)
            {
                options.Add(new Button(() => { owner.GuideRequest(command); status.text = confirmation; })
                    { text = text });
            }
            Action("Restart First Dive", Lesson.Restart, "First Dive restarted");
            Action("Skip First Dive", Lesson.Skip, "First Dive skipped");
            tips.RegisterValueChangedCallback(e => owner.GuideRequest(e.newValue ? Lesson.TipsOn : Lesson.TipsOff));
            options.Add(tips);
            var steady=new Toggle("Reduced motion · Horror effects"){value=PlayerPrefs.GetInt("BTS.Steady")==1};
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
            if (inventory.NetEquipped) return "Net ready";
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

        // Rewards and one-off tips share the card with the next playable objective.
        private (int voyage, int contract, bool step, int band, int count, int marks, int storm, int moon, int ice, int order, int weather, ReefRun run) lastCard;
        private string questHeader, questCopy, banner, weatherCopy;
        private bool showingOrders;
        private void ReefCard(FishingProfile p, float dt)
        {
            if (p.CelebrateDive)
            {
                p.CelebrateDive = false;
                banner = "First Dive complete!";
                notice = 4;
                DiveAudio.Play("Bell",.65f);
            }
            if (p.ReefPayout > 0 || p.MarksEarned > 0)
            {
                banner = p.ReefPayout > 0 ? $"You earned ${p.ReefPayout} and +{p.MarksEarned} marks" :
                    $"+{p.MarksEarned} {(p.MarksEarned == 1 ? "mark" : "marks")} earned";
                if (p.HarnessPrice > 0) banner += $"  |  Lift Harness {p.Expedition.marks}/{p.HarnessPrice}";
                p.ReefPayout = p.MarksEarned = 0;
                DiveAudio.Play("Bell",.56f);
                notice = 4;
            }
            if (notice <= 0 && delay <= 0 && p.TipsEnabled && Tip(p) is Lesson tip)
            {
                p.GuideRequest(tip);
                banner = Tips[(int)tip-14];
                notice = 6;
            }
            int weather = (OceanRenderer.Gale ? 1 : 0) | (OceanRenderer.BloodMoon ? 2 : 0) |
                (OceanRenderer.Snowing ? 4 : 0);
            var e = p.Expedition;
            var key = (e.voyages,p.Contract,p.NextStep,p.RunBand,p.RunCount,e.marks,e.stormSales,e.moonSales,e.iceFish,e.weatherOrder,weather,p.Run);
            if (key != lastCard || questCopy == null)
            {
                lastCard = key;
                questHeader = $"{p.RunTitle}   {p.RunProgress}";
                string task = p.OrderStep;
                if (p.LookingForBigFish) task += ". Look for BIG above the fish";
                questCopy = $"{task}.\nReward: ${p.RunCash} and {p.RunMarks} marks.";
                weatherCopy = p.WeatherUnlocked ? p.WeatherOrder : null;
            }
            showingOrders = true;
            header = questHeader;
            copy = questCopy;
            if (notice > 0) { notice -= dt; delay = 2; }
            else delay -= dt;
            displayed = -1;
            hold = 0;
            opacity = Mathf.MoveTowards(opacity,1,dt/fadeSeconds);
        }

        // The two pier steps reflect where the player is standing. They do not
        // change the ten saved First Dive bits or erase a returning diver’s progress.
        private bool atPierLesson;
        private void HarborLesson(FishingProfile p, Transform pier, Vector3 boardingPoint, string action, Key interact, float dt)
        {
            if (!p.Learning || !pier)
            {
                visible = false;
                opacity = 0;
                displayed = -1;
                return;
            }
            bool boarding = action != null;
            atPierLesson = true;
            displayed = boarding ? 1 : 0;
            header = "FIRST DIVE";
            title = boarding ? action : "Walk to the pier";
            counter = boarding ? "2 / 2" : "1 / 2";
            copy = !boarding ? "Use [WASD] to follow the marker to the end of the pier." :
                action == "Set Sail" ? $"[{interact}] here or at the helm. [WASD] steer, [Space] anchor, [{interact}] let go. [R] docks at your pier." :
                action == "Join Crew" ? $"Press [{interact}] here or on deck to join your crew." :
                    $"Press [{interact}] to reach your boat’s pier. Follow the marker there to set sail.";
            if (!camera) camera = Camera.main;
            Pin(pier,boardingPoint);
            markerLabel = "Board here";
            progress = boarding ? $"[{interact}]" : $"{Mathf.CeilToInt(Vector3.Distance(p.transform.position,boardingPoint))} m";
            opacity = Mathf.MoveTowards(opacity,1,dt/fadeSeconds);
        }

        internal void Tick(bool active, FishingProfile p, PlayerInventory bag, PlayerVitals vitals,
            FishSchool school, Transform eye, Key interact, Key journal, Transform pier=null,
            Vector3 boardingPoint=default, string departure=null, bool piloting=false)
        {
            showingOrders = false;
            mark = null;
            markerLabel = null;
            kelpMarker = false;
            bool showingHunt = specimen != null;
            specimen = null;
            visible = active && p && p.GuideReady && p.Boat;
            var sea=OceanRenderer.Active;
            if (atPierLesson && (!p || !p.AtHarbor))
            {
                atPierLesson = false;
                displayed = -1;
                opacity = 0;
            }
            // The buoys are physical landmarks, independent of the tutorial overlay.
            if ((active || piloting) && p && !p.AtHarbor && p.Boat && sea && sea.HasFloor)
            {
                if(!camera) camera=Camera.main;
                if(camera)
                {
                    buoys??=new PassageBuoys();
                    buoys.Chart(camera,p.Boat,sea,p.Destination);
                }
            }
            if (!visible) { hold = opacity = 0; return; }
            instruments = bag && bag.HUD ? bag.HUD.Instruments : null;
            float dt = Time.unscaledDeltaTime;
            if (p.Learning)
            {
                notice = 0;
                if (SkipHeld(Keyboard.current?.f10Key.isPressed == true,dt)) p.GuideRequest(Lesson.Skip);
            }
            if (p.AtHarbor)
            {
                HarborLesson(p,pier,boardingPoint,departure,interact,dt);
                return;
            }
            if (p.Destination == 0) soundedFor = 0;
            if (sea && GuardianLesson(p,sea,eye,dt)) return;
            if (showingHunt) opacity = 0;
            if ((!p.Learning || p.HuntHints && p.NeedsRelics) && p.DeckDisplay && !p.PredatorNearby && !p.CelebrateDive)
            {
                var boat = p.Boat;
                bool route = p.TryPassage(out _, out int distance);
                bool lowering = boat.WinchDirection > 0;
                bool raising = boat.AnchorDown >= 1 || boat.WinchDirection < 0;
                bool waiting = !raising && !lowering && boat.WinchLock == Boats.BoatPrefab.CrewLock;
                bool arriving = route && distance <= FishingProfile.DropLead && !raising && !waiting;
                int remaining = Mathf.Max(0, distance - FishingProfile.DropLead);
                bool ready = route && !raising && !waiting && distance<=32 && remaining <= Mathf.CeilToInt(boat.SpeedAt(boat.Installed)*3);
                if (arriving && !lowering && soundedFor != p.Destination)
                {
                    soundedFor = p.Destination;
                    DiveAudio.Play("Bell",.55f);
                }
                if (route || (!p.ShowOrders && p.TipsEnabled && boat.AnchorDown < 1 && !p.CelebrateDive))
                {
                    header = boat.Bell.Out ? "RETRIEVE THE BELL" : lowering ? "LOWERING ANCHOR" :
                        waiting ? "WAITING FOR CREW" :
                        raising ? "SAIL TO DEEPER WATER" : arriving ? "AUTO ANCHOR" :
                        ready ? "APPROACHING BUOY" : "UNDER WAY";
                    copy = boat.Bell.Out ? "Bring the diving bell back up before raising the anchor." :
                        waiting ? "Anchor up. The boat will move when everyone is back aboard." :
                        lowering ? "Wait for the anchor to stop. Then dive." :
                        raising ? boat.WinchLock ?? "Hold [E] to sail to the deepest stop the whole crew can reach." :
                        arriving ? "The anchor drops by itself." :
                        ready ? $"The boat stops in about {remaining} m." :
                        route ? "Watch for the red buoy. The boat anchors at the crew’s suit limit." :
                        "Hold [E] at the winch to drop anchor before diving. The boat waits for everyone to board.";
                    if(boat.Manual && !boat.Bell.Out && !waiting && !lowering)
                    {
                        header=boat.Driver==0?"TAKE THE HELM":raising?"AT ANCHOR":arriving?"AT THE BUOY":"UNDER WAY";
                        copy=boat.Driver==0?"Approach the helm and press [E] to steer.":
                            raising?"The pilot can raise the anchor with [Space].":
                            arriving?"Press [Space] to drop anchor here. Turn back to revisit shallower water.":
                            "Steer with [WASD]. Press [Space] to anchor. Press [R] at your pier to dock.";
                    }
                    if (!boat.Bell.Out && (raising || lowering || arriving || ready))
                    {
                        Pin(p.Boat.transform, boat.Manual ? boat.transform.TransformPoint(boat.HelmGrip) : p.StationPoint(Station.Anchor));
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
                if (p.ShowOrders) ReefCard(p,dt);
                else
                {
                    // A tracked hunt owns the slot even between guidance steps.
                    opacity = notice = 0;
                    displayed = -1;
                }
                return;
            }

            Lesson step = p.NextLesson;
            if (displayed != (int)step)
            {
                displayed = (int)step;
                opacity = scan = 0;
                header = "FIRST DIVE";
                counter = $"{displayed+1} / 10";
                fish = null;
                guideFish = -1;
            }
            title = Titles[displayed];
            opacity = Mathf.MoveTowards(opacity,1,dt/fadeSeconds);
            var vessel = p.Boat;
            bool stopping = step is Lesson.Walk or Lesson.Anchor;
            bool backToDeck = (stopping || step == Lesson.Rope) && p.GetComponent<BoatTestPlayer>().IsSwimming;
            bool useHelm = stopping && vessel.Manual && p.AtFreeHelm && !backToDeck;
            bool dropping = stopping && vessel.WinchDirection > 0;
            bool lost = step == Lesson.Sell && bag.FishCount+p.CargoCount == 0;
            bool returning = step == Lesson.Sell && !lost && !p.DeckDisplay && !p.InCabin;
            if (backToDeck) title = "Climb back aboard";
            else if (dropping) title = "Lower the anchor";
            else if (useHelm) title = "Anchor for your dive";
            if (lost || step == Lesson.Fish || step == Lesson.Depth || step == Lesson.Swim)
            {
                if (school && Time.unscaledTime >= scan)
                {
                    fish = school.GuideFish(eye,p,ref guideFish);
                    scan = Time.unscaledTime + .25f;
                }
                if (fish && fish.gameObject.activeInHierarchy)
                {
                    Pin(fish, fish.position);
                    markerLabel = "Net target";
                }
            }
            else if (backToDeck || returning || step == Lesson.Board)
            {
                float side = eye && vessel.transform.InverseTransformPoint(eye.position).x < 0 ? -1 : 1;
                float beam = vessel.HasWorkDeck ? vessel.HalfBeam : vessel.SkiffWidth+.14f;
                Pin(vessel.transform, vessel.transform.TransformPoint(new Vector3(side * beam,.1f,0)));
                markerLabel = "Climb here";
            }
            else if (!useHelm) switch (step)
            {
                case Lesson.Walk:
                case Lesson.Anchor: Pin(vessel.transform, p.StationPoint(Station.Anchor)); markerLabel = "Winch"; break;
                case Lesson.Rope: Pin(vessel.transform, p.StationPoint(Station.Rope)); markerLabel = "Rescue rope"; break;
                case Lesson.Sell: Pin(vessel.transform, p.StationPoint(Station.Market)); markerLabel = "Market"; break;
                case Lesson.Gear: Pin(vessel.transform, p.StationPoint(Station.Gear)); markerLabel = "Dive gear"; break;
            }
            if (mark.HasValue && !camera) camera = Camera.main;
            progress = step switch {
                _ when backToDeck => $"[{interact}]",
                _ when dropping => $"{Mathf.FloorToInt(vessel.AnchorDown*100)}%",
                _ when useHelm => "[Space] at helm",
                Lesson.Walk => $"{p.QuarterMetres*.25f:0.##} / 3 m",
                Lesson.Depth => $"Depth   {Mathf.FloorToInt(vitals.DepthMeters)} / 5 m",
                Lesson.Anchor => $"{Mathf.FloorToInt(p.Boat.AnchorDown*100)}%",
                _ => "0 / 1"
            };
            copy = step switch {
                _ when backToDeck => $"Hold [Space] to surface. Face the side of your boat and tap [{interact}] to climb aboard.",
                _ when dropping && useHelm => $"If the anchor stops, take the helm with [{interact}] and press [Space] to finish.",
                _ when dropping => $"If the anchor stops, hold [{interact}] at the winch to finish.",
                _ when useHelm => $"Press [{interact}] to take the {(vessel.HasWorkDeck ? "wheel" : "oars")}, then [Space] to drop anchor. Or walk to the bow winch.",
                Lesson.Walk => "Walk to the winch at the front of your boat.",
                Lesson.Anchor => $"Face the winch and hold [{interact}] to drop anchor.",
                Lesson.Rope => "Face the rescue rope and press [T] to clip in before diving.",
                Lesson.Swim => "Jump into the water. Hold [Space] to swim up.",
                Lesson.Depth => $"{Net(bag)}. Hold [Shift] to dive to 5 m or deeper.",
                Lesson.Fish when !vitals.HeadUnderwater => "Dive below the surface with [Shift]. Look around for a fish.",
                Lesson.Fish when !fish => $"{Net(bag)}. Look for a fish nearby.",
                Lesson.Fish => $"{Net(bag)}. Swim close, aim at the fish and tap [{interact}].",
                Lesson.Sell when returning => $"Return to your own boat to sell fish. Tap [{interact}] at the marked side.",
                Lesson.Board => $"Hold [Space] to swim up. Face your boat and tap [{interact}] to climb in.",
                Lesson.Sell when lost => $"No fish to sell yet. Dive back in. {Net(bag)}. Aim and tap [{interact}].",
                Lesson.Sell => $"Press [{interact}] at the market and sell a fish. Choose Keep for catches you want in your aquarium.",
                Lesson.Gear => $"Browse the shop [{interact}]. A bigger pack lets you bring more fish back.",
                _ => $"Press [{journal}] to see your fish and goals. Back home, use the desk for boat upgrades and research."
            };
        }

        internal void Dispose()
        {
            buoys?.Dispose();
            panel = null;
        }

        internal Vector2 CardOrigin(float width, Rect navigation)
        {
            float x = width - inset.x - 356;
            // At large tutorial scales or in a narrow window, clear the entire readout.
            float y = navigation.width > 0 && navigation.xMax + 12 > x
                ? Mathf.Max(inset.y, navigation.yMax + 12) : inset.y;
            return new Vector2(x, y);
        }

        // The projection, brackets and distance label all share the scaled GUI space.
        internal static Rect MarkerBar(Vector2 center, float radius, int corner, bool vertical)
        {
            float width = vertical ? 2.5f : 11, height = vertical ? 11 : 2.5f;
            return new Rect(center.x + ((corner & 1) == 0 ? -radius : radius - width),
                center.y + ((corner & 2) == 0 ? -radius : radius - height), width, height);
        }

        internal static Vector2 MarkerPosition(Vector3 viewport, Vector2 size, out Vector2 bearing)
        {
            Vector2 half = size * .5f;
            Vector2 offset = new Vector2(viewport.x * size.x - half.x, half.y - viewport.y * size.y);
            if (viewport.z <= 0) offset = offset.sqrMagnitude < .01f ? Vector2.up : -offset;
            float reach = Mathf.Max(Mathf.Abs(offset.x) / Mathf.Max(1, half.x - 43),
                Mathf.Abs(offset.y) / Mathf.Max(1, half.y - 53));
            bool edge = viewport.z <= 0 || reach > 1;
            bearing = edge ? offset.normalized : Vector2.zero;
            return half + (edge ? offset / Mathf.Max(.000001f, reach) : offset);
        }

        internal void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!visible || opacity<=0) return;
            var old = GUI.matrix;
            var tint = GUI.color;
            float s = Mathf.Min(Screen.width/1380f,Screen.height/870f)*scale;
            if (s<=0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s,s,1));
            float w = Screen.width/s, h = Screen.height/s;
            Rect navigation = instruments?.NavigationBounds(new Vector2(w,h)) ?? default;
            var safe = Screen.safeArea;
            Vector2 origin = CardOrigin(safe.xMax/s,navigation);
            float x = Mathf.Max(safe.xMin/s,origin.x);
            float y = Mathf.Max(origin.y,(Screen.height-safe.yMax)/s+12);
            GUI.color = new Color(1,1,1,opacity);
            static void Box(Rect rect,Color color) => VoyageOverlay.Fill(rect,color);
            float height = CardHeight();
            if (mark.HasValue && camera && markerParent && markerParent.gameObject.activeInHierarchy)
            {
                Vector3 point = markerParent.TransformPoint(localMark);
                var center = MarkerPosition(camera.WorldToViewportPoint(point), new Vector2(w,h), out var bearing);
                bool edge = bearing != Vector2.zero;
                if (edge && navigation.width > 0 && center.x > navigation.xMin-35 && center.x < navigation.xMax+35)
                    center.y = Mathf.Max(center.y, navigation.yMax+26);
                // Keep the pointer on the station even when the boat moves under the card.
                if (new Rect(x-40,y-50,436,height+78).Contains(center))
                    y = center.y+56+height < h ? center.y+56 : Mathf.Max(0,center.y-32-height);
                var markerInk = kelpMarker ? new Color(.38f,1,.95f) : gold;
                float radius = 17 + 1.4f*Mathf.Sin(Time.unscaledTime*4);
                var shadow = new Color(.025f,.06f,.08f,.85f);
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < 8; i++)
                    {
                        Rect bar = MarkerBar(center,radius,i/2,(i&1)!=0);
                        if (pass==0) Box(new Rect(bar.x-1,bar.y-1,bar.width+2,bar.height+2), shadow);
                        else Box(bar,markerInk);
                    }
                if (edge)
                {
                    var basis = GUI.matrix;
                    var facing = basis * Matrix4x4.TRS(center, Quaternion.Euler(0,0,
                        Mathf.Atan2(bearing.y,bearing.x)*Mathf.Rad2Deg),Vector3.one);
                    for (int side=-1; side<=1; side+=2)
                    {
                        GUI.matrix = facing * Matrix4x4.TRS(new Vector3(6,0),Quaternion.Euler(0,0,side*40),Vector3.one);
                        Box(new(-14,-2.5f,16,5),shadow);
                        Box(new(-13,-1.5f,14,3),markerInk);
                    }
                    GUI.matrix = basis;
                }
                int m = Mathf.RoundToInt(Vector3.Distance(camera.transform.position,point));
                float width = markerLabel == null ? 72 : 174;
                var distance = new Rect(Mathf.Clamp(center.x-width*.5f,8,w-width-8),center.y+22,width,24);
                VoyageOverlay.Glass(distance,.45f,8);
                panel.Text(distance,markerLabel == null ? $"{m} m" : $"{markerLabel} · {m} m away",15,kelpMarker ? markerInk : ink);
            }
            DrawCard(new Rect(x,y,356,height));
            if (showingOrders)
            {
                float bottom = y + height;
                if (weatherCopy != null)
                    bottom = DrawExtra(x,bottom+12,"Weather bonus",weatherCopy,bodySize,new Color(.45f,.9f,1));
                if (notice > 0 && !string.IsNullOrEmpty(banner))
                    DrawExtra(x,bottom+12,null,banner,16,ink);
            }
            GUI.color = tint;
            GUI.matrix = old;
        }

        private const float CardInner = 320;

        private float CardHeight()
        {
            panel ??= new VoyageOverlay();
            if (specimen != null) return 108 + panel.Height(copy,bodySize,CardInner);
            float textHeight = panel.Height(copy,bodySize,CardInner);
            return 60 + textHeight + (displayed >= 0 ? panel.Height(title,headingSize,CardInner)+46 : 0);
        }

        private float DrawExtra(float x,float y,string label,string message,int size,Color border)
        {
            float top = label == null ? 12 : 46;
            float lines = panel.Height(message,size,CardInner);
            var card = new Rect(x,y,356,top+lines+14);
            DrawFrame(card,border);
            if (label != null)
            {
                panel.Text(new Rect(x+18,y+8,CardInner,24),label,17,border,TextAnchor.MiddleLeft);
                VoyageOverlay.Fill(new Rect(x+18,y+35,CardInner,2),border,1);
            }
            panel.Text(new Rect(x+18,y+top,CardInner,lines),message,size,ink,TextAnchor.MiddleLeft,true);
            return card.yMax;
        }

        private void DrawFrame(Rect card, Color border)
        {
            var glass = Color.Lerp(new Color(.08f,.068f,.06f),ocean,.24f);
            glass.a = ocean.a*.5f;
            VoyageOverlay.Fill(card,glass,14);
            VoyageOverlay.Fill(card,border,14,2);
        }

        private void DrawCard(Rect card)
        {
            bool lesson = displayed >= 0;
            float x = card.x+18, y = card.y;
            DrawFrame(card,VoyageOverlay.Rim);
            panel.Text(new Rect(x,y+8,CardInner,24),header,17,gold,TextAnchor.MiddleLeft);
            if (specimen != null)
            {
                GUI.DrawTexture(new Rect(x,y+31,56,56),specimen.Specimen.texture,ScaleMode.ScaleToFit,true);
                panel.Text(new Rect(x+66,y+33,CardInner-66,25),title,18,ink,TextAnchor.MiddleLeft);
                panel.Text(new Rect(x+66,y+58,CardInner-66,23),progress,16,gold,TextAnchor.MiddleLeft);
                VoyageOverlay.Fill(new Rect(x,y+86,CardInner,2),VoyageOverlay.Rim,1);
                y+=50;
            }
            else if (lesson)
            {
                panel.Text(new Rect(x,y+8,CardInner,24),counter,16,ink,TextAnchor.MiddleRight);
                int steps = atPierLesson ? 2 : Titles.Length;
                float span = (CardInner+4)/steps;
                for (int i=0;i<steps;i++)
                    VoyageOverlay.Fill(new Rect(x+i*span,y+35,span-4,3),
                        i<=displayed ? gold : new Color(1,1,1,.34f),1.5f);
                float titleHeight = panel.Height(title,headingSize,CardInner);
                panel.Text(new Rect(x,y+46,CardInner,titleHeight),title,headingSize,ink,TextAnchor.MiddleLeft,true);
                y += titleHeight+6;
                float footer = card.yMax-39;
                panel.Key(new Rect(x,footer,48,27),"F10");
                panel.Text(new Rect(x+57,footer,110,27),"Hold to skip",15,ink,TextAnchor.MiddleLeft);
                panel.Text(new Rect(x+168,footer,CardInner-168,27),progress,16,gold,TextAnchor.MiddleRight);
                if (hold>0) VoyageOverlay.Fill(new Rect(x,footer+30,145*Mathf.Clamp01(hold*.5f),3),gold,1.5f);
            }
            else VoyageOverlay.Fill(new Rect(x,y+35,CardInner,2),VoyageOverlay.Rim,1);
            panel.Text(new Rect(x,y+46,CardInner,panel.Height(copy,bodySize,CardInner)),copy,bodySize,ink,TextAnchor.MiddleLeft,true);
        }
    }
}
