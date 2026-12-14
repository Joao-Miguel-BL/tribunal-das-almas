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
        public int finesDeducted;
        public int streakBonusCredits;
        public int bestStreak;
        public float sanityPercent;
        public int kaelStrikes;
    }

    /// <summary>
    /// Motor de Expediente por Tempo dos 5 Dias do Ato I ("O Setor de Triagem 7"),
    /// estilo Papers, Please, com trava de proteção de história no fim do expediente,
    /// desbloqueio escalonado de ferramentas, multas progressivas com Lâmpadas de Glosa,
    /// Streak ("Ritmo"), Taxa Diária fixa de 20 CR e Upgrades Progressivos de 2 níveis.
    /// </summary>
    public class Act1ShiftManager : VerticalSliceGameManager
    {
        private const string Act1LogPrefix = "[Act1ShiftManager]";
        private const string LockedToolDiegeticMessage = "Ferramenta bloqueada pela Diretoria neste expediente";
        private const int MaxAct1Days = Act1UpgradeCatalog.MaxAct1Days;
        private const string DefaultDemoSceneName = "Demo_Act1";

        public const int LegalVerdictRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;
        public const int BribeRewardCredits = Act1UpgradeCatalog.BribeRewardCredits;
        public const int DailyMaintenanceTax = Act1UpgradeCatalog.DailyPermanenceTaxCredits;
        public const int CostLucidityFragment = Act1UpgradeCatalog.LucidityFragmentCost;

        [Header("Configuração do Expediente (Estilo Papers, Please)")]
        [SerializeField, Min(15f)] private float shiftDurationSeconds = Act1UpgradeCatalog.DefaultShiftDurationSeconds;
        [SerializeField, Range(0.25f, 0.55f)] private float betweenSoulsTransitionDelay = 0.38f;
        [SerializeField, Range(1, MaxAct1Days)] private int startingDay = 1;
        [SerializeField] private string demoSceneName = DefaultDemoSceneName;

        [Header("Sistemas do Ato I")]
        [SerializeField] private ProceduralSoulGenerator soulGenerator;
        [SerializeField] private DialogueSubtitleUI subtitleUI;
        [SerializeField] private WeighingScaleController weighingScale;
        [SerializeField] private RevealingInkController revealingInk;
        [SerializeField] private PneumaticLeverController pneumaticLever;
        [SerializeField] private ShiftClockController shiftClock;
        [SerializeField] private KaelBriefingController kaelBriefing;
        [SerializeField] private IntercomController intercomController;
        [SerializeField] private BribeNoteController bribeNoteController;
        [SerializeField] private EndOfDayLedgerUI endOfDayLedger;

        [Header("Fluxo Completo, Pausa, Game Over & Finais (Bloco 3 / 7B / 7C)")]
        [SerializeField] private bool startWithMainMenu = true;
        [SerializeField] private MainMenuUI mainMenuUI;
        [SerializeField] private PauseMenuUI pauseMenuUI;
        [SerializeField] private GameOverUI gameOverUI;
        [SerializeField] private EndingScreenUI endingScreenUI;
        [SerializeField] private AuditorManualUI auditorManual;
        [SerializeField] private DayDirectiveMemoUI dayDirectiveMemo;
        [SerializeField] private ErrorLampsHUD errorLampsHUD;

        [Header("Sistemas Narrativos, Lembranças, Eventos & Mostra (Bloco 7C)")]
        [SerializeField] private Act1NarrativeBeatsController narrativeBeats;
        [SerializeField] private AlignmentGameplayController alignmentController;
        [SerializeField] private DeskKeepsakesController keepsakesController;
        [SerializeField] private ShiftMicroEventController microEventController;
        [SerializeField] private FirstCaseGuideController firstCaseGuide;
        [SerializeField] private ShowcaseDebugOverlay showcaseOverlay;

        [Header("Casos Obrigatórios de História (Mapeados para 5 Dias)")]
        [SerializeField] private SoulCaseData day1Case1_Zulmira;
        [SerializeField] private SoulCaseData day1Case2_Valdir;

        [Header("Casos Obrigatórios — Valdir/Artur (Dia 2), Otávio (Dia 3)")]
        [SerializeField] private SoulCaseData day2Case1_Artur;
        [SerializeField] private SoulCaseData day2CaseMid_Otavio;

        [Header("Casos Obrigatórios — Clara (Dia 4) e Helena (Dia 5)")]
        [SerializeField] private SoulCaseData day3Case2_Clara;
        [SerializeField] private SoulCaseData day3CaseFinal_Helena;

        private struct DayStartSnapshot
        {
            public int dayNumber;
            public int totalCredits;
            public int lucidityLevel;
            public int bribesAcceptedCount;
            public int campaignSoulsProcessed;
            public int campaignCorrectVerdicts;
            public int campaignWrongVerdicts;
            public int campaignTotalFines;
            public int currentStreak;
            public float sanityPercent;
            public int lucidityScore;
            public int corporateScore;
            public int keepsakesMask;
            public int upgradeExpediente;
            public int upgradeDespacho;
            public int upgradeBalanca;
            public int upgradeTinta;
            public int upgradeCabine;
            public bool helenaTruthRevealed;
            public bool hasHelenaVerdict;
            public VerdictType helenaVerdict;
        }

        private readonly List<SoulCaseData> _pendingMandatoryStoryCases = new List<SoulCaseData>();
        private readonly int[] _upgradeLevels = new int[5];

        private int _currentDay = 1;
        private float _remainingTime;
        private bool _isShiftTimeExpired;
        private bool _isClockPausedForOnboarding;
        private bool _isPausedByModal;
        private bool _isShiftActive;
        private int _soulsSpawnedToday;
        private Coroutine _dayStartCoroutine;
        private Coroutine _dispatchCoroutine;

        // Métricas do dia atual e economia / progressão acumulada do Ato I (Bloco 7B)
        private int _soulsProcessed;
        private int _correctVerdicts;
        private int _wrongVerdicts;
        private int _earnedCredits;
        private int _totalCredits;
        private int _dayStartingCredits;
        private int _dayLegalCredits;
        private int _dayStreakBonusCredits;
        private int _dayBribeCredits;
        private int _dayErrors;
        private int _dayFinesTotal;
        private int _currentStreak;
        private int _bestStreakToday;
        private int _bribesAcceptedCount;
        private int _lucidityLevel;
        private float _sanityPercent = 100f;
        private bool _hasAcceptedBribe;
        private bool _isIntercomUnlocked;

        private int _campaignSoulsProcessed;
        private int _campaignCorrectVerdicts;
        private int _campaignWrongVerdicts;
        private int _campaignErrorsTotal;
        private int _campaignTotalFines;
        private bool _helenaTruthRevealed;
        private bool _hasHelenaVerdict;
        private VerdictType _helenaVerdict;
        private DayStartSnapshot _dayStartSnapshot;
        private bool _hasDayStartSnapshot;

        public int CurrentDay => _currentDay;
        public float ShiftDurationSeconds => shiftDurationSeconds;
        public float EffectiveShiftDurationSeconds =>
            Mathf.Max(15f, shiftDurationSeconds
                + (GetUpgradeLevel(UpgradeLineId.Expediente) >= 1 ? 15f : 0f)
                + (keepsakesController != null ? keepsakesController.BonusShiftSeconds : 0f));
        public string CurrentStanceLabel => alignmentController != null ? alignmentController.CurrentStanceLabel : "NEUTRO";
        public int KeepsakesCount => keepsakesController != null ? keepsakesController.UnlockedCount : 0;
        public float RemainingTime => _remainingTime;
        public bool IsShiftTimeExpired => _isShiftTimeExpired;
        public bool IsIntercomUnlocked => _isIntercomUnlocked;
        public int SoulsProcessed => _soulsProcessed;
        public int WrongVerdicts => _wrongVerdicts;
        public int EarnedCredits => _earnedCredits;
        public int TotalCredits => _totalCredits;
        public int DayErrors => _dayErrors;
        public int DayFinesTotal => _dayFinesTotal;
        public int CurrentStreak => _currentStreak;
        public int BestStreakToday => _bestStreakToday;
        public float SanityPercent => _sanityPercent;
        public int BribesAcceptedCount => _bribesAcceptedCount;
        public int LucidityLevel => _lucidityLevel;
        public bool HasClockSlowdown => GetUpgradeLevel(UpgradeLineId.Expediente) >= 2;
        public bool HasFastDryPad => GetUpgradeLevel(UpgradeLineId.DespachoCarimbos) >= 1;
        public bool HasLubricatedPiston => GetUpgradeLevel(UpgradeLineId.DespachoCarimbos) >= 2;
        public bool HasCalibratedPivot => GetUpgradeLevel(UpgradeLineId.BalancaPesar) >= 1;
        public bool HasSensitivePans => GetUpgradeLevel(UpgradeLineId.BalancaPesar) >= 2;
        public bool HasExpandedInkBottle => GetUpgradeLevel(UpgradeLineId.TintaReveladora) >= 1;
        public bool HasConcentratedInk => GetUpgradeLevel(UpgradeLineId.TintaReveladora) >= 2;
        public bool HasStabilizedLamp => GetUpgradeLevel(UpgradeLineId.CabineSanidade) >= 1;
        public bool HasIntercomAmplifier => GetUpgradeLevel(UpgradeLineId.CabineSanidade) >= 2;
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
            _dayStreakBonusCredits = 0;
            _dayBribeCredits = 0;
            _dayErrors = 0;
            _dayFinesTotal = 0;
            _currentStreak = 0;
            _bestStreakToday = 0;
            _bribesAcceptedCount = 0;
            _lucidityLevel = 0;
            _sanityPercent = 100f;

            for (int i = 0; i < _upgradeLevels.Length; i++)
            {
                _upgradeLevels[i] = 0;
            }

            _campaignSoulsProcessed = 0;
            _campaignCorrectVerdicts = 0;
            _campaignWrongVerdicts = 0;
            _campaignErrorsTotal = 0;
            _campaignTotalFines = 0;
            _helenaTruthRevealed = false;
            _hasHelenaVerdict = false;
            _helenaVerdict = VerdictType.Reencarnacao;
            _hasDayStartSnapshot = false;

            ApplyAllUpgradesToMechanics(refillInkNow: true);

            if (errorLampsHUD != null)
            {
                errorLampsHUD.ResetForNewDay();
            }

            if (alignmentController != null)
            {
                alignmentController.ResetAlignment(subtitleUI);
            }

            if (keepsakesController != null)
            {
                keepsakesController.ResetAllKeepsakes();
            }

            if (firstCaseGuide != null)
            {
                firstCaseGuide.ResetForNewRun();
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

            // Expediente Nv 2 (Relógio Descalibrado): relógio corre 50% mais devagar com o Manual aberto.
            float clockDelta = (AuditorManualUI.IsManualOpen && HasClockSlowdown)
                ? Time.deltaTime * 0.5f
                : Time.deltaTime;

            _remainingTime = Mathf.Max(0f, _remainingTime - clockDelta);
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

            // Reinicia métricas do expediente (mantém saldo, upgrades e lucidez; zera erros diários nas 5 Lâmpadas!)
            _soulsSpawnedToday = 0;
            _soulsProcessed = 0;
            _correctVerdicts = 0;
            _wrongVerdicts = 0;
            _earnedCredits = 0;
            _dayStartingCredits = _totalCredits;
            _dayLegalCredits = 0;
            _dayStreakBonusCredits = 0;
            _dayBribeCredits = 0;
            _dayErrors = 0;
            _dayFinesTotal = 0;
            _bestStreakToday = 0;

            // Reinicia relógio do expediente (08:00 -> 18:00; 135s base ou 150s com Café da Repartição)
            _remainingTime = EffectiveShiftDurationSeconds;
            _isShiftTimeExpired = false;
            _isShiftActive = true;
            _isPausedByModal = true;

            if (soulGenerator != null)
            {
                soulGenerator.ResetDayHistory();
            }

            PopulateMandatoryStoryCasesForDay(_currentDay);
            ConfigureDayToolUnlocks(_currentDay, soulNumberInDay: 1);
            ApplyAllUpgradesToMechanics(refillInkNow: Act1UpgradeCatalog.GetDayConfig(_currentDay).UnlockInk);

            if (weighingScale != null)
            {
                weighingScale.ResetScale();
            }

            if (revealingInk != null)
            {
                revealingInk.UnequipTool();
            }

            if (subtitleUI != null)
            {
                subtitleUI.ClearSubtitle();
            }

            if (dayDirectiveMemo != null)
            {
                dayDirectiveMemo.SetDay(_currentDay);
            }

            if (errorLampsHUD != null)
            {
                errorLampsHUD.ResetForNewDay();
                errorLampsHUD.SetStreak(_currentStreak, 0);
            }

            if (microEventController != null)
            {
                microEventController.ResetForNewDay(_currentDay);
            }

            if (alignmentController != null)
            {
                alignmentController.ApplyAtmosphereAndSpeed(subtitleUI);
            }

            if (_currentDay > 1 && firstCaseGuide != null)
            {
                firstCaseGuide.DisableGuidePermanently();
            }

            if (shiftClock != null)
            {
                shiftClock.SetExternalTimerPaused(true);
            }

            UpdateClockVisuals();
            UpdateStatusBanner($"DIA {_currentDay}/{MaxAct1Days}\nBRIEFING — INSPETOR KAEL");
            OnDayStarted?.Invoke(_currentDay);

            Debug.Log($"{Act1LogPrefix} === INÍCIO DO DIA {_currentDay}/{MaxAct1Days} (Duração: {EffectiveShiftDurationSeconds:0}s, Saldo: {_totalCredits} CR, Glosas: 0/5, Obrigatórios: {_pendingMandatoryStoryCases.Count}) ===");

            _dayStartCoroutine = StartCoroutine(StartDayWithBriefingRoutine());
        }

        private IEnumerator StartDayWithBriefingRoutine()
        {
            SetState(DeskState.LoadingCase);

            if (kaelBriefing != null)
            {
                AlignmentStance stance = alignmentController != null ? alignmentController.CurrentStance : AlignmentStance.Neutro;
                yield return kaelBriefing.ShowDayBriefingAndWaitRoutine(_currentDay, _totalCredits, _campaignErrorsTotal, stance);
            }

            AudioManager.Instance?.PlayShiftBell();
            _isPausedByModal = false;
            _dayStartCoroutine = null;

            if (Act1UpgradeCatalog.GetDayConfig(_currentDay).ActivateSpecialDirective && _currentDay == 4 && subtitleUI != null)
            {
                subtitleUI.ShowSubtitle(
                    DialogueSubtitleUI.SpeakerKael,
                    "PORTARIA 07-D ATIVA: Interfone liberado e adendo especial de 1968 incluído no Manual [M].",
                    5.5f);
            }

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

            // Impacto de sanidade em depoimentos pesados (Cabine Nv 1 = -30%, Botão da Zulmira = -15%)
            if (completedCase.karmicWeight == KarmicWeightType.HeavyGuilt ||
                completedCase.hasRedactedText ||
                _currentDay >= 4)
            {
                float sanityDrop = HasStabilizedLamp ? 8.4f : 12.0f;
                if (keepsakesController != null)
                {
                    sanityDrop *= keepsakesController.SanityLossMultiplier;
                }
                _sanityPercent = Mathf.Max(10f, _sanityPercent - sanityDrop);
            }

            float effectiveTransitionDelay = HasLubricatedPiston
                ? betweenSoulsTransitionDelay * 0.5f
                : betweenSoulsTransitionDelay;

            _soulsProcessed++;
            _campaignSoulsProcessed++;

            if (_currentDay == 1 && _soulsProcessed >= 1 && firstCaseGuide != null)
            {
                firstCaseGuide.DisableGuidePermanently();
            }

            if (fulfilledBribe)
            {
                // Acordo cumprido: +35 CR, limpa até 1 glosa do dia, sem multa, sobe Conformidade Corporativa
                _correctVerdicts++;
                _campaignCorrectVerdicts++;
                _correctVerdictsCount++;
                _currentStreak++;
                _bestStreakToday = Mathf.Max(_bestStreakToday, _currentStreak);

                _earnedCredits += BribeRewardCredits;
                _dayBribeCredits += BribeRewardCredits;
                _totalCredits += BribeRewardCredits;
                _bribesAcceptedCount++;

                if (alignmentController != null)
                {
                    alignmentController.RecordChoice(lucidityDelta: 0, corporateDelta: 2, subtitleUI);
                    if (alignmentController.LucidityScore > 0)
                    {
                        alignmentController.SetScores(alignmentController.LucidityScore - 1, alignmentController.CorporateScore, subtitleUI);
                    }
                }

                if (_dayErrors > 0)
                {
                    _dayErrors = Mathf.Max(0, _dayErrors - 1);
                    if (errorLampsHUD != null)
                    {
                        errorLampsHUD.SetErrorCountImmediate(_dayErrors);
                    }
                }

                if (errorLampsHUD != null)
                {
                    errorLampsHUD.SetStreak(_currentStreak, 0);
                }

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Suborno cumprido para '{completedCase.soulName}': " +
                    $"+{BribeRewardCredits} CR | Glosas hoje: {_dayErrors}/5 | Subornos aceitos: {_bribesAcceptedCount}.");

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
                        $"Excelente escolha, Auditor 404. +{BribeRewardCredits} CR depositados e ficha protegida de glosa.");
                }
            }
            else if (betrayedBribe)
            {
                // Traiu o suborno aceito (carimbou Expurgo): não ganha +25 CR
                int betrayedFine = 0;
                if (isCorrect)
                {
                    AwardLegalVerdictCreditsAndStreak(completedCase);
                }
                else
                {
                    betrayedFine = RegisterDailyGlosaError();
                }

                alignmentController?.RecordChoice(lucidityDelta: 1, corporateDelta: 0, subtitleUI);

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Acordo traído com Expurgo para '{completedCase.soulName}'. " +
                    "Bônus clandestino cancelado.");

                InvokeCaseCompleted(completedCase, submittedVerdict, isCorrect);

                if (!isCorrect && kaelBriefing != null)
                {
                    yield return kaelBriefing.ShowGlosaNoticeAndWaitRoutine(
                        completedCase,
                        submittedVerdict,
                        _dayErrors,
                        betrayedFine,
                        _totalCredits);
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
                (int baseReward, int streakBonus) = AwardLegalVerdictCreditsAndStreak(completedCase);
                ProcessAlignmentAndKeepsakeOutcome(completedCase, submittedVerdict, isCorrect: true);

                Debug.Log(
                    $"{Act1LogPrefix} [Dia {_currentDay}] Alma #{_soulsProcessed} despachada: '{completedCase.soulName}' | " +
                    $"Veredito: {submittedVerdict} (CORRETO +{baseReward} CR, Ritmo x{_currentStreak}: +{streakBonus} CR) | Saldo: {_totalCredits} CR");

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
                        yield return new WaitForSeconds(effectiveTransitionDelay);
                    }
                }
                else
                {
                    yield return new WaitForSeconds(effectiveTransitionDelay);
                }
            }
            else
            {
                int fine = RegisterDailyGlosaError();
                ProcessAlignmentAndKeepsakeOutcome(completedCase, submittedVerdict, isCorrect: false);

                Debug.LogWarning(
                    $"{Act1LogPrefix} [Dia {_currentDay}] GLOSA #{_dayErrors} (-{fine} CR) em '{completedCase.soulName}' | " +
                    $"Submetido: {submittedVerdict} | Esperado: {completedCase.expectedVerdict} | Saldo: {_totalCredits} CR");

                InvokeCaseCompleted(completedCase, submittedVerdict, false);

                if (kaelBriefing != null)
                {
                    yield return kaelBriefing.ShowGlosaNoticeAndWaitRoutine(
                        completedCase,
                        submittedVerdict,
                        _dayErrors,
                        fine,
                        _totalCredits);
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
                        yield return new WaitForSeconds(effectiveTransitionDelay);
                    }
                }
                else
                {
                    yield return new WaitForSeconds(effectiveTransitionDelay);
                }
            }

            _isPausedByModal = false;
            _dispatchCoroutine = null;

            // Libera o estado de transição antes de chamar o próximo caso
            SetState(DeskState.Idle);
            AdvanceToNextCase();
        }

        private (int baseReward, int streakBonus) AwardLegalVerdictCreditsAndStreak(SoulCaseData completedCase)
        {
            _correctVerdicts++;
            _campaignCorrectVerdicts++;
            _correctVerdictsCount++;
            _currentStreak++;
            _bestStreakToday = Mathf.Max(_bestStreakToday, _currentStreak);

            int baseReward = completedCase.baseRewardCredits >= LegalVerdictRewardCredits
                ? completedCase.baseRewardCredits
                : LegalVerdictRewardCredits;

            if (alignmentController != null && alignmentController.CurrentStance == AlignmentStance.Corporativo)
            {
                baseReward += 5; // Bônus de Eficiência Corporativa
            }

            int streakBonus = 0;
            if (_currentStreak >= Act1UpgradeCatalog.StreakThreshold)
            {
                streakBonus = Act1UpgradeCatalog.BaseStreakBonusCredits +
                              (HasFastDryPad ? Act1UpgradeCatalog.FastDryPadExtraStreakBonusCredits : 0);
            }

            int totalGain = baseReward + streakBonus;
            _dayLegalCredits += baseReward;
            _dayStreakBonusCredits += streakBonus;
            _earnedCredits += totalGain;
            _totalCredits += totalGain;

            if (errorLampsHUD != null)
            {
                errorLampsHUD.SetStreak(_currentStreak, streakBonus);
            }

            if (CurrentCase != null)
            {
                UpdateStatusBanner(BuildQuotaBannerText(CurrentCase));
            }

            return (baseReward, streakBonus);
        }

        private int RegisterDailyGlosaError()
        {
            _wrongVerdicts++;
            _campaignWrongVerdicts++;
            _dayErrors++;
            _campaignErrorsTotal++;
            _currentStreak = 0;

            int fine = Act1UpgradeCatalog.GetProgressiveFineForError(_dayErrors);
            _dayFinesTotal += fine;
            _campaignTotalFines += fine;
            _totalCredits -= fine;

            if (errorLampsHUD != null)
            {
                errorLampsHUD.SetStreak(0, 0);
                errorLampsHUD.RegisterError(_dayErrors, fine);
            }

            if (CurrentCase != null)
            {
                UpdateStatusBanner(BuildQuotaBannerText(CurrentCase));
            }

            return fine;
        }

        private void ProcessAlignmentAndKeepsakeOutcome(SoulCaseData completedCase, VerdictType submittedVerdict, bool isCorrect)
        {
            if (completedCase == null)
            {
                return;
            }

            if (IsStoryCaseMatch(completedCase, day1Case1_Zulmira, "Zulmira Tavares"))
            {
                if (isCorrect)
                {
                    alignmentController?.RecordChoice(lucidityDelta: 1, corporateDelta: 0, subtitleUI);
                    keepsakesController?.UnlockKeepsake(KeepsakeId.ZulmiraButton);
                }
                else
                {
                    alignmentController?.RecordChoice(lucidityDelta: 0, corporateDelta: 2, subtitleUI);
                }
                return;
            }

            if (IsStoryCaseMatch(completedCase, day1Case2_Valdir, "Valdir Nogueira"))
            {
                if (isCorrect)
                {
                    alignmentController?.RecordChoice(lucidityDelta: 1, corporateDelta: 0, subtitleUI);
                    keepsakesController?.UnlockKeepsake(KeepsakeId.ValdirHand);
                }
                else
                {
                    alignmentController?.RecordChoice(lucidityDelta: 0, corporateDelta: 2, subtitleUI);
                }
                return;
            }

            if (IsStoryCaseMatch(completedCase, day2Case1_Artur, "Artur Mendonça"))
            {
                alignmentController?.RecordChoice(
                    lucidityDelta: isCorrect ? 1 : 0,
                    corporateDelta: isCorrect ? 0 : 2,
                    subtitleUI);
                return;
            }

            if (IsStoryCaseMatch(completedCase, day2CaseMid_Otavio, "Otávio Magalhães"))
            {
                // Recusou o suborno e aplicou Expurgo
                if (submittedVerdict == VerdictType.Expurgo)
                {
                    alignmentController?.RecordChoice(lucidityDelta: 2, corporateDelta: 0, subtitleUI);
                }
                else
                {
                    alignmentController?.RecordChoice(lucidityDelta: 0, corporateDelta: 2, subtitleUI);
                }
                return;
            }

            if (IsStoryCaseMatch(completedCase, day3Case2_Clara, "Clara Mendes"))
            {
                if (isCorrect)
                {
                    alignmentController?.RecordChoice(lucidityDelta: 1, corporateDelta: 0, subtitleUI);
                    keepsakesController?.UnlockKeepsake(KeepsakeId.ClaraKeychain);
                }
                else
                {
                    alignmentController?.RecordChoice(lucidityDelta: 0, corporateDelta: 2, subtitleUI);
                }
                return;
            }

            if (IsHelenaCase(completedCase))
            {
                if (isCorrect)
                {
                    alignmentController?.RecordChoice(lucidityDelta: 2, corporateDelta: 0, subtitleUI);
                }
                else
                {
                    alignmentController?.RecordChoice(lucidityDelta: 0, corporateDelta: 2, subtitleUI);
                }
                return;
            }

            // Casos procedurais do catálogo
            if (isCorrect)
            {
                bool mercyOrDd013 = completedCase.expectedVerdict == VerdictType.Repouso &&
                                    (completedCase.karmicWeight == KarmicWeightType.HeavyGuilt || completedCase.hasRedactedText);
                if (mercyOrDd013)
                {
                    alignmentController?.RecordChoice(lucidityDelta: 1, corporateDelta: 0, subtitleUI);
                }
                else if (completedCase.expectedVerdict == VerdictType.Expurgo)
                {
                    alignmentController?.RecordChoice(lucidityDelta: 0, corporateDelta: 1, subtitleUI);
                }
            }
        }

        private static bool IsStoryCaseMatch(SoulCaseData candidate, SoulCaseData referenceAsset, string nameFragment)
        {
            if (candidate == null) return false;
            if (referenceAsset != null && candidate == referenceAsset) return true;
            return !string.IsNullOrWhiteSpace(candidate.soulName) &&
                   candidate.soulName.IndexOf(nameFragment, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Reinicia o dia atual restaurando o snapshot salvo no início do expediente corrente.
        /// </summary>
        public void RestartCurrentDay(bool fromGameOver)
        {
            Time.timeScale = 1f;
            StopAllShiftCoroutines();

            if (_hasDayStartSnapshot)
            {
                _totalCredits = fromGameOver
                    ? Mathf.Max(0, _dayStartSnapshot.totalCredits)
                    : _dayStartSnapshot.totalCredits;
                _lucidityLevel = _dayStartSnapshot.lucidityLevel;
                _bribesAcceptedCount = _dayStartSnapshot.bribesAcceptedCount;
                _campaignSoulsProcessed = _dayStartSnapshot.campaignSoulsProcessed;
                _campaignCorrectVerdicts = _dayStartSnapshot.campaignCorrectVerdicts;
                _campaignWrongVerdicts = _dayStartSnapshot.campaignWrongVerdicts;
                _campaignTotalFines = _dayStartSnapshot.campaignTotalFines;
                _currentStreak = _dayStartSnapshot.currentStreak;
                _sanityPercent = _dayStartSnapshot.sanityPercent;
                if (alignmentController != null)
                {
                    alignmentController.SetScores(_dayStartSnapshot.lucidityScore, _dayStartSnapshot.corporateScore, subtitleUI);
                }
                if (keepsakesController != null)
                {
                    keepsakesController.RestoreUnlockMask(_dayStartSnapshot.keepsakesMask);
                }
                _upgradeLevels[(int)UpgradeLineId.Expediente] = _dayStartSnapshot.upgradeExpediente;
                _upgradeLevels[(int)UpgradeLineId.DespachoCarimbos] = _dayStartSnapshot.upgradeDespacho;
                _upgradeLevels[(int)UpgradeLineId.BalancaPesar] = _dayStartSnapshot.upgradeBalanca;
                _upgradeLevels[(int)UpgradeLineId.TintaReveladora] = _dayStartSnapshot.upgradeTinta;
                _upgradeLevels[(int)UpgradeLineId.CabineSanidade] = _dayStartSnapshot.upgradeCabine;
                _helenaTruthRevealed = _dayStartSnapshot.helenaTruthRevealed;
                _hasHelenaVerdict = _dayStartSnapshot.hasHelenaVerdict;
                _helenaVerdict = _dayStartSnapshot.helenaVerdict;

                ApplyAllUpgradesToMechanics(refillInkNow: true);
                StartDayInternal(_dayStartSnapshot.dayNumber, captureSnapshot: false);
            }
            else
            {
                if (fromGameOver)
                {
                    _totalCredits = Mathf.Max(0, _totalCredits);
                }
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
            _totalCredits = -20;
            TriggerGameOver("Demissão por insolvência acionada manualmente via ContextMenu de Debug.", isInsolvency: true);
        }

        private void CaptureDayStartSnapshot(int dayNumber)
        {
            _dayStartSnapshot = new DayStartSnapshot
            {
                dayNumber = dayNumber,
                totalCredits = _totalCredits,
                lucidityLevel = _lucidityLevel,
                bribesAcceptedCount = _bribesAcceptedCount,
                campaignSoulsProcessed = _campaignSoulsProcessed,
                campaignCorrectVerdicts = _campaignCorrectVerdicts,
                campaignWrongVerdicts = _campaignWrongVerdicts,
                campaignTotalFines = _campaignTotalFines,
                currentStreak = _currentStreak,
                sanityPercent = _sanityPercent,
                lucidityScore = alignmentController != null ? alignmentController.LucidityScore : 0,
                corporateScore = alignmentController != null ? alignmentController.CorporateScore : 0,
                keepsakesMask = keepsakesController != null ? keepsakesController.GetUnlockMask() : 0,
                upgradeExpediente = _upgradeLevels[(int)UpgradeLineId.Expediente],
                upgradeDespacho = _upgradeLevels[(int)UpgradeLineId.DespachoCarimbos],
                upgradeBalanca = _upgradeLevels[(int)UpgradeLineId.BalancaPesar],
                upgradeTinta = _upgradeLevels[(int)UpgradeLineId.TintaReveladora],
                upgradeCabine = _upgradeLevels[(int)UpgradeLineId.CabineSanidade],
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

        private void TriggerGameOver(string dismissalReason, bool isInsolvency = true)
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
            UpdateStatusBanner($"DEMISSÃO POR INSOLVÊNCIA — DIA {_currentDay}/{MaxAct1Days}\nSALDO: {_totalCredits} CR");

            EnsureAct1OverlayUIsExist();

            GameOverStats stats = new GameOverStats
            {
                dayReached = _currentDay,
                maxDays = MaxAct1Days,
                totalSoulsProcessed = _campaignSoulsProcessed,
                totalCorrectVerdicts = _campaignCorrectVerdicts,
                currentCredits = _totalCredits,
                dayFinesTotal = _dayFinesTotal,
                dailyTax = DailyMaintenanceTax,
                dayErrors = _dayErrors,
                isInsolvency = isInsolvency,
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
                kaelBriefing.ShowSummaryDismissal(_dayErrors, () => RestartCurrentDay(fromGameOver: true));
            }
        }

        #region Compras Progressivas do Balancete (2 Níveis × 5 Linhas & Lucidez)

        public int GetUpgradeLevel(UpgradeLineId lineId)
        {
            int idx = (int)lineId;
            if (idx < 0 || idx >= _upgradeLevels.Length)
            {
                return 0;
            }

            return _upgradeLevels[idx];
        }

        public bool CanBuyUpgrade(
            UpgradeLineId lineId,
            int completedDay,
            out UpgradeTierDef displayTier,
            out string statusReason)
        {
            int currentLevel = GetUpgradeLevel(lineId);
            if (currentLevel >= 2)
            {
                displayTier = Act1UpgradeCatalog.GetTier(lineId, 2);
                statusReason = "MAX_LEVEL";
                return false;
            }

            int nextLevel = currentLevel + 1;
            displayTier = Act1UpgradeCatalog.GetTier(lineId, nextLevel);

            if (completedDay < displayTier.UnlockAfterCompletedDay)
            {
                statusReason = $"LIBERA NO DIA {displayTier.UnlockAfterCompletedDay + 1}";
                return false;
            }

            if (_totalCredits < displayTier.CostCredits)
            {
                statusReason = "CRÉDITOS INSUFICIENTES";
                return false;
            }

            statusReason = "DISPONÍVEL";
            return true;
        }

        public bool TryBuyUpgrade(UpgradeLineId lineId, int completedDay, out UpgradeTierDef purchasedTier)
        {
            if (!CanBuyUpgrade(lineId, completedDay, out purchasedTier, out _))
            {
                return false;
            }

            _totalCredits -= purchasedTier.CostCredits;
            _upgradeLevels[(int)lineId] = purchasedTier.Level;
            ApplyAllUpgradesToMechanics(refillInkNow: lineId == UpgradeLineId.TintaReveladora && Act1UpgradeCatalog.GetDayConfig(_currentDay).UnlockInk);

            Debug.Log($"{Act1LogPrefix} Upgrade adquirido: [{purchasedTier.LineTitle} Nv {purchasedTier.Level}] {purchasedTier.Name} (-{purchasedTier.CostCredits} CR). Saldo: {_totalCredits} CR.");
            return true;
        }

        public void ApplyAllUpgradesToMechanics(bool refillInkNow = false)
        {
            float slideMult = HasLubricatedPiston ? 0.5f : 1.0f;
            SetSlideSpeedMultiplier(slideMult);

            if (pneumaticLever != null)
            {
                pneumaticLever.SetSpeedMultiplier(slideMult);
            }

            if (weighingScale != null)
            {
                weighingScale.SetCalibratedPivotEnabled(HasCalibratedPivot);
                weighingScale.SetSensitivePansEnabled(HasSensitivePans);
            }

            RedactedArea.IsConcentratedFormulaEnabled = HasConcentratedInk;

            if (revealingInk != null)
            {
                int inkMax = (HasExpandedInkBottle ? 5 : RevealingInkController.MaxInkDrops) +
                             (keepsakesController != null ? keepsakesController.BonusInkCharges : 0);
                revealingInk.SetMaxInkDrops(inkMax, refillInkNow);
            }

            if (shiftClock != null)
            {
                shiftClock.SetSanityLampUpgradeEnabled(HasStabilizedLamp);
            }
        }

        public int GetMaxAllowedLucidityForDay(int completedDay)
        {
            return completedDay <= 1 ? 1 : Act1UpgradeCatalog.MaxLucidityLevel;
        }

        public bool TryBuyLucidityFragment(out string recoveredMemoryText)
        {
            int maxAllowed = GetMaxAllowedLucidityForDay(_currentDay);
            if (_lucidityLevel >= maxAllowed ||
                _lucidityLevel >= Act1UpgradeCatalog.MaxLucidityLevel ||
                _totalCredits < CostLucidityFragment)
            {
                recoveredMemoryText = string.Empty;
                return false;
            }

            _totalCredits -= CostLucidityFragment;
            _lucidityLevel = Mathf.Clamp(_lucidityLevel + 1, 1, Act1UpgradeCatalog.MaxLucidityLevel);
            alignmentController?.RecordChoice(lucidityDelta: 1, corporateDelta: 0, subtitleUI);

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

            float effectiveDuration = EffectiveShiftDurationSeconds;
            float elapsedTime = effectiveDuration - _remainingTime;
            float elapsedRatio = effectiveDuration > 0f ? elapsedTime / effectiveDuration : 1f;
            float remainingRatio = effectiveDuration > 0f ? _remainingTime / effectiveDuration : 0f;

            switch (_currentDay)
            {
                case 1:
                    // Dia 1 (Base): 1ª alma = Zulmira Tavares (onboarding 08:00); demais = catálogo Dia 1
                    if (_soulsSpawnedToday == 0 && TryConsumeMandatoryCase(day1Case1_Zulmira, out SoulCaseData zulmira))
                    {
                        return zulmira;
                    }

                    return GenerateCatalogSoul(_currentDay);

                case 2:
                    // Dia 2 (Balança + Relíquias): 1ª alma = Valdir Nogueira; meio do dia = Artur Mendonça
                    if (_soulsSpawnedToday == 0 && TryConsumeMandatoryCase(day1Case2_Valdir, out SoulCaseData valdir))
                    {
                        return valdir;
                    }

                    bool triggerArtur = elapsedRatio >= 0.42f || _soulsProcessed >= 2;
                    if (triggerArtur && TryConsumeMandatoryCase(day2Case1_Artur, out SoulCaseData artur))
                    {
                        return artur;
                    }

                    return GenerateCatalogSoul(_currentDay);

                case 3:
                    // Dia 3 (Tinta Reveladora): meio do dia = Dr. Otávio Magalhães
                    bool triggerOtavio = elapsedRatio >= 0.35f || _soulsProcessed >= 1;
                    if (triggerOtavio && TryConsumeMandatoryCase(day2CaseMid_Otavio, out SoulCaseData otavio))
                    {
                        return otavio;
                    }

                    return GenerateCatalogSoul(_currentDay);

                case 4:
                    // Dia 4 (Interfone + Portaria 07-D): 2ª alma ou meio do dia = Clara Mendes
                    if ((_soulsSpawnedToday == 1 || elapsedRatio >= 0.35f) &&
                        TryConsumeMandatoryCase(day3Case2_Clara, out SoulCaseData clara))
                    {
                        return clara;
                    }

                    return GenerateCatalogSoul(_currentDay);

                case 5:
                    // Dia 5 (Auditoria Geral 1968): gatilho final = Helena Vasconcellos
                    bool triggerHelena = remainingRatio <= 0.40f || _soulsProcessed >= 2;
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
                    break;

                case 2:
                    AddMandatoryIfValid(day1Case2_Valdir);
                    AddMandatoryIfValid(day2Case1_Artur);
                    break;

                case 3:
                    AddMandatoryIfValid(day2CaseMid_Otavio);
                    break;

                case 4:
                    AddMandatoryIfValid(day3Case2_Clara);
                    break;

                case 5:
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
            Act1DayConfig cfg = Act1UpgradeCatalog.GetDayConfig(day);
            _isIntercomUnlocked = cfg.UnlockIntercom;

            if (weighingScale != null)
            {
                weighingScale.SetLocked(!cfg.UnlockScale, "Balança do Pesar bloqueada — liberação no Dia 2.");
            }

            if (revealingInk != null)
            {
                revealingInk.SetLocked(!cfg.UnlockInk, "Tinta Reveladora bloqueada — liberação no Dia 3.");
            }

            if (auditorManual != null)
            {
                auditorManual.SetCurrentDay(day);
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

            float effectiveDuration = EffectiveShiftDurationSeconds;
            float progress = effectiveDuration > 0f
                ? Mathf.Clamp01(1f - (_remainingTime / effectiveDuration))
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
                string ritmoTag = _currentStreak >= Act1UpgradeCatalog.StreakThreshold
                    ? $"  |  <color=#D4AF37>RITMO x{_currentStreak}</color>"
                    : string.Empty;
                statusTag = $"SALDO: {_totalCredits} CR  |  GLOSAS: {_dayErrors}/5{ritmoTag}";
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

            // Fechamento contábil com Taxa Diária de Permanência fixa (-20 CR)
            _totalCredits -= DailyMaintenanceTax;
            bool isInsolvent = _totalCredits < 0;

            if (isInsolvent)
            {
                string reason =
                    $"Insolvência no fechamento do Dia {_currentDay}/{MaxAct1Days}: " +
                    $"após multas de glosa (-{_dayFinesTotal} CR) e Taxa Diária (-{DailyMaintenanceTax} CR), " +
                    $"seu saldo fechou em {_totalCredits} CR.";
                TriggerGameOver(reason, isInsolvency: true);
                _transitionCoroutine = null;
                yield break;
            }

            DayShiftMetrics metrics = new DayShiftMetrics
            {
                dayNumber = _currentDay,
                soulsProcessed = _soulsProcessed,
                correctVerdicts = _correctVerdicts,
                wrongVerdicts = _wrongVerdicts,
                earnedCredits = _earnedCredits,
                finesDeducted = _dayFinesTotal,
                streakBonusCredits = _dayStreakBonusCredits,
                bestStreak = _bestStreakToday,
                sanityPercent = _sanityPercent,
                kaelStrikes = _dayErrors
            };

            Debug.Log(
                $"{Act1LogPrefix} === DIA {_currentDay}/{MaxAct1Days} CONCLUÍDO === " +
                $"Processadas: {metrics.soulsProcessed} | Corretas: {metrics.correctVerdicts} | " +
                $"Glosas: {_dayErrors} (-{_dayFinesTotal} CR) | Taxa: -{DailyMaintenanceTax} CR | Saldo final: {_totalCredits} CR");

            EndOfDayLedgerSummary summary = new EndOfDayLedgerSummary
            {
                dayNumber = _currentDay,
                maxDays = MaxAct1Days,
                previousBalance = _dayStartingCredits,
                soulsProcessed = _soulsProcessed,
                correctVerdicts = _correctVerdicts,
                wrongVerdicts = _wrongVerdicts,
                legalCreditsEarned = _dayLegalCredits,
                streakBonusEarned = _dayStreakBonusCredits,
                bribeCreditsEarned = _dayBribeCredits,
                finesDeducted = _dayFinesTotal,
                maintenanceTax = DailyMaintenanceTax,
                wasTaxDefaulted = false,
                currentBalance = _totalCredits,
                dayErrors = _dayErrors,
                bestStreak = _bestStreakToday,
                sanityPercent = _sanityPercent,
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
                int completedDay = _currentDay;
                int nextDay = _currentDay + 1;
                if (narrativeBeats != null)
                {
                    StartCoroutine(AdvanceDayWithInterludeRoutine(completedDay, nextDay));
                }
                else
                {
                    StartDay(nextDay);
                }
                return;
            }

            ShowAct1EndingScreen();
        }

        private IEnumerator AdvanceDayWithInterludeRoutine(int completedDay, int nextDay)
        {
            yield return narrativeBeats.ShowTransitionInterludeIfNeededRoutine(completedDay, nextDay);
            StartDay(nextDay);
        }

        private Act1EndingType EvaluateAct1Ending()
        {
            AlignmentStance stance = alignmentController != null ? alignmentController.CurrentStance : AlignmentStance.Neutro;
            bool helenaRepouso = _hasHelenaVerdict && _helenaVerdict == VerdictType.Repouso;
            bool truthOrLucidity = _helenaTruthRevealed || _lucidityLevel >= 1;

            if (stance == AlignmentStance.Lucido)
            {
                return Act1EndingType.SaltoLivre;
            }

            if (stance == AlignmentStance.Corporativo)
            {
                return _bribesAcceptedCount >= 2 ? Act1EndingType.SocioDoAbismo : Act1EndingType.EngrenagemPerfeita;
            }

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
            ShowAct1EndingScreen(EvaluateAct1Ending());
        }

        private void ShowAct1EndingScreen(Act1EndingType ending)
        {
            EnsureAct1OverlayUIsExist();

            Act1EndingStats stats = new Act1EndingStats
            {
                endingType = ending,
                daysCompleted = _currentDay,
                maxDays = MaxAct1Days,
                totalSoulsProcessed = _campaignSoulsProcessed,
                totalCorrectVerdicts = _campaignCorrectVerdicts,
                totalWrongVerdicts = _campaignWrongVerdicts,
                totalFinesPaid = _campaignTotalFines,
                finalCredits = _totalCredits,
                lucidityLevel = _lucidityLevel,
                bribesAcceptedCount = _bribesAcceptedCount,
                dominantStyleLabel = CurrentStanceLabel,
                keepsakesCollected = KeepsakesCount
            };

            Debug.Log(
                $"{Act1LogPrefix} === DESFECHO DO ATO I: {ending} === " +
                $"Dias: {_currentDay}/{MaxAct1Days} | Almas: {_campaignSoulsProcessed} | Acertos: {_campaignCorrectVerdicts} | " +
                $"Postura: {CurrentStanceLabel} | Lembranças: {KeepsakesCount}/3 | Lucidez: {_lucidityLevel}");

            if (endingScreenUI != null)
            {
                endingScreenUI.ShowEnding(stats, RestartCampaignDirectly, ReturnToMainMenu);
            }
            else
            {
                ReturnToMainMenu();
            }
        }

        #region API do Modo Mostra (Ctrl + Shift + D)

        public void ShowcaseJumpToDay(int targetDay)
        {
            Time.timeScale = 1f;
            int clamped = Mathf.Clamp(targetDay, 1, MaxAct1Days);

            if (mainMenuUI != null) mainMenuUI.HideAll();
            if (pauseMenuUI != null) pauseMenuUI.ForceClosePause();
            if (gameOverUI != null) gameOverUI.HideGameOver();
            if (endingScreenUI != null) endingScreenUI.HideEnding();
            if (endOfDayLedger != null) endOfDayLedger.HideLedger();
            if (kaelBriefing != null) kaelBriefing.CloseModal();
            if (narrativeBeats != null) narrativeBeats.HideImmediate();

            if (clamped > 1 && firstCaseGuide != null)
            {
                firstCaseGuide.DisableGuidePermanently();
            }

            StartDayInternal(clamped, captureSnapshot: true);
        }

        public void ShowcaseAddCredits(int delta)
        {
            _totalCredits += delta;
            if (CurrentCase != null)
            {
                UpdateStatusBanner(BuildQuotaBannerText(CurrentCase));
            }
            if (endOfDayLedger != null)
            {
                endOfDayLedger.RefreshIfOpen();
            }
        }

        public void ShowcaseForceAlignment(AlignmentStance stance)
        {
            ResolveAct1Dependencies();
            EnsureAct1OverlayUIsExist();
            alignmentController?.ForceStance(stance, subtitleUI);
        }

        public void ShowcaseTriggerEnding(int endingKind)
        {
            Time.timeScale = 1f;
            StopAllShiftCoroutines();
            if (mainMenuUI != null) mainMenuUI.HideAll();
            if (pauseMenuUI != null) pauseMenuUI.ForceClosePause();
            if (endOfDayLedger != null) endOfDayLedger.HideLedger();
            if (kaelBriefing != null) kaelBriefing.CloseModal();
            if (narrativeBeats != null) narrativeBeats.HideImmediate();

            if (endingKind == 2)
            {
                _totalCredits = -DailyMaintenanceTax;
                TriggerGameOver(
                    "Demonstração do Final Ruim (Insolvência): saldo insuficiente após Taxa Diária de -20 CR.",
                    isInsolvency: true);
                return;
            }

            Act1EndingType targetEnding = endingKind == 0
                ? Act1EndingType.SaltoLivre
                : Act1EndingType.EngrenagemPerfeita;

            if (endingKind == 0)
            {
                alignmentController?.ForceStance(AlignmentStance.Lucido, subtitleUI);
            }
            else
            {
                alignmentController?.ForceStance(AlignmentStance.Corporativo, subtitleUI);
            }

            ShowAct1EndingScreen(targetEnding);
        }

        #endregion

        private void HandleRelicWeighedForCounterweight(KarmicWeightType weight, DraggableDocument relic)
        {
            if (HasSensitivePans)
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

            if (errorLampsHUD == null)
            {
                errorLampsHUD = FindFirstObjectByType<ErrorLampsHUD>();
                if (errorLampsHUD == null)
                {
                    GameObject lampsObj = new GameObject("UI_ErrorLampsHUD");
                    errorLampsHUD = lampsObj.AddComponent<ErrorLampsHUD>();
                }
            }

            if (narrativeBeats == null)
            {
                narrativeBeats = FindFirstObjectByType<Act1NarrativeBeatsController>();
                if (narrativeBeats == null)
                {
                    GameObject loreObj = new GameObject("UI_LoreInterlude");
                    narrativeBeats = loreObj.AddComponent<Act1NarrativeBeatsController>();
                }
            }

            if (alignmentController == null)
            {
                alignmentController = FindFirstObjectByType<AlignmentGameplayController>();
                if (alignmentController == null)
                {
                    GameObject alignObj = new GameObject("Act1_AlignmentSystem");
                    alignmentController = alignObj.AddComponent<AlignmentGameplayController>();
                }
            }

            if (keepsakesController == null)
            {
                keepsakesController = FindFirstObjectByType<DeskKeepsakesController>();
                if (keepsakesController == null)
                {
                    GameObject ksObj = new GameObject("Desk_KeepsakesRow");
                    keepsakesController = ksObj.AddComponent<DeskKeepsakesController>();
                }
            }

            if (microEventController == null)
            {
                microEventController = FindFirstObjectByType<ShiftMicroEventController>();
                if (microEventController == null)
                {
                    GameObject evtObj = new GameObject("Act1_MicroEvents");
                    microEventController = evtObj.AddComponent<ShiftMicroEventController>();
                }
            }

            if (firstCaseGuide == null)
            {
                firstCaseGuide = FindFirstObjectByType<FirstCaseGuideController>();
                if (firstCaseGuide == null)
                {
                    GameObject guideObj = new GameObject("UI_FirstCaseGuide");
                    firstCaseGuide = guideObj.AddComponent<FirstCaseGuideController>();
                }
            }

            if (showcaseOverlay == null)
            {
                showcaseOverlay = FindFirstObjectByType<ShowcaseDebugOverlay>();
                if (showcaseOverlay == null)
                {
                    GameObject scObj = new GameObject("UI_ShowcaseDebugOverlay");
                    showcaseOverlay = scObj.AddComponent<ShowcaseDebugOverlay>();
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

            OnCaseLoaded -= HandleCaseLoadedForAlignment;
            OnCaseLoaded += HandleCaseLoadedForAlignment;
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
            OnCaseLoaded -= HandleCaseLoadedForAlignment;
        }

        private void HandleCaseLoadedForAlignment(SoulCaseData caseData, int caseIndex)
        {
            alignmentController?.EvaluateAuditorInstinctOnCaseLoaded(caseData, this, subtitleUI);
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

            if (errorLampsHUD == null)
            {
                errorLampsHUD = FindFirstObjectByType<ErrorLampsHUD>();
            }

            if (pneumaticLever == null)
            {
                pneumaticLever = FindFirstObjectByType<PneumaticLeverController>();
            }

            if (narrativeBeats == null)
            {
                narrativeBeats = FindFirstObjectByType<Act1NarrativeBeatsController>();
            }

            if (alignmentController == null)
            {
                alignmentController = FindFirstObjectByType<AlignmentGameplayController>();
            }

            if (keepsakesController == null)
            {
                keepsakesController = FindFirstObjectByType<DeskKeepsakesController>();
            }

            if (microEventController == null)
            {
                microEventController = FindFirstObjectByType<ShiftMicroEventController>();
            }

            if (firstCaseGuide == null)
            {
                firstCaseGuide = FindFirstObjectByType<FirstCaseGuideController>();
            }

            if (showcaseOverlay == null)
            {
                showcaseOverlay = FindFirstObjectByType<ShowcaseDebugOverlay>();
            }
        }
    }
}
