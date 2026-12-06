using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealMan.Audio;
using StealMan.Enemies;

namespace StealMan.UI
{
    /// <summary>
    /// Hitman: Absolution screen-space directional sightline suspicion wedges around the reticle
    /// plus a crisp "SIGNAL INTERCEPTED" toast when interrupting a guard's 1.2s radio call.
    /// Zero per-frame heap allocations.
    /// </summary>
    public class StealthSightlineArcs : MonoBehaviour
    {
        private const int PoolSize = 6;

        private readonly RectTransform[] arcRoots = new RectTransform[PoolSize];
        private readonly Image[] arcImages = new Image[PoolSize];
        private TMP_Text interceptBanner;
        private CanvasGroup interceptGroup;
        private Coroutine bannerRoutine;
        private Camera cachedCam;
        private float nextSuspicionChimeTime = 0f;
        private Transform cachedPlayer;

        public void Initialize(Transform hudSafeAreaRoot, Sprite arcSprite)
        {
            if (hudSafeAreaRoot == null || arcRoots[0] != null) return;

            for (int i = 0; i < PoolSize; i++)
            {
                var obj = new GameObject($"StealthSightArc_{i}", typeof(RectTransform));
                obj.transform.SetParent(hudSafeAreaRoot, false);
                var rt = (RectTransform)obj.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(260f, 260f);

                var img = obj.AddComponent<Image>();
                img.sprite = arcSprite;
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = false;

                arcRoots[i] = rt;
                arcImages[i] = img;
                obj.SetActive(false);
            }

            // Intercept / Counterplay Micro-Toast above reticle
            var bannerObj = new GameObject("InterceptToastBanner", typeof(RectTransform));
            bannerObj.transform.SetParent(hudSafeAreaRoot, false);
            var bRt = (RectTransform)bannerObj.transform;
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0f, 108f);
            bRt.sizeDelta = new Vector2(420f, 34f);

            interceptGroup = bannerObj.AddComponent<CanvasGroup>();
            interceptGroup.alpha = 0f;
            interceptGroup.blocksRaycasts = false;
            interceptGroup.interactable = false;

            interceptBanner = bannerObj.AddComponent<TextMeshProUGUI>();
            interceptBanner.alignment = TextAlignmentOptions.Center;
            interceptBanner.fontSize = 15f;
            interceptBanner.fontStyle = FontStyles.Bold;
            interceptBanner.color = new Color(0f, 1f, 0.72f, 1f);
            interceptBanner.raycastTarget = false;
            interceptBanner.text = "";
        }

        private void OnEnable()
        {
            GuardPerception.OnRadioCallIntercepted -= HandleRadioIntercepted;
            GuardPerception.OnRadioCallIntercepted += HandleRadioIntercepted;
        }

        private void OnDisable()
        {
            GuardPerception.OnRadioCallIntercepted -= HandleRadioIntercepted;
        }

        public void ShowBanner(string message, Color color)
        {
            if (interceptBanner == null || interceptGroup == null || !gameObject.activeInHierarchy) return;
            interceptBanner.text = message;
            interceptBanner.color = color;
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(AnimateBannerRoutine());
        }

        private void HandleRadioIntercepted(GuardPerception guard)
        {
            EspionageAudio.PlayHitConfirm(true);
            ShowBanner("SIGNAL INTERCEPTED  +15 FOCUS", new Color(0.1f, 1f, 0.72f, 1f));
        }

        private IEnumerator AnimateBannerRoutine()
        {
            interceptGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(1.3f);
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                interceptGroup.alpha = Mathf.Lerp(1f, 0f, t / 0.35f);
                yield return null;
            }
            interceptGroup.alpha = 0f;
        }

        private void LateUpdate()
        {
            if (arcRoots[0] == null) return;
            if (cachedCam == null) cachedCam = Camera.main;
            if (cachedPlayer == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) cachedPlayer = pc.transform;
            }
            if (cachedCam == null || cachedPlayer == null) return;

            int used = 0;
            var guards = SecurityGuard.ActiveGuards;
            Vector3 origin = cachedPlayer.position;
            Vector3 camFwd = Vector3.ProjectOnPlane(cachedCam.transform.forward, Vector3.up).normalized;
            if (camFwd.sqrMagnitude < 0.01f) camFwd = cachedPlayer.forward;

            for (int i = 0; i < guards.Count && used < PoolSize; i++)
            {
                var g = guards[i];
                if (g == null || !g.IsActive || g.Perception == null) continue;

                var state = g.Perception.CurrentState;
                float susp = g.Perception.SuspicionNormalized;
                bool relevant = (state == GuardState.Suspicious && susp > 0.04f)
                             || (state == GuardState.Alert)
                             || (state == GuardState.Engaged)
                             || (state == GuardState.Investigating && susp > 0.12f);
                if (!relevant) continue;

                Vector3 toGuard = Vector3.ProjectOnPlane(g.transform.position - origin, Vector3.up);
                if (toGuard.sqrMagnitude < 0.05f) continue;

                float signedAng = Vector3.SignedAngle(camFwd, toGuard.normalized, Vector3.up);
                // UI Z-rotation clockwise matches negative signed world angle
                arcRoots[used].gameObject.SetActive(true);
                arcRoots[used].localRotation = Quaternion.Euler(0f, 0f, -signedAng);

                Color wedgeColor;
                float alpha;
                if (state == GuardState.Engaged)
                {
                    wedgeColor = new Color(1f, 0.16f, 0.22f);
                    alpha = 0.85f;
                }
                else if (state == GuardState.Alert)
                {
                    float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 16f);
                    wedgeColor = new Color(1f, 0.45f, 0.08f);
                    alpha = 0.92f * pulse;
                }
                else
                {
                    wedgeColor = Color.Lerp(new Color(0.95f, 0.97f, 1f), new Color(1f, 0.78f, 0.12f), susp);
                    alpha = Mathf.Lerp(0.18f, 0.88f, susp);
                    if (susp >= 0.72f && Time.unscaledTime >= nextSuspicionChimeTime)
                    {
                        nextSuspicionChimeTime = Time.unscaledTime + 2.5f;
                        EspionageAudio.PlaySuspicionBlip();
                    }
                }

                float scale = 0.88f + 0.18f * susp;
                arcRoots[used].localScale = new Vector3(scale, scale, 1f);
                arcImages[used].color = new Color(wedgeColor.r, wedgeColor.g, wedgeColor.b, alpha);
                used++;
            }

            for (int i = used; i < PoolSize; i++)
            {
                if (arcRoots[i] != null && arcRoots[i].gameObject.activeSelf)
                    arcRoots[i].gameObject.SetActive(false);
            }
        }
    }
}
