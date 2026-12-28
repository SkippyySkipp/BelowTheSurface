"""Keep a single material sample across all faces of each joined component.

Blender may enumerate mesh edges in a different order between runs. Use the
lowest vertex as the stable component ID. For the reviewed models remember
the sample already used in their editable sources. Newly added components
use their own ID. Rebuild the small reference table in a clean Blender
process only when deliberately accepting a new grain layout.
"""
import json
from pathlib import Path

TABLE=Path(__file__).with_name("SurfaceGrain.json")
SOURCES=("Draft","Optics","Leadline","Supper","Wardrobe","Soundings","Morrow")
STEP=.6180339887

def components(mesh):
    parent=list(range(len(mesh.vertices)))
    def find(i):
        while parent[i]!=i:
            parent[i]=parent[parent[i]]
            i=parent[i]
        return i
    for edge in mesh.edges:
        a,b=edge.vertices
        a,b=find(a),find(b)
        if a!=b:
            parent[max(a,b)]=min(a,b)
    return [find(i) for i in range(len(parent))]

def read():
    return {mesh:{int(k):v for k,v in seeds.items()}
            for mesh,seeds in json.loads(TABLE.read_text(encoding="utf8")).items()}

def layout(mesh,table):
    roots=components(mesh)
    chosen=table.get(mesh.name,{})
    # A topology edit can split one old component into two. Do not pull a
    # stored sample from a vertex now belonging to a different component.
    valid={k:i for k,i in chosen.items() if i<len(roots) and roots[i]==k}
    return [valid.get(root,root)*STEP%1 for root in roots]

def capture():
    import bpy
    from struct import pack
    result={}
    for file in SOURCES:
        bpy.ops.wm.open_mainfile(filepath=str(TABLE.with_name(file+".blend")),load_ui=False,use_scripts=False)
        for mesh in bpy.data.meshes:
            if not mesh.name.startswith("Marine") or not mesh.uv_layers.get("Surface"):continue
            roots=components(mesh)
            lookup={(root,pack('f',(i*STEP)%1)):i for i,root in enumerate(roots)}
            surface=mesh.uv_layers["Surface"].data
            seeds={}
            for f in mesh.polygons:
                root=roots[f.vertices[0]]
                sample=lookup[root,pack('f',surface[f.loop_start].uv.y)]
                if sample!=root:
                    assert seeds.setdefault(root,sample)==sample
            if seeds:result[mesh.name]=seeds
    lines=[json.dumps(key)+": "+json.dumps(result[key],sort_keys=True) for key in sorted(result)]
    TABLE.write_text("{\n  "+",\n  ".join(lines)+"\n}\n",encoding="utf8")
    print("CAPTURED",len(result),"meshes",sum(len(d) for d in result.values()),"samples")

if __name__=="__main__":
    capture()
