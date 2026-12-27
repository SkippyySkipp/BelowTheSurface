"""Bind the film script to the live expedition and extract its dive props."""
from pathlib import Path
import json
import struct

root = Path("Assets/BelowTheSurface/Resources/LastSignal")
calls = [
    "Meridian calling. Does anybody hear me? My little red beacon's still out there. Find it.",
    "I left the recorder in the wreck. Look for the broken bow. The light's still on.",
    "Something just lit up beneath me. When I shut off my lamp... it kept my shadow.",
    "If you can hear this, send a pulse through the relay. I'll be listening.",
    "Kiddo? That's your light, isn't it? I'm right here. Open the hatch.",
    "You still tie that knot backwards? Good. That's how I knew it was you."
]
sites = [
    (4, "Red beacon", "Recover beacon", "Find the red distress beacon."),
    (19, "Meridian wreck", "Salvage recorder", "Find the recorder in the broken bow."),
    (28, "The light below", "Scan the light", "Dive to the light and scan its source."),
    (34, "Deep relay", "Send a pulse", "Find the relay and call your father."),
    (38, "Last chamber", "Open the hatch", "Find the chamber and open the hatch.")
]
clues = [
    [
        [
            "Hull tag",
            "MERIDIAN, port side. The torn eyelet still holds a strip of red cable."
        ],
        [
            "Distress log",
            "Dad cut the beacon loose before the ship went down. Follow the red flash."
        ]
    ],
    [
        [
            "Cargo manifest",
            "One sealed voice recorder. Dad crossed out the bridge and wrote BOW."
        ],
        [
            "Deck log",
            "The bow broke away first. Look for the amber lamp on the rail."
        ]
    ],
    [
        [
            "Lamp cell",
            "The cell is empty. Whatever made that light, it wasn't Dad's torch."
        ],
        [
            "Survey trace",
            "The light pulses in time with a heartbeat. Scan the ring at its center."
        ]
    ],
    [
        [
            "Sonar strip",
            "Two short echoes and one long. The same knock Dad used on my door."
        ],
        [
            "Return signal",
            "The echoes came back before they were sent. Send our knock through the relay."
        ]
    ],
    [
        [
            "Pressure seal",
            "Breathable air on the other side. Someone replaced this seal yesterday."
        ],
        [
            "Hatch code",
            "The code is the date we launched our first boat. The lock is still listening."
        ]
    ]
]
logs = [
    (3, "Test, one, two. Still got that practice rope, kiddo? Keep it close."),
    (5, "If the red beacon reaches the surface, leave it there. It's my way back."),
    (7, "Port engine gone. The bow is pointing down. I tied the recorder to the rail."),
    (9, "The engine's dead. Something below us is still turning the propeller."),
    (11, "I can hear the bell from the harbor. We're too far out for that."),
    (13, "I counted the chimes. It struck thirteen. Our bell only rings twice."),
    (15, "I tapped our old code on the hull. Two short, one long. Something tapped back."),
    (17, "The hull split. Follow the amber lamp. The tape should still be dry."),
    (20, "I erased tomorrow's message. It's back on the tape."),
    (22, "My lamp died an hour ago. I can still see my hands."),
    (25, "A ring of light. It follows my breathing. When I hold my breath, it stops."),
    (27, "There's a handprint on the other side of the light. It fits my glove."),
    (29, "The ring carried the sound of a door closing. Our kitchen door."),
    (31, "The relay takes sound. Try our old knock. Two short, one long."),
    (33, "I can hear footsteps on the stairs. I'm going to try the knock again."),
    (36, "I've tied your practice knot to the inside handle. I wish I could see you again.")
]


