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
    /// Menu de Pausa acionado via ESC durante o expediente ativo do Ato I.
    /// Congela Time.timeScale, relógio e interações da bancada enquanto aberto,
    /// permitindo continuar, consultar o Manual, reiniciar o dia atual ou voltar ao Menu Principal.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        private static readonly Color ColorBackdrop = new Color(0.04f, 0.05f, 0.07f, 0.86f);
        private static readonly Color ColorVoidBg = new Color32(0x1C, 0x20, 0x26, 0xFF);        // #1C2026
        private static readonly Color ColorSteelFrame = new Color32(0x34, 0x3C, 0x47, 0xFF);    // #343C47
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);    // #DFD5C0
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);          // #D4AF37
        private static readonly Color ColorOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);         // #4A5448
        private static readonly Color ColorMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF);      // #2E231E
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);       // #9E2A2B

        [Header("Referências (Auto-resolvidas se vazias)")]
        [SerializeField] private Act1ShiftManager shiftManager;
        [SerializeField] private AuditorManualUI auditorManual;
        [SerializeField] private TMP_FontAsset customFontAsset;

        private Canvas _canvas;
        private GameObject _pauseRoot;
        private Slider _volumeSlider;
        private TextMeshProUGUI _volumeLabelText;
        private Image _muteButtonBg;
        private TextMeshProUGUI _muteButtonText;
        private bool _isPaused;
        private bool _isShowingManualFromPause;
        private bool _isUpdatingAudioUi;

        public static bool IsPaused { get; private set; }
        public bool IsPauseOpen => _isPaused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsPaused = false;
        }

        private void Awake()
        {
            BuildCanvas();
            ForceClosePause();
        }

        private void Start()
        {
            ResolveDependencies();
        }

        private void OnDisable()
        {
            ForceClosePause();
        }

        private void OnDestroy()
        {
            if (_isPaused)
            {
                Time.timeScale = 1f;
                IsPaused = false;
                _isPaused = false;
            }
        }

        private void Update()
        {
            if (MainMenuUI.IsMenuOrTitleCardOpen ||
                GameOverUI.IsGameOverOpen ||
                EndingScreenUI.IsEndingOpen)
            {
                if (_isPaused)
                {
                    ForceClosePause();
                }
                return;
            }

            // Se o Manual foi aberto durante o gameplay normal (ou acabou de fechar neste frame via ESC),
            // deixa o Manual consumir o ESC antes de abrir o Menu de Pausa.
            if (!_isPaused && (AuditorManualUI.IsManualOpen || AuditorManualUI.LastClosedFrame == Time.frameCount))
            {
                return;
            }

            // Se o Manual foi aberto a partir do Menu de Pausa, ele próprio trata o ESC e chama HandleManualClosedFromPause.
            if (_isPaused && _isShowingManualFromPause)
            {
                return;
            }

            if (WasEscapePressed())
            {
                SetPaused(!_isPaused);
            }
        }

        /// <summary>
        /// Conecta dependências explicitamente.
        /// </summary>
        public void Bind(Act1ShiftManager manager, AuditorManualUI manual)
        {
            if (manager != null)
            {
                shiftManager = manager;
            }

            if (manual != null)
            {
                auditorManual = manual;
            }
        }

        /// <summary>
        /// Abre ou fecha o Menu de Pausa controlando Time.timeScale.
        /// </summary>
        public void SetPaused(bool paused)
        {
            BuildCanvas();
            if (paused)
            {
                EnsureEventSystem();
                ResolveDependencies();
            }

            _isPaused = paused;
            IsPaused = paused;
            _isShowingManualFromPause = false;
            Time.timeScale = paused ? 0f : 1f;

            if (_pauseRoot != null)
            {
                _pauseRoot.SetActive(paused);
            }

            if (paused)
            {
                SyncAudioControlsFromManager();
            }
        }

        /// <summary>
        /// Fecha forçadamente o Menu de Pausa e restaura Time.timeScale = 1f.
        /// </summary>
        public void ForceClosePause()
        {
            _isPaused = false;
            IsPaused = false;
            _isShowingManualFromPause = false;
            Time.timeScale = 1f;

            if (_pauseRoot != null)
            {
                _pauseRoot.SetActive(false);
            }
        }

        private void OnContinueClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            SetPaused(false);
        }

        private void OnManualClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            ResolveDependencies();
            if (auditorManual == null)
            {
                Debug.LogWarning("[PauseMenuUI] AuditorManualUI não encontrado na cena.");
                return;
            }

            _isShowingManualFromPause = true;
            if (_pauseRoot != null)
            {
                _pauseRoot.SetActive(false);
            }

            auditorManual.OpenFromPause(HandleManualClosedFromPause);
        }

        private void HandleManualClosedFromPause()
        {
            _isShowingManualFromPause = false;
            if (_isPaused && _pauseRoot != null)
            {
                _pauseRoot.SetActive(true);
            }
        }

        private void OnRestartCurrentDayClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            ResolveDependencies();
            ForceClosePause();
            if (shiftManager != null)
            {
                shiftManager.RestartCurrentDay(fromGameOver: false);
            }
        }

        private void OnReturnToMainMenuClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            ResolveDependencies();
            ForceClosePause();
            if (shiftManager != null)
            {
                shiftManager.ReturnToMainMenu();
            }
        }

        private void OnVolumeSliderChanged(float value)
        {
            if (_isUpdatingAudioUi)
            {
                return;
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetMasterVolume(value);
            }
            else
            {
                AudioListener.volume = Mathf.Clamp01(value);
            }

            RefreshAudioUiLabels(value, AudioManager.Instance != null && AudioManager.Instance.IsMuted);
        }

        private void OnMuteToggleClicked()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.ToggleMute();
                AudioManager.Instance.PlayUIClick();
            }
            else
            {
                AudioListener.volume = AudioListener.volume > 0f ? 0f : 0.8f;
            }

            SyncAudioControlsFromManager();
        }

        private void SyncAudioControlsFromManager()
        {
            float vol = AudioManager.Instance != null ? AudioManager.Instance.MasterVolume : AudioListener.volume;
            bool muted = AudioManager.Instance != null ? AudioManager.Instance.IsMuted : (AudioListener.volume <= 0.001f);

            _isUpdatingAudioUi = true;
            if (_volumeSlider != null)
            {
                _volumeSlider.SetValueWithoutNotify(Mathf.Clamp01(vol));
            }
            _isUpdatingAudioUi = false;

            RefreshAudioUiLabels(vol, muted);
        }

        private void RefreshAudioUiLabels(float volume, bool isMuted)
        {
            if (_volumeLabelText != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(volume) * 100f);
                _volumeLabelText.text = isMuted
                    ? $"VOLUME GERAL: {pct}% (MUDO)"
                    : $"VOLUME GERAL: {pct}%";
            }

            if (_muteButtonBg != null)
            {
                _muteButtonBg.color = isMuted ? ColorCrimson : ColorOlive;
            }

            if (_muteButtonText != null)
            {
                _muteButtonText.text = isMuted ? "MUDO" : "SOM ATIVADO";
            }
        }

        private void ResolveDependencies()
        {
            if (shiftManager == null)
            {
                shiftManager = FindFirstObjectByType<Act1ShiftManager>();
            }

            if (auditorManual == null)
            {
                auditorManual = FindFirstObjectByType<AuditorManualUI>();
            }
        }

        private void BuildCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_PauseMenuCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 135;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _pauseRoot = new GameObject("PauseMenu_Root");
            _pauseRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRect = _pauseRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            _pauseRoot.AddComponent<Image>().color = ColorBackdrop;

            GameObject borderObj = new GameObject("Pause_Border");
            borderObj.transform.SetParent(_pauseRoot.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(720f, 680f);
            borderObj.AddComponent<Image>().color = ColorGold;

            GameObject frameObj = CreateInset("Pause_Frame", borderObj.transform, 4f, ColorSteelFrame);
            GameObject cardObj = CreateInset("Pause_Card", frameObj.transform, 4f, ColorVoidBg);

            GameObject headerBar = new GameObject("Pause_Header");
            headerBar.transform.SetParent(cardObj.transform, false);
            RectTransform hRect = headerBar.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 0.87f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.offsetMin = Vector2.zero;
            hRect.offsetMax = Vector2.zero;
            headerBar.AddComponent<Image>().color = ColorSteelFrame;

            CreateText(
                "HeaderTitle",
                headerBar.transform,
                new Vector2(0.05f, 0f),
                new Vector2(0.95f, 1f),
                "EXPEDIENTE PAUSADO — SETOR 7",
                27f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorGold);

            BuildAudioControlPanel(cardObj.transform);

            CreateButton(
                "Btn_Continuar",
                cardObj.transform,
                new Vector2(0.10f, 0.53f),
                new Vector2(0.90f, 0.64f),
                "CONTINUAR EXPEDIENTE",
                ColorOlive,
                ColorPaperCream,
                23f,
                OnContinueClicked);

            CreateButton(
                "Btn_ManualControles",
                cardObj.transform,
                new Vector2(0.10f, 0.38f),
                new Vector2(0.90f, 0.49f),
                "MANUAL & CONTROLES",
                ColorSteelFrame,
                ColorPaperCream,
                22f,
                OnManualClicked);

            CreateButton(
                "Btn_ReiniciarDia",
                cardObj.transform,
                new Vector2(0.10f, 0.23f),
                new Vector2(0.90f, 0.34f),
                "REINICIAR DIA ATUAL",
                ColorMahogany,
                ColorPaperCream,
                22f,
                OnRestartCurrentDayClicked);

            CreateButton(
                "Btn_VoltarMenu",
                cardObj.transform,
                new Vector2(0.10f, 0.06f),
                new Vector2(0.90f, 0.18f),
                "VOLTAR AO MENU PRINCIPAL",
                ColorCrimson,
                Color.white,
                22f,
                OnReturnToMainMenuClicked);
        }

        private void BuildAudioControlPanel(Transform cardParent)
        {
            GameObject audioFrame = new GameObject("AudioSettings_Frame");
            audioFrame.transform.SetParent(cardParent, false);
            RectTransform afRect = audioFrame.AddComponent<RectTransform>();
            afRect.anchorMin = new Vector2(0.10f, 0.67f);
            afRect.anchorMax = new Vector2(0.90f, 0.84f);
            afRect.offsetMin = Vector2.zero;
            afRect.offsetMax = Vector2.zero;
            audioFrame.AddComponent<Image>().color = ColorSteelFrame;

            GameObject audioInner = CreateInset("AudioSettings_Inner", audioFrame.transform, 2f, new Color32(0x16, 0x1A, 0x20, 0xFF));

            _volumeLabelText = CreateText(
                "VolumeLabel",
                audioInner.transform,
                new Vector2(0.04f, 0.52f),
                new Vector2(0.64f, 0.94f),
                "VOLUME GERAL: 80%",
                19f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                ColorPaperCream);

            // Botão MUTE / SOM ATIVADO à direita
            GameObject muteBtnObj = new GameObject("Btn_ToggleMute");
            muteBtnObj.transform.SetParent(audioInner.transform, false);
            RectTransform muteRect = muteBtnObj.AddComponent<RectTransform>();
            muteRect.anchorMin = new Vector2(0.66f, 0.48f);
            muteRect.anchorMax = new Vector2(0.96f, 0.90f);
            muteRect.offsetMin = Vector2.zero;
            muteRect.offsetMax = Vector2.zero;
            muteBtnObj.AddComponent<Image>().color = ColorGold;

            GameObject muteInner = CreateInset("Inner", muteBtnObj.transform, 2f, ColorOlive);
            _muteButtonBg = muteInner.GetComponent<Image>();

            Button muteBtn = muteBtnObj.AddComponent<Button>();
            muteBtn.targetGraphic = _muteButtonBg;
            muteBtn.onClick.AddListener(OnMuteToggleClicked);

            _muteButtonText = CreateText(
                "Label",
                muteInner.transform,
                Vector2.zero,
                Vector2.one,
                "SOM ATIVADO",
                17f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Color.white);

            // Slider 0..1 abaixo
            GameObject sliderObj = new GameObject("Slider_MasterVolume");
            sliderObj.transform.SetParent(audioInner.transform, false);
            RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0.04f, 0.12f);
            sliderRect.anchorMax = new Vector2(0.96f, 0.38f);
            sliderRect.offsetMin = Vector2.zero;
            sliderRect.offsetMax = Vector2.zero;

            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0.28f);
            bgRect.anchorMax = new Vector2(1f, 0.72f);
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            bgObj.AddComponent<Image>().color = ColorSteelFrame;

            GameObject fillAreaObj = new GameObject("Fill Area");
            fillAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform fillAreaRect = fillAreaObj.AddComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0f, 0.28f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.72f);
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;

            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillAreaObj.transform, false);
            RectTransform fillRect = fillObj.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillObj.AddComponent<Image>().color = ColorGold;

            GameObject handleAreaObj = new GameObject("Handle Slide Area");
            handleAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform handleAreaRect = handleAreaObj.AddComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(10f, 0f);
            handleAreaRect.offsetMax = new Vector2(-10f, 0f);

            GameObject handleObj = new GameObject("Handle");
            handleObj.transform.SetParent(handleAreaObj.transform, false);
            RectTransform handleRect = handleObj.AddComponent<RectTransform>();
            handleRect.sizeDelta = new Vector2(22f, 30f);
            Image handleImg = handleObj.AddComponent<Image>();
            handleImg.color = ColorPaperCream;

            _volumeSlider = sliderObj.AddComponent<Slider>();
            _volumeSlider.minValue = 0f;
            _volumeSlider.maxValue = 1f;
            _volumeSlider.fillRect = fillRect;
            _volumeSlider.handleRect = handleRect;
            _volumeSlider.targetGraphic = handleImg;
            _volumeSlider.direction = Slider.Direction.LeftToRight;
            _volumeSlider.onValueChanged.AddListener(OnVolumeSliderChanged);

            SyncAudioControlsFromManager();
        }

        private void CreateButton(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string label,
            Color bgColor,
            Color textColor,
            float fontSize,
            Action onClick)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            RectTransform rect = btnObj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            btnObj.AddComponent<Image>().color = ColorGold;
            GameObject innerObj = CreateInset("Inner", btnObj.transform, 2f, bgColor);
            Image innerImg = innerObj.GetComponent<Image>();

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = innerImg;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(
                "Label",
                innerObj.transform,
                new Vector2(0.04f, 0f),
                new Vector2(0.96f, 1f),
                label,
                fontSize,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                textColor);
        }

        private static GameObject CreateInset(string name, Transform parent, float inset, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            obj.AddComponent<Image>().color = color;
            return obj;
        }

        private TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string content,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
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
            tmp.raycastTarget = false;
            return tmp;
        }

        private static bool WasEscapePressed()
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
