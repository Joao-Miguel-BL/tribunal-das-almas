using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        public const int LegalVerdictRewardCredits = 10;
        public const int BribeRewardCredits = 25;
        public const int DailyMaintenanceTax = 15;
        public const int CostReinforcedAmpoule = 20;
        public const int CostCalibratedCounterweight = 25;
        public const int CostHighPressureValve = 20;
        public const int CostLucidityFragment = 25;

        [Header("Configuração do Expediente (Estilo Papers, Please)")]
        [SerializeField, Min(15f)] private float shiftDurationSeconds = 180f;
        [SerializeField, Range(0.25f, 0.55f)] private float betweenSoulsTransitionDelay = 0.38f;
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
        [SerializeField] private EndOfDayLedgerUI endOfDayLedger;

        [Header("Fluxo Completo, Pausa, Game Over & Finais (Bloco 3)")]
        [SerializeField] private bool startWithMainMenu = true;
        [SerializeField] private MainMenuUI mainMenuUI;
        [SerializeField] private PauseMenuUI pauseMenuUI;
        [SerializeField] private GameOverUI gameOverUI;
        [SerializeField] private EndingScreenUI endingScreenUI;
        [SerializeField] private AuditorManualUI auditorManual;
        [SerializeField] private DayDirectiveMemoUI dayDirectiveMemo;

        [Header("Casos Obrigatórios de História — Dia 1")]
        [SerializeField] private SoulCaseData day1Case1_Zulmira;
        [SerializeField] private SoulCaseData day1Case2_Valdir;

        [Header("Casos Obrigatórios de História — Dia 2")]
        [SerializeField] private SoulCaseData day2Case1_Artur;
        [SerializeField] private SoulCaseData day2CaseMid_Otavio;

        [Header("Casos Obrigatórios de História — Dia 3")]
        [SerializeField] private SoulCaseData day3Case2_Clara;
        [SerializeField] private SoulCaseData day3CaseFinal_Helena;

        private struct DayStartSnapshot
        {
            public int dayNumber;
            public int totalCredits;
            public int kaelStrikes;
            public int lucidityLevel;
            public int bribesAcceptedCount;
            public int campaignSoulsProcessed;
            public int campaignCorrectVerdicts;
            public int campaignWrongVerdicts;
            public bool hasReinforcedInkAmpoule;
            public bool hasCalibratedCounterweight;
            public bool hasHighPressureValve;
            public bool helenaTruthRevealed;
            public bool hasHelenaVerdict;
            public VerdictType helenaVerdict;
        }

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

        // Métricas do dia atual e economia / progressão acumulada do Ato I
        private int _soulsProcessed;
        private int _correctVerdicts;
        private int _wrongVerdicts;
        private int _earnedCredits;
        private int _totalCredits;
        private int _dayStartingCredits;
        private int _dayLegalCredits;
        private int _dayBribeCredits;
        private bool _pendingTaxDefaultStrike;
        private int _kaelStrikes;
        private int _dayKaelStrikes;
        private int _bribesAcceptedCount;
        private int _lucidityLevel;
        private bool _hasReinforcedInkAmpoule;
        private bool _hasCalibratedCounterweight;
        private bool _hasHighPressureValve;
        private bool _usedAmnesiaTonicToday;
        private bool _hasAcceptedBribe;
        private bool _isIntercomUnlocked;

        private int _campaignSoulsProcessed;
        private int _campaignCorrectVerdicts;
        private int _campaignWrongVerdicts;
        private bool _helenaTruthRevealed;
        private bool _hasHelenaVerdict;
        private VerdictType _helenaVerdict;
        private DayStartSnapshot _dayStartSnapshot;
        private bool _hasDayStartSnapshot;

        public int CurrentDay => _currentDay;
        public float ShiftDurationSeconds => shiftDurationSeconds;
        public float RemainingTime => _remainingTime;
        public bool IsShiftTimeExpired => _isShiftTimeExpired;
        public bool IsIntercomUnlocked => _isIntercomUnlocked;
        public int SoulsProcessed => _soulsProcessed;
        public int WrongVerdicts => _wrongVerdicts;
        public int EarnedCredits => _earnedCredits;
        public int TotalCredits => _totalCredits;
        public int KaelStrikes => _kaelStrikes;
        public int BribesAcceptedCount => _bribesAcceptedCount;
        public int LucidityLevel => _lucidityLevel;
        public bool HasReinforcedInkAmpoule => _hasReinforcedInkAmpoule;
        public bool HasCalibratedCounterweight => _hasCalibratedCounterweight;
        public bool HasHighPressureValve => _hasHighPressureValve;
        public bool UsedAmnesiaTonicToday => _usedAmnesiaTonicToday;
        public bool HasAcceptedBribe => _hasAcceptedBribe;
        public IReadOnlyList<SoulCaseData> PendingMandatoryStoryCases => _pendingMandatoryStoryCases;

        public override int TotalCases => Mathf.Max(1, _soulsSpawnedToday);

        public event Action<int> OnDayStarted;
        public event Action<DayShiftMetrics> OnShiftEnded;

        protected override void Awake()
        {
            base.Awake();
            ResolveAct1Dependencies();
            EnsureLedgerExists();
            EnsureAct1OverlayUIsExist();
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
            EnsureAct1OverlayUIsExist();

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

            ResetCampaignProgressionState();

            if (startWithMainMenu && mainMenuUI != null)
            {
                ClearScenePreviewObjects();
                ClearActiveDocumentsImmediate();
                _isShiftActive = false;
                _isPausedByModal = true;
                SetState(DeskState.Idle);

                if (shiftClock != null)
                {
                    shiftClock.SetExternalTimerPaused(true);
                    shiftClock.SetExternalClockDisplay(8f, 0f, isShiftExpired: false);
                }

                if (subtitleUI != null)
                {
                    subtitleUI.ClearSubtitle();
                }

                UpdateStatusBanner("O TRIBUNAL DAS ALMAS\nSETOR DE TRIAGEM 7");
                mainMenuUI.ShowMainMenu(BeginCampaignFromMainMenu);
            }
            else
            {
                if (mainMenuUI != null)
                {
                    mainMenuUI.HideAll();
                }
                StartDay(startingDay);
            }
        }

        private void BeginCampaignFromMainMenu()
        {
            ResetCampaignProgressionState();
            StartDay(startingDay);
        }

        private void ResetCampaignProgressionState()
        {
            _totalCredits = 0;
            _dayStartingCredits = 0;
            _dayLegalCredits = 0;
            _dayBribeCredits = 0;
            _pendingTaxDefaultStrike = false;
            _kaelStrikes = 0;
            _bribesAcceptedCount = 0;
            _lucidityLevel = 0;
            _hasReinforcedInkAmpoule = false;
            _hasCalibratedCounterweight = false;
            _hasHighPressureValve = false;
            _usedAmnesiaTonicToday = false;
            _campaignSoulsProcessed = 0;
            _campaignCorrectVerdicts = 0;
            _campaignWrongVerdicts = 0;
            _helenaTruthRevealed = false;
            _hasHelenaVerdict = false;
            _helenaVerdict = VerdictType.Reencarnacao;
            _hasDayStartSnapshot = false;
            SetSlideSpeedMultiplier(1.0f);
            if (revealingInk != null)
            {
                revealingInk.SetMaxInkDrops(RevealingInkController.MaxInkDrops, refillNow: true);
            }
            if (soulGenerator != null)
            {
                soulGenerator.ResetRunPortraitDeck();
            }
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
                MainMenuUI.IsMenuOrTitleCardOpen ||
                PauseMenuUI.IsPaused ||
                GameOverUI.IsGameOverOpen ||
                EndingScreenUI.IsEndingOpen ||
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
            StartDayInternal(dayNumber, captureSnapshot: true);
        }

        private void StartDayInternal(int dayNumber, bool captureSnapshot)
        {
            Time.timeScale = 1f;
            _currentDay = Mathf.Clamp(dayNumber, 1, MaxAct1Days);
            AudioManager.Instance?.PlayDeskMusic();

            if (captureSnapshot)
            {
                CaptureDayStartSnapshot(_currentDay);
            }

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

            if (mainMenuUI != null) mainMenuUI.HideAll();
            if (pauseMenuUI != null) pauseMenuUI.ForceClosePause();
            if (gameOverUI != null) gameOverUI.HideGameOver();
            if (endingScreenUI != null) endingScreenUI.HideEnding();
            if (endOfDayLedger != null) endOfDayLedger.HideLedger();
            if (kaelBriefing != null) kaelBriefing.CloseModal();
            if (intercomController != null) intercomController.ClosePanel();
            if (bribeNoteController != null) bribeNoteController.HideNoteImmediate();

            ClearScenePreviewObjects();
            ClearActiveDocumentsImmediate();
            _activeRuntimeCase = null;
            _hasStampApplied = false;
            _hasAcceptedBribe = false;

            // Reinicia métricas do expediente (mantém saldo, upgrades, lucidez e strikes acumulados!)
            _soulsSpawnedToday = 0;
            _soulsProcessed = 0;
            _correctVerdicts = 0;
            _wrongVerdicts = 0;
            _earnedCredits = 0;
            _dayStartingCredits = _totalCredits;
            _dayLegalCredits = 0;
            _dayBribeCredits = 0;
            _dayKaelStrikes = 0;
            _usedAmnesiaTonicToday = false;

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
            SetSlideSpeedMultiplier(_hasHighPressureValve ? 0.5f : 1.0f);

            if (weighingScale != null)
            {
                weighingScale.ResetScale();
            }

            if (revealingInk != null)
            {
                revealingInk.UnequipTool();
                revealingInk.SetMaxInkDrops(_hasReinforcedInkAmpoule ? 4 : RevealingInkController.MaxInkDrops, refillNow: _currentDay >= 2);
            }

            if (subtitleUI != null)
            {
                subtitleUI.ClearSubtitle();
            }

            if (dayDirectiveMemo != null)
            {
                dayDirectiveMemo.SetDay(_currentDay);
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

            if (_pendingTaxDefaultStrike)
            {
                _pendingTaxDefaultStrike = false;
                _kaelStrikes++;

                if (kaelBriefing != null)
                {
                    yield return kaelBriefing.ShowTaxDefaultInfractionAndWaitRoutine(_kaelStrikes, 3);
                    if (_kaelStrikes >= 3)
                    {
                        _isShiftActive = false;
                        _dayStartCoroutine = null;
                        TriggerGameOver("Inadimplência na Taxa de Manutenção & Arquivo (3º Auto de Infração).");
                        yield break;
                    }
                }
            }

            if (kaelBriefing != null)
            {
                yield return kaelBriefing.ShowDayBriefingAndWaitRoutine(_currentDay, _kaelStrikes);
            }

            AudioManager.Instance?.PlayShiftBell();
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

            // Antes de recolher e destruir os documentos, verifica se Helena teve a tarja revelada e registra o veredito
            if (IsHelenaCase(completedCase))
            {
                _hasHelenaVerdict = true;
                _helenaVerdict = submittedVerdict;

                if (!_helenaTruthRevealed && CurrentCertificateDocument != null)
                {
                    RedactedArea[] areas = CurrentCertificateDocument.GetComponentsInChildren<RedactedArea>(true);
                    for (int i = 0; i < areas.Length; i++)
                    {
                        if (areas[i] != null && areas[i].EvidenceUnlocked)
                        {
                            _helenaTruthRevealed = true;
                            break;
                        }
                    }
                }
            }

            // Recolhe os papéis pela fresta inferior (Zona E) antes das reações/modais
            yield return SlideActiveDocumentsOutRoutine();
            ClearActiveDocumentsImmediate();

            bool isCorrect = submittedVerdict == completedCase.expectedVerdict;
            bool acceptedBribe = completedCase.hasBribeOffer && _hasAcceptedBribe;
            bool fulfilledBribe = acceptedBribe && submittedVerdict == VerdictType.Repouso;
            bool betrayedBribe = acceptedBribe && submittedVerdict == VerdictType.Expurgo;
            _hasAcceptedBribe = false;

            _soulsProcessed++;
            _campaignSoulsProcessed++;

            if (fulfilledBribe)
            {
                // Acordo cumprido: +25 CR, -1 advertência de Kael, sem Auto de Infração, +1 bribe para final Sócio do Abismo
                _correctVerdicts++;
                _campaignCorrectVerdicts++;
                _correctVerdictsCount++;
                _earnedCredits += BribeRewardCredits;
                _dayBribeCredits += BribeRewardCredits;
                _totalCredits += BribeRewardCredits;
                _kaelStrikes = Mathf.Max(0, _kaelStrikes - 1);
                _bribesAcceptedCount++;

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Suborno cumprido para '{completedCase.soulName}': " +
                    $"+{BribeRewardCredits} CR | Strikes: {_kaelStrikes}/3 | Subornos aceitos: {_bribesAcceptedCount}.");

                InvokeCaseCompleted(completedCase, submittedVerdict, true);

                if (subtitleUI != null)
                {
                    string defendantThanks = completedCase.GetVerdictReaction(VerdictType.Repouso);
                    if (!string.IsNullOrWhiteSpace(defendantThanks))
                    {
                        yield return subtitleUI.ShowSubtitleAndWaitRoutine(DialogueSubtitleUI.SpeakerSoul, defendantThanks);
                    }

                    yield return subtitleUI.ShowSubtitleAndWaitRoutine(
                        DialogueSubtitleUI.SpeakerValterSombra,
                        $"Excelente escolha, Auditor 404. +{BribeRewardCredits} CR depositados e 1 advertência apagada da ficha de Kael.");
                }
            }
            else if (betrayedBribe)
            {
                // Traiu o suborno aceito (carimbou Expurgo): não ganha +25 CR nem remove strike
                if (isCorrect)
                {
                    _correctVerdicts++;
                    _campaignCorrectVerdicts++;
                    _correctVerdictsCount++;
                    int reward = completedCase.baseRewardCredits > 0 ? completedCase.baseRewardCredits : LegalVerdictRewardCredits;
                    _earnedCredits += reward;
                    _dayLegalCredits += reward;
                    _totalCredits += reward;
                }
                else
                {
                    _wrongVerdicts++;
                    _campaignWrongVerdicts++;
                    _kaelStrikes++;
                    _dayKaelStrikes++;
                }

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Acordo traído com Expurgo para '{completedCase.soulName}'. " +
                    "Bônus clandestino cancelado.");

                InvokeCaseCompleted(completedCase, submittedVerdict, isCorrect);

                if (!isCorrect && kaelBriefing != null)
                {
                    yield return kaelBriefing.ShowInfractionNoticeAndWaitRoutine(
                        completedCase,
                        submittedVerdict,
                        _kaelStrikes,
                        3);
                }

                if (_kaelStrikes >= 3)
                {
                    _isShiftActive = false;
                    _dispatchCoroutine = null;
                    TriggerGameOver($"3º Auto de Infração registrado após despachar '{completedCase.soulName}'.");
                    yield break;
                }

                if (subtitleUI != null)
                {
                    yield return subtitleUI.ShowSubtitleAndWaitRoutine(
                        DialogueSubtitleUI.SpeakerSoul,
                        "Você aceitou o bilhete de V. Sombra na minha frente e ainda me jogou no Expurgo?! Traidor desgraçado!");
                }
            }
            else if (isCorrect)
            {
                _correctVerdicts++;
                _campaignCorrectVerdicts++;
                _correctVerdictsCount++;
                int reward = completedCase.baseRewardCredits > 0 ? completedCase.baseRewardCredits : LegalVerdictRewardCredits;
                _earnedCredits += reward;
                _dayLegalCredits += reward;
                _totalCredits += reward;

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Alma #{_soulsProcessed} despachada: '{completedCase.soulName}' | " +
                    $"Veredito: {submittedVerdict} (CORRETO) | Saldo atual: {_totalCredits} CR | Strikes: {_kaelStrikes}/3");

                InvokeCaseCompleted(completedCase, submittedVerdict, true);

                string reaction = completedCase.GetVerdictReaction(submittedVerdict);
                if (subtitleUI != null && !string.IsNullOrWhiteSpace(reaction))
                {
                    if (completedCase.isStoryCase)
                    {
                        yield return subtitleUI.ShowSubtitleAndWaitRoutine(DialogueSubtitleUI.SpeakerSoul, reaction);
                    }
                    else
                    {
                        subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerSoul, reaction, 2.2f);
                        yield return new WaitForSeconds(betweenSoulsTransitionDelay);
                    }
                }
                else
                {
                    yield return new WaitForSeconds(betweenSoulsTransitionDelay);
                }
            }
            else
            {
                _wrongVerdicts++;
                _campaignWrongVerdicts++;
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
                }

                if (_kaelStrikes >= 3)
                {
                    _isShiftActive = false;
                    _dispatchCoroutine = null;
                    TriggerGameOver($"3º Auto de Infração registrado após despachar '{completedCase.soulName}' com '{submittedVerdict}'.");
                    yield break;
                }

                string wrongReaction = completedCase.GetVerdictReaction(submittedVerdict);
                if (subtitleUI != null && !string.IsNullOrWhiteSpace(wrongReaction))
                {
                    if (completedCase.isStoryCase)
                    {
                        yield return subtitleUI.ShowSubtitleAndWaitRoutine(DialogueSubtitleUI.SpeakerSoul, wrongReaction);
                    }
                    else
                    {
                        subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerSoul, wrongReaction, 2.2f);
                        yield return new WaitForSeconds(betweenSoulsTransitionDelay);
                    }
                }
                else
                {
                    yield return new WaitForSeconds(betweenSoulsTransitionDelay);
                }
            }

            _isPausedByModal = false;
            _dispatchCoroutine = null;

            // Libera o estado de transição antes de chamar o próximo caso
            SetState(DeskState.Idle);
            AdvanceToNextCase();
        }

        /// <summary>
        /// Reinicia o dia atual restaurando o snapshot salvo no início do expediente corrente.
        /// Quando acionado após Game Over, garante no máximo 2 strikes para permitir nova tentativa justa.
        /// </summary>
        public void RestartCurrentDay(bool fromGameOver)
        {
            Time.timeScale = 1f;
            StopAllShiftCoroutines();

            if (_hasDayStartSnapshot)
            {
                _totalCredits = _dayStartSnapshot.totalCredits;
                _kaelStrikes = fromGameOver
                    ? Mathf.Min(_dayStartSnapshot.kaelStrikes, 2)
                    : _dayStartSnapshot.kaelStrikes;
                _lucidityLevel = _dayStartSnapshot.lucidityLevel;
                _bribesAcceptedCount = _dayStartSnapshot.bribesAcceptedCount;
                _campaignSoulsProcessed = _dayStartSnapshot.campaignSoulsProcessed;
                _campaignCorrectVerdicts = _dayStartSnapshot.campaignCorrectVerdicts;
                _campaignWrongVerdicts = _dayStartSnapshot.campaignWrongVerdicts;
                _hasReinforcedInkAmpoule = _dayStartSnapshot.hasReinforcedInkAmpoule;
                _hasCalibratedCounterweight = _dayStartSnapshot.hasCalibratedCounterweight;
                _hasHighPressureValve = _dayStartSnapshot.hasHighPressureValve;
                _helenaTruthRevealed = _dayStartSnapshot.helenaTruthRevealed;
                _hasHelenaVerdict = _dayStartSnapshot.hasHelenaVerdict;
                _helenaVerdict = _dayStartSnapshot.helenaVerdict;
                _pendingTaxDefaultStrike = false;

                SetSlideSpeedMultiplier(_hasHighPressureValve ? 0.5f : 1.0f);
                if (revealingInk != null)
                {
                    revealingInk.SetMaxInkDrops(_hasReinforcedInkAmpoule ? 4 : RevealingInkController.MaxInkDrops, refillNow: true);
                }

                StartDayInternal(_dayStartSnapshot.dayNumber, captureSnapshot: false);
            }
            else
            {
                if (fromGameOver)
                {
                    _kaelStrikes = Mathf.Min(_kaelStrikes, 2);
                }
                _pendingTaxDefaultStrike = false;
                StartDayInternal(_currentDay, captureSnapshot: false);
            }
        }

        /// <summary>
        /// Reinicia a campanha do Ato I a partir do Dia 1 sem voltar ao Menu Inicial.
        /// </summary>
        public void RestartCampaignDirectly()
        {
            Time.timeScale = 1f;
            StopAllShiftCoroutines();
            ResetCampaignProgressionState();
            StartDayInternal(1, captureSnapshot: true);
        }

        /// <summary>
        /// Retorna de forma limpa para o Menu Principal (recarregando a cena Demo_Act1).
        /// </summary>
        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            StopAllShiftCoroutines();

            if (pauseMenuUI != null) pauseMenuUI.ForceClosePause();
            if (gameOverUI != null) gameOverUI.HideGameOver();
            if (endingScreenUI != null) endingScreenUI.HideEnding();
            if (endOfDayLedger != null) endOfDayLedger.HideLedger();
            if (kaelBriefing != null) kaelBriefing.CloseModal();

            string targetScene = string.IsNullOrWhiteSpace(demoSceneName) ? DefaultDemoSceneName : demoSceneName;
            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                SceneManager.LoadScene(targetScene);
            }
            else
            {
                EnsureAct1OverlayUIsExist();
                ResetCampaignProgressionState();
                ClearScenePreviewObjects();
                ClearActiveDocumentsImmediate();
                _isShiftActive = false;
                _isPausedByModal = true;
                SetState(DeskState.Idle);

                if (mainMenuUI != null)
                {
                    mainMenuUI.ShowMainMenu(BeginCampaignFromMainMenu);
                }
                else
                {
                    StartDayInternal(1, captureSnapshot: true);
                }
            }
        }

        [ContextMenu("Debug/Forcar Game Over")]
        private void DebugForceGameOver()
        {
            _kaelStrikes = 3;
            TriggerGameOver("Demissão acionada manualmente via ContextMenu de Debug.");
        }

        private void CaptureDayStartSnapshot(int dayNumber)
        {
            _dayStartSnapshot = new DayStartSnapshot
            {
                dayNumber = dayNumber,
                totalCredits = _totalCredits,
                kaelStrikes = _kaelStrikes,
                lucidityLevel = _lucidityLevel,
                bribesAcceptedCount = _bribesAcceptedCount,
                campaignSoulsProcessed = _campaignSoulsProcessed,
                campaignCorrectVerdicts = _campaignCorrectVerdicts,
                campaignWrongVerdicts = _campaignWrongVerdicts,
                hasReinforcedInkAmpoule = _hasReinforcedInkAmpoule,
                hasCalibratedCounterweight = _hasCalibratedCounterweight,
                hasHighPressureValve = _hasHighPressureValve,
                helenaTruthRevealed = _helenaTruthRevealed,
                hasHelenaVerdict = _hasHelenaVerdict,
                helenaVerdict = _helenaVerdict
            };
            _hasDayStartSnapshot = true;
        }

        private void StopAllShiftCoroutines()
        {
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
        }

        private void TriggerGameOver(string dismissalReason)
        {
            Time.timeScale = 1f;
            _isShiftActive = false;
            _isPausedByModal = true;
            StopAllShiftCoroutines();

            if (pauseMenuUI != null) pauseMenuUI.ForceClosePause();
            if (endOfDayLedger != null) endOfDayLedger.HideLedger();
            if (kaelBriefing != null) kaelBriefing.CloseModal();
            if (intercomController != null) intercomController.ClosePanel();
            if (bribeNoteController != null) bribeNoteController.HideNoteImmediate();
            if (subtitleUI != null) subtitleUI.ClearSubtitle();

            if (shiftClock != null)
            {
                shiftClock.SetExternalTimerPaused(true);
            }

            SetState(DeskState.ShiftCompleted);
            UpdateStatusBanner($"DEMISSÃO SUMÁRIA — DIA {_currentDay}/{MaxAct1Days}\nSTRIKES: {_kaelStrikes}/3");

            EnsureAct1OverlayUIsExist();

            GameOverStats stats = new GameOverStats
            {
                dayReached = _currentDay,
                maxDays = MaxAct1Days,
                totalSoulsProcessed = _campaignSoulsProcessed,
                totalCorrectVerdicts = _campaignCorrectVerdicts,
                currentCredits = _totalCredits,
                kaelStrikes = _kaelStrikes,
                dismissalReason = dismissalReason
            };

            if (gameOverUI != null)
            {
                gameOverUI.ShowGameOver(
                    stats,
                    () => RestartCurrentDay(fromGameOver: true),
                    ReturnToMainMenu);
            }
            else if (kaelBriefing != null)
            {
                kaelBriefing.ShowSummaryDismissal(_kaelStrikes, () => RestartCurrentDay(fromGameOver: true));
            }
        }

        #region Compras do Balancete (Créditos de Conformidade & Lucidez)

        public bool TryBuyReinforcedAmpoule()
        {
            if (_hasReinforcedInkAmpoule || _totalCredits < CostReinforcedAmpoule)
            {
                return false;
            }

            _totalCredits -= CostReinforcedAmpoule;
            _hasReinforcedInkAmpoule = true;
            if (revealingInk != null)
            {
                revealingInk.SetMaxInkDrops(4, refillNow: true);
            }
            return true;
        }

        public bool TryBuyCalibratedCounterweight()
        {
            if (_hasCalibratedCounterweight || _totalCredits < CostCalibratedCounterweight)
            {
                return false;
            }

            _totalCredits -= CostCalibratedCounterweight;
            _hasCalibratedCounterweight = true;
            return true;
        }

        public bool TryBuyHighPressureValve()
        {
            if (_hasHighPressureValve || _totalCredits < CostHighPressureValve)
            {
                return false;
            }

            _totalCredits -= CostHighPressureValve;
            _hasHighPressureValve = true;
            SetSlideSpeedMultiplier(0.5f);
            return true;
        }

        public bool TryUseDirectorateTonic()
        {
            if (_usedAmnesiaTonicToday || _kaelStrikes <= 0)
            {
                return false;
            }

            _usedAmnesiaTonicToday = true;
            _kaelStrikes = Mathf.Max(0, _kaelStrikes - 1);
            _lucidityLevel--;
            return true;
        }

        public int GetMaxAllowedLucidityForDay(int completedDay)
        {
            return completedDay <= 1 ? 1 : 2;
        }

        public bool TryBuyLucidityFragment(out string recoveredMemoryText)
        {
            int maxAllowed = GetMaxAllowedLucidityForDay(_currentDay);
            if (_lucidityLevel >= maxAllowed || _lucidityLevel >= 2 || _totalCredits < CostLucidityFragment)
            {
                recoveredMemoryText = string.Empty;
                return false;
            }

            _totalCredits -= CostLucidityFragment;
            _lucidityLevel = Mathf.Clamp(_lucidityLevel + 1, 1, 2);

            recoveredMemoryText = _lucidityLevel == 1
                ? "<b>Fragmento I — Dezembro de 1968:</b>\n" +
                  "\"Você sente o cheiro de querosene e papel queimado. Uma voz feminina grita o nome <b>Gabriel Lacerda</b> " +
                  "enquanto empurra uma pasta azul para dentro do cofre metálico do Setor 7.\""
                : "<b>Fragmento II — Ata de Óbito Suprimida:</b>\n" +
                  "\"O crachá carbonizado encontrado na sala do Arquivo Municipal de 1968 não pertencia a um estranho — " +
                  "a matrícula original do Auditor 404 trazia o nome <b>Gabriel Lacerda</b> antes da amnésia funcional.\"";
            return true;
        }

        #endregion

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

        protected override bool ShouldSpawnRelicsForCurrentCase()
        {
            return _currentDay >= 2;
        }

        private void ConfigureDayToolUnlocks(int day, int soulNumberInDay)
        {
            // Dia 1: puramente investigativo (documentos cruzados); Balança, Relíquias, Tinta e Interfone abrem juntos no Dia 2.
            bool unlockScaleM2 = day >= 2;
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
            AudioManager.Instance?.PlayShiftBell();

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
            UpdateStatusBanner($"DIA {_currentDay}/{MaxAct1Days} ENCERRADO\nALMAS: {_soulsProcessed}  |  SALDO: {_totalCredits} CR");

            if (subtitleUI != null)
            {
                subtitleUI.ClearSubtitle();
            }

            if (dayDirectiveMemo != null)
            {
                dayDirectiveMemo.SetDay(_currentDay);
            }

            // Fechamento contábil com Taxa Obrigatória de Manutenção & Arquivo (-15 CR)
            int grossBeforeTax = _dayStartingCredits + _dayLegalCredits + _dayBribeCredits;
            bool taxDefaulted = grossBeforeTax < DailyMaintenanceTax;
            if (taxDefaulted)
            {
                _totalCredits = 0;
                _pendingTaxDefaultStrike = true;

                // No fechamento do Dia 3, aplica imediatamente eventual 3º strike por inadimplência antes do desfecho.
                if (_currentDay >= MaxAct1Days && (_kaelStrikes + 1) >= 3)
                {
                    _pendingTaxDefaultStrike = false;
                    _kaelStrikes++;
                    if (kaelBriefing != null)
                    {
                        yield return kaelBriefing.ShowTaxDefaultInfractionAndWaitRoutine(_kaelStrikes, 3);
                    }

                    TriggerGameOver("Inadimplência na Taxa de Manutenção & Arquivo no expediente final (3º Auto de Infração).");
                    _transitionCoroutine = null;
                    yield break;
                }
            }
            else
            {
                _totalCredits = grossBeforeTax - DailyMaintenanceTax;
                _pendingTaxDefaultStrike = false;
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
                $"Erradas: {metrics.wrongVerdicts} | Saldo pós-taxa: {_totalCredits} CR | Inadimplência: {taxDefaulted} | Strikes: {_kaelStrikes}/3");

            EndOfDayLedgerSummary summary = new EndOfDayLedgerSummary
            {
                dayNumber = _currentDay,
                maxDays = MaxAct1Days,
                previousBalance = _dayStartingCredits,
                soulsProcessed = _soulsProcessed,
                correctVerdicts = _correctVerdicts,
                wrongVerdicts = _wrongVerdicts,
                legalCreditsEarned = _dayLegalCredits,
                bribeCreditsEarned = _dayBribeCredits,
                maintenanceTax = DailyMaintenanceTax,
                wasTaxDefaulted = taxDefaulted,
                currentBalance = _totalCredits,
                kaelStrikes = _kaelStrikes,
                lucidityLevel = _lucidityLevel,
                bribesAcceptedCount = _bribesAcceptedCount
            };

            EnsureLedgerExists();
            endOfDayLedger.ShowLedger(this, summary, HandleLedgerSigned);
            OnShiftEnded?.Invoke(metrics);

            _transitionCoroutine = null;
        }

        private void HandleLedgerSigned()
        {
            if (_currentDay < MaxAct1Days)
            {
                StartDay(_currentDay + 1);
                return;
            }

            ShowAct1EndingScreen();
        }

        private Act1EndingType EvaluateAct1Ending()
        {
            bool helenaRepouso = _hasHelenaVerdict && _helenaVerdict == VerdictType.Repouso;
            bool truthOrLucidity = _helenaTruthRevealed || _lucidityLevel >= 1;

            if (helenaRepouso && truthOrLucidity && _bribesAcceptedCount == 0)
            {
                return Act1EndingType.SaltoLivre;
            }

            if (_bribesAcceptedCount >= 1)
            {
                return Act1EndingType.SocioDoAbismo;
            }

            return Act1EndingType.EngrenagemPerfeita;
        }

        private void ShowAct1EndingScreen()
        {
            EnsureAct1OverlayUIsExist();

            Act1EndingType ending = EvaluateAct1Ending();
            Act1EndingStats stats = new Act1EndingStats
            {
                endingType = ending,
                totalSoulsProcessed = _campaignSoulsProcessed,
                totalCorrectVerdicts = _campaignCorrectVerdicts,
                finalCredits = _totalCredits,
                lucidityLevel = _lucidityLevel,
                bribesAcceptedCount = _bribesAcceptedCount,
                kaelStrikes = _kaelStrikes
            };

            Debug.Log(
                $"{Act1LogPrefix} === DESFECHO DO ATO I: {ending} === " +
                $"Almas: {_campaignSoulsProcessed} | Acertos: {_campaignCorrectVerdicts} | " +
                $"HelenaVerdict: {(_hasHelenaVerdict ? _helenaVerdict.ToString() : "N/A")} | TruthRevealed: {_helenaTruthRevealed} | " +
                $"Lucidez: {_lucidityLevel} | Subornos: {_bribesAcceptedCount}");

            if (endingScreenUI != null)
            {
                endingScreenUI.ShowEnding(stats, RestartCampaignDirectly, ReturnToMainMenu);
            }
            else
            {
                ReturnToMainMenu();
            }
        }

        private void HandleRelicWeighedForCounterweight(KarmicWeightType weight, DraggableDocument relic)
        {
            if (_hasCalibratedCounterweight)
            {
                HighlightDecisiveClauseOnCurrentCertificate();
            }
        }

        private void EnsureLedgerExists()
        {
            if (endOfDayLedger == null)
            {
                endOfDayLedger = FindFirstObjectByType<EndOfDayLedgerUI>();
                if (endOfDayLedger == null)
                {
                    GameObject ledgerObj = new GameObject("UI_EndOfDayLedger");
                    endOfDayLedger = ledgerObj.AddComponent<EndOfDayLedgerUI>();
                }
            }
        }

        private void EnsureAct1OverlayUIsExist()
        {
            if (auditorManual == null)
            {
                auditorManual = FindFirstObjectByType<AuditorManualUI>();
            }

            if (mainMenuUI == null)
            {
                mainMenuUI = FindFirstObjectByType<MainMenuUI>();
                if (mainMenuUI == null)
                {
                    GameObject menuObj = new GameObject("UI_MainMenu");
                    mainMenuUI = menuObj.AddComponent<MainMenuUI>();
                }
            }

            if (pauseMenuUI == null)
            {
                pauseMenuUI = FindFirstObjectByType<PauseMenuUI>();
                if (pauseMenuUI == null)
                {
                    GameObject pauseObj = new GameObject("UI_PauseMenu");
                    pauseMenuUI = pauseObj.AddComponent<PauseMenuUI>();
                }
            }
            pauseMenuUI.Bind(this, auditorManual);

            if (gameOverUI == null)
            {
                gameOverUI = FindFirstObjectByType<GameOverUI>();
                if (gameOverUI == null)
                {
                    GameObject goObj = new GameObject("UI_GameOver");
                    gameOverUI = goObj.AddComponent<GameOverUI>();
                }
            }

            if (endingScreenUI == null)
            {
                endingScreenUI = FindFirstObjectByType<EndingScreenUI>();
                if (endingScreenUI == null)
                {
                    GameObject endObj = new GameObject("UI_EndingScreen");
                    endingScreenUI = endObj.AddComponent<EndingScreenUI>();
                }
            }

            if (dayDirectiveMemo == null)
            {
                dayDirectiveMemo = FindFirstObjectByType<DayDirectiveMemoUI>();
                if (dayDirectiveMemo == null)
                {
                    GameObject memoObj = new GameObject("UI_DayDirectiveMemo");
                    dayDirectiveMemo = memoObj.AddComponent<DayDirectiveMemoUI>();
                }
            }
        }

        private bool IsHelenaCase(SoulCaseData caseData)
        {
            if (caseData == null)
            {
                return false;
            }

            if (day3CaseFinal_Helena != null && caseData == day3CaseFinal_Helena)
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(caseData.soulName) &&
                   caseData.soulName.IndexOf("Helena Vasconcellos", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void HandleEvidenceRevealed(RedactedArea area, string revealedText)
        {
            if (IsHelenaCase(CurrentCase))
            {
                _helenaTruthRevealed = true;
            }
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
                weighingScale.OnRelicWeighed -= HandleRelicWeighedForCounterweight;
                weighingScale.OnRelicWeighed += HandleRelicWeighedForCounterweight;
            }

            if (revealingInk != null)
            {
                revealingInk.OnLockedInteractionAttempted -= HandleLockedToolAttempt;
                revealingInk.OnLockedInteractionAttempted += HandleLockedToolAttempt;
            }

            RevealingInkController.OnEvidenceRevealed -= HandleEvidenceRevealed;
            RevealingInkController.OnEvidenceRevealed += HandleEvidenceRevealed;
        }

        private void UnsubscribeToolLockCallbacks()
        {
            if (weighingScale != null)
            {
                weighingScale.OnLockedInteractionAttempted -= HandleLockedToolAttempt;
                weighingScale.OnRelicWeighed -= HandleRelicWeighedForCounterweight;
            }

            if (revealingInk != null)
            {
                revealingInk.OnLockedInteractionAttempted -= HandleLockedToolAttempt;
            }

            RevealingInkController.OnEvidenceRevealed -= HandleEvidenceRevealed;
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

            if (endOfDayLedger == null)
            {
                endOfDayLedger = FindFirstObjectByType<EndOfDayLedgerUI>();
            }

            if (mainMenuUI == null)
            {
                mainMenuUI = FindFirstObjectByType<MainMenuUI>();
            }

            if (pauseMenuUI == null)
            {
                pauseMenuUI = FindFirstObjectByType<PauseMenuUI>();
            }

            if (gameOverUI == null)
            {
                gameOverUI = FindFirstObjectByType<GameOverUI>();
            }

            if (endingScreenUI == null)
            {
                endingScreenUI = FindFirstObjectByType<EndingScreenUI>();
            }

            if (auditorManual == null)
            {
                auditorManual = FindFirstObjectByType<AuditorManualUI>();
            }

            if (dayDirectiveMemo == null)
            {
                dayDirectiveMemo = FindFirstObjectByType<DayDirectiveMemoUI>();
            }
        }
    }
}
