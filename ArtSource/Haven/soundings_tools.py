"""Blender 5.2. World units in metres. Model in the local frame of a Unity mark.
The scene and its materials are editable. Nothing in this module modifies an open editor.
"""
import bpy, math, random, zlib
from math import *
from mathutils import Vector, Euler
from mathutils import noise as fields

def V(x,y,z):
    return Vector((x,y,z))

def rotate(p, rot):
    return Euler(tuple(radians(x) for x in rot),'ZXY').to_matrix() @ Vector(p)

def rgb(c):
    if isinstance(c,str):
        return tuple(i/255 for i in bytes.fromhex(c.strip('#')))
    return tuple(c)[:3]

def tint(c,t):
    return tuple(min(1, max(0,x*t)) for x in rgb(c))

def material(k):
    name=('Dune','Mica schist','Foliage','Fronds','Fittings','Phosphor','Jelly','Fumarole','Heartwood','Crystal')[k]
    mat=bpy.data.materials.get(name)
    if mat: return mat
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    def node(typ,x,y):
        n=nodes.new('ShaderNode'+typ)
        n.location=(x,y)
        return n
    p=nodes.get('Principled BSDF')
    p.location=(220,180)
    nodes.get('Material Output').location=(540,180)
    c=node('VertexColor',-860,250)
    c.layer_name='Pigment'
    tex=node('TexNoise',-515,-84)
    tex.inputs['Scale'].default_value=4 if k==1 else 7
    tex.inputs['Detail'].default_value=5
    tex.inputs['Roughness'].default_value=.68
    coord=node('TexCoord',-960,-146)
    vector=node('VectorMath',-744,-146)
    vector.operation='MULTIPLY'
    vector.inputs[1].default_value=(.31,.42,7.3) if k==8 else (1,1,2.2 if k==1 else 1)
    link(coord.outputs['Object'],vector.inputs[0])
    link(vector.outputs[0],tex.inputs['Vector'])
    bump=node('Bump',-65,-130)
    bump.inputs['Strength'].default_value=.38
    bump.inputs['Distance'].default_value=.061 if k==1 else .009
    link(tex.outputs['Fac'],bump.inputs['Height'])
    link(bump.outputs[0],p.inputs['Normal'])
    mix=node('MixRGB',-82,231)
    mix.blend_type='OVERLAY'
    mix.inputs[0].default_value=.58
    link(c.outputs['Color'],mix.inputs[1])
    link(tex.outputs['Fac'],mix.inputs[2])
    link(mix.outputs[0],p.inputs['Base Color'])
    p.inputs['Roughness'].default_value=(.87,.69,.62,.55,.43,.33,.24,.92,.58,.21)[k]
    p.inputs['Metallic'].default_value=.33 if k==4 else 0
    if k in (5,6,7):
        link(c.outputs[0],p.inputs['Emission Color'])
        p.inputs['Emission Strength'].default_value=1.35
    return mat

def mesh(name, verts, faces, color, kind=4, smooth=True, detail=0):
    geo=bpy.data.meshes.new(name)
    geo.from_pydata([(x,-z,y) for x,y,z in verts],[],faces)
    geo.update()
    geo.polygons.foreach_set('use_smooth',[smooth]*len(faces))
    geo.materials.append(material(kind))
    pig=geo.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='POINT')
    if isinstance(color,list) and len(color)==len(verts) and not isinstance(color[0],(float,int)):
        rgba=[q for c in color for q in (*rgb(c),1)]
    else:
        rgba=[*rgb(color),1]*len(verts)
    pig.data.foreach_set('color_srgb',rgba)
    val=geo.attributes.new(name='Relief',type='FLOAT',domain='POINT')
    val.data.foreach_set('value', detail if isinstance(detail,(tuple,list)) else [detail]*len(verts))
    ob=bpy.data.objects.new('GEO-'+name,geo)
    bpy.context.collection.objects.link(ob)
    ob['surface']=kind
    return ob

def axis_frame(axis,face=(0,1,0)):
    z=Vector(axis).normalized()
    x=Vector(face).cross(z)
    if x.length<.00001: x=z.orthogonal()
    x.normalize()
    return x,z.cross(x),z

def _block(name,p,basis,size,color,kind,bevel):
    x,y,z=(v*s*.5 for v,s in zip(basis,size))
    verts=[p+s*x+t*y+r*z for r in (-1,1) for s,t in ((-1,-1),(1,-1),(1,1),(-1,1))]
    faces=[[3,2,1,0],[4,5,6,7]]+[[i,(i+1)%4,4+(i+1)%4,i+4] for i in range(4)]
    ob=mesh(name,verts,faces,color,kind,smooth=False)
    if bevel>0:
        b=ob.modifiers.new('Dressed arris','BEVEL')
        b.width=min(bevel,min(size)*.34)
        b.segments=3 if b.width>.026 else 2
        b.harden_normals=True
        b.affect='EDGES'
    return ob

