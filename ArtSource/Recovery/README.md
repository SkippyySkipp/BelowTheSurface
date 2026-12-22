# Windows Steam world recovery

This tool is for the Windows standalone game. It never reads Steam credentials. It inspects the Windows user's local PlayerPrefs. Use the same Windows account that hosted the world. Close all copies of the game first.

## Inspect only

Run from the project root with Python 3.10 or newer.

```powershell
python -B ArtSource/Recovery/expedition.py --slot 1
python -B ArtSource/Recovery/expedition.py --source 1 --slot 1
python -B ArtSource/Recovery/expedition.py --source 2 --slot 1
```

The first command reads the current 2 Idiots product namespace. Sources 1 and 2 inspect the older DefaultCompany names. Slots 1, 2 and 3 map to internal keys 0, 101 and 102. Check the seed, balance, catch XP, suit, journal and equipment. Empty inventory slots can contain a stale item ID. Only positive quantities count.

## Unassigned hosts only

A returning guest's authenticated relay ID is already in the guest profile key. A legacy host has only the steam.host key. Confirm the original host's SteamID64 with the owner. Never infer it from a nickname or automatically assign whoever signs in first.

Only for an **unassigned** original world, add `--host CONFIRMED_STEAMID64 --seed VERIFIED_SEED --apply` to the matching inspection command. This writes a timestamped registry export under the user's BTS-SaveBackups folder before staging a new generation. The migrated host inventory remains in the generation's host inventory slot guarded by the owner ID. The operation refuses existing generation pointers, conflicting IDs, partial worlds, unidentified profiles and populated cross-product destinations. It verifies staged values before adding the pointer and reads back the resulting namespace afterward.

If a generation or owner already exists, use the game's Continue option. Never rerun a recovery on an active generation. For a legacy save that lacks a seed or individual identities, keep the backup and investigate the source version separately. Never import old registry exports over a newer world.
