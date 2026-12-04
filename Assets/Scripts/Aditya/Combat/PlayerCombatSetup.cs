using System.Text.RegularExpressions;
using UnityEngine;
using StealMan.Combat;
using StealMan.UI;
using Mohit.MetaSystems;

namespace StealMan.Combat
{
    /// <summary>
    /// Auto-initializes Player combat components (PlayerHealth, PlayerWeapon, CombatHUD)
    /// and configures the two-hand held firearm attached to PlayerVisual with IK.
    /// Ensures seamless, robust weapon handling across all campaign levels L04–L10.
    /// </summary>
    public class PlayerCombatSetup : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureCombatSystems()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnCombatSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnCombatSceneLoaded;
            OnCombatSceneLoaded(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
        }

        private void Start()
        {
            ConfigurePlayerCombat();
        }

        public void ConfigurePlayerCombat()
        {
            var levelMatch = Regex.Match(gameObject.scene.name, @"^L(\d+)_Integration$");
            if (!levelMatch.Success) return;
            int levelNum = int.Parse(levelMatch.Groups[1].Value);
            if (levelNum < 3) return;

            // 1. Ensure PlayerHealth
            var health = GetComponent<PlayerHealth>();
            if (health == null)
            {
                health = gameObject.AddComponent<PlayerHealth>();
            }

            // 1.5 Ensure Procedural / Humanoid CQC Melee Combat & Cover System (L03-L10)
            var melee = GetComponent<PlayerMeleeCombat>();
            if (melee == null)
            {
                melee = gameObject.AddComponent<PlayerMeleeCombat>();
            }
            if (GetComponent<PlayerCoverSystem>() == null)
            {
                gameObject.AddComponent<PlayerCoverSystem>();
            }

            // 2.5 Ensure FocusAbilityController
            var focusAbility = GetComponent<FocusAbilityController>();
            if (focusAbility == null)
            {
                focusAbility = gameObject.AddComponent<FocusAbilityController>();
            }

            // Apply unlocked Operative Techniques (L03-L10)
            var saveMgr = SaveManager.Instance;
            if (saveMgr != null)
            {
                if (saveMgr.HasTechnique(OperativeTechnique.TriggerFinger))
                {
                    var ps = PointShootingController.Instance;
                    if (ps == null) ps = GetComponent<PointShootingController>();
                    if (ps != null) ps.ApplyTechniqueModifiers(1, 0.75f);
                }
                if (saveMgr.HasTechnique(OperativeTechnique.SpectralEndurance))
                {
                    var walk = FindAnyObjectByType<ShadowWalkAbility>();
                    if (walk != null) walk.MaxLeashLength = Mathf.Max(walk.MaxLeashLength, 32f);
                }
                if (saveMgr.HasTechnique(OperativeTechnique.SilentSpecialist))
                {
                    melee.SetBonusStealthFocus(15f);
                    focusAbility.SetBonusInterruptFocus(10f);
                }
            }

            // L03 only uses health + Focus + CQC; firearms activate from L04 onward
            if (levelNum < 4) return;

            // 2. Ensure PlayerWeapon
            var weapon = GetComponent<PlayerWeapon>();
            if (weapon == null)
            {
                weapon = gameObject.AddComponent<PlayerWeapon>();
            }

            if (saveMgr != null && saveMgr.HasTechnique(OperativeTechnique.BlackSiteArsenal))
            {
                weapon.ApplyArsenalUpgrade(18, 1.05f, true);
            }

            // 2.6 Ensure PlayerFlashlight for dark/blackout sectors
            var flashlight = GetComponent<StealMan.Lighting.PlayerFlashlight>();
            if (flashlight == null)
            {
                flashlight = gameObject.AddComponent<StealMan.Lighting.PlayerFlashlight>();
            }

            // Determine if weapon is unlocked:
            // In L04, player starts unarmed and must deliberately acquire the carbine (via guard disarm or armory pickup).
            // In L05–L10, if weapon was acquired or player reached L05+, carbine is active.
            bool weaponUnlocked = false;
            if (levelNum > 4)
            {
                weaponUnlocked = true;
            }
            else if (levelNum == 4)
            {
                weaponUnlocked = PlayerPrefs.GetInt("WeaponAcquired_L04", 0) == 1;
            }

            weapon.enabled = weaponUnlocked;

            // 3. Ensure PlayerVisual and Animator setup
            var playerVisual = transform.Find("PlayerVisual");
            var animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                var pose = animator.GetComponent<PlayerWeaponPose>();
                if (pose == null) pose = animator.gameObject.AddComponent<PlayerWeaponPose>();
            }