def box(name,pos,size,color,kind=8,bevel=.02,rot=(0,0,0)):
    basis=[rotate(n,rot) for n in ((1,0,0),(0,1,0),(0,0,1))]
    return _block(name,Vector(pos),basis,size,color,kind,bevel)

def bar(name,a,b,width,thick,color,kind=8,bevel=.02,face=(0,1,0)):
    a,b=Vector(a),Vector(b)
    return _block(name,(a+b)*.5,axis_frame(b-a,face),(width,thick,(b-a).length),color,kind,bevel)

def tube(name,points,radii,color,kind=4,sides=8,detail=0):
    pts=[Vector(p) for p in points]
    verts=[];faces=[]
    prev=(0,1,0)
    for j,p in enumerate(pts):
        x,y,z=axis_frame(pts[min(j+1,len(pts)-1)]-pts[max(j-1,0)],prev)
        prev=y
        r=radii[j] if isinstance(radii,(tuple,list)) else radii
        for i in range(sides):
            a=i*tau/sides
            verts.append(p+max(.00015,r)*(x*cos(a)+y*sin(a)))
            k=j*sides+i
            l=j*sides+(i+1)%sides
            if j: faces.append((k-sides,l-sides,l,k))
    faces.extend([tuple(reversed(range(sides))),tuple(range(len(verts)-sides,len(verts)))])
    if isinstance(detail,list) and len(detail)==len(pts): detail=[v for v in detail for _ in range(sides)]
    if isinstance(color,list) and len(color)==len(pts) and not isinstance(color[0],(float,int)):
        color=[c for c in color for _ in range(sides)]
    ob=mesh(name,verts,faces,color,kind,detail=detail)
    for cap in (-1,-2): ob.data.polygons[cap].use_smooth=False
    return ob

def rod(name,a,b,r,color,kind=4,r2=None,sides=10):
    return tube(name,[a,b],[r,r if r2 is None else r2],color,kind,sides)

def coil(name,center,axis,radius,tube,color,kind=4,steps=36,sides=8):
    x,y,z=axis_frame(axis)
    v=[];f=[]
    for i in range(steps):
        ray=x*cos(i*tau/steps)+y*sin(i*tau/steps)
        for j in range(sides):
            b=j*tau/sides
            v.append(Vector(center)+ray*(radius+tube*cos(b))+z*(tube*sin(b)))
            k=i*sides+j
            l=i*sides+(j+1)%sides
            f.append((k,(k+sides)%(steps*sides),(l+sides)%(steps*sides),l))
    return mesh(name,v,f,color,kind)

def sphere_grid(sides,rings,point):
    verts=[point(0,-1)]
    faces=[]
    for j in range(1,rings):
        for i in range(sides):
            a=i*tau/sides
            verts.append(point(a,2*j/rings-1))
            k=1+(j-1)*sides+i
            l=1+(j-1)*sides+(i+1)%sides
            if j==1: faces.append((0,k,l))
            else: faces.append((k-sides,k,l,l-sides))
            if j==rings-1: faces.append((k,(rings-1)*sides+1,l))
    verts.append(point(0,1))
    return verts,faces

def orb(name,pos,radii,color,kind=4,rot=(0,0,0),sides=16,rings=9,detail=0):
    def point(a,t):
        v=V(cos(a)*cos(t*pi/2)*radii[0],sin(t*pi/2)*radii[1],sin(a)*cos(t*pi/2)*radii[2])
        return Vector(pos)+rotate(v,rot)
    v,f=sphere_grid(sides,rings,point)
    return mesh(name,v,f,color,kind,detail=detail)

def stone(name,pos,radii,color=None,rot=(0,0,0),seed=None):
    """Fold a rounded slab against three discontinuous bedding planes."""
    rng=random.Random(seed if seed is not None else zlib.crc32(str(tuple(pos)).encode()))
    p=Vector(pos)
    radius=max(radii)
    sides,rings=(26,16) if radius>1.8 else (18,12) if radius>.6 else (11,7)
    colors=[]
    phase=rng.uniform(0,tau)
    tone=color or rng.choice(['626f79','707c7e','596671','808889','645e54','657173'])
    tilt=rng.uniform(-.44,.44)
    edge=rng.uniform(.62,.83)
    def point(a,t):
        def soften(v): return copysign(abs(v)**edge,v)
        a+=t*.11
        x,y,z=soften(cos(a)*cos(t*pi*.5)),soften(sin(t*pi*.5)),soften(sin(a)*cos(t*pi*.5))
        q=V(x+phase,y*.82,z-phase)
        n=fields.noise(q*1.9,noise_basis='PERLIN_ORIGINAL')
        chip=fields.noise(q*5,noise_basis='PERLIN_ORIGINAL')
        line=abs(sin(4.9*(y+tilt*x+.13*z+.09*n)+phase))
        split=max(0,1-4.5*line)**2
        r=1+.12*n+.052*chip+.047*sin(4*a+phase)-split*.072
        colors.append(tint(tone,(.80+.16*y+.14*n+.083*chip)*(1-.3*split)))
        return p+rotate(V((x*r+.145*y)*radii[0],(y+.108*n+.039*chip+.10*x)*radii[1],z*r*radii[2]),rot)
    v,f=sphere_grid(sides,rings,point)
    return mesh(name,v,f,colors,1,detail=phase)

