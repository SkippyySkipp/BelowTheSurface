using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    internal sealed class LegendArt : System.IDisposable
    {
        readonly Mesh[] meshes=new Mesh[LegendSculpt.Forms];
        readonly Material skin=new(Resources.Load<Shader>("Legends"));
        readonly MaterialPropertyBlock props=new();
        static readonly int Species=Shader.PropertyToID("_Species"), Beat=Shader.PropertyToID("_Beat"),
            Phase=Shader.PropertyToID("_Phase"), Life=Shader.PropertyToID("_Life");

        // Follow the replicated gaze with a slower body. Turns are measured in
        // heading space, so even a steep dive never flips the model on its back.
        struct Follow
        {
            internal float yaw,pitch,effort,stroke,last;
            internal bool valid;
        }
        readonly Follow[] follow=new Follow[LegendSculpt.Whirlpool];
        static readonly int Swim=Shader.PropertyToID("_Swim");
        internal Quaternion Track(GuardianPose pose,float time,out Vector4 swim)
        {
            ref var state=ref follow[pose.index];
            float dt=time-state.last;
            float heading=Mathf.Atan2(pose.forward.x,pose.forward.z)*Mathf.Rad2Deg;
            if(!state.valid || dt<0 || dt>.5f)
            {
                state=new Follow{valid=true,yaw=heading,stroke=pose.index*.85f};
                dt=0;
            }
            state.last=time;
            bool chase=pose.phase==1;
            state.yaw=Mathf.LerpAngle(state.yaw,heading,1-Mathf.Exp(-dt*(chase?2.85f:2.1f)));
            float arc=Mathf.Clamp(Mathf.DeltaAngle(state.yaw,heading)*Mathf.Deg2Rad,-.68f,.68f);
            float slope=Mathf.Asin(Mathf.Clamp(pose.forward.y,-1,1));
            state.pitch=Mathf.Lerp(state.pitch,slope,1-Mathf.Exp(-dt*5.4f));
            state.effort=Mathf.Lerp(state.effort,chase?1:pose.phase==2?.12f:0,1-Mathf.Exp(-dt*3.2f));
            state.stroke+=dt*(1+.6f*state.effort);
            swim=new Vector4(arc,state.pitch,state.effort,state.stroke);
            return Quaternion.Euler(0,heading-arc*Mathf.Rad2Deg*.58f,0);
        }

        readonly float[] intent=new float[LegendSculpt.Whirlpool+1];
        readonly float[] thrust=new float[LegendSculpt.Whirlpool+1];
        readonly float[] lastSample=new float[LegendSculpt.Whirlpool+1];
        static readonly int Strike=Shader.PropertyToID("_Strike"), Lunge=Shader.PropertyToID("_Lunge");
        static readonly int Socket=Shader.PropertyToID("_Socket"), Bone=Shader.PropertyToID("_Bone");
        void Draw(int id,Vector3 point,Quaternion facing,float beat,float reveal,int phase=0,Vector3? scale=null,Vector2? attack=null)
        {
            if(reveal<=0)return;
            if(!meshes[id])
            {
                meshes[id]=id>=LegendSculpt.Cliff ? LegendSculpt.Habitat(id) : LegendSculpt.Make(id);
                meshes[id].UploadMeshData(true);
            }
            var motion=attack ?? (id<=LegendSculpt.Whirlpool ? Pose(id,beat,phase) : Vector2.zero);
            props.SetFloat(Strike,motion.x);
            props.SetFloat(Lunge,motion.y);
            props.SetFloat(Species,id);
            props.SetFloat(Beat,beat);
            props.SetFloat(Phase,phase);
            props.SetFloat(Life,reveal);
            Graphics.DrawMesh(meshes[id],Matrix4x4.TRS(point,facing,scale??Vector3.one),skin,0,null,0,props,
                ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
        }

        internal Vector2 Pose(int id,float beat,int phase)
        {
            float dt=Mathf.Clamp(beat-lastSample[id],0,.125f);
            lastSample[id]=beat;
            // Timed from the authoritative tell and hit phases on each peer.
            float target=phase==2?1:phase==1?.42f:0;
            intent[id]=Mathf.MoveTowards(intent[id],target,dt*(phase==3?6.8f:1.72f));
            float windup=phase==2?-.72f:phase==3 && intent[id]>.05f?1.78f:0;
            thrust[id]=Mathf.MoveTowards(thrust[id],windup,dt*(phase==3 && windup>0?19:3.6f));
            return new Vector2(Mathf.SmoothStep(0,1,intent[id]),thrust[id]);
        }

        internal void Guardian(GuardianPose g,LegendGrounds site,Vector3 eye,float clock,GuardianAttack rig=null)
        {
            // Fade at the animal, not the patrol centre. A shark swimming
            // towards the diver must never be half-dissolved at close range.
            float reveal=Mathf.Clamp01((57-(eye-g.position).magnitude)*.08f);
            if(reveal<=0)return;
            if(g.index==(int)Legend.Twins)
                Draw(LegendSculpt.Whirlpool,site.vortex,Quaternion.Euler(0,clock*46,0),clock,reveal,g.phase);
            var facing=Track(g,clock,out var swim);
            props.SetVector(Swim,swim);
            if(rig && GuardianAttack.Active(g.phase))
            {
                float t=g.progress;
                float blend=g.phase==GuardianAttack.Telegraph ? GuardianAttack.Ease(t*2.7f) :
                    g.phase==GuardianAttack.Recover ? 1-GuardianAttack.Ease(t) : 1;
                facing=Quaternion.Slerp(facing,GuardianAttack.Basis(g.forward),blend);
                var delta=Quaternion.Inverse(facing)*(g.grip-g.position)-rig.socket;
                float roll=g.phase==GuardianAttack.Thrash ? rig.GripRoll(t)*Mathf.Deg2Rad : 0;
                // Root, spine and terminal bone share the displacement. The
                // terminal point always ends at the replicated grip.
                var root=delta*(rig.bodyFollow*blend);
                float grasp=g.phase==GuardianAttack.Grab ? GuardianAttack.Ease(t) :
                    g.phase==GuardianAttack.Thrash ? 1-GuardianAttack.Ease((t-.91f)/.09f) : 0;
                props.SetFloat("_Clasp",grasp);
                props.SetVector(Socket,new Vector4(rig.socket.x,rig.socket.y,rig.socket.z,blend));
                props.SetVector(Bone,new Vector4(delta.x-root.x,delta.y-root.y,delta.z-root.z,roll));
                var body=g.position+facing*root;
                if(g.index==(int)Legend.Kraken)body.y=Mathf.Min(body.y,GuardianPatrol.KrakenCeiling(body));
                Draw(g.index,body,facing,clock,reveal,g.phase,null,new Vector2(rig.Jaw(g.phase,t),0));
                props.SetVector(Socket,Vector4.zero);
            }
            else
            {
                var body=g.position;
                if(g.index==(int)Legend.Kraken)body.y=Mathf.Min(body.y,GuardianPatrol.KrakenCeiling(body));
                Draw(g.index,body,facing,clock,reveal,g.phase);
            }
        }

        internal void Territory(LegendGrounds site,Vector3 eye,float clock)
        {
            foreach(var rock in site.reefs)
            {
                var c=rock.crown;
                var d=c-eye;
                float radial=new Vector2(d.x,d.z).magnitude;
                float visible=Mathf.Clamp01((41-radial)/8)*Mathf.Clamp01((d.y+40)/10);
                if(visible<=0 || d.y>rock.down+33)continue;
                var rot=Quaternion.Euler(0,rock.spin,0);
                if(!rock.drift)
                    Draw(LegendSculpt.Cliff,c,rot,clock,visible,0,new Vector3(rock.radius,rock.down,rock.radius));
                float r=rock.radius/3.13f;
                Draw(LegendSculpt.Crest+(int)site.hunt.kind,c,rot,clock+rock.spin,
                    visible*Mathf.Clamp01((41-Mathf.Abs(d.y))/10),0,
                    new Vector3(r,rock.drift?1:.95f+.14f*Mathf.Cos(rock.spin),r));
            }
        }

        Mesh veilStem;
        internal void Kelp(Vector3 p,Vector3 eye,float clock)
        {
            float d=(p-eye).sqrMagnitude;
            if(d>32*32)return;
            Draw(LegendSculpt.Grove,p,Quaternion.identity,clock+p.x*.09f,Mathf.Clamp01((32-Mathf.Sqrt(d))*.16f));
            var hub=p-Vector3.up*2.56f;
            float floor=Seafloor.Height(p);
            if(!float.IsFinite(floor) || floor>=hub.y)return;
            if(!veilStem)
            {
                veilStem=LegendSculpt.VeilStem();
                veilStem.UploadMeshData(true);
            }
            // Reuse the grove draw properties, including reveal and water lighting.
            var scale=new Vector3(1,hub.y-floor+.32f,1);
            Graphics.DrawMesh(veilStem,Matrix4x4.TRS(hub,Quaternion.identity,scale),skin,0,null,0,props,
                ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
        }

        readonly GuardianRelic[] loot = new GuardianRelic[LegendHunt.All.Length];
        internal void Relic(Vector3 p,Vector3 eye,float clock,int slot,Legend kind=Legend.Megalodon)
        {
            var view=eye-p;
            if(view.sqrMagnitude<.01f || view.sqrMagnitude>=34*34)return;
            var item=loot[(int)kind]??=new GuardianRelic(LegendHunt.All[(int)kind]);
            float a=clock*1.36f+slot*2;
            var up=Mathf.Abs(view.normalized.y)>.995f ? Vector3.forward : Vector3.up;
            var rot=Quaternion.LookRotation(view,up)*Quaternion.Euler(5,Mathf.Sin(a)*21,Mathf.Cos(a)*5);
            var matrix=Matrix4x4.TRS(p+Vector3.up*(Mathf.Sin(a)*.095f),rot,Vector3.one);
            props.Clear();
            props.SetFloat(Life,Mathf.Clamp01((34-view.magnitude)*.17f));
            Graphics.DrawMesh(item.mesh,matrix,item.material,0,null,0,props,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
        }

        public void Dispose()
        {
            foreach(var item in loot)item?.Dispose();
            foreach(var mesh in meshes)if(mesh)Object.Destroy(mesh);
            if(veilStem)Object.Destroy(veilStem);
            Object.Destroy(skin);
        }
    }
}
