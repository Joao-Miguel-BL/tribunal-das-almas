using System;
using System.Collections;
using TMPro;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Postura dinâmica de Gabriel Lacerda ao longo da campanha (Bloco 7C).
    /// </summary>
    public enum AlignmentStance
    {
        Neutro = 0,
        Lucido = 1,
        Corporativo = 2
    }

    /// <summary>
    /// Controla o impacto ativo do alinhamento (Lúcido vs. Corporativo) na gameplay:
    /// - Indicador discreto de postura na HUD ("POSTURA: LÚCIDO / NEUTRO / CORPORATIVO");
    /// - Caminho Lúcido: Instinto de Auditor (destaca trechos suspeitos no dossiê + pensamento de Gabriel + luz quente);
    /// - Caminho Corporativo: +5 CR de bônus de eficiência por acerto, falas mais rápidas e luz mais fria/dessaturada.
    /// </summary>
    public class AlignmentGameplayController : MonoBehaviour
    {
        private static readonly Color ColorPanelBg = new Color32(0x1C, 0x20, 0x26, 0xEC);      // #1C2026
        private static readonly Color ColorSteelBorder = new Color32(0x34, 0x3C, 0x47, 0xFF);  // #343C47
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);         // #D4AF37
        private static readonly Color ColorCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);        // #DFD5C0
        private static readonly Color ColorCorporateBlue = new Color32(0x7F, 0xB3, 0xD5, 0xFF);

        private static readonly Color LightWarmLucid = new Color(1.00f, 0.95f, 0.87f, 1f);
        private static readonly Color LightNeutral = Color.white;
        private static readonly Color LightColdCorporate = new Color(0.84f, 0.91f, 0.99f, 1f);

        [Header("Referências (Bloco 7C)")]
        [SerializeField] private TMP_FontAsset uiFontAsset;
        [SerializeField] private Light2D globalLight2D;

        [Header("Pontuação de Alinhamento")]
        [SerializeField] private int lucidityScore;
        [SerializeField] private int corporateScore;

        private Canvas _hudCanvas;
        private GameObject _hudRoot;
        private Image _borderImage;
        private TextMeshProUGUI _stanceText;
        private Coroutine _instinctCoroutine;

        public int LucidityScore => lucidityScore;
        public int CorporateScore => corporateScore;

        public AlignmentStance CurrentStance
        {
            get
            {
                if (lucidityScore >= 2 && lucidityScore > corporateScore)
                {
                    return AlignmentStance.Lucido;
                }

                if (corporateScore >= 2 && corporateScore > lucidityScore)
                {
                    return AlignmentStance.Corporativo;
                }

                return AlignmentStance.Neutro;
            }
        }

        public string CurrentStanceLabel => CurrentStance switch
        {
            AlignmentStance.Lucido => "LÚCIDO",
            AlignmentStance.Corporativo => "CORPORATIVO",
            _ => "NEUTRO"
        };

        public event Action<AlignmentStance> OnStanceChanged;

        private void Awake()
        {
            ResolveLightIfNeeded();
            BuildHudCanvas();
            RefreshHudDisplay();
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

        public void ResetAlignment(DialogueSubtitleUI subtitleUI = null)
        {
            SetScores(0, 0, subtitleUI);
        }

        public void RecordChoice(int lucidityDelta, int corporateDelta, DialogueSubtitleUI subtitleUI = null)
        {
            SetScores(
                Mathf.Max(0, lucidityScore + lucidityDelta),
                Mathf.Max(0, corporateScore + corporateDelta),
                subtitleUI);
        }

        public void SetScores(int newLucidityScore, int newCorporateScore, DialogueSubtitleUI subtitleUI = null)
        {
            AlignmentStance previous = CurrentStance;
            lucidityScore = Mathf.Max(0, newLucidityScore);
            corporateScore = Mathf.Max(0, newCorporateScore);

            RefreshHudDisplay();
            ApplyAtmosphereAndSpeed(subtitleUI);

            AlignmentStance updated = CurrentStance;
            if (updated != previous)
            {
                Debug.Log($"[AlignmentGameplayController] Postura alterada: {previous} -> {updated} (Lúcido={lucidityScore}, Corporativo={corporateScore}).");
                OnStanceChanged?.Invoke(updated);
            }
        }

        public void ForceStance(AlignmentStance stance, DialogueSubtitleUI subtitleUI = null)
        {
            switch (stance)
            {
                case AlignmentStance.Lucido:
                    SetScores(Mathf.Max(3, corporateScore + 2), corporateScore, subtitleUI);
                    break;
                case AlignmentStance.Corporativo:
                    SetScores(lucidityScore, Mathf.Max(3, lucidityScore + 2), subtitleUI);
                    break;
                default:
                    SetScores(0, 0, subtitleUI);
                    break;
            }
        }

        public Color GetLightBaseColor()
        {
            return CurrentStance switch
            {
                AlignmentStance.Lucido => LightWarmLucid,
                AlignmentStance.Corporativo => LightColdCorporate,
                _ => LightNeutral
            };
        }

        public void ApplyAtmosphereAndSpeed(DialogueSubtitleUI subtitleUI = null)
        {
            ResolveLightIfNeeded();
            if (globalLight2D != null)
            {
                globalLight2D.color = GetLightBaseColor();
            }

            if (subtitleUI == null)
            {
                subtitleUI = FindFirstObjectByType<DialogueSubtitleUI>();
            }

            if (subtitleUI != null)
            {
                subtitleUI.SetCorporateFastMode(CurrentStance == AlignmentStance.Corporativo);
            }
        }

        /// <summary>
        /// Efeito ativo do Caminho Lúcido: quando o jogador está em postura LÚCIDO e o dossiê
        /// possui contradição/mentira/rasura relevante, destaca o trecho suspeito e exibe um
        /// pensamento curto de Gabriel Lacerda.
        /// </summary>
        public void EvaluateAuditorInstinctOnCaseLoaded(
            SoulCaseData caseData,
            VerticalSliceGameManager manager,
            DialogueSubtitleUI subtitleUI)
        {
            if (_instinctCoroutine != null)
            {
                StopCoroutine(_instinctCoroutine);
                _instinctCoroutine = null;
            }

            ApplyAtmosphereAndSpeed(subtitleUI);

            if (CurrentStance != AlignmentStance.Lucido || caseData == null || manager == null)
            {
                return;
            }

            bool hasContradictionOrRedaction =
                caseData.hasRedactedText ||
                caseData.expectedVerdict == VerdictType.Expurgo ||
                (caseData.karmicWeight == KarmicWeightType.HeavyGuilt && caseData.expectedVerdict == VerdictType.Repouso) ||
                (!string.IsNullOrWhiteSpace(caseData.decisiveClause) && caseData.karmicWeight != KarmicWeightType.Neutral);

            if (!hasContradictionOrRedaction)
            {
                return;
            }

            manager.HighlightSuspiciousClauseInDossier();

            if (subtitleUI != null && gameObject.activeInHierarchy)
            {
                string instinctLine = BuildInstinctThought(caseData);
                _instinctCoroutine = StartCoroutine(ShowDelayedInstinctThoughtRoutine(subtitleUI, instinctLine));
            }
        }

        private static string BuildInstinctThought(SoulCaseData caseData)
        {
            if (caseData.hasRedactedText)
            {
                return "Espere... há algo oculto sob essa tarja. A versão oficial parece incompleta.";
            }

            if (caseData.karmicWeight == KarmicWeightType.HeavyGuilt && caseData.expectedVerdict == VerdictType.Repouso)
            {
                return "Espere... a culpa formal não conta toda a história. Olhe o motivo no extrato.";
            }

            if (caseData.expectedVerdict == VerdictType.Expurgo)
            {
                return "Espere... essa data e esse depoimento não batem com os registros anexos.";
            }

            return "Espere... há um detalhe decisivo destacado nesse dossiê que merece atenção.";
        }

        private IEnumerator ShowDelayedInstinctThoughtRoutine(DialogueSubtitleUI subtitleUI, string thought)
        {
            yield return new WaitForSeconds(0.85f);

            if (CurrentStance == AlignmentStance.Lucido &&
                subtitleUI != null &&
                !Act1NarrativeBeatsController.IsInterludeOpen &&
                !KaelBriefingController.IsAnyModalOpen)
            {
                subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerAuditor, thought, 4.5f);
            }

            _instinctCoroutine = null;
        }

        private void RefreshHudDisplay()
        {
            if (_stanceText == null || _borderImage == null)
            {
                return;
            }

            AlignmentStance stance = CurrentStance;
            switch (stance)
            {
                case AlignmentStance.Lucido:
                    _borderImage.color = ColorGold;
                    _stanceText.text = "POSTURA: LÚCIDO";
                    _stanceText.color = ColorGold;
                    break;

                case AlignmentStance.Corporativo:
                    _borderImage.color = ColorCorporateBlue;
                    _stanceText.text = "POSTURA: CORPORATIVO";
                    _stanceText.color = ColorCorporateBlue;
                    break;

                default:
                    _borderImage.color = ColorSteelBorder;
                    _stanceText.text = "POSTURA: NEUTRO";
                    _stanceText.color = ColorCream;
                    break;
            }
        }

        private void ResolveLightIfNeeded()
        {
            if (globalLight2D == null)
            {
                globalLight2D = FindFirstObjectByType<Light2D>();
            }
        }

        private void BuildHudCanvas()
        {
            if (_hudCanvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("UI_AlignmentStanceCanvas");
            canvasObj.transform.SetParent(transform, false);

            _hudCanvas = canvasObj.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 71;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _hudRoot = new GameObject("AlignmentStance_Badge");
            _hudRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRect = _hudRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.012f, 0.880f);
            rootRect.anchorMax = new Vector2(0.165f, 0.918f);
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            _borderImage = _hudRoot.AddComponent<Image>();
            _borderImage.color = ColorSteelBorder;
            _borderImage.raycastTarget = false;

            GameObject innerObj = new GameObject("Inner");
            innerObj.transform.SetParent(_hudRoot.transform, false);
            RectTransform innerRect = innerObj.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(2f, 2f);
            innerRect.offsetMax = new Vector2(-2f, -2f);
            Image innerImg = innerObj.AddComponent<Image>();
            innerImg.color = ColorPanelBg;
            innerImg.raycastTarget = false;

            GameObject txtObj = new GameObject("StanceLabel");
            txtObj.transform.SetParent(innerObj.transform, false);
            RectTransform txtRect = txtObj.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(6f, 2f);
            txtRect.offsetMax = new Vector2(-6f, -2f);

            _stanceText = txtObj.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset chosenFont = uiFontAsset != null ? uiFontAsset : Act1TypographyRuntime.UiFont;
            if (chosenFont != null)
            {
                _stanceText.font = chosenFont;
            }
            else if (_stanceText.font == null && TMP_Settings.defaultFontAsset != null)
            {
                _stanceText.font = TMP_Settings.defaultFontAsset;
            }

            _stanceText.fontSize = 15f;
            _stanceText.enableAutoSizing = true;
            _stanceText.fontSizeMin = 11f;
            _stanceText.fontSizeMax = 16f;
            _stanceText.fontStyle = FontStyles.Bold;
            _stanceText.alignment = TextAlignmentOptions.Center;
            _stanceText.textWrappingMode = TextWrappingModes.NoWrap;
            _stanceText.raycastTarget = false;
        }
    }
}
