using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private bool devOpen;
        private const float DevTimeout = 300;
        private float devDeadline;
        private int devTarget;
        private string devNonce;
        private Label devStats;
        private Button godButton, airButton, freezeButton;
        private VisualElement resetConfirm;
        private UnderwaterEnvironment devEnvironment;

        private static void MoveDiver(Peer peer, Transform destination, bool swimming)
        {
            var motor = peer.Diver.Motor;
            peer.RescueUntil = peer.WinchUntil = 0;
            peer.Arrived = false;
            motor.Hooked = false;
            motor.SetRescue(peer.Diver.Profile.Boat, 0, 0, false);
            motor.Board(destination);
            motor.SetNetworkState(swimming, !swimming, 0);
        }

        // Unity changed the save folder when the company and product names changed.
        // Keep the PIN off the project tree and support the old installation.
        private static string PinPath()
        {
            var folder = new DirectoryInfo(Application.persistentDataPath);
            string current = Path.Combine(folder.FullName, "dev-pin.txt");
            if (File.Exists(current) || folder.Parent?.Parent == null) return current;
            string stable = Path.Combine(folder.Parent.FullName, "BelowTheSurface", "dev-pin.txt");
            string legacy = Path.Combine(folder.Parent.Parent.FullName, "DefaultCompany", "BelowTheSurface", "dev-pin.txt");
            return !File.Exists(stable) && File.Exists(legacy) ? legacy : stable;
        }

        // The host checks a one-use challenge. Never send the PIN itself.
        private static string Proof(string pin, string challenge)
        {
            using var mac = new HMACSHA256(Encoding.UTF8.GetBytes(pin));
            return Convert.ToBase64String(mac.ComputeHash(Encoding.UTF8.GetBytes(challenge)));
        }

        private void RequestDev(string command, int amount = 0, string argument = null)
        {
            if (!devOpen || !panel || leaving) return;
            var input = new CoopInput { type = "dev." + command, slot = devTarget, specimen = amount, joinCode = argument };
            if (myId != 0) Send(input);
            else if (peers.TryGetValue(1, out var host)) HandleDev(1, host, input);
        }

        private void HandleDev(int id, Peer caller, CoopInput input)
        {
            float now = Time.unscaledTime;
            void Reply(string text, Diver selected = null, string challenge = null)
            {
                var result = new CoopState { type = "devReply", feedback = text, devChallenge = challenge,
                    devLevel = selected?.Profile.Level ?? 0, devAir = selected?.Vitals.UnlimitedOxygen ?? false,
                    solarFrozen = OceanRenderer.Active && OceanRenderer.Active.SolarFrozen,
                    stormStrength = OceanRenderer.Active ? OceanRenderer.Active.StormStrength : 1,
                    peer = selected == null ? 0 : input.slot, balance = selected?.Profile.Balance ?? 0,
                    devSwimStep = selected?.Motor.DevSwimStep ?? 0, devGod = selected?.Health.GodMode ?? false };
                if (caller.Diver == local && !server) ReceiveDev(result);
                else SendTo(id, result);
            }

            if (input.type == "dev.lock" || input.type == "dev.open")
            {
                caller.DevUntil = 0;
                caller.DevChallenge = null;
                if (input.type == "dev.open")
                {
                    caller.DevChallenge = Guid.NewGuid().ToString("N");
                    Reply("Developer access", challenge: caller.DevChallenge);
                }
                return;
            }

            if (input.type == "dev.unlock")
            {
                if (caller.DevChallenge == null) return;
                if (now < caller.NextDevTry) { Reply("Wait a moment before trying again."); return; }
                string pin;
                try { pin = File.ReadAllText(PinPath()).Trim(); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Reply("The host needs to set a code in Settings with Ctrl+E.");
                    return;
                }
                if (pin.Length == 0 || input.joinCode != Proof(pin, caller.DevChallenge))
                {
                    caller.NextDevTry = now + 2;
                    caller.DevChallenge = Guid.NewGuid().ToString("N");
                    Reply("Incorrect code. Try again in 2 seconds.", challenge: caller.DevChallenge);
                    return;
                }
                caller.DevChallenge = null;
                caller.DevUntil = now + DevTimeout;
                input.slot = id;
                Reply("Developer controls", caller.Diver);
                return;
            }

            if (caller.DevUntil <= now) return;
            if (input.type != "dev.select")
            {
                if (now < caller.NextDevAction) { Reply("Wait a moment and try again."); return; }
                caller.NextDevAction = now + .08f;
            }
            if (!peers.TryGetValue(input.slot, out var target))
            {
                Reply("Player left. Select another diver.");
                return;
            }
            var diver = target.Diver;
            var motor = diver.Motor;
            var ocean = OceanRenderer.Active;
            string message = "Developer controls";
            switch (input.type)
            {
                case "dev.select": break;
                case "dev.give":
                case "dev.take":
                    if (input.specimen < 1 || input.specimen > 1000000 ||
                        !diver.Profile.AdjustDevCash(input.type == "dev.give" ? input.specimen : -input.specimen))
                    { Reply("Enter 1 to 1,000,000."); return; }
                    message = "Balance saved";
                    break;
                case "dev.faster":
                case "dev.slower":
                case "dev.normal":
                    motor.DevSwimStep = input.type == "dev.normal" ? 0 :
                        Mathf.Clamp(motor.DevSwimStep + (input.type == "dev.faster" ? 1 : -1), -3, 8);
                    target.Revision++;
                    break;
                case "dev.god":
                    diver.Health.GodMode = !diver.Health.GodMode;
                    break;
                case "dev.air":
                    diver.Vitals.UnlimitedOxygen = !diver.Vitals.UnlimitedOxygen;
                    if (diver.Vitals.UnlimitedOxygen) diver.Vitals.RefillOxygen();
                    break;
                case "dev.refill":
                    diver.Vitals.RefillOxygen();
                    message = "Oxygen refilled";
                    break;
                case "dev.heal":
                    if (diver.Health.IsDead) { Reply("Wait for respawn."); return; }
                    diver.Health.RestoreHealth(diver.Health.MaximumHealth);
                    message = "Health restored";
                    break;
                case "dev.go":
                    if (caller == target) { Reply("Choose a different player."); return; }
                    if (caller.Diver.Health.IsDead || diver.Health.IsDead || motor.Climbing)
                    { Reply("Wait for climbing or respawning to finish."); return; }
                    MoveDiver(caller, diver.Body, motor.IsSwimming);
                    message = "Teleported to diver";
                    break;
                case "dev.boat":
                    if (diver.Health.IsDead) { Reply("Wait for respawn."); return; }
                    MoveDiver(target, boat.PlayerSpawns[target.Seat], false);
                    message = "Returned diver to boat";
                    break;
                case "dev.fish":
                    if (diver.Health.IsDead || !school.Summon(Resolve(input.joinCode), motor.View))
                    { Reply("Face open water or wait for a free fish slot."); return; }
                    message = "Fish spawned near diver";
                    break;
                case "dev.level":
                    if (input.specimen < 1 || input.specimen > 9999) { Reply("Enter a level from 1 to 9,999."); return; }
                    diver.Profile.SetDevLevel(input.specimen);
                    message = "Player level saved";
                    break;
                case "dev.max":
                case "dev.reset":
                    if (input.type == "dev.reset" && input.specimen != 1) return;
                    diver.Profile.SetDevUpgrades(input.type == "dev.max");
                    message = input.type == "dev.max" ? "Personal upgrades unlocked" : "Personal upgrades reset";
                    break;
                case "dev.day":
                case "dev.night":
                    if (!devEnvironment) devEnvironment = FindAnyObjectByType<UnderwaterEnvironment>();
                    if (!ocean || !devEnvironment) { Reply("Day cycle unavailable."); return; }
                    devEnvironment.SetHour(ocean, input.type == "dev.day" ? 12 : 0);
                    message = input.type == "dev.day" ? "Noon" : "Midnight";
                    break;
                case "dev.freeze":
                    if (!ocean) return;
                    ocean.FreezeSun(!ocean.SolarFrozen);
                    message = ocean.SolarFrozen ? "Day cycle paused" : "Day cycle resumed";
                    break;
                case "dev.intensity":
                    if (!ocean || input.specimen < 10 || input.specimen > 100) { Reply("Enter 10 to 100 percent."); return; }
                    ocean.StormStrength = input.specimen / 100f;
                    message = $"Storm intensity   {input.specimen}%";
                    break;
                case "dev.gale":
                case "dev.calm":
                    if (!OceanRenderer.Active) { Reply("Ocean unavailable."); return; }
                    bool start = input.type == "dev.gale";
                    OceanRenderer.Active.SetGale(start);
                    message = start ? "Green Gale started" : "Normal weather cycle resumed";
                    break;
                default: return;
            }
            caller.DevUntil = now + DevTimeout;
            Reply(message, diver);
        }

        private void CloseDev()
        {
            if (!devOpen) return;
            RequestDev("lock");
            devOpen = false;
            devNonce = null;
            devStats = null;
            godButton = null;
            airButton = freezeButton = null;
            resetConfirm = null;
        }

        private VisualElement DevCard()
        {
            actions.Clear();
            var card = new VisualElement();
            card.AddToClassList("settings-card");
            actions.Add(card);
            return card;
        }

        private static VisualElement DevRow(VisualElement parent)
        {
            var row = new VisualElement();
            row.AddToClassList("dev-row");
            row.style.flexDirection = FlexDirection.Row;
            parent.Add(row);
            return row;
        }

        private void ShowDevLogin()
        {
            devOpen = true;
            devDeadline = Time.unscaledTime + 8;
            devTarget = myId == 0 ? 1 : myId;
            graphics.AddToClassList("hidden");
            actions.RemoveFromClassList("hidden");
            var card = DevCard();
            sessionInfo.text = "Waiting for host…";
            bool setup = myId == 0 && !File.Exists(PinPath());
            var field = new TextField(setup ? "New host code" : "Code") { isPasswordField = true, maxLength = 64 };
            card.Add(field);
            var buttons = DevRow(card);
            var unlock = new Button(() =>
            {
                string pin = field.value?.Trim();
                field.value = "";
                if (string.IsNullOrEmpty(pin) || devNonce == null) return;
                if (setup && myId == 0 && !File.Exists(PinPath()))
                {
                    if (pin.Length < 6) { sessionInfo.text = "Use at least 6 characters."; return; }
                    try
                    {
                        string path = PinPath();
                        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
                        writer.Write(pin);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    { sessionInfo.text = "Could not save the host code."; return; }
                }
                RequestDev("unlock", argument: Proof(pin, devNonce));
            }) { text = setup ? "Set code & unlock" : "Unlock" };
            buttons.Add(unlock);
            buttons.Add(new Button(ShowPauseHome) { text = "Back" });
            RequestDev("open");
            field.Focus();
        }

        private void ReceiveDev(CoopState state)
        {
            if (!devOpen || !panel) return;
            sessionInfo.text = state.feedback;
            if (state.devChallenge?.Length == 32)
            {
                devNonce = state.devChallenge;
                devDeadline = Time.unscaledTime + DevTimeout;
            }
            if (state.peer == 0 || state.peer != devTarget) return;
            devDeadline = Time.unscaledTime + DevTimeout;
            if (devStats == null) ShowDevTools();
            devStats.text = $"Lv {state.devLevel}    ${state.balance:N0}    Swim {1 + state.devSwimStep * .25f:0.##}×    Storm {state.stormStrength:0%}";
            airButton.text = state.devAir ? "Infinite air ON" : "Infinite air OFF";
            airButton.EnableInClassList("selected", state.devAir);
            freezeButton.text = state.solarFrozen ? "Resume clock" : "Freeze clock";
            godButton.text = state.devGod ? "God mode  ·  ON" : "God mode  ·  OFF";
            godButton.EnableInClassList("selected", state.devGod);
        }

        private void ShowDevTools()
        {
            var card = DevCard();
            var ids = new List<int>();
            var names = new List<string>();
            void Add(int id, string name)
            {
                ids.Add(id);
                names.Add($"{name}  #{id}");
            }
            if (myId == 0)
                foreach (var pair in peers) Add(pair.Key, pair.Value.Diver.Nickname);
            else if (world?.divers != null)
                foreach (var pose in world.divers) Add(pose.id, pose.nickname);
            if (!ids.Contains(devTarget)) Add(devTarget, local.Nickname);
            var players = new DropdownField("Player", names, ids.IndexOf(devTarget));
            players.RegisterValueChangedCallback(change =>
            {
                if (players.index < 0) return;
                devTarget = ids[players.index];
                resetConfirm.style.display = DisplayStyle.None;
                devStats.text = "Loading diver…";
                RequestDev("select");
            });
            card.Add(players);
            devStats = new Label();
            devStats.AddToClassList("error");
            card.Add(devStats);
            var tabs = DevRow(card);
            var personal = new VisualElement();
            var progress = new VisualElement();
            var environment = new VisualElement();
            card.Add(personal);
            card.Add(progress);
            card.Add(environment);
            var groups = new[] { personal, progress, environment };
            foreach (var group in groups) group.AddToClassList("dev-page");
            void Tab(int index)
            {
                for (int i = 0; i < groups.Length; i++)
                {
                    groups[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
                    tabs[i].EnableInClassList("selected", i == index);
                }
                resetConfirm.style.display = DisplayStyle.None;
            }
            tabs.Add(new Button(() => Tab(0)) { text = "Diver" });
            tabs.Add(new Button(() => Tab(1)) { text = "Progress" });
            tabs.Add(new Button(() => Tab(2)) { text = "World" });
            var travel = DevRow(personal);
            travel.Add(new Button(() => RequestDev("go")) { text = "Go to player" });
            travel.Add(new Button(() => RequestDev("boat")) { text = "Send to boat" });
            var health = DevRow(personal);
            health.Add(new Button(() => RequestDev("heal")) { text = "Restore health" });
            health.Add(new Button(() => RequestDev("refill")) { text = "Refill oxygen" });
            var toggles = DevRow(personal);
            godButton = new Button(() => RequestDev("god"));
            airButton = new Button(() => RequestDev("air"));
            toggles.Add(godButton);
            toggles.Add(airButton);
            var swim = DevRow(personal);
            swim.Add(new Button(() => RequestDev("slower")) { text = "Slower" });
            swim.Add(new Button(() => RequestDev("normal")) { text = "Normal" });
            swim.Add(new Button(() => RequestDev("faster")) { text = "Faster" });
            var amount = new TextField("Amount ($)") { value = "1000", maxLength = 7 };
            progress.Add(amount);
            void Cash(string action)
            {
                if (int.TryParse(amount.value, out int value) && value > 0 && value <= 1000000)
                    RequestDev(action, value);
                else sessionInfo.text = "Enter 1 to 1,000,000.";
            }
            var cash = DevRow(progress);
            cash.Add(new Button(() => Cash("give")) { text = "Give money" });
            cash.Add(new Button(() => Cash("take")) { text = "Take money" });
            var levelRow = DevRow(progress);
            var level = new TextField { maxLength = 4 };
            level.textEdition.placeholder = "Level 1–9999";
            level.style.flexGrow = 1;
            levelRow.Add(level);
            levelRow.Add(new Button(() =>
            {
                if (int.TryParse(level.value, out int value)) RequestDev("level", value);
                else sessionInfo.text = "Enter a player level.";
            }) { text = "Set level" });
            var gear = DevRow(progress);
            gear.Add(new Button(() => RequestDev("max")) { text = "Unlock all gear" });
            gear.Add(new Button(() => resetConfirm.style.display = DisplayStyle.Flex) { text = "Reset gear…" });
            resetConfirm = DevRow(progress);
            resetConfirm.Add(new Button(() =>
            {
                resetConfirm.style.display = DisplayStyle.None;
                RequestDev("reset", 1);
            }) { text = "Confirm reset" });
            resetConfirm.Add(new Button(() => resetConfirm.style.display = DisplayStyle.None) { text = "Cancel" });

            var sun = DevRow(environment);
            sun.Add(new Button(() => RequestDev("day")) { text = "Day" });
            sun.Add(new Button(() => RequestDev("night")) { text = "Night" });
            freezeButton = new Button(() => RequestDev("freeze"));
            sun.Add(freezeButton);
            var weather = DevRow(environment);
            weather.Add(new Button(() => RequestDev("gale")) { text = "Start Green Gale" });
            weather.Add(new Button(() => RequestDev("calm")) { text = "End storm" });
            var strength = new SliderInt("Strength %", 10, 100) { value = OceanRenderer.Active ?
                Mathf.RoundToInt(OceanRenderer.Active.StormStrength * 100) : 100, showInputField = true };
            environment.Add(strength);
            environment.Add(new Button(() => RequestDev("intensity", strength.value)) { text = "Apply storm strength" });
            var species = new List<string>();
            var speciesIds = new List<string>();
            foreach (var item in items.Values)
            {
                if (!item || !item.IsFish || !item.HeldModel) continue;
                species.Add(item.DisplayName);
                speciesIds.Add(item.ItemId);
            }
            if (species.Count > 0)
            {
                var fish = new DropdownField("Fish", species, 0);
                environment.Add(fish);
                environment.Add(new Button(() => RequestDev("fish", argument: speciesIds[fish.index])) { text = "Spawn near selected diver" });
            }
            Tab(0);
            card.Add(new Button(ShowPauseHome) { text = "Lock & back" });
        }
    }
}
