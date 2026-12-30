"""Read the authoritative game chart when generating the Blender shores."""
from pathlib import Path
import re

source=Path(__file__).resolve().parents[2]/'Assets/BelowTheSurface/Runtime/Ocean/PassageAtlas.cs'
entries=[tuple(map(int,row.split(','))) for row in re.findall(r'^            new\(([-0-9,]+)\),',source.read_text(),re.M)]
assert len(entries)==62 and all(entry[0]==index for index,entry in enumerate(entries))
RINGS=[[entry[1:] for entry in entries[start:end]] for start,end in
       ((0,10),(10,20),(20,30),(30,40),(40,50),(50,62))]
