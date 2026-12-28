"""Blender 5.3, factory startup. Set BTS_STAGE to an empty export directory."""
import os
import importlib.util
import sys
from pathlib import Path
from math import sin, cos, tau
import bpy
import bmesh
from mathutils import Vector

# Keep a single UV convention and one shared normal-mapped gear material.
spec=importlib.util.spec_from_file_location('gear',Path(__file__).with_name('build.py'))
g=importlib.util.module_from_spec(spec)
# Do not write Blender's bytecode cache alongside the editable art.
previous=sys.dont_write_bytecode
try:
    sys.dont_write_bytecode=True
    spec.loader.exec_module(g)
finally:
    sys.dont_write_bytecode=previous
g.gear=Path(os.environ['BTS_STAGE']).resolve()
g.gear.mkdir(parents=True,exist_ok=True)
g.trim=g.brass
X,Y,Z=g.X,g.Y,g.Z

def collar(z,r,t,tile):
    g.tube([Vector((r*cos(i*tau/40),r*sin(i*tau/40),z)) for i in range(40)],Z,t,tile,6,True)

def bottle():
    path=[(3,33),(5,38),(9,41),(16,43),(27,43.5),(161,43.5),(173,43),
          (180,41.7),(187,38.8),(194,33.8),(199,27.5),(203,21),(204,16)]
    start=len(g.pts)
    sides=40
    for i,(z,r) in enumerate(path):
        for j in range(sides):
            a=tau*j/sides
            g.pts.append(Vector((r*cos(a),r*sin(a),z)))
        if not i:continue
        for j in range(sides):
            k=(j+1)%sides
            b=start+(i-1)*sides
            u=(j%4)/4
            top,bottom=1-(z-3)/201,1-(path[i-1][0]-3)/201
            g.face((b+j,b+k,b+k+sides,b+j+sides),g.ocean,[(u,bottom),(u+.25,bottom),(u+.25,top),(u,top)])
    g.caps(start,start+(len(path)-1)*sides,sides,g.ocean,
           [(.5+.44*cos(tau*i/sides),.5+.44*sin(tau*i/sides)) for i in range(sides)])
    # Rubber boot, leather straps, inset buckles and the brass dial shield.
    g.disc((0,0,10),Z,47,20,g.seal,36,4)
    for z in (6,14):collar(z,46.6,1.4,g.navy)
    for z in (41,157):
        g.disc((0,0,z),Z,45.5,16,g.hide,40,2)
        for offset in (-7,7):collar(z+offset,45.4,1.05,g.bronze)
        g.panel((0,-45,z),(26,19,5),g.brass,4,1.2)
        g.panel((0,-48,z),(17,12,2),g.seal,2,.7)
        g.panel((0,-49,z),(4,11,2),g.gold,1,.45)
        for side in (-1,1):g.disc((side*10.4,-47.3,z),Y,1.55,2,g.silver,8,.4)
    g.disc((0,0,177),Z,43.1,8,g.ivory,40,1.3)
    collar(172,42.6,1.4,g.brass)
    collar(181,41.2,1.3,g.brass)
    # Recessed crest. The finial and valve above this badge are the aim landmarks.
    g.disc((0,-41.8,99),Y,20,6.6,g.bronze,32,1.5)
    g.disc((0,-45,99),Y,17.8,3.1,g.navy,32,1)
    g.ring((0,-46.5,99),16.7,1.32,g.brass,32)
    for i in range(8):
        a=i*tau/8
        axis=X*cos(a)+Z*sin(a)
        v=Vector((0,-47,99))
        g.tube([v,v+axis*(12 if i%2==0 else 7)],Y,1.41 if i%2==0 else 1,g.ivory if i%2==0 else g.brass,6)
    g.disc((0,-48,99),Y,4.2,3,g.mint,12,.7)
    # Continuous throat, relief valve, gauge stem and protective bezel.
    g.disc((0,0,205),Z,19,9,g.bronze,28,2)
    g.disc((0,0,215),Z,14,15,g.brass,10,1.4)
    g.disc((0,0,228),Z,13,20,g.bronze,24,2)
    g.disc((0,0,231),X,10,61,g.brass,16,1.3)
    for x in (-28,26):
        g.disc((x,0,231),X,12,9,g.bronze,8,1.3)
    g.disc((-35,0,231),X,8.6,9,g.seal,22)
    g.disc((-40,0,231),X,10,6,g.silver,24)
    g.disc((-43,0,231),X,5.9,1.2,g.navy,20,.4)
    g.disc((0,0,245),Z,6.2,18,g.silver,16)
    g.disc((0,0,257),Z,17,11,g.oxblood,20,2)
    for i in range(10):
        a=tau*i/10
        g.disc((16*cos(a),16*sin(a),257),Z,3.55,10.7,g.red,9,1.4)
    g.disc((0,0,264),Z,6,6,g.brass,8)
    g.disc((0,-13,231),Y,7,22,g.brass,16)
    gauge=Vector((0,-29,231))
    g.gauge(gauge,22)
    g.ring(gauge-Y*6.3,20,2.35,g.gold,40)
    g.ring(gauge-Y*7,16.9,.85,g.ivory,32)
    for i in range(8):
        a=(i+.5)*3.14159*1.4/8-.62
        axis=X*cos(a)+Z*sin(a)
        g.tube([gauge-Y*8+axis*13,gauge-Y*8+axis*15],Y,.52,g.ivory,5)
    # Restrained copper pipe around the shoulder, with two socket rings.
    g.tube([(27,0,231),(37,0,231),(43,0,229),(46,0,224),(46,0,209),
            (44,0,203),(39,0,197),(32,0,192)],Y,4.15,g.bronze,12)
    for z in (208,222):g.disc((46,0,z),Z,5,4,g.brass,12,.9)

bottle()
obj=g.finish('AirReserve')
obj.name='AirReserve'
bm=bmesh.new()
bm.from_mesh(obj.data)
bm.normal_update()
for face in bm.faces:face.smooth=True
for edge in bm.edges:edge.smooth=edge.calc_face_angle(0)<.62
bm.to_mesh(obj.data)
bm.free()
g.export(obj)
g.studio()
g.scene.cycles.samples=24
g.scene.render.resolution_x=g.scene.render.resolution_y=512
g.render_icon(obj,(.54,-1,.392),.39)
