using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal enum Hunt { Away, Circle, Warn, Rush, Retreat, Hold, Forage, Feed, Strike, Rise, Guard, Exhausted, Restraining }
        internal enum Hunter { Blacktip, Eel, Angler, Ray, Siren, Mimic, Listener, Dynamo, Sentry, Lure }

        // Only the host rolls encounters. Send positions in the existing world snapshot.
        [System.Serializable]
        internal sealed class DiveState
        {
            public RescueSite rescue;
            public int attempt,handler,helper;
            public float windowEnd,tension;
            public Vector3[] pearls;
            public Vector3 shark, direction; // Shared predator position, retaining the original wire name.
            public Hunter hunter;
            public Hunt phase;
            public int target, presses, required, mimicId;
            // Latched for the retreat so a missed snapshot cannot turn a dodge into a hit.
            public bool anglerHit;
        }

        private readonly DiveState dive = new();
        private float[] pearlReady;
        private float nextHunt, phaseUntil, nextSearch, nextScatter, nextSightCheck;
        private Vector3 flank;
        private float turn;
        private const int Repel = -1;
        private DiveState SeenDive => school.Replica ? world?.dive : dive;

        private void InitializeDives()
        {
            school.BiteLure=SpringLure;
            school.Distress=FishCry;
            school.Landing=LandedForCrew;
            school.netTrials=!Race;
            if(!server) local.Interaction.SoundPing=PingPressed;
            tides=OceanEvents.Load();
            nextTide=Time.time+tides.first;
            int count = school.Zones.Count;
            dive.pearls = new Vector3[count];
            pearlReady = new float[count];
            school.FoodScattered += Distract;
            if (server) return;
            shells = new PearlVisual[count];
            diveCamera = local.Motor.View.GetComponent<Camera>();
            local.Interaction.DiveAction = DivePrompt;
            local.Interaction.PortAction=PortPrompt;
            local.Profile.VaultBearing=VaultReading;
            local.Profile.IceBearing=IceReading;
            local.Profile.PetrelTarget=()=>Wreck is TideVault v && OwnBerth?.book?.Charted(v)==true ?
                v.origin+TideVault.Entry : null;
            gameObject.AddComponent<LanternJellies>();
        }

        // Network vitals may describe the last packet; use the current world-space head too.
        private static bool WetHead(Vector3 eye) => WaterHeightSampler.TrySample(eye,out var water) && eye.y < water.height-.05f;

        private static bool Diving(Diver d) => d!=null && d.Motor && d.Motor.enabled && !d.Health.IsDead &&
            d.Motor.IsSwimming && d.Vitals.HeadUnderwater && !d.Motor.Climbing && WetHead(d.Motor.View.position);

        // Maximum distance from the animation pivot to a swept fin or tail.
        internal static float PredatorReach(Hunter kind) => kind switch
        {
            Hunter.Blacktip=>2.65f, Hunter.Eel=>3.8f, Hunter.Angler=>2.85f,
            Hunter.Siren=>4.8f, Hunter.Ray=>8.5f, _=>1.45f
        };

        // The eel's long, animated tail can otherwise follow the pivot out of the sea.
        // Apply after floor, stone and bell avoidance, and on the interpolated guest pose.
        internal static Vector3 SubmergeEel(Vector3 position, Vector3 direction)
        {
            if(WaterHeightSampler.TrySample(position,out var water))
                position.y=Mathf.Min(position.y,water.height-1.25f-4.4f*Mathf.Max(0,-direction.normalized.y));
            return position;
        }

        private void RefreshLunarDivers()
        {
            school.LunarDivers.Clear();
            if (OceanRenderer.BloodMoon)
            {
                foreach (var peer in peers.Values)
                {
                    var diver=peer.Diver;
                    if (!Diving(diver) || Protected(diver)) continue;
                    var eye=diver.Motor.View.position;
                    if (Boats.DivingBell.Sheltered(eye)) continue;
                    school.LunarDivers.Add(eye);
                    CheckLunarBite(diver,Time.time);
                }
            }
        }

        private void CheckLunarBite(Diver diver,float now)
        {
            if (now<diver.checkBiteAt || dive.phase!=Hunt.Away || diver.Profile.Learning ||
                diver.alarm!=0 || diver.Motor.Carried || diver.Motor.Carrying || diver.Motor.Struggling) return;
            diver.checkBiteAt=now+.10f;
            // Leave a margin for oxygen loss. School fish alone cannot cripple or kill a diver.
            var health=diver.Health;
            float damage=Mathf.Min(school.lunarBiteDamage,health.CurrentHealth-Mathf.Max(1,health.criticalThreshold));
            if (damage<=0 || !school.TryLunarNip(diver.Motor.View,now)) return;
            health.ApplyDamage(damage);
            diver.checkBiteAt=now+school.lunarBiteInterval;
            diver.biteUntil=now+.75f;
        }

        private void SimulateDive()
        {
            SeedPressureShelf();
            DriftNets();
            RefreshLunarDivers();
            for (int i=0;i<dive.pearls.Length;i++)
                if (dive.pearls[i]!=Vector3.zero) dive.pearls[i]=DeepWater.FreeWater(dive.pearls[i],.86f);
            bool arriving=dive.phase==Hunt.Away;
            if(arriving)forcedHunt=false;
            StormSearch();
            ListenForDivers();
            if (Time.time >= nextSearch)
            {
                nextSearch = Time.time + .5f;
                PlacePearls();
                if (!AtWatch && dive.phase == Hunt.Away && Time.time >= nextHunt && !GuardShoal()) LookForPrey();
            }
            if (dive.phase == Hunt.Away) return;
            Vector3 previous=dive.shark;
            if (arriving) dive.shark=Boats.DivingBell.Outside(dive.shark,PredatorReach(dive.hunter));
            SwimPredator();
            float floorGap = dive.phase is Hunt.Forage or Hunt.Feed or Hunt.Hold ? .23f : 1.2f;
            dive.shark.y = Mathf.Max(dive.shark.y, Seafloor.Height(dive.shark) + floorGap);
            float step=arriving || dive.phase is Hunt.Hold or Hunt.Strike ? 0 : (dive.shark-previous).magnitude;
            dive.shark=DeepWater.ClearStone(dive.shark,PredatorReach(dive.hunter));
            dive.shark=Boats.DivingBell.Swim(previous,dive.shark,PredatorReach(dive.hunter),step,ref dive.direction);
            if(dive.hunter==Hunter.Eel)dive.shark=SubmergeEel(dive.shark,dive.direction);
            if (Time.time >= nextScatter)
            {
                nextScatter = Time.time + .5f;
                school.ScatterFrom(dive.shark);
            }
        }

        // One shared shell per band. Never relocate a shell in sight of another diver.
        private void PlacePearls()
        {
            var ocean = OceanRenderer.Active;
            float sea = ocean && ocean.Settings ? ocean.Settings.waterLevel : 0;
            for (int i = 0; i < dive.pearls.Length; i++)
            {
                if (Time.time < pearlReady[i]) continue;
                float top = school.Zones[i].startsAt;
                float bottom = i + 1 < school.Zones.Count ? school.Zones[i+1].startsAt : top + 36;
                var treasure = school.Zones[i];
                if (treasure.pearlValue <= 0) continue;
                float depth = Mathf.Lerp(top, bottom, treasure.pearlDepthFraction);
                Vector3 old = dive.pearls[i];
                Transform explorer = null;
                bool occupied = false;
                foreach (var peer in peers.Values)
                {
                    if (!Diving(peer.Diver)) continue;
                    var view = peer.Diver.Motor.View;
                    if (old != Vector3.zero && (old - view.position).sqrMagnitude < 26*26) occupied = true;
                    // Repeat the final treasure stratum down the endless trench.
                    float viewerDepth = sea - view.position.y;
                    float candidate = Mathf.Lerp(top, bottom, treasure.pearlDepthFraction);
                    if (i == school.Zones.Count-1)
                        candidate += Mathf.Max(0, Mathf.Round((viewerDepth-candidate)/36f))*36f;
                    float distance = candidate - viewerDepth;
                    if (distance > -9 && distance < 12)
                    {
                        explorer = view;
                        depth = candidate;
                    }
                }
                if (occupied || !explorer) continue;
                Vector3 forward = Vector3.ProjectOnPlane(explorer.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .5f) forward = Vector3.forward;
                Vector3 spot = explorer.position + Quaternion.AngleAxis(Random.Range(-33f,33f), Vector3.up) * forward * 6;
                spot.y = sea - depth;
                if (spot.y > Seafloor.Height(spot) + .38f && !Boats.DivingBell.Intersects(spot,.86f)) dive.pearls[i] = spot;
            }
        }

        private bool CanHunt(Diver diver, Hunter hunter, float depthFactor = 1)
        {
            float depth = diver.Vitals.DepthMeters;
            return hunter switch
            {
                Hunter.Eel => depth >= school.eelDepth * depthFactor,
                Hunter.Angler => depth >= school.anglerDepth * depthFactor,
                _ => depth >= school.sharkDepth * depthFactor && BiomeCatalog.Current.At(diver.Profile.PressureDepth).sharks
            };
        }

        private float HuntRate => (1f + .2f * Mathf.Max(0, peers.Count - 1)) * school.LunarHuntFactor *
            (OceanRenderer.Gale && OceanRenderer.Active.Front>=3 ? 1.45f : 1);

        private void LookForPrey()
        {
            float best = -1;
            float range = 0;
            Hunter selected = default;
            foreach (var pair in peers)
            {
                Diver d = pair.Value.Diver;
                var boat = d.Profile.Boat;
                if (Protected(d) || !Diving(d) ||
                    (boat.HasBell && boat.Bell.Ready && Boats.CabinLock.InLock(boat.Bell.Local(boat,d.Body.position)))) continue;
                // Slightly more likely to notice a pass. Escape distances and damage stay unchanged.
                float detection = d.Profile.DetectionFactor * Mathf.Lerp(1,school.LunarHuntFactor,.5f);
                if (d.Profile.UsingVacuum && pair.Value.pumpMemory>=3 && Time.time<pair.Value.heardUntil)
                    detection*=1.18f;
                float score = (Random.value + Mathf.Min(d.Inventory.FishCount, 5) * .12f) * detection;
                if (score <= best) continue;
                // Cycle through the species that can hunt this diver, one encounter at a time.
                for (int i = 1; i <= 3; i++)
                {
                    var candidate = (Hunter)(((int)dive.hunter + i) % 3);
                    if (!CanHunt(d, candidate)) continue;
                    // A passing hunter only notices a diver inside its hearing radius.
                    // Give a missed encounter time to pass instead of rerolling every frame.
                    float radius = candidate == Hunter.Blacktip ? school.sharkDetection : candidate == Hunter.Eel ? school.eelDetection : school.anglerDetection;
                    float pass = radius * Random.Range(.42f, 1.2f);
                    if (pass > radius * detection)
                    {
                        nextHunt = Time.time + school.predatorInterval * .5f / HuntRate;
                        break;
                    }
                    // A lit diver can be noticed outside the normal pass radius.
                    // Keep the approach outside biting range, with room for the warning.
                    range = Mathf.Max(pass, Mathf.Min(radius * detection, radius * .85f));
                    selected = candidate;
                    best = score;
                    dive.target = pair.Key;
                    break;
                }
            }
            if (best < 0) return;
            if(TryStalker(dive.target,peers[dive.target].Diver)) return;
            var eye = peers[dive.target].Diver.Motor.View;
            turn = Random.value < .5f ? 1 : -1;
            float angle = selected == Hunter.Angler ? 18 : 52;
            flank = Quaternion.Euler(0, eye.eulerAngles.y - turn * angle, 0) * Vector3.forward;
            Vector3 spot = eye.position + flank * range + Vector3.down * 2;
            spot.y = Mathf.Max(spot.y, Seafloor.Height(spot) + 1.2f);
            if (spot.y > eye.position.y + 3 || school.Obstructed(eye, spot - eye.position)) return;
            StartPredator(selected, eye, spot);
        }

        private void StartPredator(Hunter selected, Transform eye, Vector3 spot)
        {
            dive.handler=dive.helper=0;dive.tension=0;
            pursuitStart = eye.position;
            escapeAxis = (eye.position - spot).normalized;
            dive.shark = spot;
            passedMeals.Clear();
            dive.anglerHit = false;
            wounds=0;
            dive.hunter = selected;
            dive.direction = (eye.position - spot).normalized;
            dive.phase = Hunt.Circle;
            phaseUntil = Time.time + (selected == Hunter.Blacktip ? 1.35f : selected == Hunter.Angler ? school.anglerStalk : 2.5f);
            nextSightCheck = Time.time + .25f;
        }

        private void Distract(Vector3 bait)
        {
            if ((dive.phase is Hunt.Guard or Hunt.Circle or Hunt.Warn or Hunt.Rise) && (bait - dive.shark).sqrMagnitude < 16*16)
                Retreat((bait - dive.shark).normalized);
        }

        private Vector3 pursuitStart, escapeAxis;
        internal static bool BrokePursuit(Hunter hunter, Vector3 travel, Vector3 away)
        {
            // Measure the diver's progress in world space. A faster circling predator can
            // otherwise keep its distance constant even during a sustained retreat.
            return hunter != Hunter.Angler && Vector3.Dot(travel,away) >= (hunter == Hunter.Eel ? 3.2f : 5f);
        }

        internal static float AnglerImpact(float separation)
        {
            if (separation > 3.45f) return 0;
            return Mathf.Lerp(.92f,.78f,Mathf.InverseLerp(1.55f,3.45f,separation));
        }

        private void Retreat(Vector3 course)
        {
            forcedHunt=false;
            if(StormActor(dive.hunter)) { nextStalker=Time.time+5; nextVoice=Time.time+20; }
            listenAfter=Time.time+8;
            ReleaseContact();
            dive.direction = (course + Vector3.down * .33f).normalized;
            dive.phase = Hunt.Retreat;
            phaseUntil = Time.time + 3.5f;
            float interval = dive.hunter == Hunter.Blacktip ? school.sharkInterval : school.predatorInterval;
            nextHunt = Time.time + interval * (OceanRenderer.Gale ? .66f : 1) / HuntRate;
        }

        private void SwimPredator()
        {
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if(dive.phase is Hunt.Exhausted or Hunt.Restraining){Restrain(dt);return;}
            if (dive.phase == Hunt.Rise) { FollowAscent(dt); return; }
            if (dive.phase == Hunt.Strike) { DriveStrike(dt); return; }
            if (dive.phase == Hunt.Retreat)
            {
                dive.shark += dive.direction * (5 * dt);
                if (Time.time >= phaseUntil) dive.phase = Hunt.Away;
                return;
            }
            if(forcedHunt && StageHunter())return;
            if(dive.phase==Hunt.Guard) { PatrolShoal(dt); return; }
            if(SoundHunter(dive.hunter)) { SoundPursuit(dt); return; }
            if(StormActor(dive.hunter)) { StormPursuit(dt); return; }
            if (dive.phase is Hunt.Circle or Hunt.Warn || dive.phase == Hunt.Hold && dive.hunter == Hunter.Eel)
                SeekMeal();
            if (dive.phase is Hunt.Forage or Hunt.Feed)
            {
                Feed(dt);
                return;
            }
            if (peers.TryGetValue(dive.target, out var pursued) && pursued.Diver.Profile.Boat is { } boat && boat.HasBell && boat.Bell.Ready &&
                Boats.CabinLock.InLock(boat.Bell.Local(boat,pursued.Diver.Body.position)))
            {
                if (!WitnessedEntry(pursued.Diver)) { Retreat(-dive.direction); return; }
                ReleaseContact();
                strikePort=boat.Bell.Local(boat,dive.shark).x>=0 ? 0 : 3;
                flanking=true;
                phaseUntil=Time.time+6;
                dive.phase=Hunt.Strike;
                return;
            }
            if (!peers.TryGetValue(dive.target, out var prey) || Protected(prey.Diver) || !Diving(prey.Diver) ||
                !forcedHunt && !CanHunt(prey.Diver, dive.hunter, .55f))
            {
                Retreat(dive.direction);
                return;
            }
            if (dive.phase == Hunt.Hold)
            {
                Tow(prey.Diver,dt);
                return;
            }
            Vector3 eye = prey.Diver.Motor.View.position;
            Vector3 toEye = eye - dive.shark;
            if (dive.phase is Hunt.Circle or Hunt.Warn && BrokePursuit(dive.hunter,eye-pursuitStart,escapeAxis))
            {
                Retreat(-toEye.normalized);
                return;
            }
            float loseAt = 23 * prey.Diver.Profile.DetectionFactor;
            if (toEye.sqrMagnitude > loseAt * loseAt) { Retreat(dive.direction); return; }
            if (dive.hunter != Hunter.Blacktip)
            {
                HuntDiver(prey.Diver, toEye, dt);
                return;
            }
            if (dive.phase == Hunt.Circle)
            {
                flank = Quaternion.AngleAxis(18 * turn * dt, Vector3.up) * flank;
                Vector3 path = eye + flank * 7 + Vector3.down - dive.shark;
                dive.direction = Vector3.RotateTowards(dive.direction, path.normalized, 2.4f*dt, 0);
                dive.shark += dive.direction * (5.5f * dt);
                if (Time.time < phaseUntil) return;
                dive.phase = Hunt.Warn;
                phaseUntil = Time.time + 1.5f;
            }
            if (dive.phase == Hunt.Warn)
            {
                dive.direction = Vector3.RotateTowards(dive.direction, toEye.normalized, 3*dt, 0);
                dive.shark = Vector3.MoveTowards(dive.shark, eye - toEye.normalized * 6, 6f*dt);
                if (Time.time < phaseUntil) return;
                if(prey.Diver.Profile.UseDose(true))
                {
                    Tell(dive.target,"Ink veil  ·  Shark lost your trail");
                    Retreat(-toEye.normalized);
                    return;
                }
                // Lock the heading before the rush so a sidestep can avoid it.
                dive.phase = Hunt.Rush;
                phaseUntil = Time.time + 1.7f;
            }
            // Give the dodge cue half a second to reach clients before accelerating.
            if (Time.time > phaseUntil - 1.2f)
                dive.shark = Boats.DivingBell.Outside(dive.shark+dive.direction*(11*dt),PredatorReach(dive.hunter));
            if ((eye - dive.shark - dive.direction * 1.45f).sqrMagnitude < 1.15f * 1.15f)
            {
                if (school.Obstructed(prey.Diver.Motor.View,-toEye)) { Retreat(-dive.direction); return; }
                float bite = BiomeCatalog.Current.At(prey.Diver.Profile.PressureDepth).biteDamage;
                prey.Diver.Health.ApplyDamage(bite * school.sharkDamageMultiplier);
                Seize(prey.Diver);
            }
            else if (Time.time >= phaseUntil) MissedRush(prey.Diver);
        }

        private void HuntDiver(Diver diver, Vector3 toEye, float dt)
        {
            Transform view = diver.Motor.View;
            if (Time.time >= nextSightCheck)
            {
                nextSightCheck = Time.time + .25f;
                if (school.Obstructed(view, -toEye)) { Retreat(-toEye.normalized); return; }
            }

            bool eel = dive.hunter == Hunter.Eel;
            if (dive.phase != Hunt.Rush)
            {
                // Approach slowly. The eel weaves in from the side, the angler hangs behind its lure.
                dive.direction = Vector3.RotateTowards(dive.direction, toEye.normalized, 3 * dt, 0);
                float gap = eel ? 5.5f : 8;
                Vector3 aim = view.position - toEye.normalized * gap;
                if (!eel && dive.phase == Hunt.Circle)
                {
                    // Drift across the line of sight. Settle before locking the dash.
                    float u = Mathf.Clamp01((phaseUntil-Time.time)/school.anglerStalk);
                    aim += Vector3.Cross(Vector3.up,flank)*(turn*1.5f*Mathf.Sin(u*Mathf.PI));
                    aim.y += .32f*Mathf.Sin(u*2*Mathf.PI);
                }
                if (eel && dive.phase == Hunt.Circle)
                    aim += Vector3.Cross(Vector3.up, flank) * (1.3f * Mathf.Sin(Time.time * 3));
                dive.shark = Vector3.MoveTowards(dive.shark, aim, (eel ? 4.6f : 1.4f) * dt);
                if (Time.time < phaseUntil) return;
                if (dive.phase == Hunt.Circle)
                {
                    dive.phase = Hunt.Warn;
                    phaseUntil = Time.time + (eel ? 1.6f : school.anglerWarning);
                    return;
                }
                dive.phase = Hunt.Rush;
                dive.direction = toEye.normalized;
                phaseUntil = Time.time + (eel ? 1.35f : school.anglerLock + school.anglerDashSeconds);
                return;
            }

            // Both rushes commit to one heading. Sweep the whole step to handle a slow host.
            if (!eel && Time.time < phaseUntil - school.anglerDashSeconds) return;
            float step = (eel ? school.eelSpeed : school.anglerSpeed) * dt;
            float along = Vector3.Dot(toEye,dive.direction);
            Vector3 previous=dive.shark;
            dive.shark = Boats.DivingBell.Outside(dive.shark+dive.direction*step,PredatorReach(dive.hunter));
            if(eel)dive.shark=SubmergeEel(dive.shark,dive.direction);
            Vector3 swept=dive.shark-previous;
            float fraction=Mathf.Clamp01(Vector3.Dot(view.position-previous,swept)/Mathf.Max(.000001f,swept.sqrMagnitude));
            Vector3 delta=Vector3.Lerp(previous,dive.shark,fraction)-view.position;
            float miss = delta.magnitude;
            // Jaw contact is immediate. The pressure pulse only lands at closest approach.
            if (miss <= (eel ? 1.05f : 1.55f) || (!eel && along <= step && AnglerImpact(miss)>0))
            {
                if (!school.Obstructed(view, -toEye))
                {
                    float bite = BiomeCatalog.Current.At(diver.Profile.PressureDepth).biteDamage;
                    float before = diver.Health.CurrentHealth;
                    float burn = diver.Health.MaximumHealth * AnglerImpact(miss) * (school.anglerDamageMultiplier / 1.3f);
                    diver.Health.ApplyDamage(Mathf.Round(eel ? bite * school.eelDamageMultiplier : burn));
                    if (eel) { Seize(diver); return; }
                    dive.anglerHit = diver.Health.CurrentHealth < before;
                }
                if (eel) Retreat(dive.direction);
                else
                {
                    // Peel across the victim's view after contact. Continuing straight
                    // would take the whole skinned body through the player's camera.
                    var side = Vector3.Cross(Vector3.up,dive.direction);
                    if (side.sqrMagnitude < .01f) side = view.right;
                    float passSide = Vector3.Dot(side,delta) < 0 ? -1 : 1;
                    Retreat(side.normalized * passSide - dive.direction*.28f);
                }
            }
            else if (along <= step || Time.time >= phaseUntil) MissedRush(diver);
        }

        private Vector3 predatorPoint;
        private PearlVisual[] shells;
        private ReefSharkVisual blacktip;
        private DeepPredatorVisual predator;
        private Camera diveCamera;
        private AnglerScare anglerScare;
        private Hunt previousHunt, previousAudibleHunt;
        private Hunter previousAudibleHunter;
        private float pulseAt, visibility;

        private void DisplayDive()
        {
            var state = SeenDive;
            if (state?.pearls == null || !local.Motor.View) return;
            DisplayRescue(state.rescue);
            PresentCapture(state);
            var eye = local.Motor.View.position;
            float clock = OceanRenderer.Active ? OceanRenderer.Active.WaveTime : Time.time;
            for (int i = 0; i < shells.Length && i < state.pearls.Length; i++)
            {
                var spot = state.pearls[i];
                if (spot!=Vector3.zero) spot=DeepWater.FreeWater(spot,.86f);
                var shell = shells[i];
                Vector3 offset = eye - spot;
                if (spot == Vector3.zero || offset.sqrMagnitude > 22*22)
                {
                    if (shell && shell.gameObject.activeSelf) shell.gameObject.SetActive(false);
                    continue;
                }
                if (!shell)
                {
                    shell = shells[i] = new GameObject("Tide pearl").AddComponent<PearlVisual>();
                    shell.transform.SetParent(transform, false);
                }
                if (!shell.gameObject.activeSelf) shell.gameObject.SetActive(true);
                float distance = offset.magnitude;
                var facing = Vector3.ProjectOnPlane(offset, Vector3.up);
                if (facing.sqrMagnitude > .05f)
                    shell.transform.rotation = Quaternion.LookRotation(facing);
                shell.transform.position = spot + Vector3.up * (.08f * Mathf.Sin(clock * 1.45f + i));
                shell.transform.localScale = Vector3.one * Mathf.InverseLerp(22, 16, distance);
                shell.Animate(clock, Mathf.InverseLerp(8, 2, distance));
            }

            bool visible = state.phase != Hunt.Away && (eye - state.shark).sqrMagnitude <= 30*30;
            // Track real state transitions even outside visual range; re-entering range is not a new spawn.
            bool newHunterCue=previousAudibleHunt!=state.phase || previousAudibleHunter!=state.hunter;
            previousAudibleHunt=state.phase; previousAudibleHunter=state.hunter;
            local.Profile.PredatorNearby = visible;
            ContactEffects(state,visible);
            bool shark = state.hunter == Hunter.Blacktip;
            bool angler = state.hunter == Hunter.Angler;
            bool nearShoal = !visible && Diving(local) && !local.Profile.GodMode && !local.Health.GodMode &&
                !local.Motor.MenuOpen && !panel && !local.Inventory.IsOpen;
            if ((nearShoal || visible) && diveCamera && anglerScare == null)
                anglerScare = diveCamera.gameObject.AddComponent<AnglerScare>();
            if (anglerScare)
            {
                bool target = visible && angler && IsPrey(state) && Diving(local) && !local.Profile.GodMode &&
                    !local.Health.GodMode && !local.Motor.MenuOpen && !panel;
                anglerScare.Track(target, state, school);
                if (nearShoal && !moonListening && Time.time>=local.biteUntil) school.Startle(diveCamera.transform,anglerScare);
            }
            bool ray = state.hunter==Hunter.Ray;
            if (riser!=null && (!visible || !ray)) riser.root.gameObject.SetActive(false);
            if (blacktip && blacktip.gameObject.activeSelf && (!visible || !shark)) blacktip.gameObject.SetActive(false);
            if (predator && predator.gameObject.activeSelf && (!visible || shark || ray || SoundHunter(state.hunter) || StormActor(state.hunter))) predator.gameObject.SetActive(false);
            ShowPhantoms(state,visible,eye);
            ShowSoundHunter(state,visible,clock);
            if(visible && SoundHunter(state.hunter)) { previousHunt=state.phase; return; }
            if(visible && StormActor(state.hunter)) { previousHunt=state.phase; return; }
            if (!visible)
            {
                previousHunt = Hunt.Away;
                visibility = 0;
                return;
            }
            if (ray)
            {
                ShowRay(state,clock,eye);
                previousHunt=state.phase;
                return;
            }
            if (shark && !blacktip)
            {
                blacktip = new GameObject("Reef blacktip").AddComponent<ReefSharkVisual>();
                blacktip.transform.SetParent(transform, false);
            }
            if (!shark && !predator)
            {
                predator = new GameObject("Deep predator").AddComponent<DeepPredatorVisual>();
                predator.transform.SetParent(transform, false);
            }
            var body = shark ? blacktip.transform : predator.transform;
            if (!body.gameObject.activeSelf) body.gameObject.SetActive(true);
            float blend = previousHunt == Hunt.Away ? 1 : 1 - Mathf.Exp(-Time.deltaTime * 18);
            float rotationBlend = angler && state.phase == Hunt.Retreat ? 1 - Mathf.Exp(-Time.deltaTime * 3.4f) : blend;
            Vector3 direction = state.direction.sqrMagnitude < .01f ? body.forward : state.direction;
            // Render buffered motion only. Hit tests and warnings still use the newest state.
            Vector3 point = school.Replica && renderedWorld?.dive?.hunter == state.hunter &&
                renderedWorld.dive.phase != Hunt.Away && (predatorPoint - state.shark).sqrMagnitude < 25
                ? predatorPoint : Vector3.Lerp(body.position, state.shark, blend);
            point=DeepWater.FreeWater(point,PredatorReach(state.hunter));
            if(state.hunter==Hunter.Eel)point=SubmergeEel(point,direction);
            bool winded=state.phase is Hunt.Exhausted or Hunt.Restraining;
            var huntRotation=Quaternion.LookRotation(direction);
            if(winded)huntRotation*=Quaternion.Euler(0,0,11+4*Mathf.Sin(clock*3));
            body.SetPositionAndRotation(point,Quaternion.Slerp(body.rotation,huntRotation,rotationBlend));
            visibility = Mathf.MoveTowards(visibility, 1, Time.deltaTime * 1.6f);
            body.localScale = angler ? Vector3.one : Vector3.one * Mathf.SmoothStep(0, 1, visibility);
            bool chewing = state.phase == Hunt.Feed;
            float jaw = chewing ? .52f + .45f*Mathf.Sin(clock*13) :
                state.phase == Hunt.Rush ? 1 : state.phase == Hunt.Hold ? .46f+.09f*Mathf.Sin(clock*9) : .05f;
            if (shark) blacktip.Animate(clock, winded?.12f:state.phase is Hunt.Circle or Hunt.Guard ? .25f : 1, winded?.28f+.2f*Mathf.Sin(clock*4):jaw);
            else predator.Pose(angler, state.phase is Hunt.Warn or Hunt.Rush or Hunt.Hold || chewing && jaw > .45f,
                state.phase == Hunt.Rush, diveCamera);
            if (newHunterCue && Diving(local))
            {
                if (state.phase == Hunt.Feed) DiveAudio.Play("FeedCrunch",.76f,state.shark);
                if (state.phase == Hunt.Circle)
                    DiveAudio.Play(angler ? "AnglerCall" : "Distant", .68f, state.shark);
                if (state.phase == Hunt.Warn && angler) DiveAudio.Play("AnglerJaw", .88f, state.shark);
                if (state.phase == Hunt.Rush) DiveAudio.Play(angler ? "AnglerRush" : "Splash", .62f, state.shark);
            }
            previousHunt = state.phase;
            if (state.hunter == Hunter.Eel && state.phase is (Hunt.Warn or Hunt.Rush) && Time.time > pulseAt)
            {
                DiveAudio.Play("EelClicks", .63f, state.shark);
                pulseAt = Time.time + (state.phase == Hunt.Warn ? .82f : .59f);
            }
            else if (state.phase == Hunt.Warn && IsPrey(state) && Time.time > pulseAt)
            {
                DiveAudio.Play("Pulse", .57f);
                pulseAt = Time.time + .58f;
            }
        }

        private bool IsPrey(DiveState state) => state.target == (school.Replica ? myId : 1);

        private string DivePrompt(bool pressed)
        {
            var state = SeenDive;
            if (state?.pearls == null || !Diving(local)) return null;
            Transform eye = local.Motor.View;
            int choice = Repel;
            string prompt = null;
            if(SoundHunter(state.hunter) && IsPrey(state) && state.phase is not (Hunt.Away or Hunt.Retreat))
                return SoundWarning(state);
            if(state.phase==Hunt.Rise && IsPrey(state))
                return "Below you!   Stop rising or swim sideways";
            if (state.phase == Hunt.Hold)
            {
                if (IsPrey(state))
                {
                    choice = EscapeHold;
                    prompt = (state.hunter==Hunter.Eel?"Swim up or ":"") + $"Tap [E] to break free    {state.presses} / {state.required}";
                }
                else if (Aimed(eye,state.shark,school.netRescueReach,.45f))
                {
                    if (!local.Inventory.NetEquipped) return "Use your net to free your friend";
                    choice = AssistHold;
                    prompt = "[E] Free diver with net";
                }
            }
            if (state.hunter != Hunter.Blacktip && IsPrey(state) && state.phase is (Hunt.Warn or Hunt.Rush))
            {
                if(StormActor(state.hunter)) return "Siren!  Swim toward your crew!";
                if (state.hunter == Hunter.Eel) return "Rattlejaw!  Swim away or dodge sideways!";
                return state.phase == Hunt.Warn ? "Angler! Dodge 4 m to the side!" : "Dodge wide!  Avoid the shockwave!";
            }
            if (state.hunter == Hunter.Blacktip && state.phase is (Hunt.Warn or Hunt.Rush))
            {
                if (local.Inventory.NetEquipped && Aimed(eye, state.shark, 8, .7f))
                    prompt = state.phase == Hunt.Warn ? "[E]  Repel shark" : "Dodge or [E] repel!";
                else if (IsPrey(state))
                {
                    Vector3 delta = eye.InverseTransformPoint(state.shark);
                    if (state.phase == Hunt.Rush) return "Dodge sideways!";
                    if (delta.z > 0 && Vector3.Dot(eye.forward, (state.shark - eye.position).normalized) > .7f &&
                        local.Inventory.NetEquipped) return "Shark coming!";
                    if (!local.Inventory.NetEquipped) return local.Inventory.SelectedSlot?.Item?.IsFood == true
                        ? "Shark!  [Q] Distract" : "Shark!  Equip net";
                    if (Mathf.Abs(delta.y) > Mathf.Abs(delta.x) && delta.z > 0)
                        return delta.y > 0 ? "Shark above!" : "Shark below!";
                    return delta.x > 0 ? "Shark!  Turn right" : "Shark!  Turn left";
                }
            }
            if(prompt==null && HitchHint(pressed) is string snag)return snag;
            if(prompt==null && PortPrompt(pressed) is string quayNote)return quayNote;
            if(prompt==null && FilmPrompt(pressed) is string negative)return negative;
            if(prompt==null && MinePrompt(pressed) is string minePrompt)return minePrompt;
            if(prompt==null && FloatsHint(pressed) is string probeHint)return probeHint;
            if(prompt==null && VaultPrompt(pressed) is string vaultPrompt)return vaultPrompt;
            if(prompt==null && MorrowPrompt(pressed) is string throat)return throat;
            if(prompt==null && ReefPrompt(pressed) is string reefPrompt)return reefPrompt;
            if(prompt==null && FindPrompt(pressed) is string findPrompt)return findPrompt;
            if(prompt==null && SweepPrompt(pressed) is string sweepPrompt)return sweepPrompt;
            if(prompt==null && ReservePrompt(pressed) is string cachePrompt)return cachePrompt;
            if(prompt==null && PearlHint(pressed) is string moving)return moving;
            if(prompt==null && PearlTarget(local,out var altar,out int jewel))
            {
                choice=SirenAction;
                prompt=$"[E] Take Siren Pearl  ·  {altar.seal.Count(local.Profile)}/{MermaidCourt.PearlCount}";
            }
            if(prompt==null && TidePrompt(out int token) is string find)
            {
                choice=token;
                prompt=find;
            }
            if(prompt==null && AtHoard(local))
            {
                choice=HoardAction;
                prompt="[E] Open mapped treasure";
            }
            if(prompt==null && HerbTarget(local) is Landmark herb)
            {
                choice=HarvestAction;
                prompt=herb.shade ? "[E] Harvest shade bud" : "[E] Harvest air leaf";
            }
            if (prompt == null && SurveyTarget(local, out var target) && !local.Profile.Surveyed(target.Key))
            {
                choice = SurveyAction;
                if(MermaidCourt.IsCastle(target) && !landmarks[target.cell].court.order.Cleared)
                    return $"Chest sealed  ·  {landmarks[target.cell].court.order.Remaining} guards left  ·  Use a knife or spear";
                prompt = MermaidCourt.IsCastle(target) ? "[E] Open mermaid chest" :
                    target.TreasureGrade > 0 ? "[E] " + target.CofferName + "   ·   " + target.entry.title : "[E]  Survey " + target.entry.title;
            }
            if (prompt == null)
            {
                float reach = local.Profile.Stat(Inventory.Gear.Recovery);
                for (int i = 0; i < state.pearls.Length; i++)
                {
                    Vector3 spot = state.pearls[i];
                    if (spot == Vector3.zero || !CanSalvage(local, spot, reach, .83f)) continue;
                    choice = i;
                    prompt = "[E]  Take pearl";
                    break;
                }
            }
            if (pressed && prompt != null)
            {
                if (school.Replica) Send(new CoopInput { type = "dive", slot = choice });
                else TryDiveAction(1, local, choice);
            }
            return prompt;
        }

        private static bool Aimed(Transform eye, Vector3 point, float range, float dot)
        {
            Vector3 delta = point - eye.position;
            return delta.sqrMagnitude <= range * range &&
                (delta.sqrMagnitude < .5f || Vector3.Dot(eye.forward, delta.normalized) >= dot);
        }

        private void Tell(int id, string text, string surveyedKey = null)
        {
            if (!server && id == 1) local.Interaction.ReceiveFeedback(text);
            else SendTo(id, new CoopState { type = "feedback", feedback = text, surveyedKey = surveyedKey });
        }

        private void TryDiveAction(int id, Diver d, int choice)
        {
            if (!Diving(d)) return;
            Transform eye = d.Motor.View;
            if (choice is EscapeHold or AssistHold)
            {
                Struggle(id,d,choice);
                return;
            }
            if (d.Motor.Struggling) return;
            if(choice>=16) { TakeFind(id,d,choice); return; }
            if(choice==SirenAction)
            {
                if(!PearlTarget(d,out var mark,out int index) || !d.Profile.TakeSirenPearl(mark.site,index))return;
                d.Interaction.PlayDiveAction(false);
                int count=mark.seal.Count(d.Profile);
                Tell(id,count==MermaidCourt.PearlCount ? "Siren Pearls 5/5  ·  Castle unlocked" :
                    $"Siren Pearl  {count}/{MermaidCourt.PearlCount}",mark.seal.keys[index]);
                nextStream=0;
                return;
            }
            if(choice==HarvestAction)
            {
                var herb=HerbTarget(d);
                if(herb!=null && d.Profile.Harvest(herb.herbKey,herb.shade))
                {
                    d.Interaction.PlayDiveAction(false);
                    Tell(id,(herb.shade?"Shade bud":"Air leaf")+$" ×{d.Profile.HarvestAmount}  ·  Craft or brew at boat storage",herb.herbKey);
                }
                return;
            }
            if(choice==HoardAction)
            {
                if(AtHoard(d) && d.Profile.OpenHoard(OceanRenderer.Active.FloorSeed) is string reward)
                {
                    d.Interaction.PlayDiveAction(false);
                    Tell(id,reward);
                }
                return;
            }
            if (choice == SurveyAction)
            {
                if (!SurveyTarget(d, out var site)) return;
                bool castle=MermaidCourt.IsCastle(site);
                if(castle && !landmarks[site.cell].court.order.Cleared)return;
                Vector3? chart=castle && !d.Profile.Surveyed(site.Key) && d.Profile.WantsChart(site)
                    ? ChartDestination(site,d.Profile.DepthLimit) : null;
                var ledger = !Race && peers.TryGetValue(1, out var skipper) ? skipper.Diver.Profile : null;
                string receipt = d.Profile.SurveySite(site,chart,ledger);
                if (receipt != null)
                {
                    d.Interaction.PlayDiveAction(false);
                    receipt+=ServiceCredit(d,0,"Surveyed new site");
                }
                Tell(id, receipt ?? "Already surveyed   [J]", site.Key);
                return;
            }
            if (choice == Repel)
            {
                if (dive.hunter != Hunter.Blacktip || dive.phase is not (Hunt.Warn or Hunt.Rush) || !d.Inventory.NetEquipped ||
                    !Aimed(eye, dive.shark, 8.5f, .62f)) return;
                Retreat((dive.shark - eye.position).normalized);
                d.Interaction.PlayDiveAction(true);
                Tell(id, "Blacktip driven away!");
                return;
            }
            if (choice < 0 || choice >= dive.pearls.Length || school.Replica || Time.time < pearlReady[choice] ||
                !peers.TryGetValue(id,out var owner) || owner.Diver!=d) return;
            Vector3 spot = dive.pearls[choice];
            if (spot == Vector3.zero || !CanSalvage(d, spot, d.Profile.Stat(Inventory.Gear.Recovery), .73f)) return;
            int coins = school.Zones[choice].pearlValue;
            bool CanPay(Diver recipient) => recipient.Profile.OnlineGearPurchase==null && !recipient.Profile.SaveUnavailable &&
                recipient.Profile.Balance<=long.MaxValue-coins && recipient.Profile.Earnings<=long.MaxValue-coins;
            if(coins<=0 || !CanPay(d))return;
            // A trained claw reaches past the 8 m crew bonus radius. Reserve
            // through reward callbacks and only consume after the claimant earns it.
            long expected=d.Profile.Earnings+coins;
            pearlReady[choice]=float.PositiveInfinity;
            try { d.Profile.PearlReward(coins); }
            finally
            {
                bool paid=d.Profile.Earnings>=expected;
                if(paid)dive.pearls[choice]=Vector3.zero;
                pearlReady[choice]=paid ? Time.time+school.Zones[choice].pearlCooldown : 0;
            }
            if(dive.pearls[choice]!=Vector3.zero)return;
            d.Interaction.PlayDiveAction(false);
            void Receipt(int peer,Diver recipient)
            {
                bool air = recipient.Vitals.RestoreOxygen(school.pearlOxygen);
                Tell(peer, $"Pearl   +${coins}" + (air ? "   + Oxygen" : ""));
            }
            Receipt(id,d);
            foreach (var pair in peers)
            {
                Diver helper = pair.Value.Diver;
                if (helper==d || !Diving(helper) || !helper.Profile.CanReach(spot) ||
                    (spot - helper.Motor.View.position).sqrMagnitude > 64 || !CanPay(helper)) continue;
                helper.Profile.PearlReward(coins);
                Receipt(pair.Key,helper);
            }
        }
    }
}