# (running seconds, original animation seconds). Cut between camera angles,
# keeping the actors, water and recorded performance at their original speed.
# The last caption in each chapter points to the next real dive site.
edits = {
    "intro": (87, [(0, 6), (7, 25), (36, 55), (46, 67), (54, 78),
                   (61, 85), (68, 115), (80, 135)], [
        (2, 5.9, "Father", "MER_intro_DAD_knot", "Remember the first knot I taught you?"),
        (6, 8, "Son", "MER_intro_SON_wrong", "I did it wrong."),
        (8, 12.7, "Father", "MER_intro_DAD_backwards", "You tied it backwards. I still use it."),
        (13, 15, "Son", "MER_intro_SON_really", "You do?"),
        (15, 18.5, "Father", "MER_intro_DAD_beacon", "See that red light out there?"),
        (19, 21.5, "Son", "MER_intro_SON_lost", "What if I get lost?"),
        (22, 29, "Father", "MER_intro_DAD_lost", "If I ever get lost, that's how you'll find me."),
        (29, 35, "Father", "MER_intro_DAD_turn", "You can always ask me to turn back."),
        (37, 45, "Father", "MER_intro_DAD_letter", "If you're reading this, I never made it home."),
        (46, 53, "Father", "MER_intro_DAD_light", "I followed a light below the seabed."),
        (54, 61, "Father", "MER_intro_DAD_dawn", "I thought I'd be back before you woke up."),
        (61, 68, "Father", "MER_intro_DAD_frequency", "Now it's calling me on our old frequency."),
        (69, 78, "Father", "MER_intro_DAD_promise", "Whatever you find out there, promise me you'll come home, kiddo."),
        (80, 87, "Expedition", sites[0][3]),
    ]),
    "signal": (46, [(0, 12), (6, 18), (13, 31), (20, 43),
                    (27, 60), (35, 74), (39, 80)], [
        (2, 8, "Meridian", "MER_signal_DAD_mayday", "Mayday. This is the Meridian."),
        (8, 14, "Father", "MER_signal_DAD_hear", "Can anyone hear me?"),
        (15, 22, "Father", "MER_signal_DAD_gauge", "The depth gauge says we're on the bottom."),
        (22, 30, "Father", "MER_signal_DAD_shadow", "I can see the ship's shadow falling away below us."),
        (30.5, 38, "Father", "MER_signal_DAD_seal", "I'm sealing the recorder in the bow. Look for the amber lamp."),
        (39, 46, "Expedition", sites[1][3]),
    ]),
    "wreckage": (50, [(0, 6), (8, 17), (16, 37), (23, 52),
                      (31, 68), (37, 83), (43, 105)], [
        (2, 9, "Father", "MER_wreckage_DAD_tape", "Day nineteen. I played the spare tape."),
        (9, 16, "Father", "MER_wreckage_DAD_tomorrow", "There's a recording on it dated tomorrow."),
        (17, 22, "Father", "MER_wreckage_DAD_listen", "It's my voice. Listen."),
        (23, 30, "Recorder", "MER_wreckage_DAD_order", "Leave the ship. Take the suit. Follow the light."),
        (31, 36.5, "Father", "MER_wreckage_DAD_impossible", "I haven't recorded that yet."),
        (37, 43, "Father", "MER_wreckage_DAD_hull", "There it is. Right under the hull."),
        (43, 50, "Expedition", sites[2][3]),
    ]),
    "beyond_science": (46, [(0, 5), (7, 18), (14, 25), (21, 50),
                            (29, 65), (35, 83), (39, 95)], [
        (2, 8, "Father", "MER_beyond_science_DAD_ring", "Someone built this ring."),
        (9, 15, "Father", "MER_beyond_science_DAD_glass", "I tapped the glass. Two short, one long."),
        (15, 20, "Father", "MER_beyond_science_DAD_door", "The same way I used to knock on your door."),
        (20.3, 22, "Son", "MER_beyond_science_SON_knock", "That's Dad."),
        (23, 30, "Father", "MER_beyond_science_DAD_heartbeat", "A second heartbeat came through my glove."),
        (31, 38, "Father", "MER_beyond_science_DAD_relay", "Try our knock at the relay. I'll know it's you."),
        (39, 46, "Expedition", sites[3][3]),
    ]),
    "truth": (48, [(0, 6), (6, 18), (13, 42), (20, 56),
                   (28, 70), (35, 82), (41, 105)], [
        (2, 9, "Father", "MER_truth_DAD_knock", "Hello? I heard our knock through the wall."),
        (9, 17, "Father", "MER_truth_DAD_air", "There's air in here. I've been living in the chamber."),
        (18, 22.3, "Father", "MER_truth_DAD_transmitter", "Wait. That's our old transmitter. Kiddo?"),
        (22.7, 25, "Son", "MER_truth_SON_radio", "Dad? Can you hear me?"),
        (26, 33, "Father", "MER_truth_DAD_nights", "I've been listening for you every night."),
        (33, 40, "Father", "MER_truth_DAD_hatch", "I can't get the hatch open from this side."),
        (41, 48, "Expedition", sites[4][3]),
    ]),
    "finale": (123, [(0, 11), (7, 28), (14, 35), (40, 67), (68, 96),
                     (76, 115), (86, 125), (96, 158), (113, 175), (118, 185)], [
        (2, 8, "Father", "MER_finale_DAD_lock", "I heard the lock turn."),
        (9, 15, "Father", "MER_finale_DAD_please", "Please let it be you."),
        (16, 22, "Father", "MER_finale_DAD_light", "I can see your light."),
        (23, 28, "Father", "MER_finale_DAD_found", "It's you."),
        (30, 37.1, "Father", "MER_finale_DAD_knot", calls[-1]),
        (37.4, 40, "Son", "MER_finale_SON_knot", "You said it was fine."),
        (41, 49, "Father", "MER_finale_DAD_again", "I thought I'd never see you again."),
        (50, 57, "Father", "MER_finale_DAD_sorry", "I'm sorry I kept you waiting."),
        (58, 66, "Father", "MER_finale_DAD_proud", "Look how far you've come. I'm proud of you."),
        (68, 75, "Father", "MER_finale_DAD_bottom", "I was looking for the bottom of our ocean."),
        (76, 84, "Father", "MER_finale_DAD_reef", "Look through the ring. See that reef?"),
        (86, 94, "Father", "MER_finale_DAD_passage", "Every passage opens into another sea."),
        (96, 101, "Father", "MER_finale_DAD_wait", "The rest can wait."),
        (101, 107, "Father", "MER_finale_DAD_home", "Let's go home together."),
        (107, 110.4, "Father", "MER_finale_DAD_dive", "Then... one more dive?"),
        (110.6, 112, "Son", "MER_finale_SON_one", "Just one."),
        (113, 118, "", "The end of one journey."),
        (118, 123, "Expedition", "Continue the endless expedition."),
    ]),
}


