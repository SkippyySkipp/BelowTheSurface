using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const int SirenAction=-7;
        Material pearlLustre;
        Material courtMist;
        MaterialPropertyBlock mistProps;

        void DrawCourtMist(Landmark mark)
        {
            if(!courtMist) courtMist=new Material(Resources.Load<Shader>("Nacre/CourtMist"));
            mistProps??=new MaterialPropertyBlock();
            mistProps.SetMatrix("_Court",mark.root.transform.localToWorldMatrix);
            var draw=new RenderParams(courtMist)
            {
                camera=Camera.main, matProps=mistProps,
                worldBounds=new Bounds(mark.site.position+Vector3.up*9,new Vector3(65,32,65)),
                shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off,receiveShadows=false
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6*(OceanRenderer.SceneryQuality==0 ? 76 : 196));
        }

        // Geometry belongs to the pooled landmark. Claims belong to a single
        // diver's discovery ledger, never the shared combat state.
        sealed class SirenSeal
        {
            public readonly string[] keys=new string[MermaidCourt.PearlCount];
            public readonly Vector3[] points=new Vector3[MermaidCourt.PearlCount];
            public readonly GameObject[] shells=new GameObject[MermaidCourt.PearlCount];
            public readonly GameObject[] gems=new GameObject[MermaidCourt.PearlCount];
            public GameObject gates;
            public float nextHint;
            public string hint;

            public int Count(FishingProfile profile)
            {
                int n=0;
                foreach(string key in keys)if(profile.Surveyed(key))n++;
                return n;
            }

            public bool Open(FishingProfile profile,string key) =>
                profile.Surveyed(key) || Count(profile)==keys.Length;

            public void Display(FishingProfile profile,string key)
            {
                bool locked=!Open(profile,key);
                if(gates.activeSelf!=locked)gates.SetActive(locked);
                for(int i=0;i<keys.Length;i++)
                {
                    bool show=locked && !profile.Surveyed(keys[i]);
                    if(gems[i].activeSelf!=show)gems[i].SetActive(show);
                }
            }
        }

        void PrepareSeal(Landmark mark)
        {
            var root=mark.root.transform;
            var seal=mark.seal??=new SirenSeal();
            seal.nextHint=0;
            if(!server && !seal.gates)
            {
                MermaidCourt.Create("CourtReef",root);
                if(!pearlLustre)pearlLustre=new Material(Resources.Load<Shader>("Nacre/SirenLustre"));
                var inlay=new MaterialPropertyBlock();
                inlay.SetColor("_EmissionColor",new Color(.78f,.81f,1.18f));
                seal.gates=new GameObject("Siren gates");
                seal.gates.transform.SetParent(root,false);
                for(int j=0;j<4;j++)
                {
                    var gate=MermaidCourt.Create("TideGate",seal.gates.transform).transform;
                    gate.GetComponentInChildren<MeshRenderer>().SetPropertyBlock(inlay);
                    gate.localRotation=Quaternion.Euler(0,j*90,0);
                    gate.localPosition=gate.localRotation*Vector3.back*17.4f;
                }
            }
            for(int i=0;i<seal.keys.Length;i++)
            {
                seal.keys[i]=MermaidCourt.PearlKey(mark.key,i);
                var basePoint=MermaidCourt.Shell(mark.site,i);
                seal.points[i]=MermaidCourt.Gem(basePoint);
                if(server)continue;
                if(!seal.shells[i])
                {
                    seal.shells[i]=MermaidCourt.Create("SirenShell",root);
                    seal.gems[i]=MermaidCourt.Create("SirenPearl",seal.shells[i].transform);
                    seal.gems[i].transform.localPosition=MermaidCourt.Gem(Vector3.zero);
                    seal.gems[i].GetComponentInChildren<MeshRenderer>().sharedMaterial=pearlLustre;
                }
                var outward=Vector3.ProjectOnPlane(basePoint-mark.site.position,Vector3.up);
                seal.shells[i].transform.SetPositionAndRotation(basePoint,Quaternion.LookRotation(outward));
            }
        }

        bool PearlTarget(Diver d,out Landmark target,out int index)
        {
            target=null;
            index=-1;
            var ocean=OceanRenderer.Active;
            if(!ocean)return false;
            foreach(var mark in landmarks.Values)
            {
                var seal=mark.seal;
                if(seal==null || mark.site.seed!=ocean.FloorSeed ||
                    (mark.site.position-d.Motor.View.position).sqrMagnitude>30*30)continue;
                for(int i=0;i<seal.keys.Length;i++)
                {
                    if(!CanSalvage(d,seal.points[i],3,.76f) || !d.Profile.CanTakeSirenPearl(mark.site) ||
                        d.Profile.Surveyed(mark.key) || d.Profile.Surveyed(seal.keys[i]))continue;
                    target=mark;
                    index=i;
                    return true;
                }
            }
            return false;
        }

        string SealHint(Landmark mark,Transform view)
        {
            var seal=mark.seal;
            if(Time.time<seal.nextHint)return seal.hint;
            seal.nextHint=Time.time+.2f;
            if(!local.Profile.CanTakeSirenPearl(mark.site))
                return seal.hint=$"Siren Pearls  ·  Requires tier {mark.site.tier} suit rated for {Mathf.CeilToInt(mark.site.depth)} m";
            float best=float.MaxValue;
            Vector3 target=default;
            for(int i=0;i<seal.keys.Length;i++)
            {
                if(local.Profile.Surveyed(seal.keys[i]))continue;
                float distance=(view.position-seal.points[i]).sqrMagnitude;
                if(distance>=best)continue;
                best=distance;
                target=seal.points[i];
            }
            return seal.hint=$"Castle sealed  ·  Siren Pearls {seal.Count(local.Profile)}/{seal.keys.Length}  ·  "+Bearing(view,target);
        }
    }
}
