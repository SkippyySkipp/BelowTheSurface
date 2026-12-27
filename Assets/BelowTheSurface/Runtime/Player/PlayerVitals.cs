using BelowTheSurface.Ocean;
using UnityEngine;
using UnityEngine.Events;

namespace BelowTheSurface.Player
{
    /// <summary>Inspector-tunable oxygen and depth state, independent of HUD and movement.</summary>
    public sealed class PlayerVitals : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform breathingPoint;

        [Header("Oxygen")]
        [SerializeField, Min(1f)] private float maximumOxygen = 100f;
        [SerializeField, Min(0f)] private float underwaterDrainPerSecond = 4f;
        [SerializeField, Min(0f)] private float surfaceRecoveryPerSecond = 18f;
        [SerializeField, Min(0f)] private float underwaterGraceSeconds = 1.25f;
        [SerializeField] private UnityEvent oxygenDepleted;

        internal float ClosedCircuitDepth = float.PositiveInfinity;
        private Inventory.FishingProfile pressure;
        [SerializeField, Min(0)] float crushTankFraction=.072f;
        internal float OxygenEfficiency = 1;
        internal bool PoolAir;
        internal bool UnlimitedOxygen { get; set; }
        internal bool InStep;
        internal float DrainRate => underwaterDrainPerSecond / Mathf.Max(.1f, OxygenEfficiency);
        private float submergedTime;
        private bool depletionInvoked;
        internal bool GodMode { get; private set; }

        internal void SetGodMode(bool enabled)
        {
            GodMode = enabled;
            if (!enabled) return;
            submergedTime = 0;
            RefillOxygen();
        }

        public float Oxygen { get; private set; }
        private float tankCapacity;
        public float MaximumOxygen => Mathf.Max(maximumOxygen, tankCapacity);
        public float OxygenNormalized => Mathf.Clamp01(Oxygen / MaximumOxygen);
        public void SetTankCapacity(float capacity)
        {
            tankCapacity = capacity;
            Oxygen = Mathf.Min(Oxygen, MaximumOxygen);
        }
        public float DepthMeters { get; private set; }
        public bool HeadUnderwater { get; private set; }

        public void ApplyNetworkState(float oxygen, float depth)
        {
            Oxygen = oxygen;
            DepthMeters = depth;
            Vector3 sample=breathingPoint ? breathingPoint.position : transform.position + Vector3.up * 1.6f;
            HeadUnderwater = depth > .05f && !(pressure && pressure.InPelican) && !Boats.DivingBell.Dry(sample) && OceanRenderer.Pocket(sample)<=0;
        }

        private void Awake()
        {
            pressure=GetComponent<Inventory.FishingProfile>();
            Oxygen = MaximumOxygen;
            if (breathingPoint == null && Camera.main != null)
                breathingPoint = Camera.main.transform;
        }

        private void OnValidate()
        {
            maximumOxygen = Mathf.Max(1f, maximumOxygen);
            if (!Application.isPlaying)
                Oxygen = maximumOxygen;
        }

        private void Update()
        {
            Vector3 samplePosition = breathingPoint != null ? breathingPoint.position : transform.position + Vector3.up * 1.6f;
            if (!WaterHeightSampler.TrySample(samplePosition, out WaterSample water))
                return;

            DepthMeters = Mathf.Max(0f, water.height - samplePosition.y);
            HeadUnderwater = DepthMeters > 0.05f && !(pressure && pressure.InPelican) && !Boats.DivingBell.Dry(samplePosition) && OceanRenderer.Pocket(samplePosition)<=0;
            // Depth and submersion still drive the ocean, HUD and swimming controls.
            if(PoolAir && pressure && pressure.AtHarbor && DepthMeters<5f){submergedTime=0;return;}
            if (GodMode)
            {
                RefillOxygen();
                return;
            }
            if (HeadUnderwater || pressure && pressure.OverLimit && OceanRenderer.Pocket(samplePosition)>0)
            {
                submergedTime += Time.deltaTime;
                if (UnlimitedOxygen) Oxygen = MaximumOxygen;
                else if (pressure && pressure.OverLimit)
                    Oxygen=Mathf.Max(0,Oxygen-CrushLoss(pressure.Fracture)*Time.deltaTime);
                else if (submergedTime > underwaterGraceSeconds && DepthMeters < ClosedCircuitDepth)
                    Oxygen = Mathf.Max(0f, Oxygen - DrainRate * (InStep?.92f:1) * (1-.03f*(pressure?pressure.Research(1):0)) * Time.deltaTime);
            }
            else
            {
                submergedTime = 0f;
                Oxygen = Mathf.Min(MaximumOxygen, Oxygen + surfaceRecoveryPerSecond * Time.deltaTime);
                if (Oxygen > 0f)
                    depletionInvoked = false;
            }

            if (Oxygen <= 0f && !depletionInvoked)
            {
                depletionInvoked = true;
                oxygenDepleted?.Invoke();
            }
        }

        public void Configure(Transform newBreathingPoint)
        {
            breathingPoint = newBreathingPoint;
            pressure=GetComponent<Inventory.FishingProfile>();
        }

        internal float CrushLoss(float fracture) => Mathf.Max(DrainRate*2.5f,
            MaximumOxygen*crushTankFraction*(1+Mathf.Clamp01(fracture)));

        internal bool Decant(float amount,float reserve)
        {
            if(!float.IsFinite(amount+reserve+Oxygen) || amount<=0 || reserve<=0 ||
                !HeadUnderwater || GodMode || UnlimitedOxygen || Oxygen<amount+reserve)return false;
            Oxygen-=amount;
            return true;
        }

        public void RefillOxygen()
        {
            Oxygen = MaximumOxygen;
            depletionInvoked = false;
        }

        /// <summary>Adds oxygen without exceeding the Inspector-configured maximum.</summary>
        public bool RestoreOxygen(float amount)
        {
            if (amount <= 0f || Oxygen >= MaximumOxygen)
                return false;

            Oxygen = Mathf.Min(MaximumOxygen, Oxygen + amount);
            if (Oxygen > 0f)
                depletionInvoked = false;
            return true;
        }
    }
}
