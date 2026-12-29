# First Dive

Open OceanTest. On the player, expand Dive Interaction → First Dive to change the card inset, scale, font sizes, colors and fade time. The interaction and journal keys follow Dive Interaction. Bow winch, tether, climbing, movement and hotbar prompts follow the game's fixed controls. Guidance uses one private IMGUI layer with a translucent amber-bordered panel, outlined Fredoka One lettering, ten progress segments, screen-space gold brackets and the existing Bell cue.

The profile holds ten event flags, quarter-meter walking progress, skip state, tip preference and tip receipts. The existing slot generation and host profile identity isolate players. Old profiles without guidance start at step one. Restart clears the lesson and tip history while preserving the tips preference. Disable leaves contextual tips available. A joining client displays nothing until it receives its own guide snapshot. Network peers must run the same revision.

A new suit sets a private destination in bits 24–27 of the guide. With tips on, check that buying Sovereign marks the bow. Hold E until the anchor is raised. The boat waits for every living crew member to board. Try jumping and walking over both boarding steps during passage. At the destination, lower the anchor completely with E. Check that the card clears and the steps allow diving again.

## Play route

1. Host a new slot. Follow the two boarding prompts. Try E on the pier, then repeat by walking aboard. On deck, the marker should move to the oars or wheel. While steering, check that only driving controls show. Press Space to drop anchor and E to let go. Keep holding E and verify the anchor stays put. An anchored boat credits both the walk and anchor lessons. Open J early and check the journal still gets credit at the end.
2. Clip on the rescue rope with T. Find a marked fish before reaching five meters. The catch hint should replace the depth goal. Move the net to another slot and check that both prompts follow it. Equip the net and verify the hint now focuses on aiming and pressing E. Also try a five-meter dive without a nearby fish. Both routes should advance.
3. Swim to the indicated side and tap E to climb in. Sell at the market and open the upgrade store. Close it and listen for the completion cue. Repeat after losing the catch. Check for “Catch another fish” and the right action on deck (jump), at the surface (dive) and underwater (aim). Catch another fish and confirm the market marker returns.
4. Reconnect halfway through. Check the same player's step, a new player's fresh guide and shared anchor recognition. Hold F10 briefly and release, then hold two seconds. Only that player's guide should disappear.
5. Escape → Settings → Tutorial lets each player restart, disable or toggle tips. Verify equipment, credits, capacity and finds survive a restart. Trigger storms, predators, pressure warnings and gear unlocks. Check only one hint appears at a time and seen tips stay hidden on reload.
6. Repeat across two slots and a deleted and recreated test world. Check a small window, ultrawide display and a live two-PC Steam game. Check keyboard focus and conflicts with the dive computer and other overlays.

FleetCheck covers state transitions, skip timing, shared anchor recognition, persistence, peer isolation and settings creation. It does not exercise physical keyboard input, visual HUD overlap, audio output or real network latency.


## Personal quests and Lift Harness

Finishing or skipping First Dive activates a personal shuffle, even without a sale. Players with earlier sales, including those who completed the old one-time run, join on load. Each diver gets a saved order. Verify each set of eight contains every regular objective once and alternates fishing with fieldwork, including across reshuffles. The list below identifies objectives in test fixture order. New net catches in the current session count while they remain in the pack. Loading or death clears pending net credit. A returning player can sell the same fish after receiving the landing bonus.

1. Reef run requires two fish. Two of the same kind count. A heavy fish counts as one.
2. Reef crossing measures horizontal displacement from the descent point while staying at depth.
3. Shelf survey requires two to five fish caught at or below the requested depth.
4. Wreck search accepts a fresh site survey or a continuous hold inside a two-metre depth range.
5. Big fish asks for fish marked BIG. Aim at a fish with the net to check. The marker and quest share size and depth requirements.
   Check that only the main task and its reward appear inside the gold card. After the first quest, the blue Weather bonus card should sit below it with a visible gap. Check that tips and payouts appear separately, including at the largest text size.
6. Dive training requires surfacing between descents. At 12 m and deeper, use sonar from positions at least eight metres apart.
7. Full haul requires four or five fish.
8. Field research accepts a fresh plant harvest or holding still at the requested depth. After eight completions the next set opens with a different quest from the previous first and last.

Verify the home deck sets the target using local seabed depth minus three metres and the lesser of suit rating and pressure limit minus two metres. Test shallow water and 12, 25, 50, 95, 160 and 240 m bands. Targets and prices stay fixed underwater. The base reward is $25 for fishing and $35 for fieldwork with two marks. Each band adds one mark and the cash bonus increases from $25 to $300. Check price and progress on a guest, return to the home deck, and verify a single payment. A carried player must wait for handoff.

Finish one regular quest to unlock a parallel weather order. Show the order during calm water with a wait message and no countdown. Keep assigning regular orders. Check all three in shuffled order. Sell five fish during storms for four marks, sell four during Blood Moons for five marks or catch three fresh ice fish in snow for three marks. Verify the first quest of the next shuffle differs from the last quest completed. Only the assigned weather order advances. Progress persists between windows. Each completed order pays once and a single transaction cannot spill into the next order. Test single sales and Sell All with boat storage. Net and vacuum captures count, recovering a dropped fish does not. Verify that tracking guardian loot hides both orders and turning off tracking restores them.

### Lift Harness

Dive gear page 2 sells permanent upgrades at 6, 12 and 18 marks. Each rank adds two fish capacity and removes 20 percent of the original catch drag, up to six extra fish and 60 percent less drag. Every 30 fresh fish grants one mark independently of quests. Check a stale purchase, reload, and guest inventory refresh. Confirm drop and pickup recompute drag without creating new credits.

Use a disposable Unity project for automated checks. Copy ReefCheck.cs to Assets, then run Unity with -batchmode -projectPath <copy> -executeMethod ReefCheck.Run -diveStudy. The scene test simulates positions and crew members. It never connects two Steam accounts.

## Supervised first-session study

Use fresh slots, player consent, matched builds and equal time. Keep the prior build for comparison. Run solo and pairs separately. Let each person stop at any time. Give no second-trip instructions. Keep notes on any help, quits, disconnects and time spent exploring. Ask what was worth returning for, when the swim changed and which catch they would risk next. Respect a player's decision to end after a satisfying dive.

For optional local measurement add -diveStudy to the host or solo launch arguments. This writes event times, random session tags, sale count and run state to the existing Unity log. No upload or persistent player identifier is added. The full Unity log can contain unrelated private information. Process it locally with python ArtSource/Fleet/Tests/dive_study.py <log-path> and retain just the relevant rows. Never pool scripted QA with human results.

Compare fresh sessions with a voluntary second catch following a sale and new water entry within 1,200 seconds of start. Report first sale and second catch times, incomplete sessions, failed joins and help separately. Confirm voluntary behavior by observation. The timer begins at the first host simulation step and may include loading. Keep paired players grouped for comparison. Also compare equal time after sale. A faster tutorial alone could increase the count. The logs cannot establish whether people enjoyed themselves or returned another day.
