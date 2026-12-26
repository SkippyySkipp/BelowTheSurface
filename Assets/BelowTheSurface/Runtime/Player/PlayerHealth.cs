using System;
using UnityEngine;
using UnityEngine.Events;

namespace BelowTheSurface.Player
{
    /// <summary>Reusable player health, including Inspector-tunable oxygen suffocation.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField, Min(1f)] private float maximumHealth = 100f;

        [Header("Critical injury")]
        [SerializeField, Min(1)] internal float criticalThreshold = 30;
        [SerializeField, Range(.2f,1)] internal float injuredSpeed = .53f;
        [SerializeField, Min(1)] internal float treatmentCooldown = 45;
        internal bool Critical => !IsDead && CurrentHealth < criticalThreshold;
        internal float NextTreatment { get; private set; }
        internal bool Treat(bool bedside)
        {
            if (IsDead || Time.time < NextTreatment || (CurrentHealth >= MaximumHealth &&
                (!bedside || vitals.Oxygen >= vitals.MaximumOxygen))) return false;
            RestoreHealth(bedside ? 50 : 20);
            if (bedside) vitals.RefillOxygen();
            NextTreatment = Time.time + treatmentCooldown;
            var inventory = GetComponent<Inventory.PlayerInventory>();
            if (inventory)
                foreach (var item in inventory.StarterDefinitions)
                    if (item && item.UseEffect == Inventory.ItemUseEffect.RestoreHealth)
                    {
                        GetComponent<DiveInteraction>()?.PlayTreatment(item);
                        break;
                    }
            return true;
        }

        [Header("Suffocation")]
        [SerializeField] private PlayerVitals vitals;
        [SerializeField, Min(0f)] private float suffocationOxygenThreshold = 0.1f;
        [SerializeField, Min(0f)] private float suffocationDamagePerSecond = 5f;

        [Header("Events")]
        [SerializeField] private UnityEvent damaged;
        [SerializeField] private UnityEvent died;
        [SerializeField] private UnityEvent revived;

        public event Action<float> HealthChanged;
        public event Action Died;
        public event Action Revived;

        public float CurrentHealth { get; private set; }
        public float MaximumHealth => maximumHealth;
        public float HealthNormalized => maximumHealth > 0f ? CurrentHealth / maximumHealth : 0f;
        public bool IsDead { get; private set; }
        internal bool GodMode { get; set; }
        internal float GuardianShieldUntil { get; private set; }
        internal bool GuardianShield => Time.time < GuardianShieldUntil;
        internal void GuardianHit(float fraction,float seconds)
        {
            if (IsDead || GodMode || GuardianShield) return;
            GuardianShieldUntil = Time.time + Mathf.Max(0,seconds);
            Damage(maximumHealth * Mathf.Clamp01(fraction));
        }

        public void ApplyNetworkState(float health)
        {
            bool wasDead = IsDead;
            IsDead = health <= 0;
            if (CurrentHealth != health)
            {
                CurrentHealth = health;
                HealthChanged?.Invoke(health);
            }
            if (IsDead != wasDead)
            {
                if (IsDead) Died?.Invoke();
                else Revived?.Invoke();
            }
        }

        private void Awake()
        {
            if (vitals == null)
                vitals = GetComponent<PlayerVitals>();
            CurrentHealth = maximumHealth;
        }

        private void Update()
        {
            if (IsDead || vitals == null)
                return;

            if (vitals.HeadUnderwater && vitals.Oxygen <= suffocationOxygenThreshold)
                ApplyDamage(suffocationDamagePerSecond * Time.deltaTime);
        }

        public void Configure(PlayerVitals playerVitals)
        {
            vitals = playerVitals;
        }

        // No impact impulses, wounds, death callbacks or knockback on crew hits.
        internal void PlayfulHit(float amount)
        {
            if(IsDead || GodMode || GuardianShield || CurrentHealth<=1 || amount<=0) return;
            // Don't push a healthy teammate across the movement-penalty threshold.
            CurrentHealth=Mathf.Max(Critical?1:criticalThreshold,CurrentHealth-amount);
            HealthChanged?.Invoke(CurrentHealth);
        }

        public void ApplyDamage(float amount)
        {
            if (!GuardianShield) Damage(amount);
        }

        void Damage(float amount)
        {
            if (GodMode || IsDead || amount <= 0f || (vitals && vitals.GodMode))
                return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            damaged?.Invoke();
            HealthChanged?.Invoke(CurrentHealth);
            if (CurrentHealth > 0f)
                return;

            IsDead = true;
            died?.Invoke();
            Died?.Invoke();
        }

        public bool RestoreHealth(float amount)
        {
            if (IsDead || amount <= 0f || CurrentHealth >= maximumHealth)
                return false;

            CurrentHealth = Mathf.Min(maximumHealth, CurrentHealth + amount);
            HealthChanged?.Invoke(CurrentHealth);
            return true;
        }

        public void Revive()
        {
            GuardianShieldUntil = 0;
            CurrentHealth = maximumHealth;
            IsDead = false;
            revived?.Invoke();
            HealthChanged?.Invoke(CurrentHealth);
            Revived?.Invoke();
        }

        private void OnValidate()
        {
            maximumHealth = Mathf.Max(1f, maximumHealth);
            suffocationOxygenThreshold = Mathf.Max(0f, suffocationOxygenThreshold);
            suffocationDamagePerSecond = Mathf.Max(0f, suffocationDamagePerSecond);
            if (!Application.isPlaying)
                CurrentHealth = maximumHealth;
        }
    }
}
