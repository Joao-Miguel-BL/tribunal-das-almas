using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Estados principais da bancada de trabalho da Vertical Slice.
    /// </summary>
    public enum DeskState
    {
        Idle,
        LoadingCase,
        InspectingCase,
        TransitioningCase,
        ShiftCompleted
    }

    /// <summary>
    /// Máquina de estados principal e gerenciador visual da bancada para os 3 casos
    /// da Vertical Slice de "O Tribunal das Almas (Setor de Triagem 7)".
    /// </summary>
    public class VerticalSliceGameManager : MonoBehaviour
    {
        private const string LogPrefix = "[VerticalSliceGameManager]";
        private const string SortingLayerDeskSurface = "10_DeskSurface";
        private const string SortingLayerDeskProps = "20_DeskProps_Fixed";
        private const string SortingLayerDraggableDocs = "30_DraggableDocs";

        // Paleta de cores oficial
        private static readonly Color ColorDeskSurface = new Color32(0x4A, 0x54, 0x48, 0xFF);      // #4A5448 Oliva Decadente
        private static readonly Color ColorDeskFrame = new Color32(0x2E, 0x23, 0x1E, 0xFF);        // #2E231E Mogno Desgastado
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);       // #DFD5C0 Creme Certidão
        private static readonly Color ColorMimeographPaper = new Color32(0xC8, 0xB9, 0x9E, 0xFF);  // #C8B99E Papel Mimeógrafo
        private static readonly Color ColorInkOutline = new Color32(0x18, 0x1A, 0x1E, 0xFF);       // #181A1E Alto Contraste WCAG AAA

        [Header("Casos da Vertical Slice (Ordem Sequencial)")]
        [SerializeField] private List<SoulCaseData> verticalSliceCases = new List<SoulCaseData>();
        [SerializeField] private bool autoStartOnPlay = true;
        [SerializeField] private bool autoBuildDeskPlaceholders = true;

        [Header("Referências da Cena (Opcional — Preenchidas pelo Scene Builder)")]
        [SerializeField] private TextMeshPro statusHeaderText;
        [SerializeField] private List<GameObject> scenePreviewObjectsToClear = new List<GameObject>();

        [Header("Dimensões e Limites da Bancada (Zona C)")]
        [SerializeField] private Vector2 deskBoundsMin = new Vector2(-4.5f, -2.5f);
        [SerializeField] private Vector2 deskBoundsMax = new Vector2(4.5f, 0.5f);
        [SerializeField] private Vector2 deskVisualSize = new Vector2(11.0f, 5.2f);
        [SerializeField] private Vector2 deskVisualCenter = new Vector2(0f, -1.0f);
        [SerializeField] private float frameThickness = 0.35f;

        [Header("Layout dos Documentos")]
        [SerializeField] private Vector2 certificateSize = new Vector2(3.4f, 4.3f);
        [SerializeField] private Vector2 certificateSpawnPos = new Vector2(-1.4f, -0.95f);
        [SerializeField] private Vector2 auxiliarySlipSize = new Vector2(2.7f, 2.2f);
        [SerializeField] private Vector2 auxiliarySlipSpawnPos = new Vector2(2.15f, -1.05f);
        [SerializeField] private Vector2 relicItemSize = new Vector2(2.0f, 1.0f);
        [SerializeField] private float documentFontSize = 2.0f;
        [SerializeField] private TMP_FontAsset customFontAsset;

        [Header("Pixel Art 1960 (Opcional — Bloco 4A)")]
        [SerializeField] private Sprite certificatePaperSprite;
        [SerializeField] private Sprite mimeographPaperSprite;
        [SerializeField] private Sprite redactedBarSprite;
        [SerializeField] private Sprite relicPocketWatchSprite;
        [SerializeField] private Sprite relicInsulinSprite;
        [SerializeField] private Sprite relicGoldRingSprite;
        [SerializeField] private Sprite relicArchiveKeySprite;
        [SerializeField] private Sprite relicBurnedNotebookSprite;
        [SerializeField] private Sprite relicGenericSprite;

        [Header("Transições e Despacho (Zona E)")]
        [SerializeField] private float documentSlideDuration = 0.28f;
        [SerializeField] private float offscreenSlideOffsetX = 9.5f;
        [SerializeField] private float bottomSlotExitY = -6.2f;
        [SerializeField] private bool autoEnsureEndScreen = true;

        private readonly List<DraggableDocument> _activeDocuments = new List<DraggableDocument>();
        private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
        private readonly List<Sprite> _generatedSprites = new List<Sprite>();

        private Sprite _solidWhiteSprite;
        private Sprite _borderedPaperSprite;
        private Sprite _borderedMimeographSprite;

        private Transform _deskVisualRoot;
        private Transform _documentsRoot;
        protected TextMeshPro _statusHeaderText;
        protected DraggableDocument _currentCertificateDocument;
        protected TextMeshPro _currentCertificateText;
        protected string _currentCertificateRawText;
        protected TextMeshPro _currentSecondaryDocumentText;
        protected string _currentSecondaryRawText;
        private float _slideSpeedMultiplier = 1.0f;

        protected Coroutine _transitionCoroutine;
        protected int _currentCaseIndex = -1;
        protected int _correctVerdictsCount;
        protected DeskState _currentState = DeskState.Idle;
        protected bool _hasStampApplied;
        protected VerdictType _selectedVerdict;
        protected SoulCaseData _activeRuntimeCase;

        public DeskState CurrentState => _currentState;
        public int CurrentCaseIndex => _currentCaseIndex;
        public virtual int TotalCases => verticalSliceCases != null ? verticalSliceCases.Count : 0;
        public int CorrectVerdictsCount => _correctVerdictsCount;
        public bool HasStampApplied => _hasStampApplied;
        public VerdictType SelectedVerdict => _selectedVerdict;
        public DraggableDocument CurrentCertificateDocument => _currentCertificateDocument;
        public Vector2 DeskBoundsMin => deskBoundsMin;
        public Vector2 DeskBoundsMax => deskBoundsMax;
        public TMP_FontAsset CustomFontAsset => customFontAsset;
        public virtual SoulCaseData CurrentCase =>
            _activeRuntimeCase != null
                ? _activeRuntimeCase
                : (verticalSliceCases != null && _currentCaseIndex >= 0 && _currentCaseIndex < verticalSliceCases.Count
                    ? verticalSliceCases[_currentCaseIndex]
                    : null);

        public event Action<DeskState> OnStateChanged;
        public event Action<SoulCaseData, int> OnCaseLoaded;
        public event Action<VerdictType> OnStampApplied;
        public event Action<SoulCaseData, VerdictType, bool> OnCaseCompleted;
        public event Action<int, int> OnAllCasesCompleted;

        protected virtual void Awake()
        {
            CreateProceduralSprites();

            if (statusHeaderText != null)
            {
                _statusHeaderText = statusHeaderText;
            }

            if (autoBuildDeskPlaceholders)
            {
                BuildDeskPlaceholders();
            }

            EnsureDocumentsContainer();
        }

        protected virtual void Start()
        {
            if (autoStartOnPlay)
            {
                StartVerticalSlice();
            }
        }

        protected virtual void OnDestroy()
        {
            for (int i = 0; i < _generatedSprites.Count; i++)
            {
                if (_generatedSprites[i] != null)
                {
                    Destroy(_generatedSprites[i]);
                }
            }
            _generatedSprites.Clear();

            for (int i = 0; i < _generatedTextures.Count; i++)
            {
                if (_generatedTextures[i] != null)
                {
                    Destroy(_generatedTextures[i]);
                }
            }
            _generatedTextures.Clear();
        }

        /// <summary>
        /// Inicia ou reinicia a sequência de casos da Vertical Slice a partir do Caso 1.
        /// </summary>
        public void StartVerticalSlice()
        {
            if (verticalSliceCases == null || verticalSliceCases.Count == 0)
            {
                Debug.LogError(
                    $"{LogPrefix} Nenhum SoulCaseData atribuído em 'verticalSliceCases'. " +
                    "Execute 'Tools/2. Gerar Casos Vertical Slice' e vincule os 3 casos no Inspector.",
                    this);
                UpdateStatusBanner("SEM CASOS CONFIGURADOS");
                SetState(DeskState.Idle);
                return;
            }

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            ClearScenePreviewObjects();
            ClearActiveDocumentsImmediate();
            _correctVerdictsCount = 0;
            _currentCaseIndex = 0;
            _hasStampApplied = false;

            if (RevealingInkController.ActiveInstance != null)
            {
                RevealingInkController.ActiveInstance.RefillInkForNewShift();
            }

            _transitionCoroutine = StartCoroutine(LoadCaseRoutine(_currentCaseIndex, animateOutPrevious: false));
        }

        /// <summary>
        /// Registra o selo de carimbo aplicado sobre a Certidão de Passamento atual.
        /// </summary>
        public void RegisterAppliedStamp(VerdictType verdict)
        {
            if (_currentState != DeskState.InspectingCase || CurrentCase == null)
            {
                return;
            }

            _hasStampApplied = true;
            _selectedVerdict = verdict;

            Debug.Log($"{LogPrefix} Carimbo '{verdict}' aplicado na Certidão de '{CurrentCase.soulName}'. hasStampApplied = true.");
            OnStampApplied?.Invoke(verdict);
        }

        /// <summary>
        /// Aciona o feedback de aviso visual (piscar em vermelho suave 2x) na Certidão atual
        /// quando o jogador tenta despachar sem carimbo.
        /// </summary>
        public void FlashCurrentCertificateWarning(int flashCount = 2)
        {
            if (_currentCertificateDocument != null)
            {
                _currentCertificateDocument.FlashWarningRed(flashCount);
            }
        }

        /// <summary>
        /// Registra a conclusão do caso atual utilizando o veredito carimbado (ou o esperado como fallback)
        /// e recolhe os papéis pela fresta inferior (Zona E) avançando suavemente para o próximo caso.
        /// </summary>
        public void CompleteCurrentCase()
        {
            if (CurrentCase == null)
            {
                Debug.LogWarning($"{LogPrefix} Não há caso ativo para concluir.");
                return;
            }

            VerdictType verdictToSubmit = _hasStampApplied ? _selectedVerdict : CurrentCase.expectedVerdict;
            CompleteCurrentCase(verdictToSubmit);
        }

        /// <summary>
        /// Registra o veredito submetido para o caso atual e avança suavemente para o próximo caso da sequência.
        /// </summary>
        public virtual void CompleteCurrentCase(VerdictType submittedVerdict)
        {
            if (_currentState != DeskState.InspectingCase)
            {
                Debug.LogWarning(
                    $"{LogPrefix} CompleteCurrentCase ignorado pois o estado atual é '{_currentState}'.");
                return;
            }

            SoulCaseData completedCase = CurrentCase;
            if (completedCase == null)
            {
                Debug.LogWarning($"{LogPrefix} Caso atual é nulo.");
                return;
            }

            bool isCorrect = submittedVerdict == completedCase.expectedVerdict;
            if (isCorrect)
            {
                _correctVerdictsCount++;
            }

            Debug.Log(
                $"{LogPrefix} Caso {_currentCaseIndex + 1}/{TotalCases} concluído: '{completedCase.soulName}' | " +
                $"Veredito submetido: {submittedVerdict} | Esperado: {completedCase.expectedVerdict} | " +
                $"Resultado: {(isCorrect ? "CORRETO" : "DIVERGENTE")}");

            InvokeCaseCompleted(completedCase, submittedVerdict, isCorrect);
            AdvanceToNextCase();
        }

        /// <summary>
        /// Avança suavemente para o próximo caso ou finaliza o turno caso o Caso 3 já tenha sido concluído.
        /// </summary>
        public virtual void AdvanceToNextCase()
        {
            if (_currentState == DeskState.TransitioningCase || _currentState == DeskState.LoadingCase)
            {
                return;
            }

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
            }

            int nextIndex = _currentCaseIndex + 1;
            if (nextIndex < TotalCases)
            {
                _currentCaseIndex = nextIndex;
                _transitionCoroutine = StartCoroutine(LoadCaseRoutine(_currentCaseIndex, animateOutPrevious: true));
            }
            else
            {
                _transitionCoroutine = StartCoroutine(CompleteShiftRoutine());
            }
        }

        private IEnumerator LoadCaseRoutine(int caseIndex, bool animateOutPrevious)
        {
            SetState(animateOutPrevious ? DeskState.TransitioningCase : DeskState.LoadingCase);

            if (animateOutPrevious && _activeDocuments.Count > 0)
            {
                yield return SlideActiveDocumentsOutRoutine();
                ClearActiveDocumentsImmediate();
            }

            SoulCaseData caseData = verticalSliceCases[caseIndex];
            if (caseData == null)
            {
                Debug.LogError($"{LogPrefix} O caso no índice {caseIndex} está nulo na lista 'verticalSliceCases'.");
                SetState(DeskState.Idle);
                _transitionCoroutine = null;
                yield break;
            }

            SetState(DeskState.LoadingCase);
            _hasStampApplied = false;
            _currentCertificateDocument = null;
            _currentCertificateText = null;
            _currentCertificateRawText = null;
            _currentSecondaryDocumentText = null;
            _currentSecondaryRawText = null;

            List<(DraggableDocument doc, Vector3 targetPos)> spawnedDocs = SpawnCaseDocuments(caseData, caseIndex);

            string timerTag = caseData.isOnboardingNoTimer ? "ONBOARDING (SEM TIMER)" : "TURNO ATIVO";
            UpdateStatusBanner($"SETOR DE TRIAGEM 7  |  CASO {caseIndex + 1}/{TotalCases}: {caseData.soulName.ToUpperInvariant()}  |  {timerTag}");

            yield return SlideDocumentsInRoutine(spawnedDocs);

            for (int i = 0; i < spawnedDocs.Count; i++)
            {
                spawnedDocs[i].doc.SetInteractable(true);
            }

            SetState(DeskState.InspectingCase);
            _transitionCoroutine = null;

            Debug.Log($"{LogPrefix} Caso {caseIndex + 1}/{TotalCases} carregado: {caseData.soulName} ({caseData.occupation}).");
            OnCaseLoaded?.Invoke(caseData, caseIndex);
        }

        private IEnumerator CompleteShiftRoutine()
        {
            SetState(DeskState.TransitioningCase);

            if (_activeDocuments.Count > 0)
            {
                yield return SlideActiveDocumentsOutRoutine();
                ClearActiveDocumentsImmediate();
            }

            SetState(DeskState.ShiftCompleted);
            UpdateStatusBanner($"EXPEDIENTE CONCLUÍDO  |  ACERTOS: {_correctVerdictsCount}/{TotalCases}");

            Debug.Log($"{LogPrefix} Todos os {TotalCases} casos da Vertical Slice foram concluídos! Acertos: {_correctVerdictsCount}/{TotalCases}.");

            EnsureEndScreenExistsIfConfigured();
            OnAllCasesCompleted?.Invoke(_correctVerdictsCount, TotalCases);
            _transitionCoroutine = null;
        }

        private void EnsureEndScreenExistsIfConfigured()
        {
            if (!autoEnsureEndScreen)
            {
                return;
            }

            VerticalSliceEndScreen existingScreen = FindFirstObjectByType<VerticalSliceEndScreen>();
            if (existingScreen == null)
            {
                GameObject endScreenObj = new GameObject("VerticalSlice_EndScreen");
                VerticalSliceEndScreen endScreen = endScreenObj.AddComponent<VerticalSliceEndScreen>();
                endScreen.BindToGameManager(this);
            }
        }

        /// <summary>
        /// Ajusta o multiplicador de duração das animações de entrada e saída dos papéis (ex.: 0.5f para Válvula de Alta Pressão).
        /// </summary>
        public void SetSlideSpeedMultiplier(float multiplier)
        {
            _slideSpeedMultiplier = Mathf.Clamp(multiplier, 0.2f, 2.0f);
        }

        /// <summary>
        /// Destaca em negrito/cor de alto contraste na Certidão atual a cláusula decisiva do caso
        /// (habilitado pelo upgrade Contrapeso de Latão Calibrado ao pesar a relíquia).
        /// </summary>
        /// <summary>
        /// Efeito ativo do Caminho Lúcido ("Instinto de Auditor"): destaca sutilmente em âmbar/carmim
        /// o trecho suspeito ou contraditório na Certidão ou no Extrato Anexo.
        /// </summary>
        public bool HighlightSuspiciousClauseInDossier()
        {
            SoulCaseData activeCase = CurrentCase;
            if (activeCase == null)
            {
                return false;
            }

            string clause = activeCase.decisiveClause;
            if (string.IsNullOrWhiteSpace(clause))
            {
                return false;
            }

            if (TryApplyHighlightToDocument(_currentCertificateText, _currentCertificateRawText, clause, "#A93226"))
            {
                return true;
            }

            return TryApplyHighlightToDocument(_currentSecondaryDocumentText, _currentSecondaryRawText, clause, "#A93226");
        }

        private static bool TryApplyHighlightToDocument(
            TextMeshPro tmp,
            string rawText,
            string clause,
            string hexColor)
        {
            if (tmp == null || string.IsNullOrWhiteSpace(rawText) || string.IsNullOrWhiteSpace(clause))
            {
                return false;
            }

            int idx = rawText.IndexOf(clause, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return false;
            }

            string originalSlice = rawText.Substring(idx, clause.Length);
            tmp.text = rawText.Substring(0, idx) +
                       $"<color={hexColor}><b><u>{originalSlice}</u></b></color>" +
                       rawText.Substring(idx + clause.Length);
            return true;
        }

        public void HighlightDecisiveClauseOnCurrentCertificate()
        {
            SoulCaseData activeCase = CurrentCase;
            if (activeCase == null || _currentCertificateText == null || string.IsNullOrWhiteSpace(_currentCertificateRawText))
            {
                return;
            }

            string clause = activeCase.decisiveClause;
            if (string.IsNullOrWhiteSpace(clause))
            {
                return;
            }

            int idx = _currentCertificateRawText.IndexOf(clause, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string originalSlice = _currentCertificateRawText.Substring(idx, clause.Length);
                string highlighted = _currentCertificateRawText.Substring(0, idx) +
                                     $"<color=#8C2D19><b><u>{originalSlice}</u></b></color>" +
                                     _currentCertificateRawText.Substring(idx + clause.Length);
                _currentCertificateText.text = highlighted;
            }
            else
            {
                _currentCertificateText.text =
                    _currentCertificateRawText +
                    $"\n\n<color=#8C2D19><b>[CONTRAPESO]: {clause}</b></color>";
            }
        }

        private List<(DraggableDocument doc, Vector3 targetPos)> SpawnCaseDocuments(SoulCaseData caseData, int caseIndex)
        {
            List<(DraggableDocument doc, Vector3 targetPos)> spawned = new List<(DraggableDocument, Vector3)>();

            // Documento 1: Certidão de Passamento em Creme (#DFD5C0) à esquerda do tapete
            Vector3 certTargetPos = new Vector3(
                Mathf.Clamp(certificateSpawnPos.x, deskBoundsMin.x, deskBoundsMax.x),
                Mathf.Clamp(certificateSpawnPos.y, deskBoundsMin.y, deskBoundsMax.y),
                0f);

            string certificateBody =
                $"<b>CERTIDÃO DE PASSAMENTO — CASO {(caseIndex + 1):00}</b>\n" +
                $"────────────────────────\n" +
                $"<b>Alma:</b> {caseData.soulName}\n" +
                $"<b>Ocupação:</b> {caseData.occupation}\n\n" +
                $"<b>Laudo Oficial:</b>\n{caseData.certificateSummary}";

            _currentCertificateRawText = certificateBody;

            DraggableDocument certificateDoc = CreatePaperDocument(
                $"Doc1_Certidao_Caso{(caseIndex + 1):00}_{caseData.soulName}",
                certificateSize,
                certificateBody,
                certTargetPos,
                certificatePaperSprite != null ? certificatePaperSprite : _borderedPaperSprite,
                out TextMeshPro certTmp);
            certificateDoc.IsDeathCertificate = true;
            _currentCertificateDocument = certificateDoc;
            _currentCertificateText = certTmp;

            // Se o caso possuir trecho censurado (M3 / DD-011), reserva espaço inferior para a tarja e anexa RedactedArea
            if (caseData.hasRedactedText)
            {
                if (certTmp != null)
                {
                    certTmp.rectTransform.sizeDelta = new Vector2(certificateSize.x - 0.65f, certificateSize.y * 0.64f);
                    certTmp.transform.localPosition = new Vector3(0f, certificateSize.y * 0.13f, -0.01f);
                }

                AttachRedactedAreaToDocument(certificateDoc, caseData);
            }

            spawned.Add((certificateDoc, certTargetPos));

            // Documento 2: Extrato de Ocorrências / Carta Anexa em Papel Mimeógrafo (#C8B99E) à direita
            Vector3 auxTargetPos = new Vector3(
                Mathf.Clamp(auxiliarySlipSpawnPos.x, deskBoundsMin.x, deskBoundsMax.x),
                Mathf.Clamp(auxiliarySlipSpawnPos.y, deskBoundsMin.y, deskBoundsMax.y),
                0f);

            string relicDisplay = string.IsNullOrWhiteSpace(caseData.relicName)
                ? "Nenhuma relíquia registrada."
                : caseData.relicName;

            string secondaryTitle = !string.IsNullOrWhiteSpace(caseData.secondaryDocTitle)
                ? caseData.secondaryDocTitle.ToUpperInvariant()
                : "EXTRATO DE OCORRÊNCIAS";

            string auxBody;
            if (!string.IsNullOrWhiteSpace(caseData.secondaryDocBody))
            {
                auxBody =
                    $"<b>{secondaryTitle}</b>\n" +
                    $"────────────────────\n" +
                    $"{caseData.secondaryDocBody}\n\n" +
                    $"<b>Relíquia Retida:</b> {relicDisplay}";
            }
            else
            {
                string bribeLine = caseData.hasBribeOffer && !string.IsNullOrWhiteSpace(caseData.bribeOfferText)
                    ? $"\n\n<b>[BILHETE ANEXO]:</b> {caseData.bribeOfferText}"
                    : string.Empty;

                auxBody =
                    $"<b>FICHA DE TRIAGEM</b>\n" +
                    $"──────────────────\n" +
                    $"<b>Relíquia:</b>\n{relicDisplay}\n\n" +
                    $"<b>Protocolo:</b>\n" +
                    $"{(caseData.isOnboardingNoTimer ? "Avaliação inicial sem limite de tempo." : "Verifique provas antes do carimbo.")}" +
                    bribeLine;
            }

            DraggableDocument auxDoc = CreatePaperDocument(
                $"Doc2_Extrato_Caso{(caseIndex + 1):00}",
                auxiliarySlipSize,
                auxBody,
                auxTargetPos,
                mimeographPaperSprite != null ? mimeographPaperSprite : _borderedMimeographSprite,
                out TextMeshPro auxTmp);

            _currentSecondaryDocumentText = auxTmp;
            _currentSecondaryRawText = auxBody;

            spawned.Add((auxDoc, auxTargetPos));

            // Se o caso possuir relíquia física (M2) e o dia atual permitir relíquias, instancia o objeto puro
            if (ShouldSpawnRelicsForCurrentCase() && !string.IsNullOrWhiteSpace(caseData.relicName))
            {
                Vector3 relicTargetPos = new Vector3(
                    Mathf.Clamp(auxiliarySlipSpawnPos.x + 0.4f, deskBoundsMin.x, deskBoundsMax.x),
                    Mathf.Clamp(deskBoundsMax.y - (relicItemSize.y * 0.65f), deskBoundsMin.y, deskBoundsMax.y),
                    0f);

                Sprite relicIcon = caseData.customRelicSprite != null
                    ? caseData.customRelicSprite
                    : ResolveRelicSprite(caseData.relicName);
                DraggableDocument relicItem;

                if (relicIcon != null)
                {
                    relicItem = CreatePhysicalRelicObject(caseData, caseIndex, relicTargetPos, relicIcon);
                }
                else
                {
                    // Fallback para Sandbox_VerticalSlice ou casos sem sprite atribuído
                    relicItem = CreatePaperDocument(
                        $"Relic_Caso0{caseIndex + 1}_{caseData.relicName}",
                        relicItemSize,
                        $"<b>[RELÍQUIA]</b>\n{caseData.relicName}",
                        relicTargetPos,
                        certificatePaperSprite != null ? certificatePaperSprite : _borderedPaperSprite,
                        out _);
                    relicItem.IsRelic = true;
                }

                spawned.Add((relicItem, relicTargetPos));
            }

            return spawned;
        }

        protected virtual bool ShouldSpawnRelicsForCurrentCase() => true;

        private DraggableDocument CreatePhysicalRelicObject(
            SoulCaseData caseData,
            int caseIndex,
            Vector3 targetDeskPosition,
            Sprite relicIcon)
        {
            string docLayer = ResolveSortingLayerOrDefault(SortingLayerDraggableDocs);

            GameObject relicObj = new GameObject($"Relic_Caso0{caseIndex + 1}_{caseData.relicName}");
            relicObj.transform.SetParent(_documentsRoot, false);
            relicObj.transform.position = new Vector3(
                targetDeskPosition.x + offscreenSlideOffsetX,
                targetDeskPosition.y,
                targetDeskPosition.z);

            // Escala o sprite recortado para tamanho manipulável bem visível na bancada (~2.55 unidades)
            Vector2 rawBounds = relicIcon.bounds.size;
            float maxDim = Mathf.Max(0.1f, Mathf.Max(rawBounds.x, rawBounds.y));
            float targetVisualSize = Mathf.Max(2.55f, relicItemSize.y * 1.15f);
            float visualScale = targetVisualSize / maxDim;
            Vector2 worldSpriteSize = new Vector2(rawBounds.x * visualScale, rawBounds.y * visualScale);

            GameObject visualObj = new GameObject("Relic_SpriteVisual");
            visualObj.transform.SetParent(relicObj.transform, false);
            visualObj.transform.localPosition = Vector3.zero;
            visualObj.transform.localScale = new Vector3(visualScale, visualScale, 1f);

            SpriteRenderer relicSr = visualObj.AddComponent<SpriteRenderer>();
            relicSr.sprite = relicIcon;
            relicSr.color = Color.white;
            relicSr.sortingLayerName = docLayer;
            relicSr.sortingOrder = 1;

            BoxCollider2D col = relicObj.AddComponent<BoxCollider2D>();
            col.size = new Vector2(
                Mathf.Max(1.35f, worldSpriteSize.x),
                Mathf.Max(1.35f, worldSpriteSize.y));

            SortingGroup sortingGroup = relicObj.AddComponent<SortingGroup>();
            sortingGroup.sortingLayerName = docLayer;

            DraggableDocument draggable = relicObj.AddComponent<DraggableDocument>();
            draggable.IsRelic = true;
            draggable.ConfigureDeskBounds(deskBoundsMin, deskBoundsMax);
            draggable.SetInteractable(false);

            // Etiqueta / tooltip discreta abaixo do objeto exibida ao passar o mouse ou arrastar
            GameObject tooltipObj = new GameObject("Relic_TooltipTag");
            tooltipObj.transform.SetParent(relicObj.transform, false);
            tooltipObj.transform.localPosition = new Vector3(0f, -(col.size.y * 0.5f) - 0.44f, -0.02f);

            float pillWidth = Mathf.Clamp((caseData.relicName.Length * 0.22f) + 0.9f, 3.1f, 6.4f);
            float pillHeight = 0.78f;

            GameObject pillBgObj = new GameObject("Tooltip_Bg");
            pillBgObj.transform.SetParent(tooltipObj.transform, false);
            pillBgObj.transform.localScale = new Vector3(pillWidth, pillHeight, 1f);

            SpriteRenderer pillSr = pillBgObj.AddComponent<SpriteRenderer>();
            pillSr.sprite = _solidWhiteSprite;
            pillSr.color = new Color(0.11f, 0.125f, 0.15f, 0.94f);
            pillSr.sortingLayerName = docLayer;
            pillSr.sortingOrder = 10;

            GameObject pillTextObj = new GameObject("Tooltip_Text");
            pillTextObj.transform.SetParent(tooltipObj.transform, false);
            pillTextObj.transform.localPosition = new Vector3(0f, 0f, -0.01f);

            TextMeshPro pillTmp = pillTextObj.AddComponent<TextMeshPro>();
            pillTmp.rectTransform.sizeDelta = new Vector2(pillWidth - 0.25f, pillHeight - 0.1f);
            pillTmp.text = caseData.relicName;
            pillTmp.fontSize = 3.2f;
            pillTmp.enableAutoSizing = true;
            pillTmp.fontSizeMin = 2.0f;
            pillTmp.fontSizeMax = 3.4f;
            pillTmp.fontStyle = FontStyles.Bold;
            pillTmp.alignment = TextAlignmentOptions.Center;
            pillTmp.textWrappingMode = TextWrappingModes.Normal;
            pillTmp.color = ColorPaperCream;
            TMP_FontAsset docFont = customFontAsset != null
                ? customFontAsset
                : Act1TypographyRuntime.DocumentFont;
            if (docFont != null)
            {
                pillTmp.font = docFont;
            }
            else if (pillTmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                pillTmp.font = TMP_Settings.defaultFontAsset;
            }

            MeshRenderer pillMr = pillTmp.GetComponent<MeshRenderer>();
            if (pillMr != null)
            {
                pillMr.sortingLayerName = docLayer;
                pillMr.sortingOrder = 11;
            }

            draggable.SetHoverTooltip(tooltipObj);
            _activeDocuments.Add(draggable);
            return draggable;
        }

        private Sprite ResolveRelicSprite(string relicName)
        {
            if (string.IsNullOrWhiteSpace(relicName))
            {
                return relicGenericSprite;
            }

            string n = relicName.ToLowerInvariant();
            if (n.Contains("relógio") || n.Contains("relogio") || n.Contains("bolso"))
            {
                return relicPocketWatchSprite != null ? relicPocketWatchSprite : relicGenericSprite;
            }

            if (n.Contains("insulina") || n.Contains("frasco") || n.Contains("penicilina") || n.Contains("remédio") || n.Contains("remedio") || n.Contains("ampola"))
            {
                return relicInsulinSprite != null ? relicInsulinSprite : relicGenericSprite;
            }

            if (n.Contains("anel") || n.Contains("aliança") || n.Contains("alianca") || n.Contains("sinete") || n.Contains("ouro") || n.Contains("abotoadura"))
            {
                return relicGoldRingSprite != null ? relicGoldRingSprite : relicGenericSprite;
            }

            if (n.Contains("chave") || n.Contains("arquivo") || n.Contains("cofre") || n.Contains("crachá") || n.Contains("cracha"))
            {
                return relicArchiveKeySprite != null ? relicArchiveKeySprite : relicGenericSprite;
            }

            if (n.Contains("caderno") || n.Contains("diário") || n.Contains("diario") || n.Contains("livro") || n.Contains("bloco") || n.Contains("lauda") || n.Contains("queimad") || n.Contains("alicate"))
            {
                return relicBurnedNotebookSprite != null ? relicBurnedNotebookSprite : relicGenericSprite;
            }

            if (n.Contains("medalhão") || n.Contains("medalhao") || n.Contains("medalha") || n.Contains("broche") || n.Contains("locket"))
            {
                return relicGenericSprite;
            }

            return relicGenericSprite;
        }

        // Helper legado mantido para retrocompatibilidade; relíquias com sprite usam CreatePhysicalRelicObject.
        private void AttachRelicIconToItem(DraggableDocument relicItem, TextMeshPro relicTmp, Sprite relicIcon)
        {
            GameObject iconObj = new GameObject("Relic_IconSprite");
            iconObj.transform.SetParent(relicItem.transform, false);
            iconObj.transform.localPosition = new Vector3(-relicItemSize.x * 0.32f, 0f, -0.015f);

            float targetMaxHeight = relicItemSize.y * 0.78f;
            Vector2 spriteSize = relicIcon.bounds.size;
            float maxDim = Mathf.Max(0.01f, Mathf.Max(spriteSize.x, spriteSize.y));
            float uniformScale = targetMaxHeight / maxDim;
            iconObj.transform.localScale = new Vector3(uniformScale, uniformScale, 1f);

            SpriteRenderer iconSr = iconObj.AddComponent<SpriteRenderer>();
            iconSr.sprite = relicIcon;
            iconSr.color = Color.white;
            iconSr.sortingLayerName = ResolveSortingLayerOrDefault(SortingLayerDraggableDocs);
            iconSr.sortingOrder = 2;

            if (relicTmp != null)
            {
                relicTmp.transform.localPosition = new Vector3(relicItemSize.x * 0.14f, 0f, -0.01f);
                relicTmp.rectTransform.sizeDelta = new Vector2(relicItemSize.x * 0.62f, relicItemSize.y - 0.35f);
            }
        }

        private void AttachRedactedAreaToDocument(DraggableDocument document, SoulCaseData caseData)
        {
            GameObject redactedObj = new GameObject("RedactedArea_Tarja");
            redactedObj.transform.SetParent(document.transform, false);
            redactedObj.transform.localPosition = new Vector3(0f, -certificateSize.y * 0.32f, -0.02f);

            RedactedArea redactedArea = redactedObj.AddComponent<RedactedArea>();
            redactedArea.Configure(caseData, new Vector2(certificateSize.x - 0.6f, certificateSize.y * 0.22f), customFontAsset, redactedBarSprite);
        }

        private DraggableDocument CreatePaperDocument(
            string objectName,
            Vector2 paperSize,
            string contentText,
            Vector3 targetDeskPosition,
            Sprite paperSpriteOverride,
            out TextMeshPro createdTextMesh)
        {
            GameObject docObj = new GameObject(objectName);
            docObj.transform.SetParent(_documentsRoot, false);
            docObj.transform.position = new Vector3(
                targetDeskPosition.x + offscreenSlideOffsetX,
                targetDeskPosition.y,
                targetDeskPosition.z);

            // Papel (#DFD5C0 ou #C8B99E) com contorno de 1px (#1C2026) via sprite 9-sliced
            SpriteRenderer paperRenderer = docObj.AddComponent<SpriteRenderer>();
            paperRenderer.sprite = paperSpriteOverride != null ? paperSpriteOverride : _borderedPaperSprite;
            paperRenderer.drawMode = SpriteDrawMode.Sliced;
            paperRenderer.size = paperSize;
            paperRenderer.color = Color.white; // Cores já baked no sprite para preservar preenchimento + borda de 1px
            paperRenderer.sortingLayerName = ResolveSortingLayerOrDefault(SortingLayerDraggableDocs);
            paperRenderer.sortingOrder = 0;

            BoxCollider2D collider2D = docObj.AddComponent<BoxCollider2D>();
            collider2D.size = paperSize;

            SortingGroup sortingGroup = docObj.AddComponent<SortingGroup>();
            sortingGroup.sortingLayerName = ResolveSortingLayerOrDefault(SortingLayerDraggableDocs);

            DraggableDocument draggable = docObj.AddComponent<DraggableDocument>();
            draggable.ConfigureDeskBounds(deskBoundsMin, deskBoundsMax);
            draggable.SetInteractable(false);

            // Texto TextMeshPro (World Space) filho do documento para acompanhar o SortingGroup
            GameObject textObj = new GameObject("DocumentText");
            textObj.transform.SetParent(docObj.transform, false);
            textObj.transform.localPosition = new Vector3(0f, 0f, -0.01f);

            TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
            ConfigureTmpComponent(tmp, paperSize - new Vector2(0.65f, 0.65f), contentText, documentFontSize, TextAlignmentOptions.TopLeft);
            tmp.color = ColorInkOutline;
            createdTextMesh = tmp;

            MeshRenderer textRenderer = tmp.GetComponent<MeshRenderer>();
            if (textRenderer != null)
            {
                textRenderer.sortingLayerName = ResolveSortingLayerOrDefault(SortingLayerDraggableDocs);
                textRenderer.sortingOrder = 1;
            }

            _activeDocuments.Add(draggable);
            return draggable;
        }

        private void BuildDeskPlaceholders()
        {
            if (_deskVisualRoot != null)
            {
                return;
            }

            GameObject deskRootObj = new GameObject("Desk_VisualPlaceholders");
            deskRootObj.transform.SetParent(transform, false);
            _deskVisualRoot = deskRootObj.transform;

            string deskLayer = ResolveSortingLayerOrDefault(SortingLayerDeskSurface);
            string propsLayer = ResolveSortingLayerOrDefault(SortingLayerDeskProps);

            // Moldura da Bancada (#2E231E - Mogno Desgastado)
            GameObject frameObj = new GameObject("Desk_Frame_Mogno");
            frameObj.transform.SetParent(_deskVisualRoot, false);
            frameObj.transform.position = new Vector3(deskVisualCenter.x, deskVisualCenter.y, 0.2f);
            frameObj.transform.localScale = new Vector3(
                deskVisualSize.x + frameThickness * 2f,
                deskVisualSize.y + frameThickness * 2f,
                1f);

            SpriteRenderer frameRenderer = frameObj.AddComponent<SpriteRenderer>();
            frameRenderer.sprite = _solidWhiteSprite;
            frameRenderer.color = ColorDeskFrame;
            frameRenderer.sortingLayerName = deskLayer;
            frameRenderer.sortingOrder = 0;

            // Tampo da Bancada (#4A5448 - Oliva Decadente)
            GameObject surfaceObj = new GameObject("Desk_Surface_Oliva");
            surfaceObj.transform.SetParent(_deskVisualRoot, false);
            surfaceObj.transform.position = new Vector3(deskVisualCenter.x, deskVisualCenter.y, 0.1f);
            surfaceObj.transform.localScale = new Vector3(deskVisualSize.x, deskVisualSize.y, 1f);

            SpriteRenderer surfaceRenderer = surfaceObj.AddComponent<SpriteRenderer>();
            surfaceRenderer.sprite = _solidWhiteSprite;
            surfaceRenderer.color = ColorDeskSurface;
            surfaceRenderer.sortingLayerName = deskLayer;
            surfaceRenderer.sortingOrder = 1;

            // Placa de cabeçalho fixa na moldura superior da bancada
            GameObject headerObj = new GameObject("Desk_StatusHeader");
            headerObj.transform.SetParent(_deskVisualRoot, false);
            headerObj.transform.position = new Vector3(
                deskVisualCenter.x,
                deskVisualCenter.y + (deskVisualSize.y * 0.5f) + (frameThickness * 0.5f),
                0f);

            _statusHeaderText = headerObj.AddComponent<TextMeshPro>();
            ConfigureTmpComponent(
                _statusHeaderText,
                new Vector2(deskVisualSize.x, frameThickness),
                "SETOR DE TRIAGEM 7 — AGUARDANDO CASO",
                2.1f,
                TextAlignmentOptions.Center);
            _statusHeaderText.color = ColorPaperCream;

            MeshRenderer headerRenderer = _statusHeaderText.GetComponent<MeshRenderer>();
            if (headerRenderer != null)
            {
                headerRenderer.sortingLayerName = propsLayer;
                headerRenderer.sortingOrder = 5;
            }
        }

        private void EnsureDocumentsContainer()
        {
            if (_documentsRoot != null)
            {
                return;
            }

            GameObject rootObj = new GameObject("ActiveDocuments");
            rootObj.transform.SetParent(transform, false);
            _documentsRoot = rootObj.transform;
        }

        private void CreateProceduralSprites()
        {
            // Sprite branco sólido (1x1 unidade em PPU=4) para o tampo e moldura
            Texture2D solidTex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] solidPixels = new Color32[16];
            for (int i = 0; i < solidPixels.Length; i++)
            {
                solidPixels[i] = new Color32(255, 255, 255, 255);
            }

            solidTex.SetPixels32(solidPixels);
            solidTex.Apply();

            _solidWhiteSprite = Sprite.Create(
                solidTex,
                new Rect(0, 0, 4, 4),
                new Vector2(0.5f, 0.5f),
                4f);

            _generatedTextures.Add(solidTex);
            _generatedSprites.Add(_solidWhiteSprite);

            _borderedPaperSprite = CreateBorderedPaperSprite(ColorPaperCream);
            _borderedMimeographSprite = CreateBorderedPaperSprite(ColorMimeographPaper);
        }

        private Sprite CreateBorderedPaperSprite(Color32 fillColor)
        {
            const int texSize = 16;
            Texture2D paperTex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32 borderColor = ColorInkOutline;
            Color32[] paperPixels = new Color32[texSize * texSize];

            for (int y = 0; y < texSize; y++)
            {
                for (int x = 0; x < texSize; x++)
                {
                    bool isBorder = x == 0 || y == 0 || x == texSize - 1 || y == texSize - 1;
                    paperPixels[y * texSize + x] = isBorder ? borderColor : fillColor;
                }
            }

            paperTex.SetPixels32(paperPixels);
            paperTex.Apply();

            Sprite sprite = Sprite.Create(
                paperTex,
                new Rect(0, 0, texSize, texSize),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                new Vector4(1f, 1f, 1f, 1f));

            _generatedTextures.Add(paperTex);
            _generatedSprites.Add(sprite);
            return sprite;
        }

        private void ConfigureTmpComponent(
            TextMeshPro tmp,
            Vector2 rectSize,
            string text,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            TMP_FontAsset docFont = customFontAsset != null
                ? customFontAsset
                : Act1TypographyRuntime.DocumentFont;
            if (docFont != null)
            {
                tmp.font = docFont;
            }
            else if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            if (tmp.font == null)
            {
                Debug.LogWarning(
                    $"{LogPrefix} Nenhuma fonte TextMeshPro padrão encontrada. " +
                    "Importe 'Window > TextMeshPro > Import TMP Essential Resources' ou atribua 'customFontAsset'.",
                    this);
            }

            RectTransform rect = tmp.rectTransform;
            rect.sizeDelta = rectSize;

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = Mathf.Max(2.0f, fontSize * 0.68f);
            tmp.fontSizeMax = fontSize;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Truncate;
        }

        private IEnumerator SlideDocumentsInRoutine(List<(DraggableDocument doc, Vector3 targetPos)> docs)
        {
            if (docs.Count == 0)
            {
                yield break;
            }

            Vector3[] startPositions = new Vector3[docs.Count];
            for (int i = 0; i < docs.Count; i++)
            {
                startPositions[i] = docs[i].doc.transform.position;
            }

            float duration = Mathf.Max(0.01f, documentSlideDuration * _slideSpeedMultiplier);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

                for (int i = 0; i < docs.Count; i++)
                {
                    if (docs[i].doc != null)
                    {
                        docs[i].doc.transform.position = Vector3.Lerp(startPositions[i], docs[i].targetPos, t);
                    }
                }

                yield return null;
            }

            for (int i = 0; i < docs.Count; i++)
            {
                if (docs[i].doc != null)
                {
                    docs[i].doc.transform.position = docs[i].targetPos;
                }
            }
        }

        protected IEnumerator LoadDynamicCaseRoutine(
            SoulCaseData caseData,
            int displayIndex,
            string bannerText,
            bool animateOutPrevious)
        {
            SetState(animateOutPrevious ? DeskState.TransitioningCase : DeskState.LoadingCase);

            if (animateOutPrevious && _activeDocuments.Count > 0)
            {
                yield return SlideActiveDocumentsOutRoutine();
                ClearActiveDocumentsImmediate();
            }

            if (caseData == null)
            {
                Debug.LogError($"{LogPrefix} Caso dinâmico nulo recebido em LoadDynamicCaseRoutine.");
                SetState(DeskState.Idle);
                _transitionCoroutine = null;
                yield break;
            }

            SetState(DeskState.LoadingCase);
            _activeRuntimeCase = caseData;
            _currentCaseIndex = displayIndex;
            _hasStampApplied = false;
            _currentCertificateDocument = null;
            _currentCertificateText = null;
            _currentCertificateRawText = null;
            _currentSecondaryDocumentText = null;
            _currentSecondaryRawText = null;

            List<(DraggableDocument doc, Vector3 targetPos)> spawnedDocs = SpawnCaseDocuments(caseData, displayIndex);

            if (!string.IsNullOrEmpty(bannerText))
            {
                UpdateStatusBanner(bannerText);
            }

            yield return SlideDocumentsInRoutine(spawnedDocs);

            for (int i = 0; i < spawnedDocs.Count; i++)
            {
                spawnedDocs[i].doc.SetInteractable(true);
            }

            SetState(DeskState.InspectingCase);
            _transitionCoroutine = null;

            InvokeCaseLoaded(caseData, displayIndex);
        }

        protected IEnumerator SlideActiveDocumentsOutRoutine()
        {
            int count = _activeDocuments.Count;
            if (count == 0)
            {
                yield break;
            }

            Vector3[] startPositions = new Vector3[count];
            Vector3[] targetPositions = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                DraggableDocument doc = _activeDocuments[i];
                if (doc == null)
                {
                    continue;
                }

                doc.SetInteractable(false);
                doc.ResetZoom(instant: false);

                startPositions[i] = doc.transform.position;
                // Recolhe os documentos pela fresta inferior (Zona E)
                targetPositions[i] = new Vector3(
                    Mathf.Lerp(startPositions[i].x, deskVisualCenter.x, 0.35f),
                    bottomSlotExitY,
                    startPositions[i].z);
            }

            float duration = Mathf.Max(0.01f, documentSlideDuration * _slideSpeedMultiplier);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

                for (int i = 0; i < count; i++)
                {
                    if (_activeDocuments[i] != null)
                    {
                        _activeDocuments[i].transform.position = Vector3.Lerp(startPositions[i], targetPositions[i], t);
                    }
                }

                yield return null;
            }
        }

        protected void ClearScenePreviewObjects()
        {
            if (scenePreviewObjectsToClear == null || scenePreviewObjectsToClear.Count == 0)
            {
                return;
            }

            for (int i = 0; i < scenePreviewObjectsToClear.Count; i++)
            {
                if (scenePreviewObjectsToClear[i] != null)
                {
                    Destroy(scenePreviewObjectsToClear[i]);
                }
            }

            scenePreviewObjectsToClear.Clear();
        }

        protected void ClearActiveDocumentsImmediate()
        {
            for (int i = 0; i < _activeDocuments.Count; i++)
            {
                if (_activeDocuments[i] != null)
                {
                    Destroy(_activeDocuments[i].gameObject);
                }
            }

            _activeDocuments.Clear();
        }

        protected void UpdateStatusBanner(string message)
        {
            if (_statusHeaderText != null)
            {
                _statusHeaderText.text = message;
            }
        }

        protected void SetState(DeskState newState)
        {
            if (_currentState == newState)
            {
                return;
            }

            _currentState = newState;
            OnStateChanged?.Invoke(_currentState);
        }

        protected void InvokeCaseLoaded(SoulCaseData caseData, int caseIndex)
        {
            OnCaseLoaded?.Invoke(caseData, caseIndex);
        }

        protected void InvokeCaseCompleted(SoulCaseData completedCase, VerdictType submittedVerdict, bool isCorrect)
        {
            OnCaseCompleted?.Invoke(completedCase, submittedVerdict, isCorrect);
        }

        protected void InvokeAllCasesCompleted(int correctCount, int totalCount)
        {
            OnAllCasesCompleted?.Invoke(correctCount, totalCount);
        }

        private static string ResolveSortingLayerOrDefault(string layerName)
        {
            return SortingLayer.NameToID(layerName) != 0 ? layerName : "Default";
        }

#if UNITY_EDITOR
        private void Reset()
        {
            TryAutoPopulateDefaultCases();
        }

        [ContextMenu("Auto-Carregar Casos da Vertical Slice")]
        private void TryAutoPopulateDefaultCases()
        {
            string[] defaultPaths =
            {
                "Assets/_Project/ScriptableObjects/Cases/Case01_Zulmira.asset",
                "Assets/_Project/ScriptableObjects/Cases/Case02_Valdir.asset",
                "Assets/_Project/ScriptableObjects/Cases/Case03_Artur.asset"
            };

            verticalSliceCases.Clear();

            foreach (string path in defaultPaths)
            {
                SoulCaseData caseAsset = AssetDatabase.LoadAssetAtPath<SoulCaseData>(path);
                if (caseAsset != null)
                {
                    verticalSliceCases.Add(caseAsset);
                }
            }
        }
#endif
    }
}
