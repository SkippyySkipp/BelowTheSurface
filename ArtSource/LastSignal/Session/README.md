# Meridian recording handoff

[Dad](Dad.md) and [Son](Son.md) are the separate sides. [Rehearsal](Rehearsal.md) gives the running order. [Recording.csv](Recording.csv) has the exact text, the previous cue, physical setting, direction, speaker, mix, window in seconds, file stem and script revision. Check [Missing](Missing.md) for pickups.

## Before recording

- Cast consenting human performers cleared for the game and its distribution. Keep agreements, any required guardian approvals, actor details and unedited sessions in private storage outside this checkout. Do not record a player or import voice chat.
- Auditioned legacy material in Frequency includes five spoken radio calls and Call6 at the reunion. Those files do not establish human provenance or rights. They stay intact and silent. Squelch and KeyTap are effects.
- Read the preceding line to the actor. Give them a person to address and a physical action. Get a quiet, close pass and a second with a different intention. Avoid a trailer delivery. Let silence do some of the work. Record room tone and leave breath space.
- Capture dry mono 48 kHz 24-bit PCM WAV. Leave peaks below clipping. Keep an unprocessed master and all alternate takes. For each selection edit a separate file to fit inside its cue window including the offset. Use gentle cuts and fades, retain natural breaths, and match perceived level across characters. Leave the radio processing to the game.

## Review levels privately

From the repository root, run `python -B ArtSource/LastSignal/dialogue.py --review "D:/Private/Meridian"` on the dry selections before signing off. Use the exact cue stem and take number. This read-only check prints duration, sample peak and RMS for matching files. It flags possible edge clicks, low headroom and DC offset. An edge warning can also be a natural consonant. Listen before editing. Whole-file RMS includes pauses and is not a loudness target.

The importer preserves the exact 24-bit samples in a clean PCM container. Recorder notes, location, session labels, artwork and other extra WAV chunks stay out of the game. The cue digest covers the exported WAV. Keep the source and all private approvals separately.

## Approve and import

1. Listen through the exchange on headphones, a small speaker and in mono at low volume. Check pronunciation, performance, text, noise, dynamics, breaths, ending and timing. Request a pickup if it sounds forced or the line has to be rushed. Confirm clearance independently. Approval flags record this human decision.
2. Put the edited selection in a private folder outside the project. For the first Dad line the filename would be `MER_intro_DAD_knot_en_take01.wav`. Use the current CSV stem, underscore, take and two digits. Keep filenames free of performer names.
3. In that folder make `approved.json` with a JSON array of only the approved imports. Copy the current id, actor and revision from the sheet. This example shows the format for a future selection. No take has been approved by this example.

```json
[
  {
    "id": "MER_intro_DAD_knot",
    "actor": "Dad",
    "revision": "cc4c5d76d8ace02f",
    "take": "take01",
    "offset": 0.08,
    "humanCleared": true,
    "listeningApproved": true
  }
]
```

4. From the repository root run the commands below, replacing the folder with the private drop. The tool checks the sheet and selects only distribution WAVs. It builds 40 Hz jaw samples. A reviewed `jaw` array in the same record can replace those samples with the same count and values from 0 to 1. Previously approved unchanged cues are retained.

```powershell
python -B ArtSource/LastSignal/dialogue.py --approved "D:/Private/Meridian"
python -B ArtSource/LastSignal/dialogue.py --check
```

5. In Unity let the WAVs in `Assets/BelowTheSurface/Resources/LastSignal/Performances` import. Open **Below The Surface → Meridian recording booth**. Audition each selection again in its scene, radio or journal context. Check mouth timing at the beginning, pauses and final consonants. Compare subtitles at normal and instant speeds. Test low volume, muted dialogue, skip, pause, scene restart, late join and simultaneous crew chat. Leave unapproved lines as text.
6. Review the updated cue catalog, CSV, sides, missing report and selected WAVs with their Unity metadata. Never commit the private drop or contracts. If dialogue changes, update the source script and reapprove the affected revisions before import. A successful validator cannot establish human authorship or listening quality.
