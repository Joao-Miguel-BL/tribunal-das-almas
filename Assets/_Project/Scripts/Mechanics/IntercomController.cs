using System;
using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace TribunalDasAlmas.Mechanics
{
    /// <summary>
    /// Mecânica M5 — Interfone do Guichê (Zona A).
    /// No Dia 1 exibe mensagem diegética de ferramenta bloqueada pela Diretoria.
    /// A partir do Dia 2, abre uma fita datilografada (#DFD5C0) com até 2 perguntas para a alma:
    /// - Pergunta 1 sempre clicável.
    /// - Pergunta 2 liberada após pesar a relíquia na Balança OU revelar a tarja com a Tinta.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class IntercomController : MonoBehaviour
    {
        private static readonly Color ColorLedUnlocked = new Color32(0xD4, 0xAF, 0x37, 0xFF); // #D4AF37
        private static readonly Color ColorLedLocked = new Color32(0x9E, 0x2A, 0x2B, 0xFF);   // #9E2A2B
        private static readonly Color ColorBackdrop = new Color(0.08f, 0.09f, 0.11f, 0.55f);
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);  // #DFD5C0
        private static readonly Color ColorBorderMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF);
        private static readonly Color ColorInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);
        private static readonly Color ColorBtnEnabled = new Color32(0x4A, 0x54, 0x48, 0xFF);
        private static readonly Color ColorBtnDisabled = new Color32(0x34, 0x3C, 0x47, 0xFF);

        [Header("Referências")]
        [SerializeField] private Act1ShiftManager shiftManager;
        [SerializeField] private DialogueSubtitleUI subtitleUI;
        [SerializeField] private WeighingScaleController weighingScale;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private SpriteRenderer ledRenderer;
        [SerializeField] private TextMeshPro buttonLabelText;

        private BoxCollider2D _buttonCollider;
        private Canvas _intercomCanvas;
        private GameObject _panelRoot;
        private TextMeshProUGUI _panelTitleText;
        private Button _question1Button;
        private Image _question1Image;
        private TextMeshProUGUI _question1Text;
        private Button _question2Button;
        private Image _question2Image;
        private TextMeshProUGUI _question2Text;
        private Button _lucidityButton;
        private Image _lucidityImage;
        private TextMeshProUGUI _lucidityText;

        private bool _isPanelOpen;
        private bool _hasInvestigatedCurrentCase;

        public static bool IsPanelOpen { get; private set; }
        public bool HasInvestigatedCurrentCase => _hasInvestigatedCurrentCase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsPanelOpen = false;
        }

        private void Awake()
        {
            _buttonCollider = GetComponent<BoxCollider2D>();
            BuildIntercomCanvas();
            ClosePanel();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            SubscribeEvents();
            RefreshPhysicalButtonVisual();
        }

        private void Start()
        {
            ResolveDependencies();
            SubscribeEvents();
            RefreshPhysicalButtonVisual();
        }

        private void OnDisable()
        {
            ClosePanel();
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (MainMenuUI.IsMenuOrTitleCardOpen ||
                PauseMenuUI.IsPaused ||
                GameOverUI.IsGameOverOpen ||
                EndingScreenUI.IsEndingOpen ||
                KaelBriefingController.IsAnyModalOpen ||
                EndOfDayLedgerUI.IsLedgerOpen)
            {
                if (_isPanelOpen)
                {
                    ClosePanel();
                }
                return;
            }

            if (_isPanelOpen && WasEscapePressed())
            {
                ClosePanel();
                return;
            }

            if (AuditorManualUI.IsManualOpen ||
                (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                return;
            }

            if (!ResolveCameraIfNeeded())
            {
                return;
            }

            if (!TryReadLeftClick(out Vector2 screenPos))
            {
                return;
            }

            float depth = Mathf.Abs(targetCamera.transform.position.z - transform.position.z);
            Vector3 worldPos = targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, depth));
            Vector2 point2D = new Vector2(worldPos.x, worldPos.y);

            if (_buttonCollider != null && _buttonCollider.OverlapPoint(point2D))
            {
                HandlePhysicalButtonClicked();
            }
        }

        /// <summary>
        /// Fecha imediatamente o painel de perguntas do Interfone.
        /// </summary>
        public void ClosePanel()
        {
            _isPanelOpen = false;
            IsPanelOpen = false;

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }
        }

        private void HandlePhysicalButtonClicked()
        {
            ResolveDependencies();

            if (shiftManager == null || shiftManager.CurrentState != DeskState.InspectingCase)
            {
                return;
            }

            if (!shiftManager.IsIntercomUnlocked)
            {
                if (subtitleUI != null)
                {
                    subtitleUI.ShowSubtitle(
                        DialogueSubtitleUI.SpeakerAuditor,
                        "Interfone bloqueado pela Diretoria — liberação prevista no Dia 4.");
                }
                return;
            }

            if (_isPanelOpen)
            {
                ClosePanel();
            }
            else
            {
                OpenPanel();
            }
        }

        private void OpenPanel()
        {
            SoulCaseData activeCase = shiftManager != null ? shiftManager.CurrentCase : null;
            if (activeCase == null)
            {
                return;
            }

            BuildIntercomCanvas();
            EnsureEventSystem();

            _panelTitleText.text = $"INTERFONE DO GUICHÊ — {activeCase.soulName.ToUpperInvariant()}";

            bool hasQ1 = !string.IsNullOrWhiteSpace(activeCase.intercomQuestion1);
            _question1Button.interactable = hasQ1;
            _question1Image.color = hasQ1 ? ColorBtnEnabled : ColorBtnDisabled;
            _question1Text.text = hasQ1
                ? $"1. {activeCase.intercomQuestion1}"
                : "1. (Sem pergunta registrada para este dossiê)";
            _question1Text.color = Color.white;

            bool hasQ2 = !string.IsNullOrWhiteSpace(activeCase.intercomQuestion2);
            bool q2Unlocked = hasQ2 && _hasInvestigatedCurrentCase;
            _question2Button.interactable = q2Unlocked;
            _question2Image.color = q2Unlocked ? ColorBtnEnabled : ColorBtnDisabled;

            if (!hasQ2)
            {
                _question2Text.text = "2. (Nenhuma pergunta investigativa adicional)";
                _question2Text.color = new Color(0.85f, 0.85f, 0.85f, 0.7f);
            }
            else if (!q2Unlocked)
            {
                _question2Text.text = "2. [BLOQUEADA] Investigue com Balança ou Tinta primeiro";
                _question2Text.color = ColorPaperCream;
            }
            else
            {
                _question2Text.text = $"2. {activeCase.intercomQuestion2}";
                _question2Text.color = Color.white;
            }

            // Pergunta extra de Lucidez (desbloqueada com Fragmentos de 1968 no Balancete)
            if (_lucidityButton != null)
            {
                bool hasLucidityQ = shiftManager != null &&
                                    shiftManager.LucidityLevel >= 1 &&
                                    !string.IsNullOrWhiteSpace(activeCase.lucidityExtraQuestion);
                _lucidityButton.gameObject.SetActive(hasLucidityQ);
                if (hasLucidityQ)
                {
                    _lucidityImage.color = new Color32(0x6C, 0x34, 0x83, 0xFF);
                    _lucidityText.text = $"[LUCIDEZ] {activeCase.lucidityExtraQuestion}";
                    _lucidityText.color = Color.white;
                }
            }

            _isPanelOpen = true;
            IsPanelOpen = true;
            _panelRoot.SetActive(true);
            AudioManager.Instance?.PlayIntercom();
        }

        private void OnLucidityQuestionClicked()
        {
            AudioManager.Instance?.PlayIntercom();
            SoulCaseData activeCase = shiftManager != null ? shiftManager.CurrentCase : null;
            ClosePanel();

            if (activeCase != null && subtitleUI != null && !string.IsNullOrWhiteSpace(activeCase.lucidityExtraAnswer))
            {
                subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerSoul, activeCase.lucidityExtraAnswer);
            }
        }

        private void OnQuestion1Clicked()
        {
            AudioManager.Instance?.PlayIntercom();
            SoulCaseData activeCase = shiftManager != null ? shiftManager.CurrentCase : null;
            ClosePanel();

            if (activeCase != null && subtitleUI != null && !string.IsNullOrWhiteSpace(activeCase.intercomAnswer1))
            {
                subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerSoul, FormatIntercomAnswer(activeCase, activeCase.intercomAnswer1));
            }
        }

        private void OnQuestion2Clicked()
        {
            if (!_hasInvestigatedCurrentCase)
            {
                return;
            }

            AudioManager.Instance?.PlayIntercom();
            SoulCaseData activeCase = shiftManager != null ? shiftManager.CurrentCase : null;
            ClosePanel();

            if (activeCase != null && subtitleUI != null && !string.IsNullOrWhiteSpace(activeCase.intercomAnswer2))
            {
                subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerSoul, FormatIntercomAnswer(activeCase, activeCase.intercomAnswer2));
            }
        }

        private string FormatIntercomAnswer(SoulCaseData activeCase, string rawAnswer)
        {
            if (shiftManager == null || !shiftManager.HasIntercomAmplifier || string.IsNullOrWhiteSpace(rawAnswer))
            {
                return rawAnswer;
            }

            bool isSuspicious = activeCase != null &&
                                (activeCase.expectedVerdict == VerdictType.Expurgo ||
                                 activeCase.karmicWeight == KarmicWeightType.HeavyGuilt ||
                                 ContainsHesitationCue(rawAnswer));

            if (!isSuspicious)
            {
                return $"<color=#D4AF37>[AMPLIFICADOR — VOZ ESTÁVEL]</color> {rawAnswer}";
            }

            return $"<color=#FF9E64>[AMPLIFICADOR — HESITAÇÃO/MENTIRA]</color> <color=#FFD166>{rawAnswer}</color>";
        }

        private static bool ContainsHesitationCue(string answer)
        {
            string lower = answer.ToLowerInvariant();
            return lower.Contains("...") ||
                   lower.Contains("nunca") ||
                   lower.Contains("engano") ||
                   lower.Contains("ordem") ||
                   lower.Contains("intriga") ||
                   lower.Contains("calúnia") ||
                   lower.Contains("calunia") ||
                   lower.Contains("acidente") ||
                   lower.Contains("preço") ||
                   lower.Contains("preco");
        }

        private void HandleCaseLoaded(SoulCaseData caseData, int caseIndex)
        {
            _hasInvestigatedCurrentCase = false;
            ClosePanel();
            RefreshPhysicalButtonVisual();
        }

        private void HandleDayStarted(int day)
        {
            _hasInvestigatedCurrentCase = false;
            ClosePanel();
            RefreshPhysicalButtonVisual();
        }

        private void HandleRelicWeighed(KarmicWeightType weight, DraggableDocument relic)
        {
            _hasInvestigatedCurrentCase = true;
            if (_isPanelOpen)
            {
                OpenPanel();
            }
        }

        private void HandleEvidenceRevealed(RedactedArea area, string revealedText)
        {
            _hasInvestigatedCurrentCase = true;
            if (_isPanelOpen)
            {
                OpenPanel();
            }
        }

        private void RefreshPhysicalButtonVisual()
        {
            bool unlocked = shiftManager != null && shiftManager.IsIntercomUnlocked;

            if (ledRenderer != null)
            {
                ledRenderer.color = unlocked ? ColorLedUnlocked : ColorLedLocked;
            }

            if (buttonLabelText != null)
            {
                buttonLabelText.text = unlocked ? "INTERFONE" : "INTERFONE\n[BLOQ.]";
            }
        }

        private void SubscribeEvents()
        {
            if (shiftManager != null)
            {
                shiftManager.OnCaseLoaded -= HandleCaseLoaded;
                shiftManager.OnCaseLoaded += HandleCaseLoaded;
                shiftManager.OnDayStarted -= HandleDayStarted;
                shiftManager.OnDayStarted += HandleDayStarted;
            }

            if (weighingScale != null)
            {
                weighingScale.OnRelicWeighed -= HandleRelicWeighed;
                weighingScale.OnRelicWeighed += HandleRelicWeighed;
            }

            RevealingInkController.OnEvidenceRevealed -= HandleEvidenceRevealed;
            RevealingInkController.OnEvidenceRevealed += HandleEvidenceRevealed;
        }

        private void UnsubscribeEvents()
        {
            if (shiftManager != null)
            {
                shiftManager.OnCaseLoaded -= HandleCaseLoaded;
                shiftManager.OnDayStarted -= HandleDayStarted;
            }

            if (weighingScale != null)
            {
                weighingScale.OnRelicWeighed -= HandleRelicWeighed;
            }

            RevealingInkController.OnEvidenceRevealed -= HandleEvidenceRevealed;
        }

        private void ResolveDependencies()
        {
            if (shiftManager == null)
            {
                shiftManager = FindFirstObjectByType<Act1ShiftManager>();
            }

            if (subtitleUI == null)
            {
                subtitleUI = FindFirstObjectByType<DialogueSubtitleUI>();
            }

            if (weighingScale == null)
            {
                weighingScale = FindFirstObjectByType<WeighingScaleController>();
            }
        }

        private bool ResolveCameraIfNeeded()
        {
            if (targetCamera != null)
            {
                return true;
            }

            targetCamera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            return targetCamera != null;
        }

        private void BuildIntercomCanvas()
        {
            if (_intercomCanvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("ZoneA_IntercomCanvas");
            canvasObj.transform.SetParent(transform, false);

            _intercomCanvas = canvasObj.AddComponent<Canvas>();
            _intercomCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _intercomCanvas.sortingOrder = 65;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("Intercom_Backdrop");
            _panelRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform bgRect = _panelRoot.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            Image bgImg = _panelRoot.AddComponent<Image>();
            bgImg.color = ColorBackdrop;

            // Fita datilografada em papel creme (#DFD5C0)
            GameObject borderObj = new GameObject("Intercom_TapeBorder");
            borderObj.transform.SetParent(_panelRoot.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(960f, 440f);
            Image borderImg = borderObj.AddComponent<Image>();
            borderImg.color = ColorBorderMahogany;

            GameObject cardObj = new GameObject("Intercom_PaperTape");
            cardObj.transform.SetParent(borderObj.transform, false);
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = new Vector2(8f, 8f);
            cardRect.offsetMax = new Vector2(-8f, -8f);
            Image cardImg = cardObj.AddComponent<Image>();
            cardImg.color = ColorPaperCream;

            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(cardObj.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.05f, 0.78f);
            titleRect.anchorMax = new Vector2(0.95f, 0.94f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            _panelTitleText = titleObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_panelTitleText, "INTERFONE DO GUICHÊ", 26f, FontStyles.Bold, TextAlignmentOptions.Center, ColorInkDark);

            // Botão Pergunta 1
            (_question1Button, _question1Image, _question1Text) = CreateTapeButton(
                "Button_Question1",
                cardObj.transform,
                new Vector2(0.06f, 0.56f),
                new Vector2(0.94f, 0.76f),
                OnQuestion1Clicked);

            // Botão Pergunta 2
            (_question2Button, _question2Image, _question2Text) = CreateTapeButton(
                "Button_Question2",
                cardObj.transform,
                new Vector2(0.06f, 0.34f),
                new Vector2(0.94f, 0.54f),
                OnQuestion2Clicked);

            // Botão Pergunta Extra de Lucidez (oculto quando não aplicável)
            (_lucidityButton, _lucidityImage, _lucidityText) = CreateTapeButton(
                "Button_LucidityQuestion",
                cardObj.transform,
                new Vector2(0.06f, 0.17f),
                new Vector2(0.94f, 0.32f),
                OnLucidityQuestionClicked);
            _lucidityButton.gameObject.SetActive(false);

            // Botão Fechar
            var (closeBtn, closeImg, closeTxt) = CreateTapeButton(
                "Button_CloseIntercom",
                cardObj.transform,
                new Vector2(0.36f, 0.03f),
                new Vector2(0.64f, 0.14f),
                ClosePanel);
            closeImg.color = ColorBorderMahogany;
            closeTxt.text = "FECHAR";
            closeTxt.color = Color.white;
        }

        private static (Button btn, Image img, TextMeshProUGUI txt) CreateTapeButton(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            RectTransform rect = btnObj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image img = btnObj.AddComponent<Image>();
            img.color = ColorBtnEnabled;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform txtRect = txtObj.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(14f, 4f);
            txtRect.offsetMax = new Vector2(-14f, -4f);

            TextMeshProUGUI txt = txtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(txt, string.Empty, 21f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 16f;
            txt.fontSizeMax = 22f;

            return (btn, img, txt);
        }

        private static void ConfigureTmp(
            TextMeshProUGUI tmp,
            string content,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color)
        {
            if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = color;
        }

        private static bool TryReadLeftClick(out Vector2 screenPosition)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
            {
                screenPosition = Vector2.zero;
                return false;
            }

            screenPosition = mouse.position.ReadValue();
            return true;
#else
            if (!Input.GetMouseButtonDown(0))
            {
                screenPosition = Vector2.zero;
                return false;
            }

            screenPosition = Input.mousePosition;
            return true;
#endif
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private static void EnsureEventSystem()
        {
            EventSystem current = EventSystem.current != null
                ? EventSystem.current
                : FindFirstObjectByType<EventSystem>();

            if (current == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                current = esObj.AddComponent<EventSystem>();
            }

#if ENABLE_INPUT_SYSTEM
            if (current.GetComponent<InputSystemUIInputModule>() == null)
            {
                StandaloneInputModule legacy = current.GetComponent<StandaloneInputModule>();
                if (legacy != null)
                {
                    Destroy(legacy);
                }

                current.gameObject.AddComponent<InputSystemUIInputModule>();
            }
#else
            if (current.GetComponent<StandaloneInputModule>() == null)
            {
                current.gameObject.AddComponent<StandaloneInputModule>();
            }
#endif
        }
    }
}
