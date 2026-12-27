"""Depth legible acoustic returns for the skiff. XY plane, 1 m radius."""
from soundings import *

def pulse():
    # Each arc has a flared leading lobe and two tiny pressure wave crests.
    # The drawn breaks remain open even at the far inspection distance.
    for i in range(5):
        a=i*tau/5
        def ray(u):
            theta=a+.081+u*(tau/5-.17)
            return X*cos(theta)+Y*sin(theta)
        points=[ray(j/24) for j in range(25)]
        tube(points,[.031+.023*sin(pi*j/24)**.61+.017*(j/24)**3 for j in range(25)],15,16,True)
        nose=ray(1)
        orb(nose,(.076,.076,.049),9,16)
        for side in (-1,1):
            wave=[ray(.64+.34*j/12)*(1+side*(.105-.081*j/12)) for j in range(13)]
            tube(wave,[.008+.016*j/12 for j in range(13)],9,9)
        for j in range(2):
            p=ray(.34-.16*j)*.912
            orb(p,.024-j*.006,10,11)

def build_dunlin():
    if os.getenv('BTS_VAULT_OUT'):kit.out=Path(os.environ['BTS_VAULT_OUT'])
    kit.out.mkdir(exist_ok=True,parents=True)
    for name,fn,offset in [('Pulse',pulse,P(0,0))]:
        random.seed('dunlin-'+name)
        lanterns.clear()
        export('MarineDunlin'+name,fn,0)
        for ob in bpy.context.selected_objects:
            ob.location=offset
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove') is not None
    file=Path(__file__).resolve().with_name('Dunlin.blend')
    for image in bpy.data.images:
        if image.packed_file:
            image.unpack(method='REMOVE')
            image.filepath='//'+os.path.relpath(image.filepath,file.parent).replace('\\','/')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(file),compress=True,relative_remap=False)
