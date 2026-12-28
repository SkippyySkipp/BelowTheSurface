using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Only the observation animal uses this rig. Keep jaws, fin pivots
        // and longitudinal bone coordinates in metres in the swim frame.
        sealed class Inkwash
        {
            internal readonly Transform root,jaw;
            readonly Transform[] flippers=new Transform[2];
            readonly Transform[] spine=new Transform[8];
            readonly List<Mesh> owned=new();
            readonly Renderer[] skin;
            readonly MaterialPropertyBlock shade=new();
            readonly float[] joints={.85f,.429f,.071f,-.282f,-.574f,-.788f,-1.068f,-1.414f};
            internal Inkwash(Transform parent)
            {
                root=NewPart("Reef blacktip   /   field study",parent,Vector3.zero);
                var body=FoundryPart("InkwashBody",root,Vector3.zero);
                for(int i=0;i<8;i++)
                {
                    spine[i]=NewPart("Spine "+(i+1),i==0?root:spine[i-1],Vector3.zero);
                    spine[i].position=root.TransformPoint(Vector3.forward*joints[i]);
                }
                foreach(var mf in body.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer=mf.GetComponent<MeshRenderer>();
                    var source=mf.sharedMesh;
                    if(!renderer || !source || !source.isReadable)continue;
                    var mesh=Instantiate(source);
                    owned.Add(mesh);
                    var points=mesh.vertices;
                    var weights=new BoneWeight[points.Length];
                    Matrix4x4 toBody=root.worldToLocalMatrix*mf.transform.localToWorldMatrix;
                    for(int v=0;v<points.Length;v++)
                    {
                        float z=toBody.MultiplyPoint3x4(points[v]).z;
                        int b=0;
                        while(b<6 && z<joints[b+1])b++;
                        float u=Mathf.InverseLerp(joints[b],joints[b+1],z);
                        weights[v]=new BoneWeight{boneIndex0=b,boneIndex1=b+1,weight0=1-u,weight1=u};
                    }
                    mesh.boneWeights=weights;
                    mesh.bindposes=System.Array.ConvertAll(spine,b=>b.worldToLocalMatrix*mf.transform.localToWorldMatrix);
                    mesh.UploadMeshData(true);
                    // A distinct transform prevents two renderers competing on the imported object.
                    var child=NewPart("Skin",mf.transform,Vector3.zero);
                    var flex=child.gameObject.AddComponent<SkinnedMeshRenderer>();
                    flex.rootBone=root;flex.bones=spine;flex.sharedMesh=mesh;
                    flex.localBounds=new Bounds(Vector3.zero,new Vector3(3.9f,2.4f,4.1f));
                    flex.quality=SkinQuality.Bone2;
                    flex.sharedMaterials=renderer.sharedMaterials;
                    renderer.GetPropertyBlock(shade);flex.SetPropertyBlock(shade);
                    renderer.enabled=false;
                }
                for(int j=0;j<2;j++)
                {
                    var wing=flippers[j]=NewPart("Pectoral",spine[1],Vector3.zero);
                    int side=j==0?-1:1;
                    wing.position=root.TransformPoint(new Vector3(.124f*side,-.092f,.451f));
                    wing.localScale=new Vector3(side,1,1);
                    FoundryPart("InkwashWing",wing,Vector3.zero);
                }
                jaw=NewPart("Mandible",spine[0],new Vector3(0,-.105f,-.004f));
                FoundryPart("InkwashJaw",jaw,Vector3.zero);
                skin=System.Array.FindAll(root.GetComponentsInChildren<Renderer>(),r=>r.enabled);
            }
            internal void Swim(Vector3 at,Vector3 along,float t)
            {
                float wave=4.68f*t;
                root.SetPositionAndRotation(at,Quaternion.LookRotation(along)*Quaternion.Euler(0,0,7*Mathf.Sin(.583f*t)));
                for(int i=0;i<8;i++)
                {
                    float yaw=Mathf.Sin(wave-i*.477f)*(i==0?3:i<4?1.68f:i==7?14:i*1.37f);
                    spine[i].localRotation=Quaternion.Euler(.47f*Mathf.Sin(.711f*wave-i*.48f),yaw,0);
                }
                jaw.localRotation=Quaternion.Euler(3.16f+2.26f*Mathf.Sin(.653f*wave),0,0);
                for(int j=0;j<2;j++)flippers[j].localRotation=Quaternion.Euler(3*Mathf.Cos(.416f*wave),0,(j==0?-1:1)*5*Mathf.Sin(.637f*wave+j*.18f));
                foreach(var element in skin)
                {
                    element.GetPropertyBlock(shade);
                    shade.SetVector("_Petrel",new Vector4(at.x,at.y,at.z,22));
                    SaltglassFinish.Apply(element,shade);
                }
            }
            internal void Remove()
            {
                foreach(var m in owned)if(m)Destroy(m);
                RemoveWatchPart(root);
            }
        }
    }
}
