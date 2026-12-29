"""Render the same geometry and trim regions as the in-game vessel."""
import bpy
from mathutils import Vector as V

def portrait(b,name,obs,output,fast,detail=None):
    scene=b.scene
    scene.render.engine='CYCLES'
    scene.cycles.samples=5 if fast else 14
    scene.cycles.use_denoising=True
    scene.cycles.max_bounces=4
    scene.render.film_transparent=True
    scene.render.resolution_x,scene.render.resolution_y=(1056,640) if fast else (1440,864)
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGBA'
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.world=bpy.data.worlds.new('Open sky')
    scene.world.color=(.312,.412,.654)
    for p,energy,c,size in [((4,-4,10),1740,(1,.812,.623),7),((-4,3,8),1780,(1,.644,.355),6),((1,-9,4),833,(.444,.758,1),4),((6,6,4),762,(.895,.758,.614),4)]:
        lamp=bpy.data.lights.new('Softbox','AREA')
        lamp.energy=energy
        lamp.color=c
        lamp.shape='DISK'
        lamp.size=size
        ob=bpy.data.objects.new('Softbox',lamp)
        b.studio.objects.link(ob)
        ob.location=p
        ob.rotation_euler=(-V(p)+V((0,0,1.55))).to_track_quat('-Z','Y').to_euler()
    cam=bpy.data.objects.new('Shop view',bpy.data.cameras.new('Portrait'))
    b.studio.objects.link(cam)
    cam.data.type='ORTHO'
    scene.camera=cam
    def photo(file,v,focus=None,scale=None):
        q=(-V(v)).to_track_quat('-Z','Y')
        if focus is None:
            pts=[q.inverted()@v.co for ob in obs for v in ob.data.vertices]
            lo=V(tuple(min(p[i] for p in pts) for i in range(3)))
            hi=V(tuple(max(p[i] for p in pts) for i in range(3)))
            focus=q@((lo+hi)/2)
            scale=max((hi-lo).x,(hi-lo).y*1.667)*1.087
        cam.location=V(focus)+q@V((0,0,39))
        cam.rotation_euler=q.to_euler()
        cam.data.ortho_scale=scale
        scene.render.filepath=str(output/file)
        bpy.ops.render.render(write_still=True)
    if detail:
        photo(name+'Deck.png',(1,-.2,2.7))
        photo(name+'PortRail.png',(-1,-.39,.23),detail,2.57)
    photo(name+('Trial.png' if fast else 'View.png'),(1,-.525,.352))


def rigging(b,game,w):
    # Preview the live prefab fittings without baking duplicate winches into the FBX.
    directory=game/'Models/Boats/Tidefin/Anchor'
    mat,bs,tree=b.mat('Fittings reference')
    img=tree.nodes.new('ShaderNodeTexImage')
    img.image=bpy.data.images.load(str(directory/'RigColor.png'))
    img.image.pack()
    tree.links.new(img.outputs[0],bs.inputs[0])
    for key,scale,offset in [('Rig',(-1,1,1),(w-.895,-.22,-.07)),('Rescue',(.7,.7,.7),(-.271-(w-.96),2.614-.03,.224-.04))]:
        bpy.ops.import_scene.fbx(filepath=str(directory/('Tidefin'+key+'.fbx')),bake_space_transform=True)
        for ob in bpy.context.selected_objects:
            for col in list(ob.users_collection):col.objects.unlink(ob)
            b.studio.objects.link(ob)
            ob.location=V(offset)+V(scale)*ob.location
            ob.scale=V(scale)*ob.scale
            ob.data.materials.clear()
            ob.data.materials.append(mat)