def fir(name,pos,height,seed=1):
    rng=random.Random(seed)
    p=Vector(pos)
    h=height
    def trunk(t):
        return p+h*V(.038*t*t,.99*t,.013*sin(5*t))
    bark=rng.choice(('534033','594035','593829'))
    stem=tube(name+' | trunk',[trunk(t) for t in (-.18,.03,.29,.57,.75,1)],
              [h*r for r in (.047,.028,.021,.015,.009,.002)],bark,8,sides=12)
    for j in range(5):
        a=tau*j/5+seed
        ray=V(cos(a),0,sin(a))
        tube(name+' | root',[p+V(0,h*.07,0),p+ray*h*.054,p+ray*h*.12-V(0,h*.037,0)],
             [h*.023,h*.017,h*.003],bark,8,7)
    colors=[]; verts=[]; faces=[]; w=[]
    spruce=rng.choice(['35503a','325243','385748','485e34'])
    # Stagger boughs around the bole, then overlap forked sprays of needles.
    for i in range(53):
        t=.18+i/67
        a=i*2.39996+seed+rng.uniform(-.14,.14)
        ray=V(cos(a),0,sin(a))
        cross=V(-sin(a),0,cos(a))
        span=h*(.022+.263*(1-t)**.77)*rng.uniform(.79,1.11)
        lean=rng.uniform(-.13,.14)+.28*t
        def shoot(u,v):
            return trunk(t)+span*((ray+V(0,lean-.23*sin(pi*u),0))*u+v*cross)
        for j in range(5):
            side=(1 if j%2 else -1) if j!=4 else 0
            r=j*.151
            origin=shoot(r,0)
            tip=shoot(r+.51,side*(.32-.22*r))+V(0,span*rng.uniform(-.15,.02),0)
            shade=tint(spruce,rng.uniform(.85,1.2)*(.8+.39*t))
            k=len(verts)
            for step,width,rise in ((0,.046,.01),(.31,.16,.09),(.71,.127,.046),(.99,.013,.025)):
                centre=origin.lerp(tip,step)
                for u in (-1,0,1):
                    verts.append(centre+span*(u*width*cross+V(0,rise-abs(u)*width*.64,0)))
                    colors.append(tint(shade,.64+.55*step+.17*(u==0)))
                    w.append(t*.47+.3*step)
            for q in range(3):
                for s in range(2):
                    l=k+3*q+s
                    faces.append((l,l+1,l+4,l+3))
    mesh(name+' | needle fans',verts,faces,colors,2,detail=w)
    return stem

def tuft(name,pos,height,seed=1,eel=False):
    rng=random.Random(seed)
    verts=[];faces=[];colors=[];w=[]
    color=rng.choice(('216e57','4d8464','307369') if eel else ('536e34','697939','6a783a','42602e'))
    for i in range(18):
        a=i*2.399+seed
        ray=V(cos(a),0,sin(a))
        h=height*rng.uniform(.56,1.18)
        root=Vector(pos)+ray*h*rng.uniform(0,.21)
        k=len(verts)
        reach=rng.uniform(.13,.82)
        for j in range(6):
            t=j/5
            p=root+h*(V(0,t*(1-reach*t*.29)-.052,0)+ray*t*t*reach)
            width=.062*(.035+sin(.55+2.58*t)**2)
            for s in (-1,0,1):
                verts.append(p+h*width*(V(-sin(a+t),0,cos(a+t))*s+V(0,.34*(s==0),0)))
                colors.append(tint(color,.56+.61*t+.10*(s==0)))
                w.append(t)
            if j:
                for l in (k,k+1): faces.append((l,l+1,l+4,l+3))
                k+=3
    return mesh(name,verts,faces,colors,3 if eel else 2,detail=w)


def dock_lantern(centre,size=1):
    # Use the very same Saltglass dimensions as the wharf and lodge.
    from saltglass_lamp import saltglass
    def turn(o,rows,c):
        tube('Saltglass | casing',[o+V(0,h,0) for h,_ in rows],
             [r for _,r in rows],c,5 if c=='ffcd60' else 4,8)
    def rib(a,b,r,c,n): rod('Saltglass | cage',a,b,r,c,sides=n)
    def bail(p,x,y,r,c,n): coil('Saltglass | bail',p,(0,0,1),x.length,r,c,steps=n)
    saltglass(centre,size,V(1,0,0),V(0,0,1),V(0,1,0),
              turn,rib,bail,'925522','edb554','ffcd60')
