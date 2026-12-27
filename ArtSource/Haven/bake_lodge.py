"""Bake a soft bounce from the shared lamp list without adding dozens of real-time lights."""
import numpy as np

def bounce(objects,lamps):
    for ob in objects:
        mesh=ob.data
        corners=len(mesh.loops)
        ids=np.empty(corners,dtype=np.int32)
        mesh.loops.foreach_get("vertex_index",ids)
        vertices=np.empty(len(mesh.vertices)*3,dtype=np.float32)
        mesh.vertices.foreach_get("co",vertices)
        position=vertices.reshape((-1,3))[ids]
        normals=np.empty(corners*3,dtype=np.float32)
        mesh.loops.foreach_get("normal",normals)
        normals=normals.reshape((-1,3))
        warm=np.zeros(corners,dtype=np.float32)
        for x,y,z,size in lamps:
            delta=np.array([x,y,z],np.float32)-position
            d=np.einsum('ij,ij->i',delta,delta)
            facing=np.einsum('ij,ij->i',delta,normals)/np.sqrt(.001+d)
            warm+=size**2*.287*np.maximum(0,1-d/13)**2*(.18+.82*np.maximum(0,facing))/(.091+d)
        # UV3 is explicitly non-colour data so Unity's vertex colour conversion
        # cannot change the intensity. Keep UV0 and vertex red for grain and AO.
        bounce=mesh.uv_layers.new(name='LanternBounce',do_init=False)
        pair=np.column_stack((np.minimum(warm,3),np.zeros(corners,np.float32)))
        bounce.data.foreach_set('uv',pair.ravel())
        mesh.uv_layers.active_index=0
        print(ob.name,'lamp light',round(float(warm.max()),3))
