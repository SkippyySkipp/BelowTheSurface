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
        (2, 8, "Father", "Remember the first knot I taught you?"),
        (8, 15, "Father", "You tied it backwards. I still use it."),
        (15, 21.5, "Father", "See that red light out there?"),
        (22, 29, "Father", "If I ever get lost, that's how you'll find me."),
        (29, 35, "Father", "You can always ask me to turn back."),
        (37, 45, "Father", "If you're reading this, I never made it home."),
        (46, 53, "Father", "I followed a light below the seabed."),
        (54, 61, "Father", "I thought I'd be back before you woke up."),
        (61, 68, "Father", "Now it's calling me on our old frequency."),
        (69, 78, "Father", "Whatever you find out there, promise me you'll come home, kiddo."),
        (80, 87, "Expedition", sites[0][3]),
    ]),
    "signal": (46, [(0, 12), (6, 18), (13, 31), (20, 43),
                    (27, 60), (35, 74), (39, 80)], [
        (2, 8, "Meridian", "Mayday. This is the Meridian."),
        (8, 14, "Father", "Can anyone hear me?"),
        (15, 22, "Father", "The depth gauge says we're on the bottom."),
        (22, 30, "Father", "I can see the ship's shadow falling away below us."),
        (30.5, 38, "Father", "I'm sealing the recorder in the bow. Look for the amber lamp."),
        (39, 46, "Expedition", sites[1][3]),
    ]),
    "wreckage": (50, [(0, 6), (8, 17), (16, 37), (23, 52),
                      (31, 68), (37, 83), (43, 105)], [
        (2, 9, "Father", "Day nineteen. I played the spare tape."),
        (9, 16, "Father", "There's a recording on it dated tomorrow."),
        (17, 22, "Father", "It's my voice. Listen."),
        (23, 30, "Recorder", "Leave the ship. Take the suit. Follow the light."),
        (31, 36.5, "Father", "I haven't recorded that yet."),
        (37, 43, "Father", "There it is. Right under the hull."),
        (43, 50, "Expedition", sites[2][3]),
    ]),
    "beyond_science": (46, [(0, 5), (7, 18), (14, 25), (21, 50),
                            (29, 65), (35, 83), (39, 95)], [
        (2, 8, "Father", "Someone built this ring."),
        (9, 15, "Father", "I tapped the glass. Two short, one long."),
        (15, 22, "Father", "The same way I used to knock on your door."),
        (23, 30, "Father", "A second heartbeat came through my glove."),
        (31, 38, "Father", "Try our knock at the relay. I'll know it's you."),
        (39, 46, "Expedition", sites[3][3]),
    ]),
    "truth": (48, [(0, 6), (6, 18), (13, 42), (20, 56),
                   (28, 70), (35, 82), (41, 105)], [
        (2, 9, "Father", "Hello? I heard our knock through the wall."),
        (9, 17, "Father", "There's air in here. I've been living in the chamber."),
        (18, 25, "Father", "Wait. That's our old transmitter. Kiddo?"),
        (26, 33, "Father", "I've been listening for you every night."),
        (33, 40, "Father", "I can't get the hatch open from this side."),
        (41, 48, "Expedition", sites[4][3]),
    ]),
    "finale": (123, [(0, 11), (7, 28), (14, 35), (40, 67), (68, 96),
                     (76, 115), (86, 125), (96, 158), (113, 175), (118, 185)], [
        (2, 8, "Father", "I heard the lock turn."),
        (9, 15, "Father", "Please let it be you."),
        (16, 22, "Father", "I can see your light."),
        (23, 28, "Father", "It's you."),
        (30, 40, "Father", calls[-1]),
        (41, 49, "Father", "I thought I'd never see you again."),
        (50, 57, "Father", "I'm sorry I kept you waiting."),
        (58, 66, "Father", "Look how far you've come. I'm proud of you."),
        (68, 75, "Father", "I was looking for the bottom of our ocean."),
        (76, 84, "Father", "Look through the ring. See that reef?"),
        (86, 94, "Father", "Every passage opens into another sea."),
        (96, 101, "Father", "The rest can wait."),
        (101, 107, "Father", "Let's go home together."),
        (107, 112, "Father", "Then... one more dive?"),
        (113, 118, "", "The end of one journey."),
        (118, 123, "Expedition", "Continue the endless expedition."),
    ]),
}


def bind(scenes):
    assert [scene["id"] for scene in scenes] == list(edits)
    for scene in scenes:
        duration, cuts, lines = edits[scene["id"]]
        scene["duration"] = duration
        scene["shots"] = [dict(at=start, source=source) for start, source in cuts]
        scene["cues"] = [dict(at=a, until=b, speaker=s, text=t) for a, b, s, t in lines]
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
