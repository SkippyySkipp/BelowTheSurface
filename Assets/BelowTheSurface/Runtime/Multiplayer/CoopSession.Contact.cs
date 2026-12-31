using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private const int EscapeHold = -3, AssistHold = -4;
        private float nextStruggle, nextMealSearch, nextThrash;
        private int mealId;
        private readonly System.Collections.Generic.HashSet<int> passedMeals = new();
        private ParticleSystem bubbles;
        private Material foam;

        private static bool Protected(Diver diver) =>
            diver.concealed || diver.Motor.InGuardianAttack || diver.Health.GuardianShield || diver.Health.GodMode || diver.Profile.GodMode || diver.Motor.Pulling;

        private void ApplyContact(BoatTestPlayer motor, DiveState state, int id)
        {
            if (state == null || state.phase != Hunt.Hold || id != state.target || motor.Pulling || !WetHead(motor.View.position))
            {
                motor.PredatorContact(false);
                return;
            }
            if(StormActor(state.hunter))
            {
                motor.PredatorContact(true,state.hunter==Hunter.Siren?Vector3.down*descentSpeed:Vector3.zero);
                return;
            }
            bool eel = state.hunter == Hunter.Eel;
            motor.PredatorContact(true, eel ? Vector3.zero : state.direction * school.towSpeed,
                eel ? Mathf.Max(.84f,school.latchMobility) : 0);
        }

        private void Seize(Diver victim)
        {
            if (victim.Health.IsDead)
            {
                nextMealSearch = 0;
                SeekMeal();
                if (dive.phase == Hunt.Forage) return;
            }
            if (Protected(victim) || !Diving(victim))
            {
                Retreat(-dive.direction);
                return;
            }
            bool eel = dive.hunter == Hunter.Eel;
            dive.phase = Hunt.Hold;
            dive.presses = 0;
            dive.required = eel ? 2 : school.escapePresses;
            nextStruggle = Time.time;
            phaseUntil = Time.time + (eel ? school.latchDuration+1.2f : school.holdDuration);
            dive.direction = Vector3.ProjectOnPlane(dive.direction, Vector3.up).normalized;
            if (dive.direction.sqrMagnitude < .1f) dive.direction = Vector3.forward;
            Tow(victim,0);
        }

        private void Tow(Diver victim, float dt)
        {
            if (Time.time >= phaseUntil || Protected(victim) || !Diving(victim) || dive.hunter==Hunter.Eel && victim.Motor.Velocity.y>.48f)
            {
                Retreat(-dive.direction);
                return;
            }
            bool eel = dive.hunter == Hunter.Eel;
            dive.direction = Quaternion.AngleAxis((eel ? 21 : 47) * (turn < 0 ? -1 : 1) * dt, Vector3.up) * dive.direction;
            var mouth = victim.Motor.View.position - Vector3.up * (eel ? .63f : .44f);
            dive.shark = mouth - dive.direction * (eel ? .38f : 1.47f);
            ApplyContact(victim.Motor, dive, dive.target);
        }

        private void ReleaseContact()
        {
            if (dive.phase == Hunt.Hold && peers.TryGetValue(dive.target, out var prey))
                prey.Diver.Motor.PredatorContact(false);
            dive.required = dive.presses = 0;
        }

        private void Struggle(int id, Diver diver, int action)
        {
            if (dive.phase != Hunt.Hold || !peers.TryGetValue(dive.target,out var prey) || !Diving(prey.Diver)) return;
            if (id == dive.target)
            {
                if (action != EscapeHold || Time.time < nextStruggle) return;
                nextStruggle = Time.time + .11f;
                if (++dive.presses >= dive.required) Retreat(-dive.direction);
                return;
            }
            if (action != AssistHold || !diver.Inventory.NetEquipped) return;
            Transform eye = diver.Motor.View;
            if (!Aimed(eye,dive.shark,school.netRescueReach,.45f) ||
                school.Obstructed(eye,dive.shark-eye.position)) return;
            diver.Interaction.PlayDiveAction(true);
            Retreat((dive.shark-eye.position).normalized);
            Tell(id,"Diver freed!");
        }

        private void SeekMeal()
        {
            if (Time.time < nextMealSearch) return;
            nextMealSearch = Time.time + .22f;
            int candidate = school.NearestMeal(dive.shark,passedMeals);
            if (candidate == 0) return;
            passedMeals.Add(candidate);
            if (Random.value >= school.distractionChance) return;
            ReleaseContact();
            mealId = candidate;
            dive.target = 0;
            dive.phase = Hunt.Forage;
            phaseUntil = Time.time + 2 + school.attractionDistance / 5;
        }

        private void Feed(float dt)
        {
            if (!school.Meal(mealId,out var point)) { Retreat(dive.direction); return; }
            float reach = dive.hunter == Hunter.Blacktip ? 1.48f : dive.hunter == Hunter.Eel ? .45f : 1.35f;
            var delta = point-dive.shark;
            if (dive.phase == Hunt.Forage)
            {
                if (Time.time > phaseUntil) { Retreat(dive.direction); return; }
                dive.direction = Vector3.RotateTowards(dive.direction,delta.normalized,4*dt,0);
                dive.shark = Vector3.MoveTowards(dive.shark,point - delta.normalized*reach,6*dt);
                if (delta.magnitude > reach+.24f || Vector3.Dot(dive.direction,delta.normalized)<.83f) return;
                dive.phase = Hunt.Feed;
                phaseUntil = Time.time + school.feedSeconds;
            }
            if (delta.magnitude > reach+.55f) { Retreat(dive.direction); return; }
            dive.direction = Vector3.RotateTowards(dive.direction,delta.normalized,5*dt,0);
            if (Time.time < phaseUntil) return;
            school.Meal(mealId,out _,true);
            Retreat(-dive.direction);
        }

        private void ContactEffects(DiveState state, bool visible)
        {
            bool held = visible && state.phase == Hunt.Hold && state.hunter!=Hunter.Mimic;
            bool seized=local?.Motor && local.Motor.InGuardianAttack;
            // One world-space emitter, prioritizing the local encounter.
            GuardianPose attack=seized ? local.Motor.BitePose : default;
            if(!seized && !held && watches!=null && local?.Motor)
            {
                float nearest=24*24;
                foreach(var w in watches)
                {
                    if(!w.awake || w.pose.phase is not (GuardianAttack.Grab or GuardianAttack.Thrash))continue;
                    float sq=(w.pose.grip-local.Body.position).sqrMagnitude;
                    if(sq>=nearest)continue;
                    nearest=sq;
                    attack=w.pose;
                }
            }
            if (!held && !seized && !GuardianAttack.Captive(attack.phase))
            {
                if (bubbles && bubbles.isPlaying) bubbles.Stop();
                return;
            }
            if (!bubbles)
            {
                bubbles = new GameObject("Struggle bubbles").AddComponent<ParticleSystem>();
                bubbles.transform.SetParent(transform,false);
                bubbles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = bubbles.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = .82f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(.23f,.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(.018f,.065f);
                main.maxParticles = 44;
                var velocity = bubbles.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.y = 1.45f;
                var shape = bubbles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .36f;
                var emission = bubbles.emission;
                emission.rateOverTime = OceanRenderer.SceneryQuality == 0 ? 13 : 36;
                foam = new Material(Resources.Load<Shader>("DiveBubbles"));
                bubbles.GetComponent<ParticleSystemRenderer>().sharedMaterial = foam;
            }
            if(seized || GuardianAttack.Captive(attack.phase))
            {
                bubbles.transform.position=seized ? Chest(local) : attack.grip;
                if(!bubbles.isPlaying)bubbles.Play();
                if(attack.phase==GuardianAttack.Thrash && Time.time>=nextThrash)
                {
                    nextThrash=Time.time+.59f;
                    bubbles.Emit(7);
                    DiveAudio.Play("Bubbles",.23f,bubbles.transform.position);
                }
                return;
            }
            bubbles.transform.position = state.shark + state.direction * (state.hunter == Hunter.Blacktip ? 1.42f : .37f);
            if (!bubbles.isPlaying) bubbles.Play();
            if (previousHunt != Hunt.Hold) DiveAudio.Play("JawClap",.85f,state.shark);
            if (previousHunt != Hunt.Hold || Time.time >= nextThrash)
            {
                nextThrash = Time.time + 1.22f;
                DiveAudio.Play("Struggle",.68f,state.shark);
            }
        }
    }
}
