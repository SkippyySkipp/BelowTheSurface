"""Encode Unity's optional HousingCheck -houseTour raw RGB captures as H.264.
Usage: python ArtSource/Haven/encode_tour.py <scratch Unity project> [tier]
Needs PyAV and NumPy. No audio or synthetic frames are used.
"""
from pathlib import Path
import sys
import av
import numpy as np

def encode(source,tier):
    n=550 if tier==4 else 390
    name='House'+str(tier)
    path=source/(name+'.rgb')
    shape=(648,1152,3)
    length=648*1152*3
    if path.stat().st_size!=length*n:
        raise ValueError(f'Incomplete {path.name}')
    destination=Path(__file__).parent/'Review'/(name+'.mp4')
    with path.open('rb') as raw,av.open(str(destination),'w',options={'movflags':'+faststart'}) as output:
        video=output.add_stream('libx264',rate=24)
        video.width,video.height=1152,648
        video.pix_fmt='yuv420p'
        video.options={'crf':'17','preset':'fast'}
        for j in range(n):
            # Unity's first row is the bottom scanline.
            frame=av.VideoFrame.from_ndarray(np.frombuffer(raw.read(length),np.uint8).reshape(shape)[::-1],format='rgb24')
            for packet in video.encode(frame):output.mux(packet)
        for packet in video.encode():output.mux(packet)
    with av.open(str(destination)) as movie:
        count=sum(1 for _ in movie.decode(video=0))
        assert count==n
    print(destination.name,count,'frames',destination.stat().st_size,'bytes')

if __name__=='__main__':
    for i in ([int(sys.argv[2])] if len(sys.argv)>2 else [2,3,4]):
        encode(Path(sys.argv[1]),i)
