using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Resumo das métricas contabilizadas em um expediente diário do Ato I.
    /// </summary>
    [Serializable]
    public struct DayShiftMetrics
    {
        public int dayNumber;
        public int soulsProcessed;
        public int correctVerdicts;
        public int wrongVerdicts;
        public int earnedCredits;
        public int kaelStrikes;
    }

    /// <summary>
    /// Motor de Expediente por Tempo dos 3 Dias do Ato I ("O Setor de Triagem 7"),
    /// estilo Papers, Please, com trava de proteção de história no fim do expediente,
    /// desbloqueio gradual de ferramentas e painel provisório de fechamento de dia.
    /// Herda de VerticalSliceGameManager para reutilizar intactos todos os controladores 2D da Etapa 7.
    /// </summary>
    public class Act1ShiftManager : VerticalSliceGameManager
    {
        private const string Act1LogPrefix = "[Act1ShiftManager]";
        private const string LockedToolDiegeticMessage = "Ferramenta bloqueada pela Diretoria neste expediente";
        private const int MaxAct1Days = 3;
        private const string DefaultDemoSceneName = "Demo_Act1";

        // Paleta oficial 70-20-10 para o painel provisório de fim de dia
        private static readonly Color UiBackdrop = new Color(0.08f, 0.09f, 0.11f, 0.88f);
        private static readonly Color UiBorderMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF);
        private static readonly Color UiPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);
        private static readonly Color UiInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);
        private static readonly Color UiButtonOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);

        [Header("Configuração do Expediente (Estilo Papers, Please)")]
        [SerializeField, Min(15f)] private float shiftDurationSeconds = 180f;
        [SerializeField, Range(1, MaxAct1Days)] private int startingDay = 1;
        [SerializeField] private string demoSceneName = DefaultDemoSceneName;

        [Header("Sistemas do Ato I")]
        [SerializeField] private ProceduralSoulGenerator soulGenerator;
        [SerializeField] private DialogueSubtitleUI subtitleUI;
        [SerializeField] private WeighingScaleController weighingScale;
        [SerializeField] private RevealingInkController revealingInk;
        [SerializeField] private ShiftClockController shiftClock;
        [SerializeField] private KaelBriefingController kaelBriefing;
        [SerializeField] private IntercomController intercomController;
        [SerializeField] private BribeNoteController bribeNoteController;

        [Header("Casos Obrigatórios de História — Dia 1")]
        [SerializeField] private SoulCaseData day1Case1_Zulmira;
        [SerializeField] private SoulCaseData day1Case2_Valdir;

        [Header("Casos Obrigatórios de História — Dia 2")]
        [SerializeField] private SoulCaseData day2Case1_Artur;
        [SerializeField] private SoulCaseData day2CaseMid_Otavio;

        [Header("Casos Obrigatórios de História — Dia 3")]
        [SerializeField] private SoulCaseData day3Case2_Clara;
        [SerializeField] private SoulCaseData day3CaseFinal_Helena;

        private readonly List<SoulCaseData> _pendingMandatoryStoryCases = new List<SoulCaseData>();

        private int _currentDay = 1;
        private float _remainingTime;
        private bool _isShiftTimeExpired;
        private bool _isClockPausedForOnboarding;
        private bool _isPausedByModal;
        private bool _isShiftActive;
        private int _soulsSpawnedToday;
        private Coroutine _dayStartCoroutine;
        private Coroutine _dispatchCoroutine;

        // Métricas do dia atual e acumulados
        private int _soulsProcessed;
        private int _correctVerdicts;
        private int _wrongVerdicts;
        private int _earnedCredits;
        private int _totalAccumulatedCredits;
        private int _kaelStrikes;
        private int _dayKaelStrikes;
        private bool _hasAcceptedBribe;
        private bool _isIntercomUnlocked;

        // Painel provisório de fim de dia (Canvas Overlay)
        private Canvas _endOfDayCanvas;
        private GameObject _endOfDayRoot;
        private TextMeshProUGUI _endOfDayTitleText;
        private TextMeshProUGUI _endOfDayMetricsText;
        private TextMeshProUGUI _endOfDayButtonText;
        private Button _endOfDayActionButton;

        public int CurrentDay => _currentDay;
        public float ShiftDurationSeconds => shiftDurationSeconds;
        public float RemainingTime => _remainingTime;
        public bool IsShiftTimeExpired => _isShiftTimeExpired;
        public bool IsIntercomUnlocked => _isIntercomUnlocked;
        public int SoulsProcessed => _soulsProcessed;
        public int WrongVerdicts => _wrongVerdicts;
        public int EarnedCredits => _earnedCredits;
        public int KaelStrikes => _kaelStrikes;
        public bool HasAcceptedBribe => _hasAcceptedBribe;
        public IReadOnlyList<SoulCaseData> PendingMandatoryStoryCases => _pendingMandatoryStoryCases;

        public override int TotalCases => Mathf.Max(1, _soulsSpawnedToday);

        public event Action<int> OnDayStarted;
        public event Action<DayShiftMetrics> OnShiftEnded;

        protected override void Awake()
        {
            base.Awake();
            ResolveAct1Dependencies();
            BuildEndOfDaySummaryCanvas();
            SetEndOfDayPanelVisible(false);
        }

        private void OnEnable()
        {
            ResolveAct1Dependencies();
            SubscribeToolLockCallbacks();
        }

        protected override void Start()
        {
            // Não chama base.Start() para impedir VerticalSliceGameManager de sobrescrever a fila do Ato I.
            ResolveAct1Dependencies();
            SubscribeToolLockCallbacks();

            if (!ValidateRequiredReferences())
            {
                SetState(DeskState.Idle);
                UpdateStatusBanner("ERRO DE CONFIGURAÇÃO\nVERIFIQUE O CONSOLE");
                return;
            }

            if (shiftClock != null)
            {
                shiftClock.SetExternalClockControl(true);
            }

            _totalAccumulatedCredits = 0;
            _kaelStrikes = 0;
            StartDay(startingDay);
        }

        private bool ValidateRequiredReferences()
        {
            List<string> missing = new List<string>();

            if (soulGenerator == null)
            {
                missing.Add("soulGenerator (ProceduralSoulGenerator)");
            }
            else if (soulGenerator.Catalog == null)
            {
                missing.Add("soulGenerator.catalog (NPCCatalog_Act1.asset)");
            }

            if (day1Case1_Zulmira == null) missing.Add("day1Case1_Zulmira (Story01_Day1_Zulmira.asset)");
            if (day1Case2_Valdir == null) missing.Add("day1Case2_Valdir (Story02_Day1_Valdir.asset)");
            if (day2Case1_Artur == null) missing.Add("day2Case1_Artur (Story03_Day2_Artur.asset)");
            if (day2CaseMid_Otavio == null) missing.Add("day2CaseMid_Otavio (Story04_Day2_Otavio.asset)");
            if (day3Case2_Clara == null) missing.Add("day3Case2_Clara (Story05_Day3_Clara.asset)");
            if (day3CaseFinal_Helena == null) missing.Add("day3CaseFinal_Helena (Story06_Day3_Helena.asset)");

            if (missing.Count > 0)
            {
                Debug.LogError(
                    $"{Act1LogPrefix} Referências obrigatórias ausentes no _GameManager: {string.Join(", ", missing)}. " +
                    "Execute 'Tools/Demo Ato 1/1. Gerar Catalogo Ponderado e Casos de Historia' e depois " +
                    "'Tools/Demo Ato 1/2. Criar Cena Demo_Act1' para reconectar os assets corretamente.",
                    this);
                return false;
            }

            return true;
        }

        private void OnDisable()
        {
            UnsubscribeToolLockCallbacks();
        }

        private void Update()
        {
            if (!_isShiftActive ||
                _isShiftTimeExpired ||
                _isClockPausedForOnboarding ||
                _isPausedByModal ||
                (kaelBriefing != null && kaelBriefing.IsModalOpen))
            {
                return;
            }

            if (CurrentState != DeskState.InspectingCase)
            {
                return;
            }

            _remainingTime = Mathf.Max(0f, _remainingTime - Time.deltaTime);
            UpdateClockVisuals();

            if (_remainingTime <= 0f)
            {
                HandleShiftTimeReachedZero();
            }
        }

        /// <summary>
        /// Registra que o jogador aceitou o acordo de Valter Sombra para o caso atual.
        /// </summary>
        public void AcceptBribeForCurrentCase()
        {
            if (CurrentCase == null || !CurrentCase.hasBribeOffer)
            {
                return;
            }

            _hasAcceptedBribe = true;
            Debug.Log($"{Act1LogPrefix} Acordo de V. Sombra aceito para '{CurrentCase.soulName}'.");
        }

        /// <summary>
        /// Inicia o expediente do dia especificado (1, 2 ou 3), exibindo o briefing do Inspetor Kael
        /// antes de liberar a 1ª alma do turno.
        /// </summary>
        public void StartDay(int dayNumber)
        {
            _currentDay = Mathf.Clamp(dayNumber, 1, MaxAct1Days);

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            if (_dayStartCoroutine != null)
            {
                StopCoroutine(_dayStartCoroutine);
                _dayStartCoroutine = null;
            }

            if (_dispatchCoroutine != null)
            {
                StopCoroutine(_dispatchCoroutine);
                _dispatchCoroutine = null;
            }

            SetEndOfDayPanelVisible(false);
            if (intercomController != null)
            {
                intercomController.ClosePanel();
            }
            if (bribeNoteController != null)
            {
                bribeNoteController.HideNoteImmediate();
            }

            ClearScenePreviewObjects();
            ClearActiveDocumentsImmediate();
            _activeRuntimeCase = null;
            _hasStampApplied = false;
            _hasAcceptedBribe = false;

            // Reinicia métricas do expediente (mantém _kaelStrikes acumulado entre os dias!)
            _soulsSpawnedToday = 0;
            _soulsProcessed = 0;
            _correctVerdicts = 0;
            _wrongVerdicts = 0;
            _earnedCredits = 0;
            _dayKaelStrikes = 0;

            // Reinicia relógio do expediente (08:00 -> 18:00)
            _remainingTime = Mathf.Max(15f, shiftDurationSeconds);
            _isShiftTimeExpired = false;
            _isShiftActive = true;
            _isPausedByModal = true;

            if (soulGenerator != null)
            {
                soulGenerator.ResetDayHistory();
            }

            PopulateMandatoryStoryCasesForDay(_currentDay);
            ConfigureDayToolUnlocks(_currentDay, soulNumberInDay: 1);

            if (weighingScale != null)
            {
                weighingScale.ResetScale();
            }

            if (revealingInk != null)
            {
                revealingInk.UnequipTool();
                if (_currentDay >= 2)
                {
                    revealingInk.RefillInkForNewShift();
                }
            }

            if (subtitleUI != null)
            {
                subtitleUI.ClearSubtitle();
            }

            if (shiftClock != null)
            {
                shiftClock.SetExternalTimerPaused(true);
            }

            UpdateClockVisuals();
            UpdateStatusBanner($"DIA {_currentDay}/{MaxAct1Days}\nBRIEFING — INSPETOR KAEL");
            OnDayStarted?.Invoke(_currentDay);

            Debug.Log($"{Act1LogPrefix} === INÍCIO DO DIA {_currentDay}/{MaxAct1Days} (Duração: {shiftDurationSeconds:0}s, Strikes acumulados: {_kaelStrikes}/3, Obrigatórios: {_pendingMandatoryStoryCases.Count}) ===");

            _dayStartCoroutine = StartCoroutine(StartDayWithBriefingRoutine());
        }

        private IEnumerator StartDayWithBriefingRoutine()
        {
            SetState(DeskState.LoadingCase);

            if (kaelBriefing != null)
            {
                yield return kaelBriefing.ShowDayBriefingAndWaitRoutine(_currentDay, _kaelStrikes);
            }

            _isPausedByModal = false;
            _dayStartCoroutine = null;

            SoulCaseData firstCase = SelectNextCaseToSpawn();
            if (firstCase == null)
            {
                Debug.LogError($"{Act1LogPrefix} Não foi possível obter o primeiro caso do Dia {_currentDay}.");
                SetState(DeskState.Idle);
                yield break;
            }

            SpawnNextSoulCase(firstCase, animateOutPrevious: false);
        }

        /// <summary>
        /// Registra o veredito submetido pela Alavanca Pneumática, recolhe os documentos,
        /// aplica Auto de Infração ou Bônus de Suborno, aguarda leitura da fala de despacho
        /// e só então chama a próxima alma.
        /// </summary>
        public override void CompleteCurrentCase(VerdictType submittedVerdict)
        {
            if (CurrentState != DeskState.InspectingCase)
            {
                Debug.LogWarning($"{Act1LogPrefix} CompleteCurrentCase ignorado no estado '{CurrentState}'.");
                return;
            }

            SoulCaseData completedCase = CurrentCase;
            if (completedCase == null)
            {
                Debug.LogWarning($"{Act1LogPrefix} Nenhum caso ativo para concluir.");
                return;
            }

            if (_dispatchCoroutine != null)
            {
                StopCoroutine(_dispatchCoroutine);
            }

            _dispatchCoroutine = StartCoroutine(DispatchAndEvaluateRoutine(completedCase, submittedVerdict));
        }

        private IEnumerator DispatchAndEvaluateRoutine(SoulCaseData completedCase, VerdictType submittedVerdict)
        {
            SetState(DeskState.TransitioningCase);
            _isPausedByModal = true;

            if (intercomController != null)
            {
                intercomController.ClosePanel();
            }

            if (bribeNoteController != null)
            {
                bribeNoteController.HideNote();
            }

            if (shiftClock != null)
            {
                shiftClock.SetExternalTimerPaused(true);
            }

            // Recolhe os papéis pela fresta inferior (Zona E) antes das reações/modais
            yield return SlideActiveDocumentsOutRoutine();
            ClearActiveDocumentsImmediate();

            bool isCorrect = submittedVerdict == completedCase.expectedVerdict;
            bool fulfilledBribe = completedCase.hasBribeOffer && _hasAcceptedBribe && submittedVerdict == VerdictType.Repouso;
            _hasAcceptedBribe = false;

            _soulsProcessed++;

            if (fulfilledBribe)
            {
                // Cumprimento do acordo de V. Sombra: +25 CR e remoção de 1 advertência de Kael
                _correctVerdicts++;
                _correctVerdictsCount++;
                _earnedCredits += 25;
                _totalAccumulatedCredits += 25;
                _kaelStrikes = Mathf.Max(0, _kaelStrikes - 1);

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Acordo de V. Sombra cumprido para '{completedCase.soulName}': " +
                    $"+25 CR | Strikes atualizados: {_kaelStrikes}/3.");

                InvokeCaseCompleted(completedCase, submittedVerdict, true);

                if (subtitleUI != null)
                {
                    yield return subtitleUI.ShowSubtitleAndWaitRoutine(
                        DialogueSubtitleUI.SpeakerValterSombra,
                        "Excelente serviço, Auditor 404. +25 créditos já estão na sua folha e o arquivo de Kael foi... ajustado.");
                }
            }
            else if (isCorrect)
            {
                _correctVerdicts++;
                _correctVerdictsCount++;
                int reward = Mathf.Max(1, completedCase.baseRewardCredits);
                _earnedCredits += reward;
                _totalAccumulatedCredits += reward;

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Alma #{_soulsProcessed} despachada: '{completedCase.soulName}' | " +
                    $"Veredito: {submittedVerdict} (CORRETO) | Créditos dia: {_earnedCredits} | Strikes: {_kaelStrikes}/3");

                InvokeCaseCompleted(completedCase, submittedVerdict, true);

                if (subtitleUI != null && !string.IsNullOrWhiteSpace(completedCase.verdictReactionDialogue))
                {
                    yield return subtitleUI.ShowSubtitleAndWaitRoutine(
                        DialogueSubtitleUI.SpeakerSoul,
                        completedCase.verdictReactionDialogue);
                }
            }
            else
            {
                _wrongVerdicts++;
                _kaelStrikes++;
                _dayKaelStrikes++;

                Debug.LogWarning(
                    $"{Act1LogPrefix} [Dia {_currentDay}] INFRAÇÃO #{_kaelStrikes}/3 em '{completedCase.soulName}' | " +
                    $"Submetido: {submittedVerdict} | Esperado: {completedCase.expectedVerdict}");

                InvokeCaseCompleted(completedCase, submittedVerdict, false);

                if (kaelBriefing != null)
                {
                    yield return kaelBriefing.ShowInfractionNoticeAndWaitRoutine(
                        completedCase,
                        submittedVerdict,
                        _kaelStrikes,
                        3);

                    if (_kaelStrikes >= 3)
                    {
                        _isShiftActive = false;
                        _dispatchCoroutine = null;
                        kaelBriefing.ShowSummaryDismissal(_kaelStrikes, RestartDemoFromDismissal);
                        yield break;
                    }
                }

                if (subtitleUI != null && !string.IsNullOrWhiteSpace(completedCase.verdictReactionDialogue))
                {
                    yield return subtitleUI.ShowSubtitleAndWaitRoutine(
                        DialogueSubtitleUI.SpeakerSoul,
                        completedCase.verdictReactionDialogue);
                }
            }

            _isPausedByModal = false;
            _dispatchCoroutine = null;

            // Libera o estado de transição antes de chamar o próximo caso
            SetState(DeskState.Idle);
            AdvanceToNextCase();
        }

        private void RestartDemoFromDismissal()
        {
            Time.timeScale = 1f;
            string targetScene = string.IsNullOrWhiteSpace(demoSceneName) ? DefaultDemoSceneName : demoSceneName;
            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                SceneManager.LoadScene(targetScene);
            }
            else
            {
                _totalAccumulatedCredits = 0;
                _kaelStrikes = 0;
                StartDay(1);
            }
        }

        /// <summary>
        /// Regra crítica estilo Papers, Please:
        /// - Se o relógio já zerou: bloqueia o catálogo aleatório, drena todos os NPCs obrigatórios
        ///   pendentes em pendingMandatoryStoryCases, e só dispara OnShiftEnded quando a fila esvaziar.
        /// - Se ainda há tempo: seleciona o próximo caso (gatilho de história ou catálogo ponderado).
        /// </summary>
        public override void AdvanceToNextCase()
        {
            if (CurrentState == DeskState.TransitioningCase || CurrentState == DeskState.LoadingCase)
            {
                return;
            }

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            if (_isShiftTimeExpired)
            {
                if (_pendingMandatoryStoryCases.Count > 0)
                {
                    SoulCaseData mandatoryNext = DequeueNextMandatoryCase();
                    Debug.Log(
                        $"{Act1LogPrefix} Relógio zerado (18:00), mas há caso obrigatório pendente. " +
                        $"Chamando '{mandatoryNext.soulName}' antes de fechar o Dia {_currentDay}.");

                    if (subtitleUI != null)
                    {
                        subtitleUI.ShowSubtitle(
                            DialogueSubtitleUI.SpeakerAuditor,
                            "Expediente encerrado, mas a Diretoria exige o atendimento de um caso prioritário pendente.",
                            4.5f);
                    }

                    SpawnNextSoulCase(mandatoryNext, animateOutPrevious: true);
                    return;
                }

                // Relógio zerou E todos os casos obrigatórios do dia foram concluídos -> encerra o dia!
                _transitionCoroutine = StartCoroutine(EndCurrentDayRoutine());
                return;
            }

            SoulCaseData nextCase = SelectNextCaseToSpawn();
            if (nextCase == null)
            {
                Debug.LogError($"{Act1LogPrefix} Falha ao obter o próximo caso do catálogo no Dia {_currentDay}. Verifique o NPCCatalog_Act1 no _GameManager.");
                SetState(DeskState.Idle);
                return;
            }

            SpawnNextSoulCase(nextCase, animateOutPrevious: true);
        }

        private void SpawnNextSoulCase(SoulCaseData caseData, bool animateOutPrevious)
        {
            _soulsSpawnedToday++;
            _hasAcceptedBribe = false;
            ConfigureDayToolUnlocks(_currentDay, _soulsSpawnedToday);

            if (caseData.isOnboardingNoTimer && _currentDay == 1 && _soulsSpawnedToday == 1)
            {
                _isClockPausedForOnboarding = true;
            }
            else
            {
                _isClockPausedForOnboarding = false;
            }

            if (shiftClock != null)
            {
                shiftClock.SetExternalTimerPaused(_isClockPausedForOnboarding);
            }

            UpdateClockVisuals();

            string origin = caseData.isStoryCase ? "HISTORIA" : "CATALOGO";
            Debug.Log(
                $"{Act1LogPrefix} Dia {_currentDay} | Caso: {caseData.soulName} | Origem: {origin} | " +
                $"Restantes obrigatórios: {_pendingMandatoryStoryCases.Count}");

            string bannerText = BuildQuotaBannerText(caseData);
            _transitionCoroutine = StartCoroutine(LoadDynamicCaseRoutine(
                caseData,
                displayIndex: _soulsSpawnedToday - 1,
                bannerText: bannerText,
                animateOutPrevious: animateOutPrevious));
        }

        private SoulCaseData SelectNextCaseToSpawn()
        {
            // Se o relógio já expirou, jamais sorteia aleatórios — apenas drena obrigatórios
            if (_isShiftTimeExpired)
            {
                return _pendingMandatoryStoryCases.Count > 0 ? DequeueNextMandatoryCase() : null;
            }

            float elapsedTime = shiftDurationSeconds - _remainingTime;
            float elapsedRatio = shiftDurationSeconds > 0f ? elapsedTime / shiftDurationSeconds : 1f;
            float remainingRatio = shiftDurationSeconds > 0f ? _remainingTime / shiftDurationSeconds : 0f;

            switch (_currentDay)
            {
                case 1:
                    // Dia 1: 1ª alma = Dona Zulmira Tavares (onboarding 08:00); 2ª alma = Valdir Nogueira (libera Balança M2 e relógio)
                    if (_soulsSpawnedToday == 0 && TryConsumeMandatoryCase(day1Case1_Zulmira, out SoulCaseData zulmira))
                    {
                        return zulmira;
                    }

                    if (_soulsSpawnedToday == 1 && TryConsumeMandatoryCase(day1Case2_Valdir, out SoulCaseData valdir))
                    {
                        return valdir;
                    }

                    return GenerateCatalogSoul(_currentDay);

                case 2:
                    // Dia 2: 1ª alma = Artur Mendonça; meio do dia (50% do tempo OU após 2ª alma) = Dr. Otávio Magalhães
                    if (_soulsSpawnedToday == 0 && TryConsumeMandatoryCase(day2Case1_Artur, out SoulCaseData artur))
                    {
                        return artur;
                    }

                    bool triggerOtavio = elapsedRatio >= 0.50f || _soulsProcessed >= 2;
                    if (triggerOtavio && TryConsumeMandatoryCase(day2CaseMid_Otavio, out SoulCaseData otavio))
                    {
                        return otavio;
                    }

                    return GenerateCatalogSoul(_currentDay);

                case 3:
                    // Dia 3: 2ª alma = Clara Mendes; gatilho final (<= 35% tempo restante OU após 3ª alma) = Helena Vasconcellos
                    if (_soulsSpawnedToday == 1 && TryConsumeMandatoryCase(day3Case2_Clara, out SoulCaseData clara))
                    {
                        return clara;
                    }

                    bool triggerHelena = remainingRatio <= 0.35f || _soulsProcessed >= 3;
                    if (triggerHelena && TryConsumeMandatoryCase(day3CaseFinal_Helena, out SoulCaseData helena))
                    {
                        return helena;
                    }

                    return GenerateCatalogSoul(_currentDay);

                default:
                    return GenerateCatalogSoul(1);
            }
        }

        private SoulCaseData GenerateCatalogSoul(int day)
        {
            if (soulGenerator == null)
            {
                Debug.LogError($"{Act1LogPrefix} ProceduralSoulGenerator não está conectado no _GameManager.");
                return null;
            }

            return soulGenerator.GenerateSoulForDay(day);
        }

        private void PopulateMandatoryStoryCasesForDay(int day)
        {
            _pendingMandatoryStoryCases.Clear();

            switch (day)
            {
                case 1:
                    AddMandatoryIfValid(day1Case1_Zulmira);
                    AddMandatoryIfValid(day1Case2_Valdir);
                    break;

                case 2:
                    AddMandatoryIfValid(day2Case1_Artur);
                    AddMandatoryIfValid(day2CaseMid_Otavio);
                    break;

                case 3:
                    AddMandatoryIfValid(day3Case2_Clara);
                    AddMandatoryIfValid(day3CaseFinal_Helena);
                    break;
            }
        }

        private void AddMandatoryIfValid(SoulCaseData storyCase)
        {
            if (storyCase == null)
            {
                return;
            }

            _pendingMandatoryStoryCases.Add(storyCase);
            if (soulGenerator != null)
            {
                soulGenerator.ReserveNameForToday(storyCase.soulName);
            }
        }

        private bool TryConsumeMandatoryCase(SoulCaseData targetCase, out SoulCaseData result)
        {
            if (targetCase != null)
            {
                int idx = _pendingMandatoryStoryCases.IndexOf(targetCase);
                if (idx >= 0)
                {
                    result = _pendingMandatoryStoryCases[idx];
                    _pendingMandatoryStoryCases.RemoveAt(idx);
                    return true;
                }
            }

            result = null;
            return false;
        }

        private SoulCaseData DequeueNextMandatoryCase()
        {
            if (_pendingMandatoryStoryCases.Count == 0)
            {
                return null;
            }

            SoulCaseData next = _pendingMandatoryStoryCases[0];
            _pendingMandatoryStoryCases.RemoveAt(0);
            return next;
        }

        private void ConfigureDayToolUnlocks(int day, int soulNumberInDay)
        {
            bool unlockScaleM2 = day >= 2 || (day == 1 && soulNumberInDay >= 2);
            bool unlockInkM3 = day >= 2;
            _isIntercomUnlocked = day >= 2;

            if (weighingScale != null)
            {
                weighingScale.SetLocked(!unlockScaleM2, LockedToolDiegeticMessage);
            }

            if (revealingInk != null)
            {
                revealingInk.SetLocked(!unlockInkM3, LockedToolDiegeticMessage);
            }
        }

        private void HandleShiftTimeReachedZero()
        {
            _isShiftTimeExpired = true;
            _remainingTime = 0f;

            if (shiftClock != null)
            {
                shiftClock.SetExternalClockDisplay(18f, 0f, isShiftExpired: true);
            }

            if (CurrentCase != null)
            {
                UpdateStatusBanner(BuildQuotaBannerText(CurrentCase));
            }

            Debug.Log($"{Act1LogPrefix} [Dia {_currentDay}] Relógio chegou a 18:00 — FIM DE EXPEDIENTE (sem penalidade). Pendentes obrigatórios: {_pendingMandatoryStoryCases.Count}.");

            if (subtitleUI != null)
            {
                string msg = _pendingMandatoryStoryCases.Count > 0
                    ? "FIM DE EXPEDIENTE (18:00). Conclua a alma na bancada; há ainda casos prioritários da Diretoria na fila."
                    : "FIM DE EXPEDIENTE (18:00). Conclua a alma na bancada sem pressa para fechar o turno.";
                subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerAuditor, msg, 6.5f);
            }
        }

        private void UpdateClockVisuals()
        {
            if (shiftClock == null)
            {
                return;
            }

            if (_isClockPausedForOnboarding)
            {
                shiftClock.SetExternalClockDisplay(8f, 0f, isShiftExpired: false);
                return;
            }

            float progress = shiftDurationSeconds > 0f
                ? Mathf.Clamp01(1f - (_remainingTime / shiftDurationSeconds))
                : 1f;

            // Expediente de 08:00 às 18:00 (10 horas = 600 minutos)
            float elapsedInGameMinutes = progress * 600f;
            float currentHours = 8f + (elapsedInGameMinutes / 60f);
            float currentMinutes = elapsedInGameMinutes % 60f;

            shiftClock.SetExternalClockDisplay(currentHours, currentMinutes, _isShiftTimeExpired);
        }

        private string BuildQuotaBannerText(SoulCaseData caseData)
        {
            string statusTag;
            if (_isShiftTimeExpired)
            {
                statusTag = "<color=#D4AF37>FIM DE EXPEDIENTE</color>";
            }
            else if (_isClockPausedForOnboarding)
            {
                statusTag = "ONBOARDING (08:00)";
            }
            else
            {
                statusTag = $"CRÉDITOS: {_earnedCredits}  |  STRIKES: {_kaelStrikes}";
            }

            string soulLabel = caseData != null ? caseData.soulName.ToUpperInvariant() : "AGUARDANDO";
            return $"DIA {_currentDay}/{MaxAct1Days} — ALMA #{_soulsSpawnedToday}\n{soulLabel}\n{statusTag}";
        }

        private IEnumerator EndCurrentDayRoutine()
        {
            _isShiftActive = false;
            SetState(DeskState.TransitioningCase);

            if (CurrentCertificateDocument != null || _activeRuntimeCase != null)
            {
                yield return SlideActiveDocumentsOutRoutine();
                ClearActiveDocumentsImmediate();
            }

            SetState(DeskState.ShiftCompleted);
            UpdateStatusBanner($"DIA {_currentDay}/{MaxAct1Days} ENCERRADO\nALMAS: {_soulsProcessed}  |  CRÉDITOS: {_earnedCredits}");

            if (subtitleUI != null)
            {
                subtitleUI.ClearSubtitle();
            }

            DayShiftMetrics metrics = new DayShiftMetrics
            {
                dayNumber = _currentDay,
                soulsProcessed = _soulsProcessed,
                correctVerdicts = _correctVerdicts,
                wrongVerdicts = _wrongVerdicts,
                earnedCredits = _earnedCredits,
                kaelStrikes = _kaelStrikes
            };

            Debug.Log(
                $"{Act1LogPrefix} === DIA {_currentDay} CONCLUÍDO === " +
                $"Processadas: {metrics.soulsProcessed} | Corretas: {metrics.correctVerdicts} | " +
                $"Erradas: {metrics.wrongVerdicts} | Créditos: {metrics.earnedCredits} | Strikes Kael: {metrics.kaelStrikes}");

            ShowEndOfDayPanel(metrics);
            OnShiftEnded?.Invoke(metrics);

            _transitionCoroutine = null;
        }

        private void HandleLockedToolAttempt(string message)
        {
            string finalMsg = string.IsNullOrWhiteSpace(message) ? LockedToolDiegeticMessage : message;
            if (subtitleUI != null)
            {
                subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerAuditor, finalMsg, 4.5f);
            }
            else
            {
                Debug.Log($"{Act1LogPrefix} {finalMsg}");
            }
        }

        private void SubscribeToolLockCallbacks()
        {
            if (weighingScale != null)
            {
                weighingScale.OnLockedInteractionAttempted -= HandleLockedToolAttempt;
                weighingScale.OnLockedInteractionAttempted += HandleLockedToolAttempt;
            }

            if (revealingInk != null)
            {
                revealingInk.OnLockedInteractionAttempted -= HandleLockedToolAttempt;
                revealingInk.OnLockedInteractionAttempted += HandleLockedToolAttempt;
            }
        }

        private void UnsubscribeToolLockCallbacks()
        {
            if (weighingScale != null)
            {
                weighingScale.OnLockedInteractionAttempted -= HandleLockedToolAttempt;
            }

            if (revealingInk != null)
            {
                revealingInk.OnLockedInteractionAttempted -= HandleLockedToolAttempt;
            }
        }

        private void ResolveAct1Dependencies()
        {
            if (soulGenerator == null)
            {
                soulGenerator = GetComponent<ProceduralSoulGenerator>();
                if (soulGenerator == null)
                {
                    soulGenerator = FindFirstObjectByType<ProceduralSoulGenerator>();
                }
            }

            if (subtitleUI == null)
            {
                subtitleUI = FindFirstObjectByType<DialogueSubtitleUI>();
            }

            if (weighingScale == null)
            {
                weighingScale = FindFirstObjectByType<WeighingScaleController>();
            }

            if (revealingInk == null)
            {
                revealingInk = FindFirstObjectByType<RevealingInkController>();
            }

            if (shiftClock == null)
            {
                shiftClock = FindFirstObjectByType<ShiftClockController>();
            }

            if (kaelBriefing == null)
            {
                kaelBriefing = FindFirstObjectByType<KaelBriefingController>();
            }

            if (intercomController == null)
            {
                intercomController = FindFirstObjectByType<IntercomController>();
            }

            if (bribeNoteController == null)
            {
                bribeNoteController = FindFirstObjectByType<BribeNoteController>();
            }
        }

        #region Painel Provisório de Fim de Dia (Canvas Overlay)

        private void BuildEndOfDaySummaryCanvas()
        {
            if (_endOfDayCanvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("Act1_EndOfDayCanvas");
            canvasObj.transform.SetParent(transform, false);

            _endOfDayCanvas = canvasObj.AddComponent<Canvas>();
            _endOfDayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _endOfDayCanvas.sortingOrder = 110;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _endOfDayRoot = new GameObject("EndOfDay_Backdrop");
            _endOfDayRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform bgRect = _endOfDayRoot.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;

            Image bgImg = _endOfDayRoot.AddComponent<Image>();
            bgImg.color = UiBackdrop;

            GameObject borderObj = new GameObject("EndOfDay_CardBorder");
            borderObj.transform.SetParent(_endOfDayRoot.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(880f, 540f);
            Image borderImg = borderObj.AddComponent<Image>();
            borderImg.color = UiBorderMahogany;

            GameObject cardObj = new GameObject("EndOfDay_Card");
            cardObj.transform.SetParent(borderObj.transform, false);
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = new Vector2(10f, 10f);
            cardRect.offsetMax = new Vector2(-10f, -10f);
            Image cardImg = cardObj.AddComponent<Image>();
            cardImg.color = UiPaperCream;

            // Título
            GameObject titleObj = new GameObject("EndOfDay_Title");
            titleObj.transform.SetParent(cardObj.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.06f, 0.76f);
            titleRect.anchorMax = new Vector2(0.94f, 0.93f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            _endOfDayTitleText = titleObj.AddComponent<TextMeshProUGUI>();
            ConfigureEndOfDayTmp(_endOfDayTitleText, "RELATÓRIO DE EXPEDIENTE", 34f, FontStyles.Bold, TextAlignmentOptions.Center, UiInkDark);

            // Métricas
            GameObject metricsObj = new GameObject("EndOfDay_Metrics");
            metricsObj.transform.SetParent(cardObj.transform, false);
            RectTransform metricsRect = metricsObj.AddComponent<RectTransform>();
            metricsRect.anchorMin = new Vector2(0.10f, 0.28f);
            metricsRect.anchorMax = new Vector2(0.90f, 0.74f);
            metricsRect.offsetMin = Vector2.zero;
            metricsRect.offsetMax = Vector2.zero;
            _endOfDayMetricsText = metricsObj.AddComponent<TextMeshProUGUI>();
            ConfigureEndOfDayTmp(_endOfDayMetricsText, string.Empty, 26f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, UiInkDark);

            // Botão "Avançar para Próximo Dia" / "Reiniciar Demo Ato I"
            GameObject btnObj = new GameObject("EndOfDay_ActionButton");
            btnObj.transform.SetParent(cardObj.transform, false);
            RectTransform btnRect = btnObj.AddComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0.08f);
            btnRect.anchorMax = new Vector2(0.5f, 0.08f);
            btnRect.pivot = new Vector2(0.5f, 0f);
            btnRect.sizeDelta = new Vector2(460f, 76f);

            Image btnImg = btnObj.AddComponent<Image>();
            btnImg.color = UiButtonOlive;

            _endOfDayActionButton = btnObj.AddComponent<Button>();
            _endOfDayActionButton.targetGraphic = btnImg;
            _endOfDayActionButton.onClick.AddListener(HandleEndOfDayActionClicked);

            GameObject btnTextObj = new GameObject("ButtonText");
            btnTextObj.transform.SetParent(btnObj.transform, false);
            RectTransform btnTextRect = btnTextObj.AddComponent<RectTransform>();
            btnTextRect.anchorMin = Vector2.zero;
            btnTextRect.anchorMax = Vector2.one;
            btnTextRect.offsetMin = Vector2.zero;
            btnTextRect.offsetMax = Vector2.zero;

            _endOfDayButtonText = btnTextObj.AddComponent<TextMeshProUGUI>();
            ConfigureEndOfDayTmp(_endOfDayButtonText, "Iniciar Próximo Dia", 28f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
        }

        private void ShowEndOfDayPanel(DayShiftMetrics metrics)
        {
            EnsureEventSystemForEndOfDay();

            bool isFinalDay = metrics.dayNumber >= MaxAct1Days;
            if (_endOfDayTitleText != null)
            {
                _endOfDayTitleText.text = isFinalDay
                    ? "FIM DO ATO I — O SETOR DE TRIAGEM 7"
                    : $"RESUMO DO EXPEDIENTE — DIA {metrics.dayNumber} DE {MaxAct1Days}";
            }

            if (_endOfDayMetricsText != null)
            {
                // Sem spoilers sobre o que será desbloqueado nos próximos dias: apenas resumo do dia encerrado.
                _endOfDayMetricsText.text =
                    $"<b>Almas Julgadas:</b> {metrics.soulsProcessed}\n" +
                    $"<b>Acertos:</b> {metrics.correctVerdicts}\n" +
                    $"<b>Erros:</b> {metrics.wrongVerdicts}\n" +
                    $"<b>Créditos do Dia:</b> {metrics.earnedCredits} CR\n" +
                    $"<b>Créditos Acumulados:</b> {_totalAccumulatedCredits} CR\n" +
                    $"<b>Advertências do Inspetor Kael (Acumuladas):</b> {metrics.kaelStrikes}/3";
            }

            if (_endOfDayButtonText != null)
            {
                _endOfDayButtonText.text = isFinalDay
                    ? "Reiniciar Demo Ato I"
                    : "Iniciar Próximo Dia";
            }

            SetEndOfDayPanelVisible(true);
        }

        private void HandleEndOfDayActionClicked()
        {
            if (_currentDay < MaxAct1Days)
            {
                StartDay(_currentDay + 1);
                return;
            }

            Time.timeScale = 1f;
            string targetScene = string.IsNullOrWhiteSpace(demoSceneName) ? DefaultDemoSceneName : demoSceneName;
            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                SceneManager.LoadScene(targetScene);
            }
            else
            {
                _totalAccumulatedCredits = 0;
                _kaelStrikes = 0;
                StartDay(1);
            }
        }

        private void SetEndOfDayPanelVisible(bool visible)
        {
            if (_endOfDayRoot != null)
            {
                _endOfDayRoot.SetActive(visible);
            }
        }

        private void ConfigureEndOfDayTmp(
            TextMeshProUGUI tmp,
            string content,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color)
        {
            if (CustomFontAsset != null)
            {
                tmp.font = CustomFontAsset;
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

        private static void EnsureEventSystemForEndOfDay()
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

        #endregion
    }
}