            // 4. Attach/Build PlayerCarbine under PlayerVisual
            Transform visualParent = playerVisual != null ? playerVisual : transform;
            AttachWeaponVisual(weapon, visualParent);

            var carbineObj = visualParent.Find("PlayerCarbine");
            if (carbineObj != null)
            {
                carbineObj.gameObject.SetActive(weaponUnlocked);
            }

            // 5. Bind Muzzle
            foreach (var socket in GetComponentsInChildren<Transform>(true))
            {
                if (socket.name == "Muzzle" && socket.parent != null && socket.parent.name == "PlayerCarbine")
                {
                    weapon.BindMuzzle(socket);
                    break;
                }
            }

            // 6. Refresh IK sockets on PlayerWeaponPose
            if (animator != null)
            {
                var pose = animator.GetComponent<PlayerWeaponPose>();
                if (pose != null) pose.FindWeaponSockets();
            }

            // 7. Tactical Operative Scale & Cinematic Over-The-Shoulder Camera Framing (~2.1m, subtle shoulder offset)
            transform.localScale = Vector3.one; // Strictly lock player root scale to (1, 1, 1)

            if (playerVisual != null)
            {
                playerVisual.localScale = new Vector3(0.92f, 0.92f, 0.92f);
            }

            var tpFollow = FindAnyObjectByType<Unity.Cinemachine.CinemachineThirdPersonFollow>();
            if (tpFollow != null)
            {
                tpFollow.CameraDistance = 3.0f;
                tpFollow.ShoulderOffset = new Vector3(0.38f, 0.58f, 0f);
            }
        }

        private void AttachWeaponVisual(PlayerWeapon weapon, Transform visualParent)
        {
            // Remove misplaced PlayerCarbine instances outside visualParent
            var allChildren = GetComponentsInChildren<Transform>(true);
            foreach (var t in allChildren)
            {
                if (t != null && t.name == "PlayerCarbine" && t.parent != visualParent)
                {
                    DestroyImmediate(t.gameObject);
                }
            }

            var existingGun = visualParent.Find("PlayerCarbine");
            if (existingGun != null)
            {
                // Verify required sockets exist
                if (existingGun.Find("RightHandGrip") == null || existingGun.Find("LeftHandGrip") == null || existingGun.Find("Muzzle") == null)
                {
                    DestroyImmediate(existingGun.gameObject);
                    existingGun = null;
                }
            }

            if (existingGun == null)
            {
                var prefab = Resources.Load<GameObject>("PlayerCarbine");
                GameObject gunObj;
                if (prefab != null)
                {
                    gunObj = Instantiate(prefab, visualParent);
                    gunObj.name = "PlayerCarbine";
                }
                else
                {
                    gunObj = new GameObject("PlayerCarbine");
                    gunObj.transform.SetParent(visualParent, false);
                }

                gunObj.transform.localPosition = new Vector3(0.22f, 1.12f, 0.36f);
                gunObj.transform.localRotation = Quaternion.identity;
            }
        }

        private static void OnCombatSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            CombatPhysics.TerminalState = false;
            var match = Regex.Match(scene.name, @"^L(\d+)_Integration$");
            if (!match.Success || int.Parse(match.Groups[1].Value) < 3) return;

            if (FindAnyObjectByType<StealMan.Enemies.EncounterNavigation>() == null)
            {
                new GameObject("EncounterNavigation").AddComponent<StealMan.Enemies.EncounterNavigation>();
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            var setup = player.GetComponent<PlayerCombatSetup>();
            if (setup == null) setup = player.AddComponent<PlayerCombatSetup>();
            setup.ConfigurePlayerCombat();

            if (FindAnyObjectByType<CombatHUD>() == null)
            {
                new GameObject("CombatHUD").AddComponent<CombatHUD>();
            }

            // In L04, place a deliberate Armory weapon pickup near the bridge entrance if none exists
            if (match.Success && int.Parse(match.Groups[1].Value) == 4)
            {
                EnsureL04WeaponPickup();
            }
        }

        private static void EnsureL04WeaponPickup()
        {
            if (GameObject.Find("ArmoryWeaponPickup") != null) return;

            // Spawn deliberate weapon pickup near bridge entrance catwalk
            var pickupObj = new GameObject("ArmoryWeaponPickup");
            pickupObj.transform.position = new Vector3(0.5f, 0.4f, 48.0f); // Guard encounter start / bridge threshold
            var pickup = pickupObj.AddComponent<WeaponUnlockPickup>();
        }
    }
}
