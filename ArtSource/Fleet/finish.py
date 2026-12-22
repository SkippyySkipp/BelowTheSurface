"""Hull finish, with ambient occlusion stored on mesh corners for moving vessels."""
from mathutils.bvhtree import BVHTree
from mathutils import Vector
from math import cos, sin, sqrt
import bpy, bmesh

def finish(obs, level):
    # Split at planed edges, preserve highlights around rolled chines, rails and glass.
    points,faces=[],[]
    for ob in obs:
        m=ob.data
        bm=bmesh.new()
        bm.from_mesh(m)
        for e in bm.edges:
            e.smooth=e.calc_face_angle(3.14)<.77
        for f in bm.faces:f.smooth=True
        bm.to_mesh(m)
        bm.free()
        m.update()
        offset=len(points)
        points.extend(v.co.copy() for v in m.vertices)
        faces.extend([v+offset for v in p.vertices] for p in m.polygons)
    if level==2:return
    tree=BVHTree.FromPolygons(points,faces)
    count=12 if not level else 6
    fan=[]
    for i in range(count):
        t=sqrt((i+.5)/count)
        fan.append((cos(i*2.39996)*t,sin(i*2.39996)*t,sqrt(1-t*t)))
    for ob in obs:
        m=ob.data
        if ob.active_material.name.endswith('Lantern'):continue
        colors=m.color_attributes.new(name="Cove",type='BYTE_COLOR',domain='CORNER')
        cache={}
        data=[]
        vertices=[v.co.copy() for v in m.vertices]
        for l in m.loops:
            n=l.normal.copy()
            key=(l.vertex_index,*[round(a*9) for a in n])
            if key not in cache:
                p=vertices[l.vertex_index]+n*.009
                x=n.orthogonal().normalized()
                y=n.cross(x)
                ao=0
                for a,c,d in fan:
                    hit=tree.ray_cast(p,x*a+y*c+n*d,1.28)[3]
                    if hit is not None:ao+=1/(1+3*hit)
                cache[key]=max(.32,1-ao/count*.84)
            data.extend((cache[key],)*3+(1.,))
        colors.data.foreach_set("color",data)

def studio_finish(b):
    # Match enamel, brass and smoke glass to the game's UV-based surface selection.
    nodes=b.tree.nodes
    link=b.tree.links.new
    tex=b.bs.inputs[0].links[0].from_socket
    node=nodes.new
    def op(kind,a,c):
        k=node('ShaderNodeMath')
        k.operation=kind
        for i,s in enumerate((a,c)):
            if isinstance(s,(int,float)):k.inputs[i].default_value=s
            else:link(s,k.inputs[i])
        return k.outputs[0]
    uv=node('ShaderNodeTexCoord').outputs['UV']
    parts=node('ShaderNodeSeparateXYZ')
    link(uv,parts.inputs[0])
    u=op('MULTIPLY',parts.outputs[0],2048.)
    v=op('MULTIPLY',parts.outputs[1],2048.)
    ix=op('FLOOR',op('DIVIDE',op('SUBTRACT',u,1024.),256.),0)
    iy=op('FLOOR',op('DIVIDE',op('SUBTRACT',v,1344.),176.),0)
    slot=op('ADD',ix,op('MULTIPLY',iy,4))
    ok=op('MULTIPLY',op('GREATER_THAN',u,1024.),op('GREATER_THAN',v,1344.))
    metal=op('MULTIPLY',ok,op('LESS_THAN',slot,3.5))
    link(metal,b.bs.inputs['Metallic'])
    rough=op('SUBTRACT',.53,op('MULTIPLY',metal,.27))
    for i,col,r in [(3,(1,.57,.18,1),.24),(4,(.94,.83,.62,1),.42),(6,(.014,.42,.43,1),.43),(12,(.91,.94,1,1),.22),(13,(.009,.045,.094,1),.091),(14,(.008,.024,.055,1),.24)]:
        fac=op('MULTIPLY',ok,op('LESS_THAN',op('ABSOLUTE',op('SUBTRACT',slot,i),0),.1))
        mix=node('ShaderNodeMixRGB')
        link(fac,mix.inputs[0]);link(tex,mix.inputs[1]);mix.inputs[2].default_value=col
        tex=mix.outputs[0]
        rough=op('SUBTRACT',rough,op('MULTIPLY',fac,(.26 if i==3 else .53)-r))
    link(rough,b.bs.inputs['Roughness'])
    link(tex,b.bs.inputs[0])
    for i,n in enumerate(nodes):
        if n.type not in ('OUTPUT_MATERIAL','BSDF_PRINCIPLED'):n.location=(-2500+195*(i%11),900-258*(i//11))
