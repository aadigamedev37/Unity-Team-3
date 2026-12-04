using UnityEngine;
using UnityEngine.UI;

namespace StealMan.Enemies
{
    /// <summary>
    /// Displays a clean, subtle awareness icon/pip above the guard's head.
    /// Only visible during Suspicious, Alert, Investigating, Engaged, or Disarmed states.
    /// Completely avoids huge floating debug text.
    /// </summary>
    public class GuardAwarenessUI : MonoBehaviour
    {
        [SerializeField] private GuardPerception perception;
        [SerializeField] private GuardWeapon weapon;
        [SerializeField] private Transform anchor;
        [SerializeField] private float heightOffset = 2.1f;

        private GameObject canvasObject;
        private CanvasGroup canvasGroup;
        private Image meterImage;
        private Image radioRingImage;
        private TMPro.TextMeshProUGUI radioTag;
        private Camera mainCamera;

        public void Initialize(GuardPerception guardPerception, GuardWeapon guardWeapon)
        {
            perception = guardPerception;
            weapon = guardWeapon;
            SetupUI();
        }

        private void SetupUI()
        {
            if (canvasObject != null) return;

            canvasObject = new GameObject("AwarenessCanvas");
            canvasObject.transform.SetParent(transform, false);
            canvasObject.transform.localPosition = Vector3.up * heightOffset;

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = canvasObject.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1f, 0.25f);
            canvasObject.transform.localScale = Vector3.one * 0.015f;

            canvasGroup = canvasObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;

            // Background meter
            var bgObj = new GameObject("MeterBG");
            bgObj.transform.SetParent(canvasObject.transform, false);
            var bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.1f, 0.1f, 0.1f, 0.6f);
            var bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.sizeDelta = new Vector2(60f, 12f);

            // Fill meter
            var fillObj = new GameObject("MeterFill");
            fillObj.transform.SetParent(bgObj.transform, false);
            meterImage = fillObj.AddComponent<Image>();
            meterImage.color = new Color(1f, 0.8f, 0.1f, 0.9f);
            var fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.sizeDelta = new Vector2(56f, 8f);

            // Telegraphed Radio-Call Interrupt Ring (only visible while IsRadioCalling)
            var radioObj = new GameObject("RadioInterruptRing", typeof(RectTransform));
            radioObj.transform.SetParent(canvasObject.transform, false);
            var rRt = (RectTransform)radioObj.transform;
            rRt.anchoredPosition = new Vector2(0f, 24f);
            rRt.sizeDelta = new Vector2(36f, 36f);
            radioRingImage = radioObj.AddComponent<Image>();
            radioRingImage.sprite = CreateRingSprite();
            radioRingImage.type = Image.Type.Filled;
            radioRingImage.fillMethod = Image.FillMethod.Radial360;
            radioRingImage.fillOrigin = (int)Image.Origin360.Top;
            radioRingImage.fillClockwise = true;
            radioRingImage.color = new Color(1f, 0.45f, 0.08f, 0.95f);

            var tagObj = new GameObject("RadioTag", typeof(RectTransform));
            tagObj.transform.SetParent(radioObj.transform, false);
            var tRt = (RectTransform)tagObj.transform;
            tRt.anchoredPosition = new Vector2(0f, 22f);
            tRt.sizeDelta = new Vector2(120f, 22f);
            radioTag = tagObj.AddComponent<TMPro.TextMeshProUGUI>();
            radioTag.alignment = TMPro.TextAlignmentOptions.Center;
            radioTag.fontSize = 11f;
            radioTag.fontStyle = TMPro.FontStyles.Bold;
            radioTag.color = new Color(1f, 0.52f, 0.12f, 1f);
            radioTag.text = "RADIO!";
            radioObj.SetActive(false);

            mainCamera = Camera.main;
        }

        private void LateUpdate()
        {
            if (perception == null || canvasGroup == null) return;

            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null && canvasObject != null)
            {
                canvasObject.transform.rotation = Quaternion.LookRotation(canvasObject.transform.position - mainCamera.transform.position);
            }

            GuardState state = perception.CurrentState;
            float suspicion = perception.SuspicionNormalized;

            if (state == GuardState.Patrol || state == GuardState.Dead)
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 0f, Time.deltaTime * 3f);
            }
            else
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 1f, Time.deltaTime * 4f);

                if (meterImage != null)
                {
                    if (state == GuardState.Disarmed)
                    {
                        meterImage.rectTransform.localScale = new Vector3(1f, 1f, 1f);
                        meterImage.color = new Color(0.2f, 0.6f, 1f); // Blue for disarmed
                    }
                    else if (state == GuardState.Engaged)
                    {
                        meterImage.rectTransform.localScale = new Vector3(1f, 1f, 1f);
                        meterImage.color = Color.red;
                    }
                    else if (state == GuardState.Alert)
                    {
                        float progress = perception.IsRadioCalling ? perception.RadioCallProgress : 1f;
                        meterImage.rectTransform.localScale = new Vector3(Mathf.Clamp01(progress), 1f, 1f);
                        meterImage.color = new Color(1f, 0.45f, 0.1f);
                    }
                    else if (state == GuardState.Investigating || state == GuardState.Searching)
                    {
                        meterImage.rectTransform.localScale = new Vector3(1f, 1f, 1f);
                        meterImage.color = new Color(1f, 0.9f, 0.2f);
                    }
                    else
                    {
                        meterImage.rectTransform.localScale = new Vector3(Mathf.Clamp01(suspicion), 1f, 1f);
                        meterImage.color = new Color(1f, 0.85f, 0.15f);
                    }
                }

                if (radioRingImage != null)
                {
                    bool calling = state == GuardState.Alert && perception.IsRadioCalling;
                    radioRingImage.gameObject.SetActive(calling);
                    if (calling)
                    {
                        float prog = perception.RadioCallProgress;
                        radioRingImage.fillAmount = Mathf.Max(0.08f, prog);
                        float pulse = 1.0f + 0.28f * Mathf.Sin(Time.unscaledTime * 16f);
                        radioRingImage.rectTransform.localScale = Vector3.one * pulse;
                        radioRingImage.color = Color.Lerp(new Color(1f, 0.65f, 0.12f, 0.95f), new Color(1f, 0.14f, 0.18f, 1f), prog);
                    }
                }
            }
        }

        private static Sprite CreateRingSprite()
        {
            int sz = 48;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            var cols = new Color32[sz * sz];
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    bool onRing = d >= 14f && d <= 21f;
                    cols[y * sz + x] = onRing ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        }
    

private void OnDisable() { if (canvasGroup != null) canvasGroup.alpha = 0f; }
}
}
