using System;
using Unity.Netcode;
using UnityEngine;
using BelowTheSurface.Boats;

namespace BelowTheSurface.Multiplayer
{
    // One reusable authority token per shared hull. The actual hull stays
    // in its scene so inventory, lighting and boarding references survive.
    [RequireComponent(typeof(NetworkObject))]
    public sealed class DynamicOwnershipInteractable : NetworkBehaviour
    {
        [SerializeField,Range(10,30)] int sendRate=20;
        [SerializeField,Range(.75f,5)] float leaseTimeout=1.75f;

        struct Lease : INetworkSerializable,IEquatable<Lease>
        {
            public int slot,driver,generation;
            public ulong client;
            public Vector3 point;
            public Quaternion rotation;
            public float speed;
            public bool Equals(Lease other)=>generation==other.generation;
            public void NetworkSerialize<T>(BufferSerializer<T> io) where T:IReaderWriter
            {
                io.SerializeValue(ref slot); io.SerializeValue(ref driver); io.SerializeValue(ref generation);
                io.SerializeValue(ref client); io.SerializeValue(ref point); io.SerializeValue(ref rotation);
                io.SerializeValue(ref speed);
            }
        }

        readonly NetworkVariable<Lease> lease = new();
        SteamLobbyManager link;
        Rigidbody hull;
        BoatController motor;
        int applied,sequence,last;
        float next,deadline,lastAt,credit;
        Vector3 goal;
        Quaternion facing;
        internal int Driver=>lease.Value.driver;
        internal bool Driving=>motor && motor.enabled && IsSpawned && IsOwner &&
            applied==lease.Value.generation && Driver>1 && lease.Value.client==NetworkManager.LocalClientId;

        public override void OnNetworkSpawn()=>link=NetworkManager.GetComponent<SteamLobbyManager>();

        bool Bind(int slot)
        {
            if(!link || !link.Session || (uint)slot>=link.Vehicles.Length)return false;
            if(!hull)
            {
                hull=link.Session.SharedHull(slot);
                if(!hull)return false;
                motor=hull.GetComponent<BoatController>();
                link.Vehicles[slot]=this;
            }
            return true;
        }

        internal void Assign(int slot,int driver,ulong client)
        {
            if(!IsServer || !IsSpawned || driver<=1 || Driver==driver || !Bind(slot))return;
            float speed=motor.enabled ? motor.TransitSpeed : latestSpeed;
            latestSpeed=speed;
            goal=hull.position;
            facing=hull.rotation;
            last=0;
            count=0;
            credit=.5f;
            lastAt=Time.unscaledTime;
            deadline=lastAt+leaseTimeout;
            motor.SetSimulation(false,0);
            lease.Value=new Lease { slot=slot, driver=driver, client=client, generation=lease.Value.generation+1,
                point=goal,rotation=facing,speed=speed };
            NetworkObject.ChangeOwnership(client);
        }

        internal void Reclaim()
        {
            if(!IsServer || !IsSpawned || Driver<=1)return;
            var state=lease.Value;
            state.generation++;
            state.driver=0;
            state.client=0;
            lease.Value=state;
            if(!IsOwner)NetworkObject.RemoveOwnership();
            if(motor)motor.SetSimulation(true,latestSpeed);
        }

        float latestSpeed;
        // Interpolate between independent owner samples on a short delayed
        // timeline. Arrival jitter must not modulate the speed of the deck.
        struct Sample
        {
            internal float time;
            internal Vector3 point;
            internal Quaternion rotation;
        }
        readonly Sample[] samples = new Sample[12];
        int count;
        float cursor;

        void Push(float time)
        {
            if (count == samples.Length) DropOldest();
            samples[count++] = new Sample { time = time, point = goal, rotation = facing };
            if (count == 1 || time - cursor > .45f) cursor = time - 1.65f / sendRate;
        }

        void DropOldest()
        {
            Array.Copy(samples,1,samples,0,--count);
        }

