using System.Collections;
using UnityEngine;

namespace BelowTheSurface.Player
{
    /// <summary>Handles death input lockout and an optional timed respawn at the boat.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDeathController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private BoatTestPlayer movement;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Transform respawnPoint;
        [SerializeField] private bool boardOnRespawn;

        [Header("Respawning")]
        [SerializeField] private bool automaticallyRespawn = true;
        [SerializeField, Min(0f)] private float respawnDelay = 3f;

        public bool IsDead => health != null && health.IsDead;
        public void SetSpawn(Transform spawn) => respawnPoint = spawn;

        private void Awake()
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (vitals == null) vitals = GetComponent<PlayerVitals>();
            if (movement == null) movement = GetComponent<BoatTestPlayer>();
            if (characterController == null) characterController = GetComponent<CharacterController>();
        }

        private void OnEnable()
        {
            if (health != null)
                health.Died += HandleDeath;
        }

        private void OnDisable()
        {
            if (health != null)
                health.Died -= HandleDeath;
        }

        public void Configure(PlayerHealth playerHealth, PlayerVitals playerVitals,
            BoatTestPlayer playerMovement, CharacterController controller, Transform newRespawnPoint)
        {
            health = playerHealth;
            vitals = playerVitals;
            movement = playerMovement;
            characterController = controller;
            respawnPoint = newRespawnPoint;
        }

        private void HandleDeath()
        {
            GetComponent<DiveInteraction>()?.DropCarriedItems();
            if (movement != null)
                movement.enabled = false;
            if (!movement || !movement.ServerControlled)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (automaticallyRespawn)
                StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(respawnDelay);
            Respawn();
        }

        [ContextMenu("Respawn Player")]
        public void Respawn()
        {
            if (health == null)
                return;

            if (respawnPoint != null && movement != null && boardOnRespawn)
                movement.Board(respawnPoint);
            else if (respawnPoint != null)
            {
                if (characterController != null) characterController.enabled = false;
                transform.SetPositionAndRotation(respawnPoint.position,
                    Quaternion.Euler(0f, respawnPoint.eulerAngles.y + 180f, 0f));
                if (characterController != null) characterController.enabled = true;
            }

            vitals?.RefillOxygen();
            health.Revive();
            if (movement != null)
                movement.enabled = true;
        }
    }
}
