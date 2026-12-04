using UnityEngine;
using StealMan.Combat;

namespace StealMan.Combat
{
    /// <summary>
    /// Pickup item or restock station that replenishes player reserve ammunition.
    /// Resets on level restart.
    /// </summary>
    public class AmmoPickup : MonoBehaviour
    {
        [SerializeField] private int ammoAmount = 24;
        [SerializeField] private float respawnCooldown = -1f; // -1 means one-time per attempt
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip pickupAudioClip;

        private Collider col;
        private MeshRenderer meshRenderer;
        private float respawnTimer = 0f;
        private bool isCollected = false;

        private void Awake()
        {
            col = GetComponent<Collider>();
            meshRenderer = GetComponent<MeshRenderer>() ?? GetComponentInChildren<MeshRenderer>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (isCollected && respawnCooldown > 0f)
            {
                respawnTimer -= Time.deltaTime;
                if (respawnTimer <= 0f)
                {
                    ResetPickup();
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isCollected) return;

            var playerWeapon = other.GetComponent<PlayerWeapon>() ?? other.GetComponentInParent<PlayerWeapon>();
            if (playerWeapon != null)
            {
                Collect(playerWeapon);
            }
        }

        private void Collect(PlayerWeapon weapon)
        {
            isCollected = true;
            weapon.AddReserveAmmo(ammoAmount);

            if (audioSource != null && pickupAudioClip != null)
            {
                audioSource.PlayOneShot(pickupAudioClip);
            }

            if (col != null) col.enabled = false;
            if (meshRenderer != null) meshRenderer.enabled = false;

            if (respawnCooldown > 0f)
            {
                respawnTimer = respawnCooldown;
            }
        }

        public void ResetPickup()
        {
            isCollected = false;
            respawnTimer = 0f;
            if (col != null) col.enabled = true;
            if (meshRenderer != null) meshRenderer.enabled = true;
        }
    }
}