        void FollowOwner()
        {
            if (count == 0) return;
            float delay = samples[count-1].time - cursor;
            float rate = Mathf.Clamp(1 + 1.8f * (delay - 1.65f/sendRate), .91f, 1.09f);
            cursor += Mathf.Min(delay, Time.unscaledDeltaTime * rate);
            while (count > 2 && samples[1].time <= cursor) DropOldest();
            var a = samples[0];
            var b = samples[count > 1 ? 1 : 0];
            float u = Mathf.InverseLerp(a.time, b.time, cursor);
            hull.position = Vector3.Lerp(a.point, b.point, u);
            hull.rotation = Quaternion.Slerp(a.rotation, b.rotation, u);
        }
        void Update()
        {
            if(!IsSpawned)return;
            var current=lease.Value;
            if(current.generation==0 || !Bind(current.slot))return;
            if(IsServer)
            {
                if(Driver<=1)return;
                if(Time.unscaledTime>deadline || OwnerClientId!=current.client ||
                    !link.Session.MayDrive(Driver,current.slot))
                { Reclaim(); return; }
                FollowOwner();
                return;
            }

            // Ownership messages and the replicated generation may arrive on
            // different ticks. Never integrate before both name this machine.
            if(!IsOwner || current.client!=NetworkManager.LocalClientId || Driver<=1)
            {
                if(motor.enabled)motor.SetSimulation(false,0);
                return;
            }
            if(applied!=current.generation)
            {
                hull.position=current.point;
                hull.rotation=current.rotation;
                motor.SetSimulation(true,current.speed);
                applied=current.generation;
                sequence=0;
                next=0;
            }
            if(Time.unscaledTime<next)return;
            next=Mathf.Max(next+1f/sendRate,Time.unscaledTime+.5f/sendRate);
            SimulatedRpc(current.generation,++sequence,Time.unscaledTime,hull.position,hull.rotation,motor.TransitSpeed);
        }

        internal static bool Allowed(Vector3 previous,Vector3 p,Quaternion q,float speed,float maxSpeed,float distance)
        {
            float norm=Quaternion.Dot(q,q);
            return float.IsFinite(p.sqrMagnitude) && norm is >.99f and <1.01f &&
                speed>=0 && speed<=maxSpeed && Mathf.Abs(p.x-previous.x)<.06f &&
                p.z>=previous.z-.001f && p.z-previous.z<=distance &&
                Mathf.Abs(p.y-previous.y)<3 && Vector3.Dot(q*Vector3.up,Vector3.up)>.77f;
        }

        [Rpc(SendTo.Server,Delivery=RpcDelivery.Unreliable,InvokePermission=RpcInvokePermission.Owner)]
        void SimulatedRpc(int generation,int serial,float stamp,Vector3 p,Quaternion q,float speed,RpcParams rpc=default)
        {
            var state=lease.Value;
            if(!IsServer || !hull || Driver<=1 || rpc.Receive.SenderClientId!=state.client ||
                OwnerClientId!=state.client || generation!=state.generation || serial<=last)return;
            float now=Time.unscaledTime;
            var boat=motor.Expedition;
            float limit=boat.SpeedAt(boat.Installed)+.5f;
            float available=Mathf.Min(limit*.55f+1,credit+limit*(now-lastAt));
            if(!float.IsFinite(stamp) || stamp<0 || (count>0 && stamp<=samples[count-1].time) ||
                !Allowed(goal,p,q,speed,limit,available) ||
                Mathf.Abs(p.y-state.point.y)>6 || Quaternion.Angle(q,state.rotation)>49 ||
                (!boat.Underway && p.z>goal.z+.03f)) { Reclaim(); return; }
            credit=available-Mathf.Max(0,p.z-goal.z);
            lastAt=now;
            last=serial;
            deadline=now+leaseTimeout;
            goal=new Vector3(state.point.x,p.y,Mathf.Max(p.z,goal.z));
            facing=q.normalized;
            latestSpeed=speed;
            Push(stamp);
        }

        public override void OnLostOwnership()
        {
            if(!IsServer && motor)motor.SetSimulation(false,0);
        }

        public override void OnNetworkDespawn()
        {
            if(motor)motor.SetSimulation(IsServer,latestSpeed);
            if(link && link.Vehicles[lease.Value.slot]==this)link.Vehicles[lease.Value.slot]=null;
        }
    }
}
