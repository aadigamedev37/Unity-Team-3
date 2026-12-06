using System.Collections;
using UnityEngine;
using StealMan.Enemies;

namespace StealMan.Combat
{
    /// <summary>
    /// Attached to the enemy's weapon (e.g. SecurityCarbine).
    /// Inherits from StealableBase so StealInteractor natively detects it.
    /// When stolen by the shadow:
    /// - Disarms the guard for disarmDuration (e.g. 6.0s).
    /// - Guard enters Disarmed state and retreats.
    /// - Automatically restores after duration or on level reset.
    /// </summary>
    public class StealableWeapon : StealableBase
    {
        [SerializeField] private SecurityGuard guard;
        [SerializeField] private float disarmDuration = 6.0f;

        private Coroutine restoreCoroutine;

        private void Awake()
        {
            if (guard == null)
            {
                guard = GetComponentInParent<SecurityGuard>();
            }
        }

        private static string lastDisarmVoiceScene = "";

        protected override StealableState GetStateAfterSteal()
        {
            return StealableState.Ghost;
        }

        protected override void OnStateChanged(StealableState newState)
        {
            if (guard == null) guard = GetComponentInParent<SecurityGuard>();

            if (newState == StealableState.Ghost)
            {
                if (guard != null && guard.Weapon != null)
                {
                    guard.Weapon.Disarm(disarmDuration);
                }

                string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                var comms = StealMan.Audio.CommsVoiceDatabase.Instance;
                if (comms != null && lastDisarmVoiceScene != sceneName)
                {
                    lastDisarmVoiceScene = sceneName;
                    comms.PlayEventComms("event_shadow_disarm");
                }
                else
                {
                    StealMan.UI.EspionageHandlerHUD.PostUpdate("FACILITY ALERT: Sentinel disarmed! Guard is retreating!");
                }

                // Deliberately grant weapon unlock if not already acquired
                PlayerPrefs.SetInt("WeaponAcquired_L04", 1);
                PlayerPrefs.Save();
                var p = GameObject.FindWithTag("Player");
                if (p != null)
                {
                    var pw = p.GetComponent<PlayerWeapon>();
                    if (pw != null) pw.enabled = true;
                    var visual = p.transform.Find("PlayerVisual");
                    if (visual != null)
                    {
                        var gun = visual.Find("PlayerCarbine");
                        if (gun != null) gun.gameObject.SetActive(true);
                    }
                }

                if (restoreCoroutine != null) StopCoroutine(restoreCoroutine);
                if (gameObject.activeInHierarchy)
                {
                    restoreCoroutine = StartCoroutine(AutoRestoreRoutine());
                }
            }
            else if (newState == StealableState.Solid)
            {
                if (restoreCoroutine != null)
                {
                    StopCoroutine(restoreCoroutine);
                    restoreCoroutine = null;
                }
                if (guard != null && guard.Weapon != null && guard.Weapon.IsDisarmed)
                {
                    guard.Weapon.RestoreWeapon();
                }
            }
        }

        private IEnumerator AutoRestoreRoutine()
        {
            yield return new WaitForSeconds(disarmDuration);
            Restore();
            restoreCoroutine = null;
        }

        public override bool CanSteal()
        {
            if (guard != null && guard.Health != null && guard.Health.IsDead)
                return false;

            return base.CanSteal();
        }

        public void ResetWeaponSteal()
        {
            if (restoreCoroutine != null)
            {
                StopCoroutine(restoreCoroutine);
                restoreCoroutine = null;
            }
            Restore();
        }
    }
}
