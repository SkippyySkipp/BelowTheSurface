using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal enum Hunt { Away, Circle, Warn, Rush, Retreat }

        // Only the host rolls encounters. Send positions in the existing world snapshot.
        [System.Serializable]
        internal sealed class DiveState
        {
            public Vector3[] pearls;
            public Vector3 shark, direction;
            public Hunt phase;
            public int target;
        }

        private readonly DiveState dive = new();
        private float[] pearlReady;
        private float nextHunt, phaseUntil, nextSearch, nextScatter;
        private Vector3 flank;
        private float turn;
        private const int Repel = -1;
        private DiveState SeenDive => school.Replica ? world?.dive : dive;

        private void InitializeDives()
        {
            int count = school.Zones.Count;
            dive.pearls = new Vector3[count];
            pearlReady = new float[count];
            school.FoodScattered += Distract;
            if (server) return;
            shells = new PearlVisual[count];
            local.Interaction.DiveAction = DivePrompt;
            gameObject.AddComponent<LanternJellies>();
        }

        private static bool Diving(Diver d) => d.Motor.enabled && !d.Health.IsDead &&
            d.Motor.IsSwimming && d.Vitals.HeadUnderwater && !d.Motor.Climbing;

        private void SimulateDive()
        {
            if (Time.time >= nextSearch)
            {
                nextSearch = Time.time + .5f;
                PlacePearls();
                if (dive.phase == Hunt.Away && Time.time >= nextHunt) LookForPrey();
            }
            if (dive.phase == Hunt.Away) return;
            SwimShark();
            dive.shark.y = Mathf.Max(dive.shark.y, Seafloor.Height(dive.shark) + 1.2f);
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
                if (spot.y > Seafloor.Height(spot) + .38f) dive.pearls[i] = spot;
            }
        }

        private void LookForPrey()
        {
            float best = -1;
            foreach (var pair in peers)
            {
                Diver d = pair.Value.Diver;
                if (d.Profile.GodMode || !Diving(d) || d.Vitals.DepthMeters < school.sharkDepth ||
                    !BiomeCatalog.Current.At(d.Profile.PressureDepth).sharks) continue;
                float score = Random.value + Mathf.Min(d.Inventory.FishCount, 5) * .12f;
                if (score <= best) continue;
                best = score;
                dive.target = pair.Key;
            }
            if (best < 0) return;
            var eye = peers[dive.target].Diver.Motor.View;
            turn = Random.value < .5f ? 1 : -1;
            flank = Quaternion.Euler(0, eye.eulerAngles.y - turn * 52, 0) * Vector3.forward;
            dive.shark = eye.position + flank * 14 + Vector3.down * 2;
            dive.direction = -flank;
            dive.phase = Hunt.Circle;
            phaseUntil = Time.time + 4;
        }

        private void Distract(Vector3 bait)
        {
            if ((dive.phase is Hunt.Circle or Hunt.Warn) && (bait - dive.shark).sqrMagnitude < 16*16)
                Retreat((bait - dive.shark).normalized);
        }

        private void Retreat(Vector3 course)
        {
            dive.direction = (course + Vector3.down * .33f).normalized;
            dive.phase = Hunt.Retreat;
            phaseUntil = Time.time + 3.5f;
            nextHunt = Time.time + school.sharkInterval * (OceanRenderer.Gale ? .66f : 1);
        }

        private void SwimShark()
        {
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (dive.phase == Hunt.Retreat)
            {
                dive.shark += dive.direction * (5 * dt);
                if (Time.time >= phaseUntil) dive.phase = Hunt.Away;
                return;
            }
            if (!peers.TryGetValue(dive.target, out var prey) || prey.Diver.Profile.GodMode || !Diving(prey.Diver) ||
                !BiomeCatalog.Current.At(prey.Diver.Profile.PressureDepth).sharks ||
                prey.Diver.Vitals.DepthMeters < school.sharkDepth * .55f)
            {
                Retreat(dive.direction);
                return;
            }
            Vector3 eye = prey.Diver.Motor.View.position;
            Vector3 toEye = eye - dive.shark;
            if (toEye.sqrMagnitude > 23*23) { Retreat(dive.direction); return; }
            if (dive.phase == Hunt.Circle)
            {
                flank = Quaternion.AngleAxis(18 * turn * dt, Vector3.up) * flank;
                Vector3 path = eye + flank * 7 + Vector3.down - dive.shark;
                dive.direction = Vector3.RotateTowards(dive.direction, path.normalized, 2.4f*dt, 0);
                dive.shark += dive.direction * (3.6f * dt);
                if (Time.time < phaseUntil) return;
                dive.phase = Hunt.Warn;
                phaseUntil = Time.time + 2.4f;
            }
            if (dive.phase == Hunt.Warn)
            {
                dive.direction = Vector3.RotateTowards(dive.direction, toEye.normalized, 3*dt, 0);
                dive.shark = Vector3.MoveTowards(dive.shark, eye - toEye.normalized * 7, 3f*dt);
                if (Time.time < phaseUntil) return;
                // Lock the heading before the rush so a sidestep can avoid it.
                dive.phase = Hunt.Rush;
                phaseUntil = Time.time + 1.7f;
            }
            // Give the dodge cue half a second to reach clients before accelerating.
            if (Time.time > phaseUntil - 1.2f)
                dive.shark += dive.direction * (8 * dt);
            if ((eye - dive.shark - dive.direction * 1.45f).sqrMagnitude < 1.15f * 1.15f)
            {
                prey.Diver.Health.ApplyDamage(BiomeCatalog.Current.At(prey.Diver.Profile.PressureDepth).biteDamage);
                Retreat(dive.direction);
            }
            else if (Time.time >= phaseUntil) Retreat(dive.direction);
        }

        private PearlVisual[] shells;
        private ReefSharkVisual blacktip;
        private Hunt previousHunt;
        private float pulseAt, visibility;

        private void DisplayDive()
        {
            var state = SeenDive;
            if (state?.pearls == null || !local.Motor.View) return;
            var eye = local.Motor.View.position;
            float clock = OceanRenderer.Active ? OceanRenderer.Active.WaveTime : Time.time;
            for (int i = 0; i < shells.Length && i < state.pearls.Length; i++)
            {
                var spot = state.pearls[i];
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

            if (state.phase == Hunt.Away || (eye - state.shark).sqrMagnitude > 30*30)
            {
                if (blacktip && blacktip.gameObject.activeSelf) blacktip.gameObject.SetActive(false);
                previousHunt = Hunt.Away;
                visibility = 0;
                return;
            }
            if (!blacktip)
            {
                blacktip = new GameObject("Reef blacktip").AddComponent<ReefSharkVisual>();
                blacktip.transform.SetParent(transform, false);
            }
            if (!blacktip.gameObject.activeSelf) blacktip.gameObject.SetActive(true);
            var body = blacktip.transform;
            float blend = previousHunt == Hunt.Away ? 1 : 1 - Mathf.Exp(-Time.deltaTime * 18);
            Vector3 direction = state.direction.sqrMagnitude < .01f ? body.forward : state.direction;
            body.SetPositionAndRotation(Vector3.Lerp(body.position, state.shark, blend),
                Quaternion.Slerp(body.rotation, Quaternion.LookRotation(direction), blend));
            visibility = Mathf.MoveTowards(visibility, 1, Time.deltaTime * 1.6f);
            body.localScale = Vector3.one * Mathf.SmoothStep(0, 1, visibility);
            blacktip.Animate(clock, state.phase == Hunt.Circle ? .25f : 1);
            if (previousHunt != state.phase)
            {
                if (state.phase == Hunt.Circle) DiveAudio.Play("Distant", .68f, state.shark);
                if (state.phase == Hunt.Rush) DiveAudio.Play("Splash", .62f, state.shark);
                previousHunt = state.phase;
            }
            if (state.phase == Hunt.Warn && IsPrey(state) && Time.time > pulseAt)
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
            if (state.phase is Hunt.Warn or Hunt.Rush)
            {
                if (local.Inventory.NetEquipped && Aimed(eye, state.shark, 8, .7f))
                    prompt = state.phase == Hunt.Warn ? "[E]  Repel shark" : "Dodge or [E] repel!";
                else if (IsPrey(state))
                {
                    Vector3 delta = eye.InverseTransformPoint(state.shark);
                    if (state.phase == Hunt.Rush) return "Dodge sideways!";
                    if (delta.z > 0 && Vector3.Dot(eye.forward, (state.shark - eye.position).normalized) > .7f &&
                        local.Inventory.NetEquipped) return "Shark closing in!";
                    if (!local.Inventory.NetEquipped) return local.Inventory.SelectedSlot?.Item?.IsFood == true
                        ? "Shark!  [Q] Distract" : "Shark!  Equip net";
                    if (Mathf.Abs(delta.y) > Mathf.Abs(delta.x) && delta.z > 0)
                        return delta.y > 0 ? "Shark above!" : "Shark below!";
                    return delta.x > 0 ? "Shark!  Turn right" : "Shark!  Turn left";
                }
            }
            if (prompt == null && SurveyTarget(local, out var target) && !local.Profile.Surveyed(target.Key))
            {
                choice = SurveyAction;
                prompt = "[E]  Survey " + target.entry.title;
            }
            if (prompt == null)
            {
                for (int i = 0; i < state.pearls.Length; i++)
                {
                    Vector3 spot = state.pearls[i];
                    if (spot == Vector3.zero || !local.Profile.CanReach(spot) || !Aimed(eye, spot, 2.75f, .83f)) continue;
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
            if (choice == SurveyAction)
            {
                if (!SurveyTarget(d, out var site)) return;
                string receipt = d.Profile.SurveySite(site);
                if (receipt != null) d.Interaction.PlayDiveAction(false);
                Tell(id, receipt ?? "Already surveyed   [J]", site.Key);
                return;
            }
            if (choice == Repel)
            {
                if (dive.phase is not (Hunt.Warn or Hunt.Rush) || !d.Inventory.NetEquipped ||
                    !Aimed(eye, dive.shark, 8.5f, .62f)) return;
                Retreat((dive.shark - eye.position).normalized);
                d.Interaction.PlayDiveAction(true);
                Tell(id, "Blacktip driven away!");
                return;
            }
            if (choice < 0 || choice >= dive.pearls.Length) return;
            Vector3 spot = dive.pearls[choice];
            if (spot == Vector3.zero || !d.Profile.CanReach(spot) || !Aimed(eye, spot, 3.2f, .73f)) return;
            // Consume before paying to prevent two simultaneous claims.
            dive.pearls[choice] = Vector3.zero;
            pearlReady[choice] = Time.time + school.Zones[choice].pearlCooldown;
            d.Interaction.PlayDiveAction(false);
            foreach (var pair in peers)
            {
                Diver helper = pair.Value.Diver;
                if (!Diving(helper) || !helper.Profile.CanReach(spot) || (spot - helper.Motor.View.position).sqrMagnitude > 64) continue;
                int coins = school.Zones[choice].pearlValue;
                helper.Profile.PearlReward(coins);
                bool air = helper.Vitals.RestoreOxygen(school.pearlOxygen);
                Tell(pair.Key, $"Pearl   +${coins}" + (air ? "   + Oxygen" : ""));
            }
        }
    }
}
