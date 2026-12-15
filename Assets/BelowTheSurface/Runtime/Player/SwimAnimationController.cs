using UnityEngine;

namespace BelowTheSurface.Player
{
    /// <summary>
    /// Drives simple first-person swim strokes now and optional Animator parameters later.
    /// Imported character animations can replace the procedural arms without changing movement code.
    /// </summary>
    public sealed class SwimAnimationController : MonoBehaviour
    {
        [Header("Optional Animator")]
        [SerializeField] private Animator animator;
        [SerializeField] private string swimmingParameter = "Swimming";
        [SerializeField] private string speedParameter = "MoveSpeed";

        [Header("Procedural First-Person Arms")]
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [SerializeField, Min(0.1f)] private float strokeFrequency = 1.4f;
        [SerializeField, Range(0f, 80f)] private float strokeAngle = 48f;
        [SerializeField, Min(0f)] private float blendSpeed = 7f;

        private bool swimming;
        private float movementAmount;
        private float blend;
        private bool hasSwimmingParameter;
        private bool hasSpeedParameter;

        private void Awake()
        {
            if (animator == null)
                return;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                hasSwimmingParameter |= parameter.name == swimmingParameter && parameter.type == AnimatorControllerParameterType.Bool;
                hasSpeedParameter |= parameter.name == speedParameter && parameter.type == AnimatorControllerParameterType.Float;
            }
        }

        public void Configure(Transform newLeftArm, Transform newRightArm)
        {
            leftArm = newLeftArm;
            rightArm = newRightArm;
        }

        public void SetMovementState(bool isSwimming, float moveAmount)
        {
            swimming = isSwimming;
            movementAmount = Mathf.Clamp01(moveAmount);
            if (animator != null)
            {
                if (hasSwimmingParameter)
                    animator.SetBool(swimmingParameter, swimming);
                if (hasSpeedParameter)
                    animator.SetFloat(speedParameter, movementAmount, 0.1f, Time.deltaTime);
            }
        }

        private void LateUpdate()
        {
            blend = Mathf.MoveTowards(blend, swimming ? 1f : 0f, blendSpeed * Time.deltaTime);
            AnimateArm(leftArm, 0f, blend);
            AnimateArm(rightArm, Mathf.PI, blend);
        }

        private void AnimateArm(Transform arm, float phaseOffset, float weight)
        {
            if (arm == null)
                return;
            arm.gameObject.SetActive(weight > 0.01f);
            float phase = Time.time * strokeFrequency * Mathf.PI * 2f + phaseOffset;
            float angle = Mathf.Sin(phase) * strokeAngle * Mathf.Lerp(0.35f, 1f, movementAmount) * weight;
            arm.localRotation = Quaternion.Euler(58f + angle, 0f, phaseOffset > 0f ? -14f : 14f);
        }
    }
}
