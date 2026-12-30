using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private bool devOpen;
        private const float DevTimeout = 300;
        private float devDeadline;
        private int devTarget;
        private const ulong AustinSteamId = 76561199730504170UL;
        private const ulong JimySteamId = 76561198847469713UL;

        private static bool IsAdminAccount(ulong steamId) =>
            steamId == AustinSteamId || steamId == JimySteamId;

        private float nextAdminCheck;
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

        private static bool SignedInAdmin => SteamDiveLobby.Active && SteamDiveLobby.Active.Ready &&
            IsAdminAccount(SteamUser.GetSteamID().m_SteamID);

        // Permissions always come from the connection. Only explicit grant and spawn
        // commands read a separate recipient after the caller has been verified.
        // Only Steam relay connections have an authenticated remote account.
        private bool IsAdmin(int id, Peer peer)
        {
            if (server) return false;
            if (id == 1 && peer.Diver == local) return LocalDive && SignedInAdmin;
            return steam && steam.Hosting && steam.Guests.TryGetValue(id, out var channel) &&
                channel.Connected && !channel.Finished && IsAdminAccount(channel.Remote.m_SteamID);
        }

        private void CheckAdminSession()
        {
            if (Time.unscaledTime < nextAdminCheck) return;
            nextAdminCheck = Time.unscaledTime + 1;
            if (!devOpen && !local.Profile.GodMode && !local.Vitals.UnlimitedOxygen && local.Motor.DevSwimStep == 0) return;
            if (SignedInAdmin) return;
            if (devOpen) ClosePanel();
            local.Profile.SetGodMode(false);
            local.Vitals.UnlimitedOxygen = false;
            local.Motor.DevSwimStep = 0;
        }

        private void RequestDev(string command, int amount = 0, string argument = null, int recipient = 0)
        {
            if (!devOpen || !panel || leaving || !SignedInAdmin) return;
            var input = new CoopInput { type = "dev." + command, slot = devTarget, specimen = amount, joinCode = argument, rescueTarget = recipient };
            if (myId != 0) Send(input);
            else if (peers.TryGetValue(1, out var host)) HandleDev(1, host, input);
        }

        private void HandleDev(int id, Peer caller, CoopInput input)
        {
            if (!IsAdmin(id, caller) || input.slot != id) return;
            float now = Time.unscaledTime;
            void Reply(string text, Diver selected = null)
            {
                var result = new CoopState { type = "devReply", feedback = text,
                    devLevel = selected?.Profile.Level ?? 0, devAir = selected?.Vitals.UnlimitedOxygen ?? false,
                    solarFrozen = OceanRenderer.Active && OceanRenderer.Active.SolarFrozen,
                    stormStrength = OceanRenderer.Active ? OceanRenderer.Active.StormStrength : 1,
                    peer = selected == null ? 0 : input.slot, balance = selected?.Profile.Balance ?? 0,
                    devSwimStep = selected?.Motor.DevSwimStep ?? 0, devGod = selected?.Profile.GodMode ?? false };
                if (caller.Diver == local && !server) ReceiveDev(result);
                else SendTo(id, result);
            }

            if (input.type == "dev.lock") { caller.DevUntil = 0; return; }
            if (input.type == "dev.open")
            {
                caller.DevUntil = now + DevTimeout;
                Reply("Admin panel   ·   Esc to close", caller.Diver);
                return;
            }

            if (caller.DevUntil <= now) return;
            if (now < caller.NextDevAction) { Reply("Wait a moment and try again."); return; }
            caller.NextDevAction = now + .08f;
            var diver = caller.Diver;
            var motor = diver.Motor;
            var ocean = OceanRenderer.Active;
            string message = "Admin panel   ·   Esc to close";
            switch (input.type)
            {
                case "dev.give":
                case "dev.take":
                    if (input.specimen < 1 || input.specimen > 1000000 ||
                        !diver.Profile.AdjustDevCash(input.type == "dev.give" ? input.specimen : -input.specimen))
                    { Reply("Enter 1 to 1,000,000."); return; }
                    message = "Balance saved";
                    break;
                case "dev.balance":
                    if (!diver.Profile.SetAdminBalance(input.specimen))
                    { Reply("Enter a balance from 0 to 1,000,000."); return; }
                    message = "Balance saved";
                    break;
                case "dev.faster":
                case "dev.slower":
                case "dev.normal":
                    motor.DevSwimStep = input.type == "dev.normal" ? 0 :
                        Mathf.Clamp(motor.DevSwimStep + (input.type == "dev.faster" ? 1 : -1), -3, 8);
                    caller.Revision++;
                    break;
                case "dev.god":
                    if (diver.Health.IsDead) { Reply("Wait for respawn."); return; }
                    diver.Profile.SetGodMode(!diver.Profile.GodMode);
                    caller.Revision++;
                    message = diver.Profile.GodMode ? "Pressure, oxygen and damage protection enabled" : "God mode disabled";
                    break;
                case "dev.air":
                    diver.Vitals.UnlimitedOxygen = !diver.Vitals.UnlimitedOxygen;
                    caller.Revision++;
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
                    if (!peers.TryGetValue(input.specimen, out var destination) || caller == destination) { Reply("Choose a different player."); return; }
                    if (destination.Diver.Health.IsDead || diver.Health.IsDead || destination.Diver.Motor.Climbing)
                    { Reply("Wait for climbing or respawning to finish."); return; }
                    MoveDiver(caller, destination.Diver.Body, destination.Diver.Motor.IsSwimming);
                    message = "Teleported to diver";
                    break;
                case "dev.boat":
                    if (diver.Health.IsDead) { Reply("Wait for respawn."); return; }
                    MoveDiver(caller, caller.Diver.Profile.Boat.PlayerSpawns[caller.Seat % Seats % caller.Diver.Profile.Boat.PlayerSpawns.Length], false);
                    message = "Returned diver to boat";
                    break;
                case "dev.grantCash":
                case "dev.grantLevel":
                    message = GrantDiver(input.rescueTarget, input.specimen, input.type == "dev.grantLevel");
                    break;
                case "dev.fish":
                case "dev.guardian":
                case "dev.hunter":
                case "dev.colossus":
                case "dev.event":
                case "dev.supply":
                    message = SpawnAt(input.rescueTarget, input.type, input.specimen, input.joinCode);
                    break;
                case "dev.endHunt":
                    if (dive.phase != Hunt.Away) Retreat(-dive.direction);
                    if (VisitingKind != 0) SetVisitor(0, default);
                    message = "Hunter recalled and visiting guardian dismissed";
                    break;
                case "dev.patrol":
                    message = PatrolBoat(input.specimen, input.rescueTarget);
                    break;
                case "dev.breach":
                    message = BreachBoat(input.specimen, input.rescueTarget, input.joinCode);
                    break;
                case "dev.weather":
                    message = ApplyWeather(input.specimen);
                    break;
                case "dev.level":
                    if (input.specimen < 1 || input.specimen > 9999) { Reply("Enter a level from 1 to 9,999."); return; }
                    diver.Profile.SetDevLevel(input.specimen);
                    message = "Player level saved";
                    break;
                case "dev.suitTier":
                case "dev.houseTier":
                case "dev.relicGrant":
                case "dev.titleGrant":
                    message=ApplyTargetedGrant(caller,input);
                    break;                case "dev.max":
                case "dev.reset":
                    if (input.type == "dev.reset" && input.specimen != 1) return;
                    diver.Profile.SetDevUpgrades(input.type == "dev.max");
                    message = input.type == "dev.max" ? "Personal upgrades unlocked" : "Personal upgrades reset";
                    break;
                case "dev.time":
                    if (input.specimen < 0 || input.specimen >= 1440) { Reply("Choose a valid time."); return; }
                    if (!devEnvironment) devEnvironment = FindAnyObjectByType<UnderwaterEnvironment>();
                    if (!ocean || !devEnvironment) { Reply("Day cycle unavailable."); return; }
                    devEnvironment.SetHour(ocean, input.specimen / 60f);
                    message = $"Time set to {input.specimen / 60:00}:{input.specimen % 60:00}";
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
                    message = start ? "Storm started" : "Normal weather cycle resumed";
                    break;
                default: return;
            }
            caller.DevUntil = now + DevTimeout;
            Reply(message, diver);
        }

        // New progression helpers are intentionally self-only and noncompetitive.
        // HandleDev has already verified the caller's Steam identity and timeout.
        string ApplyTargetedGrant(Peer caller,CoopInput input)
        {
            if(Race)return "Targeted grants are unavailable in Competitive.";
            var diver=caller.Diver;
            var p=diver.Profile;
            if(!p.CanDevGrant || diver.Motor.Carried || diver.Motor.Carrying || diver.Motor.InGuardianAttack)
                return "Finish the current activity before using a targeted grant.";
            string feedback;
            switch(input.type)
            {
                case "dev.suitTier":
                    if(!p.GrantDevSuit(input.specimen))return "Choose a valid higher suit tier. Your owned gear is unchanged.";
                    feedback=$"Suit {p.Suit.tier} unlocked.";
                    break;
                case "dev.relicGrant":
                    if((uint)input.specimen>=LegendHunt.All.Length || !int.TryParse(input.joinCode,out int amount) || amount<1 || amount>5)
                        return "Choose a named relic and 1 to 5 pieces.";
                    var hunt=LegendHunt.All[input.specimen];
                    int given=p.GrantDevRelics(input.specimen,amount);
                    if(given==0)return "Relic requirement already complete.";
                    feedback=$"{hunt.relic}: +{given} ({hunt.Count(p.Relics)}/{hunt.required}).";
                    break;
                case "dev.titleGrant":
                    if(!p.GrantDevTitle(input.specimen))return "Choose an ungranted in-game title.";
                    feedback=HarborLog.titles[input.specimen]+" granted as an admin award. Equip it in Harbor Titles.";
                    break;
                case "dev.houseTier":
                    var b=caller.Harbor.card;
                    if(!caller.Harbor.arrived || b==null || b.pilot)return "Go inside your own house to grant a higher tier.";
                    int oldTier=p.Harbor.Tier;
                    feedback=ChangeResidence(b,caller,input.specimen,true);
                    if(p.Harbor.Tier==oldTier)return feedback;
                    break;
                default:return "Unknown targeted grant.";
            }
            caller.Revision++;
            if(caller.Harbor.card!=null){caller.Harbor.card.revision++;nextHarbor=0;}
            return feedback;
        }
        private void CloseDev()
        {
            if (!devOpen) return;
            RequestDev("lock");
            devOpen = false;
            actions.parent.RemoveFromClassList("admin-panel");
            actions.parent.style.width=StyleKeyword.Null;
            var shade=pauseRoot?.Q("shade");
            if(shade!=null)shade.style.width=StyleKeyword.Null;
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
            card.style.width=552;
            card.style.paddingTop=16;card.style.paddingBottom=12;
            card.style.paddingLeft=16;card.style.paddingRight=16;
            card.style.backgroundColor=new Color(.020f,.094f,.153f,.94f);
            card.style.borderTopWidth=1.5f;card.style.borderBottomWidth=1.5f;
            card.style.borderLeftWidth=1.5f;card.style.borderRightWidth=1.5f;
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

        private void OpenAdmin()
        {
            if (leaving || local.Health.IsDead || (!LocalDive && !(steam && myId != 0 && socket is SteamDiveChannel))) return;
            SteamDiveLobby.Get();
            if (!SignedInAdmin) return;
            if (!panel) OpenPanel();
            if (pauseRoot == null) { ClosePanel(); return; }
            devOpen = subPage = true;
            actions.parent.AddToClassList("admin-panel");
            actions.parent.style.width=552;
            var shade=pauseRoot.Q("shade");
            if(shade!=null)shade.style.width=Length.Percent(100);
            devDeadline = Time.unscaledTime + 8;
            devTarget = myId == 0 ? 1 : myId;
            graphics.AddToClassList("hidden");
            actions.parent.style.display=DisplayStyle.Flex;
            actions.RemoveFromClassList("hidden");
            actions.Clear();
            sessionInfo.text = "Checking admin access…";
            RequestDev("open");
        }

        private void ReceiveDev(CoopState state)
        {
            if (!devOpen || !panel) return;
            sessionInfo.text = state.feedback;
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
            var title = new Label("Admin tools   /   " + local.Nickname) { enableRichText = false };
            title.AddToClassList("heading");
            title.style.fontSize=22;title.style.marginBottom=4;
            card.Add(title);
            devStats = new Label();
            devStats.AddToClassList("error");
            devStats.style.minHeight=24;devStats.style.fontSize=14;
            card.Add(devStats);
            var tabs = DevRow(card);
            var personal = new VisualElement();
            var progress = new VisualElement();
            var environment = new VisualElement();
            card.Add(personal);
            card.Add(progress);
            card.Add(environment);
            tabs.AddToClassList("dev-tabs");
            var crew = new VisualElement();
            var spawn = new VisualElement();
            var fleet = new VisualElement();
            var voyage = new VisualElement();
            var grants = new VisualElement();
            card.Add(crew);
            card.Add(spawn);
            card.Add(fleet);
            card.Add(voyage);
            card.Add(grants);
            Action refreshVoyage = BuildVoyageTools(voyage);
            Action clearGrant=BuildGrantTools(grants);
            var groups = new[] { personal, progress, environment, crew, spawn, fleet, voyage, grants };
            foreach (var group in groups){group.AddToClassList("dev-page");group.style.height=282;}
            tabs.style.borderBottomWidth=1;tabs.style.borderBottomColor=new Color(.65f,.87f,.92f,.18f);
            tabs.style.marginBottom=7;
            void Tab(int index)
            {
                for (int i = 0; i < groups.Length; i++)
                {
                    groups[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
                    tabs[i].EnableInClassList("selected", i == index);
                    var accent=new Color(.51f,.85f,1);
                    tabs[i].style.backgroundColor=Color.clear;
                    tabs[i].style.color=i==index?accent:new Color(.73f,.82f,.86f);
                    tabs[i].style.borderBottomWidth=2;
                    tabs[i].style.borderBottomColor=i==index?accent:Color.clear;
                    tabs[i].style.borderTopLeftRadius=0;tabs[i].style.borderTopRightRadius=0;
                    tabs[i].style.borderBottomLeftRadius=0;tabs[i].style.borderBottomRightRadius=0;
                }
                resetConfirm.style.display = DisplayStyle.None;
                clearGrant();
                if (index==6) refreshVoyage();
            }
            tabs.Add(new Button(() => Tab(0)) { text = "Diver" });
            tabs.Add(new Button(() => Tab(1)) { text = "Progress" });
            tabs.Add(new Button(() => Tab(2)) { text = "World" });
            tabs.Add(new Button(() => Tab(3)) { text = "Crew" });
            tabs.Add(new Button(() => Tab(4)) { text = "Spawn" });
            tabs.Add(new Button(() => Tab(5)) { text = "Boats" });
            tabs.Add(new Button(() => Tab(6)) { text = "Voyage" });
            tabs.Add(new Button(() => Tab(7)) { text = "Grants" });
            var travel = DevRow(personal);
            travel.Add(new Button(() => RequestDev("boat")) { text = "Return to boat" });
            var ids = new List<int>();
            var names = new List<string>();
            void Add(int id, string name)
            {
                if (id == devTarget) return;
                ids.Add(id);
                names.Add($"{name}  #{id}");
            }
            if (myId == 0)
                foreach (var pair in peers) Add(pair.Key, pair.Value.Diver.Nickname);
            else if (world?.divers != null)
                foreach (var pose in world.divers) Add(pose.id, pose.nickname);
            if (ids.Count > 0)
            {
                var players = new DropdownField(names, 0);
                travel.Add(players);
                travel.Add(new Button(() => RequestDev("go", ids[players.index])) { text = "Go to diver" });
            }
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
                if (int.TryParse(amount.value, out int value) && value >= (action == "balance" ? 0 : 1) && value <= 1000000)
                    RequestDev(action, value);
                else sessionInfo.text = "Enter 1 to 1,000,000.";
            }
            var cash = DevRow(progress);
            cash.Add(new Button(() => Cash("give")) { text = "Give money" });
            cash.Add(new Button(() => Cash("take")) { text = "Take money" });
            cash.Add(new Button(() => Cash("balance")) { text = "Set balance" });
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
            var clock = new TextField { value = "12:00", maxLength = 5 };
            sun.Add(clock);
            sun.Add(new Button(() =>
            {
                if (TimeSpan.TryParseExact(clock.value, @"hh\:mm", System.Globalization.CultureInfo.InvariantCulture, out var time))
                    RequestDev("time", (int)time.TotalMinutes);
                else sessionInfo.text = "Enter a time from 00:00 to 23:59.";
            }) { text = "Set time" });
            freezeButton = new Button(() => RequestDev("freeze"));
            sun.Add(freezeButton);
            OceanTools(environment, crew, spawn, fleet);
            Tab(0);
            card.Add(new Button(ClosePanel) { text = "Esc   ·   Back to dive" });
        }
    }
}
