"""Bake the morphology library read by AbyssGarden. No external packages."""
from pathlib import Path
from random import Random
import struct

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/BelowTheSurface/Resources/AbyssGarden.bytes"
# Name, radial organs, crown tiers, height, span, basal and terminal pigments.
families = [
    ("Glass sponge", 6, 3, 3.9, 1.5, "255163", "87fbdd"),
    ("Organ pipe", 11, 5, 3.4, 1.7, "803349", "ff9774"),
    ("Black smoker", 7, 7, 8.5, 2.8, "242639", "ff7232"),
    ("Basket star", 9, 3, 2.1, 2.1, "764066", "ffd395"),
    ("Ice chimney", 5, 5, 6.8, 2.7, "203b6d", "91fee9"),
    ("Ghost ammonite", 5, 5, 2.8, 2.1, "55305c", "eac38f"),
    ("Spiral tusk", 4, 4, 5.5, 1.9, "474456", "e3efd0"),
    ("Coiled coral", 8, 6, 3.9, 2.1, "173649", "54fce7"),
    ("Rib fossil", 7, 4, 5.0, 3.0, "79494b", "f6d69c"),
    ("Thorn shell", 7, 6, 3.6, 2.4, "393249", "cb88fc"),
    ("Lantern fern", 9, 5, 4.1, 1.8, "0d564b", "fae579"),
    ("Veil willow", 8, 6, 6.1, 2.3, "443377", "fd82d3"),
    ("Sea pen", 6, 8, 4.8, 1.3, "1e5860", "f09ba4"),
    ("Copper fan", 7, 7, 3.2, 2.6, "983942", "ffac61"),
    ("Widow palm", 5, 6, 7.4, 2.2, "252242", "ab96ff"),
    ("Porcelain shelf", 5, 6, 2.8, 2.1, "2c6170", "f4edbf"),
    ("Sun ear", 4, 6, 2.2, 1.7, "af3e30", "ffe275"),
    ("Silver bonnet", 7, 4, 3.4, 1.6, "385187", "82ecff"),
    ("Bleeding cup", 6, 5, 2.7, 1.6, "4f1628", "ff5849"),
    ("Oyster terrace", 4, 7, 4.1, 1.9, "562d55", "ffe6d3"),
    ("Nacre lily", 10, 3, 2.9, 1.8, "2e4268", "b3ffd6"),
    ("Abyss iris", 7, 4, 4.8, 1.5, "272150", "af79fd"),
    ("Storm orchid", 8, 3, 3.4, 2.0, "19374f", "64c9ff"),
    ("Sunken rose", 9, 4, 2.6, 1.7, "572238", "ff7867"),
    ("Venus cage", 12, 3, 3.5, 2.0, "383c3b", "dfff84"),
]

def bake():
    data = bytearray()
    geom = set()
    for family, (_, count, tiers, height, span, base, tip) in enumerate(families):
        for specimen in range(2000):
            r = Random(family * 2000 + specimen + 844591)
            # Each record independently controls the 3D sweep and topology.
            angles = [r.randrange(256) for _ in range(8)]
            dims = struct.pack("<BBBBHH8B", family, r.randint(count-2,count+2),
                               r.randint(tiers-1,tiers+1), r.randint(4,10),
                               round(1000*height*r.uniform(.69,1.4)),
                               round(1000*span*r.uniform(.74,1.31)), *angles)
            assert dims not in geom
            geom.add(dims)
            data += dims
            for pigment in (base,tip):
                data += bytes(max(0,min(255,c+r.randrange(-21,22))) for c in bytes.fromhex(pigment))
            data += bytes((r.randint(25,148),r.randint(15,90)))
    assert len(geom)==50000 and len(data)==1200000
    OUT.write_bytes(data)
    print(len(geom),"morphologies in",len(families),"families,",len(data),"bytes")

if __name__=="__main__":
    bake()
