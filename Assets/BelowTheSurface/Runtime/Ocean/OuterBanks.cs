using UnityEngine;
using System;

namespace BelowTheSurface.Ocean
{
    // A chart stays with the host. Personal discoveries travel on the diver's own card.
    internal sealed partial class FarSound
    {
        public Vector3 derrick,railway,strip,oriel;
        public int scripts;
        internal static readonly string[] Relief={"Moon","Wave","Flame"};
        internal static readonly Vector3[] Inscription={new(-8,3.22f,.151f),new(8,3.22f,.151f),new(0,3.22f,8.151f),
            new(-1.222f,1.78f,-4.476f),new(0,1.78f,-4.476f),new(1.222f,1.78f,-4.476f)};
        internal static readonly Vector3[] Mail={new(-12.71f,1.913f,-6.242f),new(1.06f,2.026f,-3.049f),
            new(0,2.723f,6.957f),new(-13.4f,7.406f,6.821f)};
        internal static readonly string[] MailLabels={"Terminal bag","Cabin bag","Flight recorder","Dispatch case"};
        // The broken tail lies beside the fuselage. Guide the diver through
        // a real opening before pointing at a bag through the cabin wall.
        internal static Vector3 MailApproach(Vector3 eye,int stage,out string label)
        {
            stage=Mathf.Clamp(stage,0,3);
            bool inside=Mathf.Abs(eye.x)<1.8f && eye.y is >1.7f and <4.38f && eye.z is >-7.48f and <7.42f;
            if(stage==1 && !inside && !(Mathf.Abs(eye.x)<1.1f && eye.z< -7 && eye.y is >2.3f and <3.8f))
            {
                label="Open cabin rear";
                return new Vector3(0,2.92f,-8.13f);
            }
            if(stage==2 && !inside)
            {
                label="Side opening";
                return new Vector3(0,2.92f,5.25f);
            }
            if(stage==3 && inside)
            {
                label="Exit behind cockpit";
                return Mathf.Abs(eye.z-5.25f)>.58f?new Vector3(0,2.92f,5.25f):
                    new Vector3(eye.x>.4f?2.8f:-2.8f,2.92f,5.25f);
            }
            label=MailLabels[stage];
            return Mail[stage];
        }
        public bool lifted;
        public long raisedAt;
        internal void ReleaseGrille()
        {
            if(lifted)return;
            lifted=true;raisedAt=FulmarLine.Clock;revision++;
        }
        internal float LiftAt(long now)
        {
            if(!lifted)return 0;
            // Pre-timestamp saves represent a fully raised grille.
            if(raisedAt<=0 || now-raisedAt>=1450)return 1;
            return Mathf.Clamp01((now-raisedAt)*.000691f);
        }
        internal static readonly Vector3[] SaltStops={new(4.32f,3.17f,-5.644f),new(1.761f,2.438f,-2.952f),
            new(1.761f,2.438f,-10.352f),new(-2.163f,2.24f,14.5f)};
        internal static readonly string[] SaltLabels={"Read platform clock","Punch coach 2","Punch coach 7","Pull maintenance handle"};
        internal static readonly Vector3[] PumpTargets={new(-4,-8.756f,-4.49f),new(4,-8.756f,-4.49f),
            new(-1.37f,1.352f,4.066f),new(0,1.352f,4.066f),new(1.37f,1.352f,4.066f)};
        internal static string[] RigNames={"West pump plate","East pump plate","Recorder I","Recorder II","Recorder III"};
        internal static Vector3 Ladder(int side)=>new(side*3.6f,-6,-7.85f);

