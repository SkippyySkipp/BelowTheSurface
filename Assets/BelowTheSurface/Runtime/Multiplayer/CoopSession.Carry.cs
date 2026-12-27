using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        static bool CanLift(Diver helper, Diver patient)
        {
            if (helper == patient || helper.Health.IsDead || helper.Health.Critical || !patient.Health.Critical ||
                helper.Motor.InGuardianAttack || patient.Motor.InGuardianAttack ||
                helper.Motor.Climbing || helper.Motor.Pulling || patient.Motor.Climbing || patient.Motor.Pulling ||
                helper.Motor.Carried || patient.Motor.Carried || patient.Motor.Carrying || helper.Motor.Carrying ||
                patient.Profile.InCabin != helper.Profile.InCabin) return false;
            var eye = helper.Motor.StationEye;
            var delta = patient.Body.position + Vector3.up - eye;
            return delta.sqrMagnitude < 3.24f && Vector3.Dot(helper.Motor.View.forward,delta.normalized) > .78f &&
                !Physics.Raycast(eye,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers & ~(1<<patient.Root.layer),QueryTriggerInteraction.Ignore);
        }

        bool AtHandoff(Diver helper)
        {
            if (!boat.HasBell || !boat.Bell.Ready || boat.Bell.Lock.Busy) return false;
            var p = boat.Bell.Local(boat,helper.Body.position);
            return Mathf.Abs(p.x)<.9f && Mathf.Abs(p.y)<.75f && p.z>7.85f && p.z<9.1f;
        }

        string CarryPrompt(Diver diver)
        {
            var m = diver.Motor;
            if (m.Carried) return "A friend is helping  [R] Let go";
            if (m.Carrying)
            {
                if (AtHandoff(diver)) return "[Hold E] Move friend through airlock   [R] Let go";
                if (diver.Profile.AtBerth) return "[Hold E] Heal friend   [R] Let go";
                return "[R] Put down teammate";
            }
            if (PlayerHost || server)
            {
                foreach(var other in peers.Values)
                    if (other.Diver.Profile.Boat == diver.Profile.Boat && CanLift(diver,other.Diver)) return "[Hold E] Carry "+other.Diver.Nickname;
            }
            else foreach(var other in avatars.Values)
                if (other.Profile.Boat == diver.Profile.Boat && CanLift(diver,other)) return "[Hold E] Carry "+other.Nickname;
            return null;
        }

        static void Release(Peer helper, Peer patient)
        {
            helper.Patient = 0;
            helper.Diver.Motor.Carrying = false;
            helper.GripTime = 0;
            helper.LetGo = false;
            if (patient == null) return;
            patient.Carrier = 0;
            patient.Diver.Motor.Carried = false;
            patient.LetGo = false;
            patient.SafeUntil = Time.time + 3;
        }

        void Assist()
        {
            foreach(var pair in crewPeers)
            {
                var h = pair.Value;
                var diver = h.Diver;
                var m = diver.Motor;
                bool hold = h.ZipUntil > Time.unscaledTime;
                if (!hold) { h.MustRelease = false; h.GripTime = 0; h.GripTarget = 0; }
                if (h.Carrier != 0 && (!crewPeers.TryGetValue(h.Carrier,out var source) || source.Patient != pair.Key))
                {
                    h.Carrier = 0;
                    m.Carried = false;
                }
                if (h.Patient != 0)
                {
                    if (!crewPeers.TryGetValue(h.Patient,out var patient) || patient.Carrier != pair.Key)
                    {
                        Release(h,null);
                        continue;
                    }
                    var injured = patient.Diver;
                    if (h.LetGo || patient.LetGo || diver.Health.IsDead || diver.Health.Critical ||
                        !injured.Health.Critical || (injured.Body.position-diver.Body.position).sqrMagnitude > 9)
                    {
                        Release(h,patient);
                        continue;
                    }
                    Vector3 offset = m.IsSwimming ? new(.41f,.19f,-.43f) : new(.34f,.46f,-.17f);
                    injured.Motor.AssistedStep(diver.Body.TransformPoint(offset),6);
                    CreditEffort(h,patient,Time.deltaTime);
                    if (!hold || h.MustRelease) continue;
                    if (AtHandoff(diver) || diver.Profile.AtBerth)
                    {
                        h.GripTime += Time.deltaTime;
                        if (h.GripTime < .65f) continue;
                        if (AtHandoff(diver))
                        {
                            patient.TransferUntil = Time.time + 12 + 2*boat.pumpSeconds + 4*boat.unzipSeconds;
                            patient.TransferStage = 1;
                            boat.Bell.Lock.owner = h.Patient;
                        }
                        else injured.Health.Treat(true);
                        Release(h,patient);
                        h.MustRelease = true;
                    }
                    continue;
                }
                if (m.Carried || h.TransferStage != 0 || !hold || h.MustRelease || diver.Health.IsDead) continue;
                int candidate = 0;
                foreach(var other in crewPeers)
                {
                    if (other.Value.SafeUntil > Time.time || other.Value.TransferStage != 0 || other.Value.LetGo ||
                        !CanLift(diver,other.Value.Diver)) continue;
                    if (boat.Bell.Ready && CabinLock.InLock(boat.Bell.Local(boat,other.Value.Diver.Body.position))) continue;
                    candidate = other.Key;
                    break;
                }
                if (candidate == 0 || candidate != h.GripTarget) h.GripTime = 0;
                h.GripTarget = candidate;
                if (candidate == 0) continue;
                h.GripTime += Time.deltaTime;
                if (h.GripTime < .65f) continue;
                h.Patient = candidate;
                m.Carrying = true;
                h.MustRelease = true;
                h.GripTime = 0;
                crewPeers[candidate].Carrier = pair.Key;
                crewPeers[candidate].Diver.Motor.Carried = true;
            }
        }

        void TransferPatient(ref int id,ref Vector3 waist,ref bool held)
        {
            var bell=boat.Bell;
            foreach(var pair in crewPeers)
            {
                var peer = pair.Value;
                if (peer.TransferStage == 0) continue;
                var patient = peer.Diver;
                if (!bell.Ready || patient.Health.IsDead || Time.time>peer.TransferUntil ||
                    peer.LetGo || bell.Lock.owner!=pair.Key)
                {
                    peer.TransferStage = 0;
                    patient.Motor.Carried = false;
                    continue;
                }
                id = pair.Key;
                patient.Motor.Carried = true;
                var p = bell.Local(boat,patient.Body.position);
                if (peer.TransferStage == 1 && (p-new Vector3(0,-.38f,8.35f)).sqrMagnitude < .0225f && bell.Lock.outer==1)
                    peer.TransferStage = 2;
                if (peer.TransferStage == 2 && bell.Lock.inner==1) peer.TransferStage = 3;
                float z = peer.TransferStage == 1 ? 8.35f : peer.TransferStage == 2 ? 5.78f : 3.14f;
                patient.Motor.AssistedStep(bell.Point(boat,new Vector3(0,-1.18f,z)),2.6f);
                waist = peer.TransferStage == 1 ? new(0,-.38f,8.35f) : bell.Local(boat,patient.Body.position);
                held = peer.TransferStage == 1 || peer.TransferStage == 2 && waist.z < 6.18f;
                if (peer.TransferStage == 3 && waist.z < 3.45f)
                {
                    peer.TransferStage=0;
                    patient.Motor.Carried=false;
                }
                return;
            }
        }
    }
}
