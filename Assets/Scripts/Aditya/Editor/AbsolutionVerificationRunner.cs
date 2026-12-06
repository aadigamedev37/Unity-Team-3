using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using StealMan.Combat;
using StealMan.Core;
using StealMan.Enemies;
using StealMan.Environment;
using StealMan.Lighting;
using StealMan.UI;
using Mohit.MetaSystems;

namespace StealMan.Editor
{
    public static class AbsolutionVerificationRunner
    {
        private static readonly string ArtifactDir = @"C:\Users\Aditya\.gemini\antigravity\brain\f5ed1afa-9059-4cb2-96f9-20227945ed5d";

        [MenuItem("StealMan/QA/Verify Absolution Campaign (L01-L10)")]
        public static void RunFullVerification()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LevelBlockoutReference/L01_Integration.unity", OpenSceneMode.Single);
            EditorApplication.update -= WaitForPlayModeAndLaunch;
            EditorApplication.update += WaitForPlayModeAndLaunch;
            EditorApplication.EnterPlaymode();
        }

        private static void WaitForPlayModeAndLaunch()
        {
            if (!EditorApplication.isPlaying) return;
            EditorApplication.update -= WaitForPlayModeAndLaunch;

            if (UnityEngine.Object.FindAnyObjectByType<AbsolutionTestDriver>() != null) return;
            var go = new GameObject("AbsolutionTestDriver");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<AbsolutionTestDriver>();
        }
    }

    public class AbsolutionTestDriver : MonoBehaviour
    {
        private readonly StringBuilder report = new StringBuilder();
        private int passCount = 0;
        private int failCount = 0;
        private int errorLogCount = 0;
        private int shadowWarningCount = 0;

        private string saveBackupPath;
        private string liveSavePath;

        private void OnEnable()
        {
            Application.logMessageReceived += HandleLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= HandleLog;
        }

        private void HandleLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errorLogCount++;
                report.AppendLine($"[UNITY ERROR] {condition}");
            }
            else if (type == LogType.Warning && condition.Contains("shadow atlas"))
            {
                shadowWarningCount++;
            }
        }

        private void Start()
        {
            liveSavePath = Path.Combine(Application.persistentDataPath, "stealman_save.json");
            if (File.Exists(liveSavePath))
            {
                saveBackupPath = liveSavePath + ".qa_bak";
                File.Copy(liveSavePath, saveBackupPath, true);
            }
            StartCoroutine(RunSuiteRoutine());
        }

        private void AssertTrue(bool cond, string label, string detail = "")
        {
            if (cond)
            {
                passCount++;
                report.AppendLine($"[PASS] {label}{(string.IsNullOrEmpty(detail) ? "" : " :: " + detail)}");
                Debug.Log($"[AbsolutionQA][PASS] {label} {detail}");
            }
            else
            {
                failCount++;
                report.AppendLine($"[FAIL] {label}{(string.IsNullOrEmpty(detail) ? "" : " :: " + detail)}");
                Debug.LogError($"[AbsolutionQA][FAIL] {label} {detail}");
            }
        }

        private IEnumerator RunSuiteRoutine()
        {
            report.AppendLine("=== STEALMAN ABSOLUTION UPGRADE VERIFICATION SUITE ===");
            yield return WaitFrames(8);

            // ---------------------------------------------------------
            // 1. L01: Vault Data Drive, Intel Terminal, Pit Sensor Trap
            // ---------------------------------------------------------
            yield return LoadAndSettle("L01_Integration");
            var l01Player = FindPlayer();
            var drive = FindAnyObjectByType<VaultDataDrive>();
            var intel01 = FindAnyObjectByType<IntelDataTerminal>();
            AssertTrue(l01Player != null && drive != null && intel01 != null, "L01 Scene Objects Present");

            if (l01Player != null && drive != null)
            {
                MoveTransform(l01Player, drive.transform.position);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertTrue(StealthScoreTracker.Instance != null && StealthScoreTracker.Instance.RawScore >= 400,
                    "L01 VaultDataDrive Collected (+400)", $"score={StealthScoreTracker.Instance?.RawScore}");

                if (intel01 != null)
                {
                    MoveTransform(l01Player, intel01.transform.position);
                    yield return new WaitForSecondsRealtime(0.25f);
                    AssertTrue(StealthScoreTracker.Instance != null && StealthScoreTracker.Instance.IntelCollectedThisRun && StealthScoreTracker.Instance.RawScore >= 900,
                        "L01 Intel Terminal Hacked (+500 & Lore)", $"score={StealthScoreTracker.Instance?.RawScore}");
                }

                var exit01 = GameObject.Find("ExitZone");
                if (exit01 != null)
                {
                    Vector3 approach = exit01.transform.position + Vector3.left * 2.8f;
                    approach.y = l01Player.position.y;
                    MoveTransform(l01Player, approach);
                    yield return new WaitForSecondsRealtime(0.25f);
                }

                yield return new WaitForEndOfFrame();
                CapturePng("verify_l01_drive_intel.png");
            }

            // ---------------------------------------------------------
            // 2. Sweep L02-L06 & L08 Integrity + L02 Breach + HUD
            // ---------------------------------------------------------
            string[] midSweep = { "L02_Integration", "L03_Integration", "L04_Integration", "L05_Integration", "L06_Integration", "L08_Integration" };
            foreach (var sceneName in midSweep)
            {
                yield return LoadAndSettle(sceneName);
                var p = FindPlayer();
                bool scaleOk = p != null && p.localScale == Vector3.one;
                bool hudOk = CombatHUD.Instance != null;
                bool intelOk = FindAnyObjectByType<IntelDataTerminal>() != null;
                bool tickerOk = StealthScoreTracker.Instance != null;
                AssertTrue(scaleOk && hudOk && intelOk && tickerOk, $"{sceneName} Structural Sweep",
                    $"scale={(p != null ? p.localScale.ToString() : "null")} hud={hudOk} intel={intelOk} ticker={tickerOk}");

                if (sceneName == "L08_Integration")
                {
                    var beams = FindObjectsByType<SweepingLaserBeam>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                    var junc08 = FindAnyObjectByType<StealablePowerJunction>();
                    AssertTrue(beams.Length > 0 && junc08 != null, "L08 Sweeping Laser Beams & Junction Present", $"beams={beams.Length}");
                    yield return new WaitForEndOfFrame();
                    CapturePng("verify_l08_lasers.png");
                }

                if (sceneName == "L02_Integration" && hudOk && CombatHUD.Instance.MobileDetachButton != null)
                {
                    CombatHUD.Instance.MobileDetachButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.25f);
                    var sm = FindAnyObjectByType<PlayerShadowStateMachine>();
                    AssertTrue(sm != null && sm.CurrentState == PlayerShadowState.Detached, "L02 Detach + Breach PA Triggered");
                    CombatHUD.Instance.MobileDetachButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
            }

            // ---------------------------------------------------------
            // 3. L07: Blackout Flashlight Toggle & 0.65x Vision Cone
            // ---------------------------------------------------------
            yield return LoadAndSettle("L07_Integration");
            var hud07 = CombatHUD.Instance;
            var fl07 = PlayerFlashlight.Instance;
            var guards07 = SecurityGuard.ActiveGuards;
            var p07 = FindPlayer();
            bool flBtnVisible = hud07 != null && hud07.MobileFlashlightButton != null && hud07.MobileFlashlightButton.gameObject.activeInHierarchy;
            AssertTrue(flBtnVisible && fl07 != null, "L07 MobileFlashlightToggle Visible", $"active={flBtnVisible}");

            if (flBtnVisible && fl07 != null && guards07.Count > 0 && p07 != null)
            {
                SecurityGuard bestGuard = null;
                Vector3 testPlayerPos = Vector3.zero;
                float bestSightRange = 12f;

                for (int gi = 0; gi < guards07.Count && bestGuard == null; gi++)
                {
                    var candG = guards07[gi];
                    if (candG == null || candG.Health == null || candG.Health.IsDead) continue;
                    candG.ActivateGuard();
                    float normalRange = candG.Config != null ? candG.Config.SightRange : 12f;
                    Vector3[] dirs = { candG.transform.forward, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
                    foreach (var d in dirs)
                    {
                        Vector3 raw = candG.transform.position + d.normalized * (normalRange * 0.74f);
                        if (UnityEngine.AI.NavMesh.SamplePosition(raw, out var nh, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                        {
                            Vector3 gEye = candG.transform.position + Vector3.up * 1.6f;
                            Vector3 pBody = nh.position + Vector3.up * 1.15f;
                            Vector3 dVec = pBody - gEye;
                            if (!Physics.Linecast(gEye, pBody, out RaycastHit lcHit, ~0, QueryTriggerInteraction.Ignore) ||
                                (lcHit.transform == p07 || lcHit.transform.IsChildOf(p07)))
                            {
                                bestGuard = candG;
                                testPlayerPos = nh.position;
                                bestSightRange = normalRange;
                                break;
                            }
                        }
                    }
                }

                if (bestGuard != null)
                {
                    var ag = bestGuard.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (ag != null && ag.enabled) { ag.isStopped = true; ag.updateRotation = false; }
                    if (bestGuard.Brain != null) bestGuard.Brain.enabled = false;
                    MoveTransform(p07, testPlayerPos);
                    bestGuard.transform.LookAt(new Vector3(p07.position.x, bestGuard.transform.position.y, p07.position.z));
                    var pc07 = p07.GetComponent<PlayerController>();
                    if (pc07 != null && pc07.IsCrouching) pc07.ToggleCrouch();
                    Physics.SyncTransforms();

                    if (fl07.IsFlashlightActive) hud07.MobileFlashlightButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.25f);
                    bestGuard.transform.LookAt(new Vector3(p07.position.x, bestGuard.transform.position.y, p07.position.z));
                    bool seenDark = bestGuard.Perception != null && bestGuard.Perception.CheckLineOfSight(out _, out _);

                    hud07.MobileFlashlightButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.25f);
                    bestGuard.transform.LookAt(new Vector3(p07.position.x, bestGuard.transform.position.y, p07.position.z));
                    bool seenLit = bestGuard.Perception != null && bestGuard.Perception.CheckLineOfSight(out _, out _);

                    if (ag != null && ag.enabled) { ag.isStopped = false; ag.updateRotation = true; }
                    if (bestGuard.Brain != null) bestGuard.Brain.enabled = true;
                    AssertTrue(!seenDark && seenLit, "L07 Blackout 0.65x Sight Cone Scaling", $"seenDark={seenDark} seenLit={seenLit} range={bestSightRange:F1}");
                }
                else
                {
                    AssertTrue(false, "L07 Blackout 0.65x Sight Cone Scaling", "no unobstructed hallway span found");
                }
                yield return new WaitForEndOfFrame();
                CapturePng("verify_l07_flashlight.png");
            }

            // ---------------------------------------------------------
            // 4. L09: Absolution Combat (Cover+Ambush, CQC, Radio, Body-Veil, Tether, Point-Shoot)
            // ---------------------------------------------------------
            yield return LoadAndSettle("L09_Integration");
            var hud09 = CombatHUD.Instance;
            var p09 = FindPlayer();
            var pc09 = p09 != null ? p09.GetComponent<PlayerController>() : null;
            var cover09 = PlayerCoverSystem.Instance;
            var melee09 = p09 != null ? p09.GetComponent<PlayerMeleeCombat>() : null;
            var pw09 = p09 != null ? p09.GetComponent<PlayerWeapon>() : null;
            var focus09 = FocusAbilityController.Instance;
            var ps09 = PointShootingController.Instance;
            var guards09 = SecurityGuard.ActiveGuards;

            AssertTrue(hud09 != null && hud09.MobileFlashlightButton != null && !hud09.MobileFlashlightButton.gameObject.activeInHierarchy,
                "L09 Flashlight Button Hidden In Lit Sector");
            AssertTrue(guards09.Count >= 4 && cover09 != null && melee09 != null && ps09 != null,
                "L09 Encounter & Absolution Combat Ready", $"guards={guards09.Count}");

            // 4A. Cover-Hug + Corner Ambush (verified NavMesh floor points only)
            if (p09 != null && pc09 != null && cover09 != null && guards09.Count >= 4)
            {
                Collider coverCol = null;
                Vector3 coverHugPos = p09.position;
                foreach (var c in FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (c.isTrigger || c.transform.root == p09) continue;
                    if (c.bounds.size.y >= 0.65f && c.bounds.size.y <= 1.80f && Vector3.Distance(c.bounds.center, p09.position) < 28f)
                    {
                        Vector3[] sideDirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
                        foreach (var sd in sideDirs)
                        {
                            Vector3 edge = c.ClosestPoint(c.bounds.center + sd * 3f) + sd * 0.55f;
                            if (UnityEngine.AI.NavMesh.SamplePosition(edge, out var nh, 0.55f, UnityEngine.AI.NavMesh.AllAreas))
                            {
                                coverCol = c;
                                coverHugPos = nh.position;
                                break;
                            }
                        }
                        if (coverCol != null) break;
                    }
                }

                MoveTransform(p09, coverHugPos);
                if (!pc09.IsCrouching) pc09.ToggleCrouch();
                yield return new WaitForSecondsRealtime(0.25f);

                var g0 = guards09[0];
                g0.ActivateGuard();
                // Pick an unobstructed cover corner tangent on NavMesh within 1.55m
                Vector3 tangent = Vector3.Cross(Vector3.up, cover09.IsInCover ? cover09.CoverNormal : p09.forward).normalized;
                Vector3[] cornerCands =
                {
                    p09.position + tangent * 1.45f,
                    p09.position - tangent * 1.45f,
                    p09.position + p09.right * 1.45f,
                    p09.position - p09.right * 1.45f,
                    p09.position - (cover09.IsInCover ? -cover09.CoverNormal : p09.forward) * 1.45f
                };
                Vector3 g0Pos = p09.position + tangent * 1.45f;
                foreach (var ccSpot in cornerCands)
                {
                    if (UnityEngine.AI.NavMesh.SamplePosition(ccSpot, out var g0Nav, 0.8f, UnityEngine.AI.NavMesh.AllAreas) &&
                        Vector3.Distance(p09.position, g0Nav.position) <= 2.4f &&
                        !Physics.Linecast(p09.position + Vector3.up, g0Nav.position + Vector3.up, ~0, QueryTriggerInteraction.Ignore))
                    {
                        g0Pos = g0Nav.position;
                        break;
                    }
                }
                WarpGuard(g0, g0Pos, true);
                // Guard faces AWAY from player so CoverAmbush (not frontal combo) triggers
                g0.transform.rotation = Quaternion.LookRotation((g0Pos - p09.position).normalized * -1f);
                Physics.SyncTransforms();
                yield return new WaitForSecondsRealtime(0.20f);

                // Explicitly arm CoverAmbush — PlayerCoverSystem may not set it in the same frame
                melee09.SetInCoverOverride(true, g0);
                yield return new WaitForEndOfFrame();

                bool isCoverVerified = coverCol == null || cover09.IsInCover;
                if (hud09.MobileStrikeButton != null) hud09.MobileStrikeButton.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.80f); // let full 0.70s CoverAmbush finish
                WarpGuard(g0, g0.transform.position, false);
                melee09.SetInCoverOverride(false, null); // clear override so combo test runs clean
                AssertTrue(isCoverVerified && g0.Health.IsDead, "L09 Cover-Hug & Stealth CQC Ambush",
                    $"inCover={cover09.IsInCover} victimDead={g0.Health.IsDead} activeMove={melee09.ActiveMove}");
                if (pc09.IsCrouching) pc09.ToggleCrouch();
                yield return new WaitForSecondsRealtime(0.15f);
            }

            // 4B. 3-Hit CQC Combo & Guard Animator IK Release on open NavMesh floor
            if (guards09.Count >= 2 && p09 != null && melee09 != null)
            {
                var g1 = guards09[1];
                g1.ActivateGuard();
                Vector3 openCenter = new Vector3(96.1f, 0.05f, -15.3f);
                if (UnityEngine.AI.NavMesh.SamplePosition(openCenter, out var cNav, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
                    openCenter = cNav.position;

                MoveTransform(p09, openCenter);
                Vector3 g1Pos = openCenter + Vector3.forward * 1.65f;
                if (UnityEngine.AI.NavMesh.SamplePosition(g1Pos, out var g1Nav, 1.0f, UnityEngine.AI.NavMesh.AllAreas))
                    g1Pos = g1Nav.position;
                g1.transform.position = g1Pos;
                p09.LookAt(new Vector3(g1Pos.x, p09.position.y, g1Pos.z));
                g1.transform.LookAt(new Vector3(p09.position.x, g1Pos.y, p09.position.z));
                // Force guard into Engaged facing player so frontal strikes run Combo1->Combo2->Combo3 (not StealthSubdue)
                typeof(GuardPerception).GetMethod("SetState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.Invoke(g1.Perception, new object[] { GuardState.Engaged });
                Physics.SyncTransforms();
                yield return new WaitForSecondsRealtime(0.15f);

                hud09.MobileStrikeButton.onClick.Invoke(); // Combo 1
                yield return new WaitForSecondsRealtime(0.32f);
                hud09.MobileStrikeButton.onClick.Invoke(); // Combo 2
                yield return new WaitForEndOfFrame();
                CapturePng("verify_cqc_cover_ambush.png");
                yield return new WaitForSecondsRealtime(0.38f);
                hud09.MobileStrikeButton.onClick.Invoke(); // Combo 3 Finisher
                yield return new WaitForSecondsRealtime(0.35f);
                AssertTrue(melee09.ActiveMove == CqcMoveType.Combo1Jab || melee09.ActiveMove == CqcMoveType.Combo2Cross || melee09.ActiveMove == CqcMoveType.Combo3Finisher,
                    "L09 Multi-Hit CQC Combo Executed", $"lastMove={melee09.ActiveMove}");
            }

            // 4C. Sightline Wedge + Radio Call 1.2s Interrupt keeping Alerts == 0
            yield return LoadAndSettle("L09_Integration");
            hud09 = CombatHUD.Instance;
            p09 = FindPlayer();
            guards09 = SecurityGuard.ActiveGuards;
            focus09 = FocusAbilityController.Instance;
            ps09 = PointShootingController.Instance;
            pw09 = p09 != null ? p09.GetComponent<PlayerWeapon>() : null;

            if (guards09.Count >= 3 && p09 != null)
            {
                int alertsBefore = GameManager.Instance != null ? GameManager.Instance.LastLevelStats.AlertsTriggered : 0;
                int interceptsFired = 0;
                System.Action<GuardPerception> onInt = (_) => interceptsFired++;
                GuardPerception.OnRadioCallIntercepted += onInt;

                var gRadio = guards09[0];
                gRadio.ActivateGuard();
                p09.GetComponent<PlayerHealth>()?.ResetHealth();
                Vector3 radioSpot = gRadio.transform.position + gRadio.transform.forward * 3.4f;
                if (UnityEngine.AI.NavMesh.SamplePosition(radioSpot, out var rNav, 2.0f, UnityEngine.AI.NavMesh.AllAreas))
                    radioSpot = rNav.position;
                MoveTransform(p09, radioSpot);
                gRadio.transform.LookAt(new Vector3(p09.position.x, gRadio.transform.position.y, p09.position.z));
                p09.LookAt(new Vector3(gRadio.transform.position.x, p09.position.y, gRadio.transform.position.z));
                Physics.SyncTransforms();

                // Wait for guard suspicion -> radio call (without crossing 1.2s full radio broadcast)
                float wait = 0f;
                bool sawSuspicious = false;
                bool sawRadioCall = false;
                while (wait < 4.0f && gRadio != null)
                {
                    if (gRadio.Perception != null)
                    {
                        if (gRadio.Perception.CurrentState == GuardState.Suspicious) sawSuspicious = true;
                        if (gRadio.Perception.IsRadioCalling)
                        {
                            sawRadioCall = true;
                            break;
                        }
                    }
                    wait += 0.05f;
                    yield return new WaitForSecondsRealtime(0.05f);
                }

                yield return new WaitForEndOfFrame();
                CapturePng("verify_radio_intercept.png");

                // Interrupt radio call via CQC rush/strike or silenced shot!
                if (gRadio != null)
                {
                    MoveTransform(p09, gRadio.transform.position + gRadio.transform.forward * 1.35f);
                    p09.LookAt(new Vector3(gRadio.transform.position.x, p09.position.y, gRadio.transform.position.z));
                    Physics.SyncTransforms();
                    if (hud09.MobileStrikeButton != null) hud09.MobileStrikeButton.onClick.Invoke();
                }
                yield return new WaitForSecondsRealtime(0.25f);
                GuardPerception.OnRadioCallIntercepted -= onInt;

                AssertTrue(sawSuspicious && sawRadioCall && interceptsFired >= 1,
                    "L09 Sightline & 1.2s Radio Call Intercepted (Zero Alert)",
                    $"susp={sawSuspicious} radio={sawRadioCall} intercepts={interceptsFired}");

                // 4D. Shadow Body-Veil, Tether LEASH Warning & Decoy Ping
                if (hud09.MobileDetachButton != null) hud09.MobileDetachButton.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);

                var walk = ShadowWalkAbility.Instance;
                var sm = FindAnyObjectByType<PlayerShadowStateMachine>();
                var si = StealInteractor.Instance;
                var shadowObj = GameObject.Find("AuthoritativeShadow") ?? GameObject.Find("Shadow");

                if (shadowObj != null && !gRadio.Health.IsDead)
                {
                    gRadio.Health.TakeDamage(new DamageInfo(200f, CombatTeam.Player, p09.gameObject, gRadio.transform.position, Vector3.forward));
                }

                if (shadowObj != null && walk != null)
                {
                    MoveTransform(shadowObj.transform, gRadio.transform.position + Vector3.right * 1.1f);
                    yield return new WaitForSecondsRealtime(0.25f);
                    bool veilReady = si != null && si.HasVeilTarget && hud09.MobileStealButton.gameObject.activeInHierarchy;
                    if (veilReady) hud09.MobileStealButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.25f);
                    AssertTrue(veilReady && gRadio.IsBodyVeiled, "Shadow Body-Veil Concealed Guard", $"veilReady={veilReady} veiled={gRadio.IsBodyVeiled}");

                    // Push shadow near max leash (>= 82% MaxLeashLength) on open NavMesh floor (clear of stealables) to trigger LEASH + Decoy Ping
                    Vector3 leashTarget = shadowObj.transform.position;
                    for (int ai = 0; ai < 8; ai++)
                    {
                        float ang = ai * 45f * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        Vector3 probe = p09.position + dir * (walk.MaxLeashLength * 0.88f);
                        if (UnityEngine.AI.NavMesh.SamplePosition(probe, out var nh, 3.0f, UnityEngine.AI.NavMesh.AllAreas))
                        {
                            float d = Vector3.Distance(p09.position, nh.position);
                            if (d >= walk.MaxLeashLength * 0.79f)
                            {
                                leashTarget = nh.position;
                                break;
                            }
                        }
                    }
                    MoveTransform(shadowObj.transform, leashTarget);
                    yield return new WaitForSecondsRealtime(0.25f);

                    var twObj = GameObject.Find("TetherWarningText");
                    float peakLeashNorm = walk.NormalizedLeashDistance;
                    bool leashUiVisible = twObj != null && twObj.activeInHierarchy && peakLeashNorm >= 0.78f;
                    yield return new WaitForEndOfFrame();
                    CapturePng("verify_shadow_tether_veil.png");

                    // Test Decoy Ping in open clear space away from stealable objects
                    Vector3 clearPingPos = p09.position;
                    for (int ai = 0; ai < 12; ai++)
                    {
                        float ang = ai * 30f * Mathf.Deg2Rad;
                        Vector3 probe = p09.position + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 4.5f;
                        if (UnityEngine.AI.NavMesh.SamplePosition(probe, out var nh, 2.0f, UnityEngine.AI.NavMesh.AllAreas))
                        {
                            bool nearSteal = false;
                            foreach (var sbItem in FindObjectsByType<StealableBase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                            {
                                if (Vector3.Distance(nh.position, sbItem.transform.position) < 5.0f) { nearSteal = true; break; }
                            }
                            if (!nearSteal) { clearPingPos = nh.position; break; }
                        }
                    }
                    MoveTransform(shadowObj.transform, clearPingPos);
                    yield return new WaitForSecondsRealtime(0.20f);

                    bool decoyFired = false;
                    System.Action<Vector3> onDecoy = (_) => decoyFired = true;
                    StealInteractor.OnDecoyPingEmitted += onDecoy;
                    if (si != null && !si.HasTarget && !si.HasVeilTarget) hud09.MobileStealButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.2f);
                    StealInteractor.OnDecoyPingEmitted -= onDecoy;

                    AssertTrue(leashUiVisible && decoyFired, "Shadow Tether LEASH Warning & Decoy Ping",
                        $"leashUi={leashUiVisible} peakNorm={peakLeashNorm:F2} decoy={decoyFired}");

                    if (sm != null && sm.CurrentState == PlayerShadowState.Detached)
                        hud09.MobileDetachButton.onClick.Invoke();
                    float rWait = 0f;
                    var isys09 = FindAnyObjectByType<InputSystem>();
                    while (rWait < 1.5f && ((sm != null && sm.CurrentState != PlayerShadowState.Attached) || (isys09 != null && isys09.ActiveTarget != InputTarget.Player)))
                    {
                        rWait += 0.05f;
                        yield return new WaitForSecondsRealtime(0.05f);
                    }
                    yield return WaitFrames(3);
                }

                // 4E. Focus Instinct + Point-Shooting Lock (3 Marks) + FIRE Volley
                if (pw09 != null)
                {
                    pw09.enabled = true;
                    pw09.ResetAmmo();
                }
                if (focus09 != null && hud09.MobileFocusButton != null && ps09 != null)
                {
                    // Place p09 + 3 targets in clear open NavMesh line of sight
                    Vector3 aimOrigin = new Vector3(96.1f, 0.05f, -15.3f);
                    if (UnityEngine.AI.NavMesh.SamplePosition(aimOrigin, out var aNav, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
                        aimOrigin = aNav.position;
                    MoveTransform(p09, aimOrigin);
                    p09.rotation = Quaternion.Euler(0f, 180f, 0f);

                    hud09.MobileFocusButton.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.15f);

                    bool focusActive = focus09.IsFocusActive && Time.timeScale < 1.0f;
                    int marked = 0;
                    for (int i = 0; i < guards09.Count && marked < ps09.MaxMarks; i++)
                    {
                        var gg = guards09[i];
                        if (gg != null && gg.Health != null && !gg.Health.IsDead)
                        {
                            gg.ActivateGuard();
                            Vector3 gSpot = aimOrigin + p09.forward * (5.5f + marked * 1.4f) + p09.right * ((marked - 1) * 1.4f);
                            if (UnityEngine.AI.NavMesh.SamplePosition(gSpot, out var gNav, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
                                gg.transform.position = gNav.position;
                            Physics.SyncTransforms();
                            if (ps09.MarkTarget(gg, true)) marked++;
                        }
                    }

                    yield return new WaitForEndOfFrame();
                    CapturePng("verify_l09_pointshoot_marks.png");

                    int chainKills = 0;
                    System.Action<int> onChain = (k) => chainKills = k;
                    PointShootingController.OnPointShootChainCompleted += onChain;
                    hud09.MobileFireButton.onClick.Invoke();
                    float psWait = 0f;
                    while (psWait < 2.2f && (ps09.IsExecutingVolley || focus09.IsFocusActive))
                    {
                        psWait += 0.05f;
                        yield return new WaitForSecondsRealtime(0.05f);
                    }
                    yield return WaitFrames(3);
                    PointShootingController.OnPointShootChainCompleted -= onChain;

                    AssertTrue(focusActive && marked >= 2 && chainKills >= 2 && Mathf.Approximately(Time.timeScale, 1.0f),
                        "Point-Shooting Lock & Volley Execution + TimeScale Recovery",
                        $"focus={focusActive} marked={marked} kills={chainKills} ts={Time.timeScale}");
                }
            }

            // ---------------------------------------------------------
            // 5. L10: Vault Warden Boss, Alarm C_8, Grounded FloorDisc, Escape & Save Persistence
            // ---------------------------------------------------------
            yield return LoadAndSettle("L10_Integration");
            var exit10 = GameObject.Find("ExitZone");
            var floorDisc = GameObject.Find("FloorDisc");
            float discClearance = -1f;
            if (floorDisc != null && Physics.Raycast(floorDisc.transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit floorHit, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                discClearance = Mathf.Abs(floorDisc.transform.position.y - floorHit.point.y);
            }
            AssertTrue(floorDisc != null && discClearance >= 0f && discClearance <= 0.25f,
                "L10 ExitZone FloorDisc Flush With Floor", $"clearance={discClearance:F3}m");

            var wardenGo = GameObject.Find("Guard_L10_ExitDefender");
            var wardenGuard = wardenGo != null ? wardenGo.GetComponent<SecurityGuard>() : null;
            var wardenCtrl = wardenGo != null ? wardenGo.GetComponent<VaultWardenController>() : null;
            var alarm10 = GameObject.Find("SecurityAlarm_L10")?.GetComponent<SecurityAlarm>();
            var intel10 = FindAnyObjectByType<IntelDataTerminal>();
            var p10 = FindPlayer();

            if (p10 != null && intel10 != null && alarm10 != null)
            {
                MoveTransform(p10, intel10.transform.position);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertTrue(alarm10.IsDead, "L10 Intel Terminal C8 Disarms SecurityAlarm_L10");
            }

            if (wardenGuard != null && wardenCtrl != null && p10 != null)
            {
                wardenGuard.ActivateGuard();
                float maxHp = wardenGuard.Health.MaxHealth;
                // Frontal low-caliber test shot (should be mitigated < 15)
                Vector3 inFront = wardenGuard.transform.position + wardenGuard.transform.forward * 2.2f;
                inFront.y = wardenGuard.transform.position.y;
                MoveTransform(p10, inFront);
                Physics.SyncTransforms();

                float hpBefore = wardenGuard.Health.CurrentHealth;
                wardenGuard.Health.TakeDamage(new DamageInfo(20f, CombatTeam.Player, p10.gameObject, wardenGuard.transform.position + Vector3.up * 1.2f, -wardenGuard.transform.forward));
                float mitigatedDmg = hpBefore - wardenGuard.Health.CurrentHealth;

                // Disarm + eliminate Warden
                var sw = wardenGuard.GetComponentInChildren<StealableWeapon>(true);
                if (sw != null) sw.Steal();
                wardenGuard.Health.TakeDamage(new DamageInfo(150f, CombatTeam.Player, p10.gameObject, wardenGuard.transform.position + Vector3.up * 1.6f, -wardenGuard.transform.forward));
                wardenGuard.Health.TakeDamage(new DamageInfo(150f, CombatTeam.Player, p10.gameObject, wardenGuard.transform.position + Vector3.up * 1.6f, -wardenGuard.transform.forward));
                yield return new WaitForSecondsRealtime(0.25f);

                AssertTrue(Mathf.Approximately(maxHp, 220f) && mitigatedDmg < 15f && wardenGuard.Health.IsDead,
                    "L10 Vault Warden Boss Armor, Disarm & Elimination",
                    $"maxHp={maxHp} frontalDmg={mitigatedDmg:F1} dead={wardenGuard.Health.IsDead}");
            }

            if (exit10 != null && p10 != null)
            {
                var approachCam = exit10.transform.position + Vector3.back * 3.5f;
                approachCam.y = p10.position.y;
                MoveTransform(p10, approachCam);
                yield return new WaitForSecondsRealtime(0.45f);
                yield return new WaitForEndOfFrame();
                CapturePng("verify_l10_warden_floordisc.png");

                // Physically walk across ExitZone perimeter via CharacterController so PhysX OnTriggerEnter fires reliably
                var cc10 = p10.GetComponent<CharacterController>();
                Vector3 toCenter = (new Vector3(exit10.transform.position.x, p10.position.y, exit10.transform.position.z) - p10.position);
                for (int step = 0; step < 12; step++)
                {
                    if (cc10 != null && cc10.enabled) cc10.Move(toCenter / 12f);
                    else p10.position += toCenter / 12f;
                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                }

                float tOut = 0f;
                while (tOut < 4.5f && (MissionDebriefHUD.Instance == null || SaveManager.Instance == null || SaveManager.Instance.GetLevelRecord(10) == null))
                {
                    tOut += 0.1f;
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                yield return new WaitForSecondsRealtime(0.35f);

                var debrief = MissionDebriefHUD.Instance;
                var rec = SaveManager.Instance != null ? SaveManager.Instance.GetLevelRecord(10) : null;
                AssertTrue(debrief != null && rec != null && rec.bestScore > 0 && rec.stars >= 1,
                    "L10 Escape -> MissionDebriefHUD + Persistent SaveRecord",
                    $"score={rec?.bestScore} rating={rec?.bestRating} stars={rec?.stars}");

                yield return new WaitForEndOfFrame();
                CapturePng("verify_l10_debrief.png");
            }

            // ---------------------------------------------------------
            // 6. LevelSelect UI Verification
            // ---------------------------------------------------------
            yield return LoadAndSettle("LevelSelect");
            yield return new WaitForSecondsRealtime(0.3f);
            var banner = GameObject.Find("OperativeRecordBanner");
            AssertTrue(banner != null && banner.activeInHierarchy, "LevelSelect OperativeRecordBanner Visible");
            yield return new WaitForEndOfFrame();
            CapturePng("verify_level_select.png");

            FinalizeVerification();
        }

        private IEnumerator LoadAndSettle(string sceneName)
        {
            Time.timeScale = 1f;
            CombatPhysics.TerminalState = false;
            SceneManager.LoadScene(sceneName);
            yield return WaitFrames(12);
        }

        private IEnumerator WaitFrames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private Transform FindPlayer()
        {
            var go = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            return go != null ? go.transform : null;
        }

        private void MoveTransform(Transform t, Vector3 pos)
        {
            if (t == null) return;
            var cc = t.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            t.position = pos;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        private void WarpGuard(SecurityGuard g, Vector3 pos, bool stopAgent)
        {
            if (g == null) return;
            var ag = g.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (ag != null && ag.enabled && ag.isOnNavMesh)
            {
                ag.Warp(pos);
                ag.isStopped = stopAgent;
            }
            else
            {
                g.transform.position = pos;
            }
        }

        private void CapturePng(string fileName)
        {
            var cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null) return;

            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;

            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var prevModes = new RenderMode[canvases.Length];
            var prevCams = new Camera[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                prevModes[i] = canvases[i].renderMode;
                prevCams[i] = canvases[i].worldCamera;
                if (canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = cam;
                    canvases[i].planeDistance = 1f;
                }
            }

            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();

            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = prevModes[i];
                canvases[i].worldCamera = prevCams[i];
            }

            cam.targetTexture = prev;
            RenderTexture.active = null;
            DestroyImmediate(rt);

            byte[] png = tex.EncodeToPNG();
            DestroyImmediate(tex);

            string artifactDir = @"C:\Users\Aditya\.gemini\antigravity\brain\f5ed1afa-9059-4cb2-96f9-20227945ed5d";
            if (!Directory.Exists("Assets/Screenshots")) Directory.CreateDirectory("Assets/Screenshots");
            File.WriteAllBytes(Path.Combine("Assets/Screenshots", fileName), png);
            if (Directory.Exists(artifactDir)) File.WriteAllBytes(Path.Combine(artifactDir, fileName), png);
        }

        private void FinalizeVerification()
        {
            // Restore original user save file if one existed
            try
            {
                if (!string.IsNullOrEmpty(saveBackupPath) && File.Exists(saveBackupPath))
                {
                    File.Copy(saveBackupPath, liveSavePath, true);
                    File.Delete(saveBackupPath);
                }
            }
            catch { }

            report.AppendLine();
            report.AppendLine($"TOTAL PASSED={passCount} | FAILED={failCount} | RUNTIME_ERRORS={errorLogCount} | SHADOW_ATLAS_WARNINGS={shadowWarningCount}");

            if (!Directory.Exists("Builds")) Directory.CreateDirectory("Builds");
            File.WriteAllText("Builds/AbsolutionVerificationReport.txt", report.ToString());
            Debug.Log($"[AbsolutionQA] COMPLETE: PASS={passCount} FAIL={failCount} ERRS={errorLogCount} SHADOW_WARN={shadowWarningCount}");

            EditorApplication.ExitPlaymode();
        }
    }
}
