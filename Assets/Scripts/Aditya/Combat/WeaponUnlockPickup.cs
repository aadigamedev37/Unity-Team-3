using UnityEngine;
using TMPro;

namespace StealMan.Combat
{
    /// <summary>
    /// Deliberate weapon pickup in L04.
    /// Grants the player the silenced carbine and unlocks weapon usage for the rest of the campaign.
    /// </summary>
    public class WeaponUnlockPickup : MonoBehaviour
    {
        [SerializeField] private float bobSpeed = 2.5f;
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float rotationSpeed = 65f;

        private Vector3 startPos;
        private bool isCollected = false;

        private void Start()
        {
            startPos = transform.position;

            // Visual representation: miniature carbine model / crate
            var carbinePrefab = Resources.Load<GameObject>("PlayerCarbine");
            GameObject visual;
            if (carbinePrefab != null)
            {
                visual = Instantiate(carbinePrefab, transform);
                visual.name = "Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localScale = Vector3.one * 0.9f;
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Visual";
                visual.transform.SetParent(transform, false);
                visual.transform.localScale = new Vector3(0.2f, 0.12f, 0.5f);
                var mat = AssetDatabaseLoader();
                if (mat != null) visual.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            // Remove any colliders from visual child
            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
            {
                Destroy(col);
            }

            // Add trigger sphere collider
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.4f;

            // Halo glow
            var haloLight = gameObject.AddComponent<Light>();
            haloLight.type = LightType.Point;
            haloLight.range = 3.5f;
            haloLight.color = new Color(0f, 0.95f, 1f, 1f);
            haloLight.intensity = 2.0f;

            // Tactical Label
            var labelObj = new GameObject("Label");
            labelObj.transform.SetParent(transform, false);
            labelObj.transform.localPosition = Vector3.up * 0.75f;
            var text = labelObj.AddComponent<TextMeshPro>();
            text.text = "<color=#00F0FF>SEC-CARBINE</color>\n<size=1.2><color=#FFFFFF>[STAND TO EQUIP]</color></size>";
            text.fontSize = 2f;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(3f, 1.2f);
        }

        private Material AssetDatabaseLoader()
        {
            return Resources.Load<Material>("L04Security");
        }

        private void Update()
        {
            if (isCollected) return;

            float newY = startPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            transform.position = new Vector3(startPos.x, newY, startPos.z);
            transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isCollected) return;

            if (other.CompareTag("Player") || other.name == "Player" || other.GetComponent<PlayerHealth>() != null)
            {
                Collect(other.gameObject);
            }
        }

        public void Collect(GameObject player)
        {
            isCollected = true;
            PlayerPrefs.SetInt("WeaponAcquired_L04", 1);
            PlayerPrefs.Save();

            // Enable player weapon
            var weapon = player.GetComponent<PlayerWeapon>() ?? player.GetComponentInParent<PlayerWeapon>();
            if (weapon != null)
            {
                weapon.enabled = true;
            }

            // Show carbine visual
            var playerVisual = player.transform.Find("PlayerVisual") ?? player.transform;
            var gun = playerVisual.Find("PlayerCarbine");
            if (gun != null)
            {
                gun.gameObject.SetActive(true);
            }

            StealMan.Audio.EspionageAudio.PlayRadioChirp();
            var comms = StealMan.Audio.CommsVoiceDatabase.Instance;
            if (comms != null)
            {
                comms.PlayEventComms("first_gun", "FACILITY PA: Security carbine acquired! Silencer equipped (15 body / 45 headshot dmg).");
            }
            else
            {
                StealMan.UI.EspionageHandlerHUD.PostUpdate("FACILITY PA: Security carbine acquired! Silencer equipped (15 body / 45 headshot dmg).");
            }

            Destroy(gameObject, 0.1f);
        }
    }
}
