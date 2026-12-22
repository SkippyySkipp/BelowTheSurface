using System.Collections.Generic;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // Mesh-only observer copy. No controller, audio, particle emitters or network identity.
    internal sealed class FalseDiver
    {
        internal readonly Transform root;
        readonly List<(Transform from,Transform to,bool head)> parts=new();
        readonly Dictionary<Material,Material> copies=new();
        readonly Light torch;
        readonly Transform maw;
        readonly FirstPersonBodyVisuals original;
        readonly Material ivory,voidSkin;
        internal readonly Transform equipment;
        internal readonly Inventory.SuitCatalog.Suit appearance;

        internal FalseDiver(Transform parent,FirstPersonBodyVisuals source,Inventory.SuitCatalog.Suit suit)
        {
            root=new GameObject("An extra diver").transform;
            root.SetParent(parent,false);
            original=source;
            appearance=suit;
            equipment=source.CarriedModel;
            foreach(var m in source.Costume.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!m.sharedMesh || !m.gameObject.activeInHierarchy || m.transform.IsChildOf(source.MissingHand)) continue;
                if(!m.TryGetComponent<Renderer>(out var r) || !r.sharedMaterial) continue;
                Copy(m,r);
            }
            if(equipment && !equipment.IsChildOf(source.Costume))
                foreach(var m in equipment.GetComponentsInChildren<MeshFilter>())
                    if(m.TryGetComponent<Renderer>(out var r) && r.sharedMaterial) Copy(m,r);
            torch=new GameObject("Broken headlamp").AddComponent<Light>();
            torch.transform.SetParent(root,false);
            torch.transform.localPosition=new Vector3(.14f,1.65f,.19f);
            torch.type=LightType.Spot;
            torch.color=new Color(.47f,.94f,1);
            torch.spotAngle=32;
            torch.range=6;
            maw=new GameObject("Split visor").transform;
            maw.SetParent(root,false);
            ivory=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=new Color(.74f,.91f,.83f)};
            voidSkin=new Material(ivory){color=new Color(.022f,.004f,.018f)};
            void Piece(Vector3 point,Vector3 scale,float roll,Material surface)
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                obj.GetComponent<Collider>().enabled=false;
                Object.Destroy(obj.GetComponent<Collider>());
                obj.transform.SetParent(maw,false);
                obj.transform.localPosition=point;
                obj.transform.localScale=scale;
                obj.transform.localRotation=Quaternion.Euler(0,0,roll);
                obj.GetComponent<Renderer>().sharedMaterial=surface;
            }
            Piece(Vector3.forward*.16f,new(.36f,.43f,.21f),0,voidSkin);
            for(int i=0;i<24;i++)
            {
                float a=i*Mathf.PI/12;
                Piece(new Vector3(.115f*Mathf.Sin(a),.15f*Mathf.Cos(a),.235f),new(.021f,.083f+.05f*Mathf.Sin(11*a),.021f),-15*i,ivory);
            }
        }

        void Copy(MeshFilter m,Renderer r)
        {
            var clone=new GameObject(m.name).transform;
            clone.SetParent(root,false);
            clone.localScale=m.transform.lossyScale;
            clone.gameObject.AddComponent<MeshFilter>().sharedMesh=m.sharedMesh;
            var renderer=clone.gameObject.AddComponent<MeshRenderer>();
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length;i++)
            {
                var src=mats[i];
                if(!src) continue;
                if(!copies.TryGetValue(src,out var mat))
                {
                    copies[src]=mat=new Material(src);
                    if(mat.HasProperty("_Surface"))
                    {
                        mat.SetFloat("_Surface",1);
                        mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                        mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        mat.renderQueue=3000;
                    }
                }
                mats[i]=mat;
            }
            renderer.sharedMaterials=mats;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            parts.Add((m.transform,clone,m.name=="Hood" || m.name.EndsWith("-Hood")));
        }

        internal void Pose(Vector3 at,Vector3 direction,float age,float opacity,bool reveal,bool window)
        {
            root.gameObject.SetActive(true);
            root.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,Vector3.up).normalized+Vector3.forward*.0001f);
            root.position=at-Vector3.up*1.57f;
            foreach(var item in parts)
            {
                if(!item.from) continue;
                if(age<.12f || age>2 || item.head)
                {
                    item.to.localPosition=original.Costume.InverseTransformPoint(item.from.position);
                    item.to.localRotation=Quaternion.Inverse(original.Costume.rotation)*item.from.rotation;
                }
                if(item.head)
                {
                    item.to.localRotation*=Quaternion.Euler(0,reveal?Mathf.Sin(age*4)*105:0,reveal?76:23*Mathf.Sin(age*1.27f));
                    maw.localPosition=item.to.localPosition;
                    maw.localRotation=item.to.localRotation;
                }
                if(window && item.from.name=="RightGlove" && age<2)
                    item.to.localPosition=new Vector3(.24f,1.55f,.42f+.14f*Mathf.Cos(age*12));
            }
            maw.gameObject.SetActive(reveal);
            torch.intensity=opacity*(Mathf.Sin(age*16)>.52f && Mathf.Cos(age*6)>.25f?0:2.3f);
            foreach(var pair in copies)
                if(pair.Value.HasProperty("_BaseColor") && pair.Key)
                {
                    Color c=pair.Key.GetColor("_BaseColor");
                    c.a=opacity;
                    pair.Value.SetColor("_BaseColor",c);
                }
        }

        internal void Dispose()
        {
            Object.Destroy(root.gameObject);
            Object.Destroy(ivory); Object.Destroy(voidSkin);
            foreach(var mat in copies.Values) Object.Destroy(mat);
        }
    }
}
