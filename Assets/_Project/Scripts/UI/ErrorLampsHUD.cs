using System.Collections;
using TMPro;
using TribunalDasAlmas.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Régua metálica compacta na HUD superior / Zona A com 5 lâmpadas indicadoras de glosa diária
    /// (1ª em âmbar de advertência; 2ª a 5ª em vermelho carmim), feedback flutuante de multa
    /// e badge compacto de Combo / Ritmo de Triagem ("RITMO x3+", dourado #D4AF37).
    /// </summary>
    public class ErrorLampsHUD : MonoBehaviour
    {
        private const int LampCount = Act1UpgradeCatalog.MaxDailyErrorLamps;

        private static readonly Color ColorSteelFrame = new Color32(0x34, 0x3C, 0x47, 0xFF);      // #343C47
        private static readonly Color ColorMahoganyBorder = new Color32(0x2E, 0x23, 0x1E, 0xFF);  // #2E231E
        private static readonly Color ColorPanelDark = new Color32(0x1C, 0x20, 0x26, 0xEE);       // #1C2026
        private static readonly Color ColorLampRingDark = new Color32(0x10, 0x13, 0x17, 0xFF);
        private static readonly Color ColorLampOff = new Color32(0x2A, 0x30, 0x38, 0xFF);
        private static readonly Color ColorAmberWarn = new Color32(0xD4, 0xAF, 0x37, 0xFF);       // #D4AF37
        private static readonly Color ColorCrimsonError = new Color32(0x9E, 0x2A, 0x2B, 0xFF);    // #9E2A2B
        private static readonly Color ColorCrimsonGlow = new Color32(0xE0, 0x4E, 0x4E, 0xFF);
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);      // #DFD5C0

        [Header("Tipografia (Opcional — Bloco 6C/7B)")]
        [SerializeField] private TMP_FontAsset titleFontAsset;
        [SerializeField] private TMP_FontAsset uiFontAsset;

        private Canvas _canvas;
        private GameObject _hudRoot;
        private readonly Image[] _lampFills = new Image[LampCount];
        private readonly RectTransform[] _lampContainers = new RectTransform[LampCount];
        private TextMeshProUGUI _glosaHeaderText;

        private GameObject _streakBadgeObj;
        private RectTransform _streakBadgeRect;
        private TextMeshProUGUI _streakBadgeText;

        private TextMeshProUGUI _floatingFeedbackText;
        private RectTransform _floatingFeedbackRect;

        private Texture2D _circleTexture;
        private Sprite _circleSprite;
        private int _currentErrors;
        private Coroutine _floatingCoroutine;
        private Coroutine _lampPulseCoroutine;
        private Coroutine _streakPulseCoroutine;

        private void Awake()
        {
            BuildHudCanvas();
            ResetForNewDay();
        }

        private void OnDestroy()
        {
            if (_circleSprite != null)
            {
                Destroy(_circleSprite);
                _circleSprite = null;
            }

            if (_circleTexture != null)
            {
                Destroy(_circleTexture);
                _circleTexture = null;
            }
        }

        private void Update()
        {
            if (_hudRoot == null)
            {
                return;
            }

            bool shouldHide = MainMenuUI.IsMenuOrTitleCardOpen ||
                              PauseMenuUI.IsPaused ||
                              GameOverUI.IsGameOverOpen ||
                              EndingScreenUI.IsEndingOpen ||
                              EndOfDayLedgerUI.IsLedgerOpen ||
                              Act1NarrativeBeatsController.IsInterludeOpen;

            if (_hudRoot.activeSelf == shouldHide)
            {
                _hudRoot.SetActive(!shouldHide);
            }
        }

        /// <summary>
        /// Apaga todas as 5 lâmpadas e oculta o badge de Ritmo para o novo expediente.
        /// </summary>
        public void ResetForNewDay()
        {
            BuildHudCanvas();
            SetErrorCountImmediate(0);
            SetStreak(0, 0);
            ClearFloatingFeedback();
        }

        /// <summary>
        /// Atualiza imediatamente a quantidade de lâmpadas acesas sem animação nem áudio.
        /// </summary>
        public void SetErrorCountImmediate(int dailyErrorNumber)
        {
            BuildHudCanvas();
            _currentErrors = Mathf.Clamp(dailyErrorNumber, 0, LampCount);

            for (int i = 0; i < LampCount; i++)
            {
                if (_lampFills[i] == null)
                {
                    continue;
                }

                bool isLit = i < _currentErrors;
                if (!isLit)
                {
                    _lampFills[i].color = ColorLampOff;
                }
                else if (i == 0)
                {
                    _lampFills[i].color = ColorAmberWarn;
                }
                else
                {
                    _lampFills[i].color = ColorCrimsonGlow;
                }

                if (_lampContainers[i] != null)
                {
                    _lampContainers[i].localScale = Vector3.one;
                }
            }

            if (_glosaHeaderText != null)
            {
                _glosaHeaderText.text = _currentErrors >= LampCount ? "GLOSAS 5+" : "GLOSAS";
                _glosaHeaderText.color = _currentErrors >= 2 ? ColorCrimsonGlow : ColorPaperCream;
            }
        }

        /// <summary>
        /// Acende a próxima lâmpada de glosa com pulso, som de alerta e feedback flutuante da multa.
        /// </summary>
        public void RegisterError(int dailyErrorNumber, int fineCredits)
        {
            BuildHudCanvas();
            SetErrorCountImmediate(dailyErrorNumber);

            int pulsedIndex = Mathf.Clamp(dailyErrorNumber - 1, 0, LampCount - 1);
            if (gameObject.activeInHierarchy && _lampContainers[pulsedIndex] != null)
            {
                if (_lampPulseCoroutine != null)
                {
                    StopCoroutine(_lampPulseCoroutine);
                }
                _lampPulseCoroutine = StartCoroutine(PulseRectRoutine(_lampContainers[pulsedIndex], 1.38f, 0.28f));
            }

            AudioManager.Instance?.PlayKaelInfraction();

            string msg = fineCredits <= 0
                ? "ADVERTÊNCIA (0 CR)"
                : $"-{fineCredits} CR (GLOSA #{dailyErrorNumber})";
            Color msgColor = fineCredits <= 0 ? ColorAmberWarn : new Color32(0xFF, 0x7A, 0x7A, 0xFF);
            TriggerFloatingFeedback(msg, msgColor);
        }

        /// <summary>
        /// Atualiza o badge dourado de Combo/Ritmo ("RITMO xN", visível a partir de 3 acertos seguidos).
        /// </summary>
        public void SetStreak(int currentStreak, int bonusCreditsEarned = 0)
        {
            BuildHudCanvas();

            bool showStreak = currentStreak >= Act1UpgradeCatalog.StreakThreshold;
            if (_streakBadgeObj != null)
            {
                _streakBadgeObj.SetActive(showStreak);
            }

            if (showStreak && _streakBadgeText != null)
            {
                _streakBadgeText.text = $"RITMO x{currentStreak}";

                if (gameObject.activeInHierarchy && _streakBadgeRect != null)
                {
                    if (_streakPulseCoroutine != null)
                    {
                        StopCoroutine(_streakPulseCoroutine);
                    }
                    _streakPulseCoroutine = StartCoroutine(PulseRectRoutine(_streakBadgeRect, 1.18f, 0.22f));
                }
            }

            if (bonusCreditsEarned > 0)
            {
                TriggerFloatingFeedback($"+{bonusCreditsEarned} CR (RITMO x{currentStreak})", ColorAmberWarn);
            }
        }

        private void ClearFloatingFeedback()
        {
            if (_floatingCoroutine != null)
            {
                StopCoroutine(_floatingCoroutine);
                _floatingCoroutine = null;
            }

            if (_floatingFeedbackText != null)
            {
                _floatingFeedbackText.gameObject.SetActive(false);
                _floatingFeedbackText.text = string.Empty;
            }
        }

        private void TriggerFloatingFeedback(string message, Color color)
        {
            if (_floatingFeedbackText == null)
            {
                return;
            }

            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            if (_floatingCoroutine != null)
            {
                StopCoroutine(_floatingCoroutine);
            }

            _floatingCoroutine = StartCoroutine(FloatingFeedbackRoutine(message, color));
        }

        private IEnumerator FloatingFeedbackRoutine(string message, Color color)
        {
            _floatingFeedbackText.text = message;
            _floatingFeedbackText.color = color;
            _floatingFeedbackText.gameObject.SetActive(true);

            Vector2 baseMin = new Vector2(0.686f, 0.668f);
            Vector2 baseMax = new Vector2(0.988f, 0.715f);
            const float duration = 1.8f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float lift = Mathf.SmoothStep(0f, 0.032f, t);

                if (_floatingFeedbackRect != null)
                {
                    _floatingFeedbackRect.anchorMin = new Vector2(baseMin.x, baseMin.y + lift);
                    _floatingFeedbackRect.anchorMax = new Vector2(baseMax.x, baseMax.y + lift);
                }

                float alpha = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
                Color c = color;
                c.a = alpha;
                _floatingFeedbackText.color = c;
                yield return null;
            }

            _floatingFeedbackText.gameObject.SetActive(false);
            _floatingCoroutine = null;
        }

        private static IEnumerator PulseRectRoutine(RectTransform target, float peakScale, float duration)
        {
            if (target == null)
            {
                yield break;
            }

            float half = Mathf.Max(0.05f, duration * 0.5f);
            float elapsed = 0f;

            while (elapsed < half)
            {
                elapsed += Time.unscaledDeltaTime;
                float s = Mathf.Lerp(1f, peakScale, Mathf.Clamp01(elapsed / half));
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < half)
            {
                elapsed += Time.unscaledDeltaTime;
                float s = Mathf.Lerp(peakScale, 1f, Mathf.Clamp01(elapsed / half));
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }

            target.localScale = Vector3.one;
        }

        private void BuildHudCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureCircleSprite();

            GameObject canvasObj = new GameObject("UI_ErrorLampsHUDCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 70;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _hudRoot = new GameObject("ErrorLampsHUD_Root");
            _hudRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRect = _hudRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // Régua metálica compacta abaixo do Placar/Relógio e à direita da legenda (sem sobrepor nada)
            GameObject barFrame = new GameObject("GlosaLamps_MetallicBar");
            barFrame.transform.SetParent(_hudRoot.transform, false);
            RectTransform barRect = barFrame.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.686f, 0.610f);
            barRect.anchorMax = new Vector2(0.892f, 0.662f);
            barRect.offsetMin = Vector2.zero;
            barRect.offsetMax = Vector2.zero;
            Image barBorderImg = barFrame.AddComponent<Image>();
            barBorderImg.color = ColorSteelFrame;
            barBorderImg.raycastTarget = false;

            GameObject barInner = new GameObject("Inner");
            barInner.transform.SetParent(barFrame.transform, false);
            RectTransform innerRect = barInner.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(3f, 3f);
            innerRect.offsetMax = new Vector2(-3f, -3f);
            Image barBgImg = barInner.AddComponent<Image>();
            barBgImg.color = ColorPanelDark;
            barBgImg.raycastTarget = false;

            GameObject headerObj = new GameObject("Glosa_HudLabel");
            headerObj.transform.SetParent(barInner.transform, false);
            RectTransform hRect = headerObj.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0.03f, 0.08f);
            hRect.anchorMax = new Vector2(0.32f, 0.92f);
            hRect.offsetMin = Vector2.zero;
            hRect.offsetMax = Vector2.zero;
            _glosaHeaderText = headerObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_glosaHeaderText, "GLOSAS", 17f, FontStyles.Bold, TextAlignmentOptions.Center, ColorPaperCream, preferUiFont: true);

            // 5 Lâmpadas circulares indicadoras
            float lampStartX = 0.34f;
            float lampStep = 0.128f;
            for (int i = 0; i < LampCount; i++)
            {
                float cx = lampStartX + i * lampStep + (lampStep * 0.5f);

                GameObject ringObj = new GameObject($"Lamp_{i + 1}");
                ringObj.transform.SetParent(barInner.transform, false);
                RectTransform ringRect = ringObj.AddComponent<RectTransform>();
                ringRect.anchorMin = new Vector2(cx, 0.5f);
                ringRect.anchorMax = new Vector2(cx, 0.5f);
                ringRect.sizeDelta = new Vector2(30f, 30f);
                Image ringImg = ringObj.AddComponent<Image>();
                ringImg.sprite = _circleSprite;
                ringImg.color = ColorLampRingDark;
                ringImg.raycastTarget = false;
                _lampContainers[i] = ringRect;

                GameObject fillObj = new GameObject("Bulb");
                fillObj.transform.SetParent(ringObj.transform, false);
                RectTransform fillRect = fillObj.AddComponent<RectTransform>();
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = new Vector2(4f, 4f);
                fillRect.offsetMax = new Vector2(-4f, -4f);
                Image fillImg = fillObj.AddComponent<Image>();
                fillImg.sprite = _circleSprite;
                fillImg.color = ColorLampOff;
                fillImg.raycastTarget = false;
                _lampFills[i] = fillImg;
            }

            // Badge compacto de Ritmo (Streak >= 3)
            _streakBadgeObj = new GameObject("Badge_TriageStreak");
            _streakBadgeObj.transform.SetParent(_hudRoot.transform, false);
            _streakBadgeRect = _streakBadgeObj.AddComponent<RectTransform>();
            _streakBadgeRect.anchorMin = new Vector2(0.898f, 0.610f);
            _streakBadgeRect.anchorMax = new Vector2(0.988f, 0.662f);
            _streakBadgeRect.offsetMin = Vector2.zero;
            _streakBadgeRect.offsetMax = Vector2.zero;
            Image streakBorder = _streakBadgeObj.AddComponent<Image>();
            streakBorder.color = ColorAmberWarn;
            streakBorder.raycastTarget = false;

            GameObject streakInner = new GameObject("Inner");
            streakInner.transform.SetParent(_streakBadgeObj.transform, false);
            RectTransform siRect = streakInner.AddComponent<RectTransform>();
            siRect.anchorMin = Vector2.zero;
            siRect.anchorMax = Vector2.one;
            siRect.offsetMin = new Vector2(3f, 3f);
            siRect.offsetMax = new Vector2(-3f, -3f);
            Image siImg = streakInner.AddComponent<Image>();
            siImg.color = ColorMahoganyBorder;
            siImg.raycastTarget = false;

            GameObject streakTxtObj = new GameObject("StreakText");
            streakTxtObj.transform.SetParent(streakInner.transform, false);
            RectTransform stRect = streakTxtObj.AddComponent<RectTransform>();
            stRect.anchorMin = Vector2.zero;
            stRect.anchorMax = Vector2.one;
            stRect.offsetMin = new Vector2(4f, 2f);
            stRect.offsetMax = new Vector2(-4f, -2f);
            _streakBadgeText = streakTxtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_streakBadgeText, "RITMO x3", 17f, FontStyles.Bold, TextAlignmentOptions.Center, ColorAmberWarn, preferUiFont: true);
            _streakBadgeText.enableAutoSizing = true;
            _streakBadgeText.fontSizeMin = 12f;
            _streakBadgeText.fontSizeMax = 18f;
            _streakBadgeObj.SetActive(false);

            // Texto flutuante curto de multa / ritmo
            GameObject floatObj = new GameObject("Glosa_FloatingFeedback");
            floatObj.transform.SetParent(_hudRoot.transform, false);
            _floatingFeedbackRect = floatObj.AddComponent<RectTransform>();
            _floatingFeedbackRect.anchorMin = new Vector2(0.686f, 0.668f);
            _floatingFeedbackRect.anchorMax = new Vector2(0.988f, 0.715f);
            _floatingFeedbackRect.offsetMin = Vector2.zero;
            _floatingFeedbackRect.offsetMax = Vector2.zero;
            _floatingFeedbackText = floatObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_floatingFeedbackText, string.Empty, 20f, FontStyles.Bold, TextAlignmentOptions.Center, ColorAmberWarn, preferUiFont: true);
            floatObj.SetActive(false);
        }

        private void EnsureCircleSprite()
        {
            if (_circleSprite != null)
            {
                return;
            }

            const int size = 32;
            _circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] px = new Color32[size * size];
            float r = (size - 2) * 0.5f;
            float cx = (size - 1) * 0.5f;
            float sqrR = r * r;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cx;
                    byte alpha = (dx * dx + dy * dy) <= sqrR ? (byte)255 : (byte)0;
                    px[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            _circleTexture.SetPixels32(px);
            _circleTexture.Apply();
            _circleSprite = Sprite.Create(_circleTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void ConfigureTmp(
            TextMeshProUGUI tmp,
            string text,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color,
            bool preferUiFont)
        {
            TMP_FontAsset chosenFont = preferUiFont
                ? (uiFontAsset != null ? uiFontAsset : Act1TypographyRuntime.UiFont)
                : (titleFontAsset != null ? titleFontAsset : Act1TypographyRuntime.DocumentFont);

            if (chosenFont != null)
            {
                tmp.font = chosenFont;
            }
            else if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = color;
            tmp.raycastTarget = false;
        }
    }
}
