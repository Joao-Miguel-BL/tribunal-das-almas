using System;
using System.Collections;
using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.Mechanics;
using UnityEngine;
using UnityEngine.UI;

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Sistema de legendas diegéticas sem voz na área do guichê (Zona A).
    /// Exibe o nome do falante ("ALMA", "INSPETOR KAEL", "AUDITOR 404") e o texto com
    /// efeito typewriter rápido, integrando-se automaticamente aos eventos de chegada,
    /// pesagem na balança e revelação por tinta.
    /// </summary>
    public class DialogueSubtitleUI : MonoBehaviour
    {
        public const string SpeakerSoul = "ALMA";
        public const string SpeakerKael = "INSPETOR KAEL";
        public const string SpeakerAuditor = "AUDITOR 404";

        // Paleta oficial 70-20-10
        private static readonly Color ColorBoxBg = new Color(0.11f, 0.125f, 0.15f, 0.92f);         // #1C2026 translúcido
        private static readonly Color ColorBoxBorder = new Color32(0x2E, 0x23, 0x1E, 0xFF);        // #2E231E Mogno
        private static readonly Color ColorBadgeSoul = new Color32(0xDF, 0xD5, 0xC0, 0xFF);        // #DFD5C0 Creme
        private static readonly Color ColorBadgeKael = new Color32(0xD4, 0xAF, 0x37, 0xFF);        // #D4AF37 Dourado
        private static readonly Color ColorBadgeAuditor = new Color32(0x6C, 0x34, 0x83, 0xFF);     // #6C3483 Violeta
        private static readonly Color ColorDarkInk = new Color32(0x1C, 0x20, 0x26, 0xFF);          // #1C2026

        [Header("Referências (Auto-resolvidas se vazias)")]
        [SerializeField] private VerticalSliceGameManager gameManager;
        [SerializeField] private WeighingScaleController weighingScale;
        [SerializeField] private TMP_FontAsset customFontAsset;

        [Header("Animação Typewriter")]
        [SerializeField] private float charactersPerSecond = 62f;
        [SerializeField] private float defaultAutoHideSeconds = 7.0f;

        private Canvas _subtitleCanvas;
        private GameObject _boxRoot;
        private Image _speakerBadgeImage;
        private TextMeshProUGUI _speakerNameText;
        private TextMeshProUGUI _dialogueBodyText;

        private Coroutine _typingCoroutine;
        private bool _isSubscribed;

        private void Awake()
        {
            BuildSubtitleCanvas();
            SetVisible(false);
        }

        private void OnEnable()
        {
            ResolveDependencies();
            SubscribeToEvents();
        }

        private void Start()
        {
            ResolveDependencies();
            SubscribeToEvents();
        }

        private void OnDisable()
        {
            UnsubscribeFromEvents();
        }

        /// <summary>
        /// Vincula explicitamente as referências da cena.
        /// </summary>
        public void Bind(VerticalSliceGameManager manager, WeighingScaleController scale)
        {
            UnsubscribeFromEvents();
            gameManager = manager;
            weighingScale = scale;
            SubscribeToEvents();
        }

        /// <summary>
        /// Exibe uma fala na fita de legenda da Zona A com efeito typewriter rápido.
        /// </summary>
        public void ShowSubtitle(string speaker, string message, float autoHideSeconds = -1f)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            if (_boxRoot == null)
            {
                BuildSubtitleCanvas();
            }

            string normalizedSpeaker = string.IsNullOrWhiteSpace(speaker)
                ? SpeakerSoul
                : speaker.Trim().ToUpperInvariant();

            ApplySpeakerStyle(normalizedSpeaker);

            if (_typingCoroutine != null)
            {
                StopCoroutine(_typingCoroutine);
            }

            float hideDelay = autoHideSeconds > 0f ? autoHideSeconds : defaultAutoHideSeconds;
            SetVisible(true);
            _typingCoroutine = StartCoroutine(TypewriterRoutine(message.Trim(), hideDelay));
        }

        /// <summary>
        /// Oculta imediatamente a caixa de legenda.
        /// </summary>
        public void ClearSubtitle()
        {
            if (_typingCoroutine != null)
            {
                StopCoroutine(_typingCoroutine);
                _typingCoroutine = null;
            }

            if (_dialogueBodyText != null)
            {
                _dialogueBodyText.text = string.Empty;
                _dialogueBodyText.maxVisibleCharacters = 0;
            }

            SetVisible(false);
        }

        private IEnumerator TypewriterRoutine(string fullText, float autoHideSeconds)
        {
            if (_dialogueBodyText == null)
            {
                _typingCoroutine = null;
                yield break;
            }

            _dialogueBodyText.text = fullText;
            _dialogueBodyText.maxVisibleCharacters = 0;
            _dialogueBodyText.ForceMeshUpdate();

            int totalVisibleChars = _dialogueBodyText.textInfo.characterCount;
            if (totalVisibleChars <= 0)
            {
                totalVisibleChars = fullText.Length;
            }

            float charsPerSec = Mathf.Max(15f, charactersPerSecond);
            float visibleFloat = 0f;

            while (_dialogueBodyText.maxVisibleCharacters < totalVisibleChars)
            {
                visibleFloat += Time.unscaledDeltaTime * charsPerSec;
                _dialogueBodyText.maxVisibleCharacters = Mathf.Min(totalVisibleChars, Mathf.FloorToInt(visibleFloat));
                yield return null;
            }

            _dialogueBodyText.maxVisibleCharacters = int.MaxValue;

            if (autoHideSeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(autoHideSeconds);
                SetVisible(false);
            }

            _typingCoroutine = null;
        }

        private void HandleCaseLoaded(SoulCaseData caseData, int caseIndex)
        {
            if (caseData == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(caseData.openingDialogue))
            {
                ShowSubtitle(SpeakerSoul, caseData.openingDialogue, 8.5f);
            }
            else
            {
                ClearSubtitle();
            }
        }

        private void HandleRelicWeighed(KarmicWeightType weight, DraggableDocument relic)
        {
            ShowCurrentCaseInspectReaction();
        }

        private void HandleEvidenceRevealed(RedactedArea area, string revealedText)
        {
            ShowCurrentCaseInspectReaction();
        }

        private void ShowCurrentCaseInspectReaction()
        {
            ResolveDependencies();
            SoulCaseData activeCase = gameManager != null ? gameManager.CurrentCase : null;
            if (activeCase != null && !string.IsNullOrWhiteSpace(activeCase.inspectReactionDialogue))
            {
                ShowSubtitle(SpeakerSoul, activeCase.inspectReactionDialogue, 7.5f);
            }
        }

        private void ApplySpeakerStyle(string speaker)
        {
            if (_speakerNameText != null)
            {
                _speakerNameText.text = speaker;
            }

            if (_speakerBadgeImage == null || _speakerNameText == null)
            {
                return;
            }

            if (speaker.Contains("KAEL"))
            {
                _speakerBadgeImage.color = ColorBadgeKael;
                _speakerNameText.color = ColorDarkInk;
            }
            else if (speaker.Contains("AUDITOR") || speaker.Contains("DIRETORIA"))
            {
                _speakerBadgeImage.color = ColorBadgeAuditor;
                _speakerNameText.color = Color.white;
            }
            else
            {
                _speakerBadgeImage.color = ColorBadgeSoul;
                _speakerNameText.color = ColorDarkInk;
            }
        }

        private void SetVisible(bool visible)
        {
            if (_boxRoot != null)
            {
                _boxRoot.SetActive(visible);
            }
        }

        private void SubscribeToEvents()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (gameManager != null)
            {
                gameManager.OnCaseLoaded += HandleCaseLoaded;
            }

            if (weighingScale != null)
            {
                weighingScale.OnRelicWeighed += HandleRelicWeighed;
            }

            RevealingInkController.OnEvidenceRevealed += HandleEvidenceRevealed;
            _isSubscribed = true;
        }

        private void UnsubscribeFromEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (gameManager != null)
            {
                gameManager.OnCaseLoaded -= HandleCaseLoaded;
            }

            if (weighingScale != null)
            {
                weighingScale.OnRelicWeighed -= HandleRelicWeighed;
            }

            RevealingInkController.OnEvidenceRevealed -= HandleEvidenceRevealed;
            _isSubscribed = false;
        }

        private void ResolveDependencies()
        {
            if (gameManager == null)
            {
                gameManager = FindFirstObjectByType<VerticalSliceGameManager>();
            }

            if (weighingScale == null)
            {
                weighingScale = FindFirstObjectByType<WeighingScaleController>();
            }
        }

        private void BuildSubtitleCanvas()
        {
            if (_subtitleCanvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("ZoneA_DialogueSubtitleCanvas");
            canvasObj.transform.SetParent(transform, false);

            _subtitleCanvas = canvasObj.AddComponent<Canvas>();
            _subtitleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _subtitleCanvas.sortingOrder = 50;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Fita de legenda posicionada na parte inferior da Zona A (área do guichê) sem bloquear cliques
            _boxRoot = new GameObject("Subtitle_BarBorder");
            _boxRoot.transform.SetParent(canvasObj.transform, false);

            RectTransform borderRect = _boxRoot.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.06f, 0.64f);
            borderRect.anchorMax = new Vector2(0.68f, 0.76f);
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;

            Image borderImg = _boxRoot.AddComponent<Image>();
            borderImg.color = ColorBoxBorder;
            borderImg.raycastTarget = false;

            GameObject innerObj = new GameObject("Subtitle_Background");
            innerObj.transform.SetParent(_boxRoot.transform, false);
            RectTransform innerRect = innerObj.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(4f, 4f);
            innerRect.offsetMax = new Vector2(-4f, -4f);

            Image innerImg = innerObj.AddComponent<Image>();
            innerImg.color = ColorBoxBg;
            innerImg.raycastTarget = false;

            // Etiqueta do falante (topo esquerdo da fita)
            GameObject badgeObj = new GameObject("Speaker_Badge");
            badgeObj.transform.SetParent(_boxRoot.transform, false);
            RectTransform badgeRect = badgeObj.AddComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 1f);
            badgeRect.anchorMax = new Vector2(0f, 1f);
            badgeRect.pivot = new Vector2(0f, 0.15f);
            badgeRect.anchoredPosition = new Vector2(14f, 0f);
            badgeRect.sizeDelta = new Vector2(280f, 36f);

            _speakerBadgeImage = badgeObj.AddComponent<Image>();
            _speakerBadgeImage.color = ColorBadgeSoul;
            _speakerBadgeImage.raycastTarget = false;

            GameObject speakerTextObj = new GameObject("Speaker_Name");
            speakerTextObj.transform.SetParent(badgeObj.transform, false);
            RectTransform speakerRect = speakerTextObj.AddComponent<RectTransform>();
            speakerRect.anchorMin = Vector2.zero;
            speakerRect.anchorMax = Vector2.one;
            speakerRect.offsetMin = new Vector2(8f, 2f);
            speakerRect.offsetMax = new Vector2(-8f, -2f);

            _speakerNameText = speakerTextObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_speakerNameText, SpeakerSoul, 21f, FontStyles.Bold, TextAlignmentOptions.Center, ColorDarkInk);

            // Texto principal da legenda
            GameObject bodyObj = new GameObject("Dialogue_Body");
            bodyObj.transform.SetParent(innerObj.transform, false);
            RectTransform bodyRect = bodyObj.AddComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(20f, 12f);
            bodyRect.offsetMax = new Vector2(-20f, -14f);

            _dialogueBodyText = bodyObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_dialogueBodyText, string.Empty, 25f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, Color.white);
            _dialogueBodyText.enableAutoSizing = true;
            _dialogueBodyText.fontSizeMin = 19f;
            _dialogueBodyText.fontSizeMax = 26f;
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
            else if (gameManager != null && gameManager.CustomFontAsset != null)
            {
                tmp.font = gameManager.CustomFontAsset;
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
        }
    }
}