edits["regatta"] = (32, [(0, 0)], [
    (1.6, 4.3, "Son", "MER_regatta_SON_red", "The red one's yours."),
    (5.0, 8.2, "Father", "MER_regatta_DAD_race", "Hang on. You gave me the slow one."),
    (8.6, 12.2, "Son", "MER_regatta_SON_stops", "It stops when it gets to the edge."),
    (13.2, 15.7, "Father", "MER_regatta_DAD_wait", "What's it waiting for?"),
    (17.1, 19.4, "Son", "MER_regatta_SON_me", "Me."),
    (23.1, 27.7, "Father", "MER_regatta_DAD_both", "All right. Both of us, then."),
])


def bind(scenes):
    if len(scenes)==6:
        scenes.append(dict(id="regatta", tier=1, site="The far edge"))
    assert [scene["id"] for scene in scenes] == list(edits)
    for scene in scenes:
        duration, cuts, lines = edits[scene["id"]]
        scene["duration"] = duration
        scene["shots"] = [dict(at=start, source=source) for start, source in cuts]
        scene["cues"] = [dict(at=a, until=b, speaker=s, text=t, **({"voice": key[0]} if key else {}))
                         for a, b, s, *key, t in lines]
    for i, (tier, site, action, _) in enumerate(sites, 1):
        scenes[i].update(tier=tier, site=site, action=action, transmission=calls[i-1])
        scenes[i]["clues"] = [dict(name=n, text=s) for n, s in clues[i-1]]
    return dict(scenes=scenes, fragments=[dict(tier=t, text=s) for t, s in logs])


if __name__ == "__main__":
    props = {b"Beacon", b"Supply", b"Takeup", b"Instrument", b"Wreck", b"Salvage",
             b"Gate", b"Iris", b"Vault", b"Atlas"}
    with (root/"Meridian.bytes").open("rb") as source, (root/"Frequency/Sites.bytes").open("wb") as target:
        while line := source.readline():
            header = source.read(8)
            count, indices = struct.unpack("<ii", header)
            block = source.read(32*count + 4*indices)
            if line.split(b"|")[0] in props:
                target.write(line + header + block)
