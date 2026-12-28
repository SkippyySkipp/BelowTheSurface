# Meridian rehearsal desk

Open [Rehearse.html](Rehearse.html) directly in a current desktop browser. You can copy that one file to an offline recording computer. It carries the script, stage directions and cue timings. It carries no audio.

## Run a scene

1. Pick Dad or Son and a chapter, or leave both roles visible. Search by words or cue ID. The radio and ship log filters isolate the calls and optional fragments.
2. Read the line above the large text for context. Turn on **Previous line** to include that cue in playback, even if the role filter hides it. Turn on **2 s lead** for a countdown.
3. Press **Rehearse** to run the edit clock. Without a loaded clip, read the words aloud. The desk has no microphone access. **Keep going** advances through the filtered list. With an individual role selected, this lets you rehearse just that part and hear the other speaker leading in.
4. Use **←** and **→** to change lines. Press **Space** with the page focused to start or stop. Switching tabs stops playback. Each take must finish before the end of its own edit window.

## Compare recordings

Keep unedited masters, permission records, performer details and all alternates in private storage outside the project. Use a separate private folder for copies trimmed to the game windows. Never put an actor's name in a take filename.

Select **Load WAVs** or drag a batch of individual files onto the desk. Use the filenames on the current [recording manifest](Recording.csv). For the first cue these would be

| File | Handling |
| --- | --- |
| `MER_intro_DAD_knot_en.wav` | Audition only. Load game deliveries from `Assets/BelowTheSurface/Resources/LastSignal/Performances` when available. |
| `MER_intro_DAD_knot_en_take01.wav` | First private human take |
| `MER_intro_DAD_knot_en_take02.wav` | Second private human take |

- Use dry mono 48 kHz 24-bit PCM WAV for human takes. The desk checks length, format, clipping and signal before playback. It flags possible edge clicks, DC offset and low headroom. Review smaller batches if memory runs low.
- Each waveform spans the full cue window. Press **Hear** on different takes to compare them. **Select** one to use it in a rehearsal. A loaded game preview plays when there is no valid selection. The game and generated previews always remain audition-only.
- **Start delay** adds silence at the beginning, in seconds to three decimal places. A delay that would overrun the window blocks approval. Stop and re-edit a private copy if needed. The desk leaves every WAV unchanged.
- **Pickup** records a reason for a new pass and removes that cue from the handoff. Use **Save pickups** for a private text sheet with the exact line, prior cue, direction, timing, revision and reason. Select **None** when ready to review a replacement.

## Prepare the human handoff

1. Select an authorized human take and set its delay. Use **Hear** to listen through the entire selected take. Rehearsal playback does not count. Check timing, pronunciation, emotional intent, noise and dynamics. Verify permission separately, including any required guardian arrangements.
2. Confirm both statements only if they are true. Files never earn approval automatically. Replacing, deselecting or changing the offset clears the decision. A pickup also clears it.
3. Choose **Review export**. Verify every listed cue, including ones hidden by filters. Save **approved.json** alongside the private WAVs in a fresh private folder. This browser download contains cue and take identifiers, approvals, edit timing, mix, text revision and a SHA-256 fingerprint of each original WAV. Do not commit the review file.
4. Follow the [human import instructions](README.md). Check the radio and recorder mixes and subtitle timing again in Unity. The desktop desk plays the supplied audio dry.

A fingerprint can catch exact reuse of a game recording already known to the desk or loaded alongside a take. It cannot prove a voice's origin or licensing. Never rename generated audio as a human take. Keep consent records and listening decisions independent of any technical checks.

The desk uses only this tab's memory. Downloads stay wherever your browser saves them. Check that location before starting. Export before closing or reloading. After a script or recording edit, load the new files and repeat the review.

## Refresh after edits

From the repository root, regenerate the embedded script and current game recording fingerprints after the game catalog has been updated. The second command checks for drift. The last runs the workflow tests, including offline browser checks if Python Playwright and Chromium are already installed.

```powershell
python -B ArtSource/LastSignal/rehearse.py --refresh
python -B ArtSource/LastSignal/rehearse.py
python -B ArtSource/LastSignal/test_rehearse.py -v
```

The refresh changes only the cue data in `Session/Rehearse.html`. Copy the refreshed desk to the recording computer before rehearing affected lines.