        // Avoid the main routes, volcano, planted homes and all previously plotted
        // landmarks. Sample the actual ocean bed including neighboring discovery cells.
        internal Vector3 Locate(TideVault v,OceanRenderer water,Predicate<Vector3> occupied,
            int tag,float halfX,float halfZ,float air,float depth)
        {
            var rng=new System.Random(seed^tag*8377);
            float size=Mathf.Sqrt(halfX*halfX+halfZ*halfZ);
            for(int i=0;i<126;i++)
            {
                float a=2.399963f*i+(float)rng.NextDouble()*.38f+tag*1.38f;
                float r=131+17*(i/12);
                var p=v.origin+new Vector3(r*Mathf.Cos(a),0,r*Mathf.Sin(a));
                p.y=water.Settings.waterLevel;
                bool Near(Vector3 other)
                {
                    var d=other-p;
                    d.y=0;
                    return d.sqrMagnitude<(size+32)*(size+32);
                }
                if(Mathf.Abs(p.x)<size+22 || Near(quay) || occupied(p) ||
                    gorge!=null && Near(gorge.at) ||
                    teeth!=default && Near(teeth) ||
                    derrick!=default && Near(derrick) ||
                    railway!=default && Near(railway) ||
                    strip!=default && Near(strip) ||
                    oriel!=default && Near(oriel) ||
                    v.gannet is {revision:>0} mine && Near(mine.crossing) ||
                    v.reef is {revision:>0} reef && Near(reef.origin) ||
                    v.morrow is {revision:>0} cave && Near(cave.center) ||
                    water.ReefAt(p,size+4,out _) || WinterLead.Overhead(p))continue;
                float high=float.NegativeInfinity;
                bool clear=true;
                for(int x=-2;x<=2 && clear;x++)for(int z=-2;z<=2;z++)
                {
                    var q=p+new Vector3(halfX*.5f*x,0,halfZ*.5f*z);
                    float h=Seafloor.Height(q);
                    if(!float.IsFinite(h) || h>p.y-depth || Seafloor.Reserved(water,q.x,q.z,0,5.2f) ||
                        WinterLead.Overhead(q)){clear=false;break;}
                    high=Mathf.Max(high,h);
                }
                if(!clear)continue;
                if(air<0 && p.y-high>Mathf.Max(26,depth*1.86f) && i<92)continue;
                if(tag is 3 or 4 or 5)
                {
                    // The broad survey can miss a peak between probes. Check
                    // all vertices of the real 2 m terrain triangles, including
                    // those crossing the footprint edges, before fixing a site.
                    var map=water.Discoveries;
                    int xmax=Mathf.CeilToInt((p.x+halfX)*.5f),zmax=Mathf.CeilToInt((p.z+halfZ)*.5f);
                    for(int x=Mathf.FloorToInt((p.x-halfX)*.5f);x<=xmax && clear;x++)
                    for(int z=Mathf.FloorToInt((p.z-halfZ)*.5f);z<=zmax;z++)
                    {
                        float h=map.VertexHeight(water,x*2,z*2);
                        if(!float.IsFinite(h) || h>p.y-depth){clear=false;break;}
                        high=Mathf.Max(high,h);
                    }
                    if(!clear)continue;
                }
                p.y=air>0?p.y+air:high-air;
                return p;
            }
            return default;
        }

        // W into either ladder, S or strafe to release. The same swept movement
        // runs on host and predictor. No shared reservation or client teleport.
        internal static bool Climb(Vector3 feet,Vector3 input,float dt,out Vector3 stride)
        {
            stride=default;
            if(input.z<.52f || !OceanRenderer.Active ||
                OceanRenderer.Active.vault?.sound is not {revision:>0} s || s.derrick==default)return false;
            Vector3 q=feet-s.derrick;
            float side=q.x<0?-3.6f:3.6f;
            if(q.z< -8.28f || q.z> -7.13f || q.y< -8.9f || q.y>.28f || Mathf.Abs(q.x-side)>.59f)return false;
            float d=2.69f*dt;
            float z=q.y<.064f?-7.775f:-6.78f;
            stride=new Vector3(Mathf.Clamp(side-q.x,-d,d),Mathf.Min(d,.149f-q.y),Mathf.Clamp(z-q.z,-d,d));
            return true;
        }
    }
}
