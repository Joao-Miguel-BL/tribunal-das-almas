using System;
using TMPro;
using TribunalDasAlmas.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Painel diegético "MANUAL DO SETOR 7" acessível na borda inferior da bancada
    /// ou via atalho de teclado (M ou Tab), apresentando as regras objetivas do tribunal,
    /// critérios da Balança + Tinta (DD-013) e controles básicos.
    /// </summary>
    public class AuditorManualUI : MonoBehaviour
    {
        private static readonly Color ColorBackdrop = new Color(0.08f, 0.09f, 0.11f, 0.72f);
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);   // #DFD5C0
        private static readonly Color ColorBorderMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF); // #2E231E
        private static readonly Color ColorInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);      // #1C2026
        private static readonly Color ColorGoldAccent = new Color32(0xD4, 0xAF, 0x37, 0xFF);   // #D4AF37

        [Header("Referências (Opcional)")]
        [SerializeField] private TMP_FontAsset customFontAsset;

        private Canvas _manualCanvas;
        private GameObject _manualModalRoot;
        private GameObject _dockButtonObj;
        private TextMeshProUGUI _dockButtonText;
        private GameObject _tutorialHintObj;
        private float _tutorialHintRemaining = 5.0f;
        private bool _tutorialHintDismissed;
        private bool _isOpen;
        private bool _openedFromPause;
        private Action _onPauseManualClosed;

        public static bool IsManualOpen { get; private set; }
        public static int LastClosedFrame { get; private set; } = -1;
        public bool IsOpen => _isOpen;

        public event Action<bool> OnManualToggled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsManualOpen = false;
            LastClosedFrame = -1;
        }

        private void Awake()
        {
            BuildManualCanvas();
            SetManualOpen(false);
        }

        private void OnDisable()
        {
            if (_isOpen)
            {
                SetManualOpen(false);
            }
        }

        private void Update()
        {
            bool hideDock = MainMenuUI.IsMenuOrTitleCardOpen ||
                            GameOverUI.IsGameOverOpen ||
                            EndingScreenUI.IsEndingOpen;

            if (_dockButtonObj != null)
            {
                _dockButtonObj.SetActive(!hideDock);
            }

            bool blockGameplayManual = hideDock ||
                                       KaelBriefingController.IsAnyModalOpen ||
                                       EndOfDayLedgerUI.IsLedgerOpen;

            if (_tutorialHintObj != null && !_tutorialHintDismissed)
            {
                bool showHint = !blockGameplayManual && !PauseMenuUI.IsPaused && !_isOpen;
                _tutorialHintObj.SetActive(showHint);

                if (showHint)
                {
                    _tutorialHintRemaining -= Time.unscaledDeltaTime;
                    if (_tutorialHintRemaining <= 0f)
                    {
                        DismissTutorialHint();
                    }
                }
            }

            if (blockGameplayManual)
            {
                if (_isOpen)
                {
                    SetManualOpen(false);
                }
                return;
            }

            if (PauseMenuUI.IsPaused)
            {
                if (_openedFromPause && _isOpen && (WasToggleKeyPressed() || WasEscapeKeyPressed()))
                {
                    SetManualOpen(false);
                }
                return;
            }

            if (WasToggleKeyPressed())
            {
                ToggleManual();
            }
            else if (_isOpen && WasEscapeKeyPressed())
            {
                SetManualOpen(false);
            }
        }

        /// <summary>
        /// Abre o Manual temporariamente a partir do Menu de Pausa e notifica ao fechar.
        /// </summary>
        public void OpenFromPause(Action onClosedCallback)
        {
            BuildManualCanvas();
            _openedFromPause = true;
            _onPauseManualClosed = onClosedCallback;

            if (_manualCanvas != null)
            {
                _manualCanvas.sortingOrder = 145;
            }

            SetManualOpen(true);
        }

        /// <summary>
        /// Alterna a abertura do Manual do Setor 7.
        /// </summary>
        public void ToggleManual()
        {
            if (MainMenuUI.IsMenuOrTitleCardOpen ||
                GameOverUI.IsGameOverOpen ||
                EndingScreenUI.IsEndingOpen ||
                KaelBriefingController.IsAnyModalOpen ||
                EndOfDayLedgerUI.IsLedgerOpen ||
                (PauseMenuUI.IsPaused && !_openedFromPause))
            {
                return;
            }

            AudioManager.Instance?.PlayUIClick();
            SetManualOpen(!_isOpen);
        }

        /// <summary>
        /// Abre ou fecha o painel do Manual do Setor 7.
        /// </summary>
        public void SetManualOpen(bool open)
        {
            bool wasOpen = _isOpen;
            _isOpen = open;
            IsManualOpen = open;

            if (open)
            {
                DismissTutorialHint();
            }
            else if (wasOpen)
            {
                LastClosedFrame = Time.frameCount;
            }

            if (_manualModalRoot != null)
            {
                _manualModalRoot.SetActive(open);
            }

            if (_dockButtonText != null)
            {
                _dockButtonText.text = open ? "FECHAR [M]" : "MANUAL [M]";
            }

            OnManualToggled?.Invoke(_isOpen);

            if (!open && _openedFromPause)
            {
                _openedFromPause = false;
                if (_manualCanvas != null)
                {
                    _manualCanvas.sortingOrder = 75;
                }

                Action closedCallback = _onPauseManualClosed;
                _onPauseManualClosed = null;
                closedCallback?.Invoke();
            }
        }

        private void DismissTutorialHint()
        {
            _tutorialHintDismissed = true;
            if (_tutorialHintObj != null)
            {
                _tutorialHintObj.SetActive(false);
            }
        }

        private void BuildManualCanvas()
        {
            if (_manualCanvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_AuditorManualCanvas");
            canvasObj.transform.SetParent(transform, false);

            _manualCanvas = canvasObj.AddComponent<Canvas>();
            _manualCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _manualCanvas.sortingOrder = 75;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // 1. Botão diegético reposicionado no canto superior esquerdo (longe da Balança / Zona B)
            _dockButtonObj = new GameObject("Button_ManualSetor7");
            _dockButtonObj.transform.SetParent(canvasObj.transform, false);

            RectTransform dockRect = _dockButtonObj.AddComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0.012f, 0.925f);
            dockRect.anchorMax = new Vector2(0.165f, 0.982f);
            dockRect.offsetMin = Vector2.zero;
            dockRect.offsetMax = Vector2.zero;

            Image dockBorderImg = _dockButtonObj.AddComponent<Image>();
            dockBorderImg.color = ColorGoldAccent;

            GameObject dockInnerObj = new GameObject("Inner");
            dockInnerObj.transform.SetParent(_dockButtonObj.transform, false);
            RectTransform dockInnerRect = dockInnerObj.AddComponent<RectTransform>();
            dockInnerRect.anchorMin = Vector2.zero;
            dockInnerRect.anchorMax = Vector2.one;
            dockInnerRect.offsetMin = new Vector2(3f, 3f);
            dockInnerRect.offsetMax = new Vector2(-3f, -3f);

            Image dockBgImg = dockInnerObj.AddComponent<Image>();
            dockBgImg.color = ColorBorderMahogany;

            Button dockBtn = _dockButtonObj.AddComponent<Button>();
            dockBtn.targetGraphic = dockBgImg;
            dockBtn.onClick.AddListener(ToggleManual);

            GameObject dockTxtObj = new GameObject("Label");
            dockTxtObj.transform.SetParent(dockInnerObj.transform, false);
            RectTransform dockTxtRect = dockTxtObj.AddComponent<RectTransform>();
            dockTxtRect.anchorMin = Vector2.zero;
            dockTxtRect.anchorMax = Vector2.one;
            dockTxtRect.offsetMin = new Vector2(8f, 2f);
            dockTxtRect.offsetMax = new Vector2(-8f, -2f);

            _dockButtonText = dockTxtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_dockButtonText, "MANUAL [M]", 21f, FontStyles.Bold, TextAlignmentOptions.Center, ColorPaperCream);

            // Aviso tutorial discreto ao lado do botão (some em 5s ou na primeira abertura do Manual)
            _tutorialHintObj = new GameObject("Manual_TutorialHint");
            _tutorialHintObj.transform.SetParent(canvasObj.transform, false);
            RectTransform hintRect = _tutorialHintObj.AddComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0.172f, 0.928f);
            hintRect.anchorMax = new Vector2(0.39f, 0.980f);
            hintRect.offsetMin = Vector2.zero;
            hintRect.offsetMax = Vector2.zero;

            Image hintBg = _tutorialHintObj.AddComponent<Image>();
            hintBg.color = new Color(0.11f, 0.125f, 0.15f, 0.90f);
            hintBg.raycastTarget = false;

            GameObject hintTxtObj = new GameObject("HintText");
            hintTxtObj.transform.SetParent(_tutorialHintObj.transform, false);
            RectTransform hintTxtRect = hintTxtObj.AddComponent<RectTransform>();
            hintTxtRect.anchorMin = Vector2.zero;
            hintTxtRect.anchorMax = Vector2.one;
            hintTxtRect.offsetMin = new Vector2(10f, 2f);
            hintTxtRect.offsetMax = new Vector2(-10f, -2f);

            TextMeshProUGUI hintTmp = hintTxtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(hintTmp, "Aperte M para abrir o Manual", 18f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorGoldAccent);
            hintTmp.raycastTarget = false;

            // 2. Painel central em papel creme (#DFD5C0)
            _manualModalRoot = new GameObject("Manual_ModalBackdrop");
            _manualModalRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform bgRect = _manualModalRoot.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;

            Image bgImg = _manualModalRoot.AddComponent<Image>();
            bgImg.color = ColorBackdrop;

            GameObject borderObj = new GameObject("Manual_Border");
            borderObj.transform.SetParent(_manualModalRoot.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1020f, 710f);
            Image borderImg = borderObj.AddComponent<Image>();
            borderImg.color = ColorBorderMahogany;

            GameObject cardObj = new GameObject("Manual_PaperCard");
            cardObj.transform.SetParent(borderObj.transform, false);
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = new Vector2(10f, 10f);
            cardRect.offsetMax = new Vector2(-10f, -10f);
            Image cardImg = cardObj.AddComponent<Image>();
            cardImg.color = ColorPaperCream;

            // Título
            GameObject titleObj = new GameObject("Manual_Title");
            titleObj.transform.SetParent(cardObj.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.05f, 0.85f);
            titleRect.anchorMax = new Vector2(0.95f, 0.96f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            TextMeshProUGUI titleTmp = titleObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(titleTmp, "MANUAL OFICIAL — SETOR DE TRIAGEM 7", 32f, FontStyles.Bold, TextAlignmentOptions.Center, ColorInkDark);

            // Corpo das regras
            GameObject bodyObj = new GameObject("Manual_Body");
            bodyObj.transform.SetParent(cardObj.transform, false);
            RectTransform bodyRect = bodyObj.AddComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0.05f, 0.16f);
            bodyRect.anchorMax = new Vector2(0.95f, 0.84f);
            bodyRect.offsetMin = Vector2.zero;
            bodyRect.offsetMax = Vector2.zero;

            string manualContent =
                "<b>DIA 1 — CRUZAMENTO DOCUMENTAL (CERTIDÃO × EXTRATO ANEXO)</b>\n" +
                "• <color=#9A7B16><b>REPOUSO ETERNO (#D4AF37):</b></color> Sacrifício altruísta comprovado entre Certidão e Extrato, <b>OU</b> prova nobre exposta pela Tinta (<i>Isenção DD-013</i>).\n" +
                "• <color=#2B5B84><b>REENCARNAÇÃO (#2B5B84):</b></color> Ficha coerente, vida comum/neutra, sem fraude nem heroísmo extraordinário.\n" +
                "• <color=#9E2A2B><b>EXPURGO (#9E2A2B):</b></color> Contradição grave (datas, local, álibi falso) ou crime sem atenuante.\n\n" +
                "<b>DIA 2+ — BALANÇA DO PESAR, TINTA & INTERFONE</b>\n" +
                "• <b>Balança SOBE (Brilho Dourado):</b> Sacrifício altruísta -> <b>REPOUSO ETERNO</b>.\n" +
                "• <b>Balança RETA (Equilíbrio):</b> Peso neutro -> <b>REENCARNAÇÃO</b>.\n" +
                "• <b>Balança AFUNDA (Fuligem Púrpura):</b> Culpa grave -> <b>EXPURGO</b> (salvo Isenção DD-013 na tarja!).\n\n" +
                "<b>CONTROLES E NORMAS DA DIRETORIA</b>\n" +
                "• <b>Clique Esq. / Dir.:</b> Arrasta papéis/relíquias e aplica zoom (1.35x). <b>[M]</b> Manual | <b>[ESC]</b> Pausa.\n" +
                "• <b>Tolerância Zero:</b> <b>3 Advertências do Inspetor Kael = Demissão Sumária.</b>";

            TextMeshProUGUI bodyTmp = bodyObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(bodyTmp, manualContent, 23f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorInkDark);
            bodyTmp.enableAutoSizing = true;
            bodyTmp.fontSizeMin = 18f;
            bodyTmp.fontSizeMax = 24f;

            // Botão Fechar
            GameObject closeObj = new GameObject("Button_CloseManual");
            closeObj.transform.SetParent(cardObj.transform, false);
            RectTransform closeRect = closeObj.AddComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.5f, 0.04f);
            closeRect.anchorMax = new Vector2(0.5f, 0.04f);
            closeRect.pivot = new Vector2(0.5f, 0f);
            closeRect.sizeDelta = new Vector2(360f, 64f);

            Image closeImg = closeObj.AddComponent<Image>();
            closeImg.color = ColorBorderMahogany;

            Button closeBtn = closeObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(() => SetManualOpen(false));

            GameObject closeTxtObj = new GameObject("Label");
            closeTxtObj.transform.SetParent(closeObj.transform, false);
            RectTransform closeTxtRect = closeTxtObj.AddComponent<RectTransform>();
            closeTxtRect.anchorMin = Vector2.zero;
            closeTxtRect.anchorMax = Vector2.one;
            closeTxtRect.offsetMin = Vector2.zero;
            closeTxtRect.offsetMax = Vector2.zero;

            TextMeshProUGUI closeTmp = closeTxtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(closeTmp, "FECHAR [M / ESC]", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        }

        private void ConfigureTmp(
            TextMeshProUGUI tmp,
            string content,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color)
        {
            if (customFontAsset != null)
            {
                tmp.font = customFontAsset;
            }
            else if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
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

        private static bool WasToggleKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.mKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.M) || Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        private static bool WasEscapeKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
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
