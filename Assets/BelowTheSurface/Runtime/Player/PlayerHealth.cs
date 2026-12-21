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

        public void ApplyDamage(float amount)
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
