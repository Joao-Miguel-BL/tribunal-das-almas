using System;
using System.Collections;
using TMPro;
using TribunalDasAlmas.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Controla os painéis modais do Inspetor Kael (Conformidade 07-K):
    /// 1. Briefings diários pré-scriptados antes da 1ª alma de cada dia (reativos a kaelStrikes).
    /// 2. Cartão imediato de Auto de Infração em Carmim (#9E2A2B) ao despachar veredito incorreto.
    /// 3. Tela de Demissão Sumária ao atingir 3 advertências.
    /// </summary>
    public class KaelBriefingController : MonoBehaviour
    {
        private static readonly Color ColorBackdrop = new Color(0.04f, 0.05f, 0.07f, 0.90f);
        private static readonly Color ColorDarkPanel = new Color32(0x1C, 0x20, 0x26, 0xFF);     // #1C2026
        private static readonly Color ColorSteelFrame = new Color32(0x34, 0x3C, 0x47, 0xFF);    // #343C47
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);       // #9E2A2B
        private static readonly Color ColorButtonOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);   // #4A5448
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);    // #DFD5C0
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);          // #D4AF37

        [Header("Referências (Opcional)")]
        [SerializeField] private TMP_FontAsset customFontAsset;
        [SerializeField] private Sprite kaelPortraitSprite;

        private Canvas _canvas;
        private GameObject _modalRoot;
        private Image _frameBorderImage;
        private Image _headerBarImage;
        private Image _portraitFrameImage;
        private Image _infractionVignetteImage;
        private TextMeshProUGUI _headerTitleText;
        private TextMeshProUGUI _subtitleTagText;
        private TextMeshProUGUI _bodyText;
        private Image _actionButtonImage;
        private TextMeshProUGUI _actionButtonText;
        private Button _actionButton;

        private Coroutine _vignetteFlashCoroutine;
        private bool _isModalOpen;
        private bool _awaitingConfirmation;
        private Action _pendingRestartAction;

        public static bool IsAnyModalOpen { get; private set; }
        public bool IsModalOpen => _isModalOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsAnyModalOpen = false;
        }

        private void Awake()
        {
            BuildKaelCanvas();
            CloseModal();
        }

        private void OnDisable()
        {
            CloseModal();
        }

        private void OnDestroy()
        {
            if (_isModalOpen)
            {
                IsAnyModalOpen = false;
            }
        }

        /// <summary>
        /// Exibe o briefing diário do Inspetor Kael (Dias 1 a 5) e bloqueia o fluxo até o jogador clicar em
        /// "CIENTE / INICIAR EXPEDIENTE".
        /// </summary>
        public IEnumerator ShowDayBriefingAndWaitRoutine(
            int dayNumber,
            int currentCredits,
            int totalCampaignErrors,
            AlignmentStance stance = AlignmentStance.Neutro)
        {
            BuildKaelCanvas();
            EnsureEventSystem();

            Act1DayConfig dayCfg = Act1UpgradeCatalog.GetDayConfig(dayNumber);
            string header = $"INSPETOR KAEL — CONFORMIDADE 07-K  |  DIA {dayNumber}/{Act1UpgradeCatalog.MaxAct1Days}";
            string subtag = $"PAUTA: {dayCfg.Title}  |  SALDO ATUAL: {currentCredits} CR";
            string body = BuildDayBriefingText(dayNumber, currentCredits, totalCampaignErrors, stance);

            ConfigureModalStyle(isInfraction: false);
            _headerTitleText.text = header;
            _subtitleTagText.text = subtag;
            _bodyText.text = body;
            _actionButtonText.text = "CIENTE / INICIAR EXPEDIENTE";
            _pendingRestartAction = null;

            yield return WaitForButtonConfirmationRoutine();
        }

        /// <summary>
        /// Exibe o aviso imediato de Glosa Progressiva ao despachar veredito incorreto,
        /// mostrando o valor exato da multa (0 / -5 / -10 / -20 / -30 CR) sem demissão instantânea.
        /// </summary>
        public IEnumerator ShowGlosaNoticeAndWaitRoutine(
            SoulCaseData caseData,
            VerdictType submittedVerdict,
            int dailyErrorNumber,
            int fineCredits,
            int remainingBalance)
        {
            BuildKaelCanvas();
            EnsureEventSystem();

            string soulName = caseData != null ? caseData.soulName : "Alma Não Identificada";
            string expectedLabel = FormatVerdictName(caseData != null ? caseData.expectedVerdict : VerdictType.Reencarnacao);
            string submittedLabel = FormatVerdictName(submittedVerdict);
            string reason = BuildObjectiveInfractionReason(caseData);

            bool isWarningOnly = fineCredits <= 0;
            ConfigureModalStyle(isInfraction: !isWarningOnly);
            _headerTitleText.text = isWarningOnly
                ? $"GLOSA #{dailyErrorNumber} — ADVERTÊNCIA OFICIAL (0 CR)"
                : $"GLOSA #{dailyErrorNumber} — MULTA DE -{fineCredits} CR";
            _subtitleTagText.text = "ASSINADO: INSPETOR KAEL — CONFORMIDADE 07-K";
            _bodyText.text =
                $"<b>Alma Julgada:</b> {soulName}\n" +
                $"<b>Seu Carimbo:</b> {submittedLabel}   |   <b>Veredito Correto:</b> <color=#D4AF37>{expectedLabel}</color>\n\n" +
                $"<b>Parecer da Auditoria:</b> {reason}\n\n" +
                (isWarningOnly
                    ? "<b>Penalidade:</b> Primeira glosa do turno — <color=#D4AF37>0 CR</color>. Próximos erros hoje custarão -5, -10, -20 e -30 CR.\n"
                    : $"<b>Multa Debita-se Já:</b> <color=#FF9E9E>-{fineCredits} CR</color>   |   <b>Saldo Atual:</b> {remainingBalance} CR\n") +
                $"<i>Lembrete: ao fim do turno a Diretoria cobra a Taxa Diária fixa de {Act1UpgradeCatalog.DailyPermanenceTaxCredits} CR. Saldo negativo = Demissão.</i>";
            _actionButtonText.text = "CIENTE";
            _pendingRestartAction = null;

            AudioManager.Instance?.PlayKaelInfraction();
            TriggerInfractionVignetteFlash();
            yield return WaitForButtonConfirmationRoutine();
        }

        /// <summary>
        /// Wrapper retrocompatível para chamadas legadas de Auto de Infração.
        /// </summary>
        public IEnumerator ShowInfractionNoticeAndWaitRoutine(
            SoulCaseData caseData,
            VerdictType submittedVerdict,
            int currentErrors,
            int ignoredMax = 5)
        {
            int fine = Act1UpgradeCatalog.GetProgressiveFineForError(currentErrors);
            yield return ShowGlosaNoticeAndWaitRoutine(caseData, submittedVerdict, currentErrors, fine, 0);
        }

        /// <summary>
        /// Exibe Auto de Infração imediato por inadimplência da taxa diária de manutenção (15 CR),
        /// aguardando clique em "CIENTE".
        /// </summary>
        public IEnumerator ShowTaxDefaultInfractionAndWaitRoutine(
            int currentStrikes,
            int maxStrikes = 3)
        {
            BuildKaelCanvas();
            EnsureEventSystem();

            ConfigureModalStyle(isInfraction: true);
            _headerTitleText.text = $"AUTO DE INFRAÇÃO — INADIMPLÊNCIA ({currentStrikes}/{maxStrikes})";
            _subtitleTagText.text = "ASSINADO: INSPETOR KAEL — CONFORMIDADE 07-K";
            _bodyText.text =
                "<b>Motivo:</b> Insuficiência de créditos para quitar a Taxa Obrigatória de Manutenção & Arquivo (15 CR) no expediente anterior.\n\n" +
                "<b>Parecer da Auditoria:</b> Seu saldo foi zerado e esta advertência foi averbada ao seu prontuário funcional.\n\n" +
                $"<b>Situação Funcional:</b> {currentStrikes} de {maxStrikes} Autos de Infração registrados. " +
                (currentStrikes >= maxStrikes
                    ? "<color=#FF9E9E>Limite atingido. Demissão sumária decretada.</color>"
                    : "Produza vereditos corretos hoje para evitar o desligamento.");
            _actionButtonText.text = "CIENTE";
            _pendingRestartAction = null;

            AudioManager.Instance?.PlayKaelInfraction();
            TriggerInfractionVignetteFlash();
            yield return WaitForButtonConfirmationRoutine();
        }

        private void TriggerInfractionVignetteFlash()
        {
            if (_infractionVignetteImage == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            if (_vignetteFlashCoroutine != null)
            {
                StopCoroutine(_vignetteFlashCoroutine);
            }

            _vignetteFlashCoroutine = StartCoroutine(FlashInfractionVignetteRoutine());
        }

        private IEnumerator FlashInfractionVignetteRoutine()
        {
            const float duration = 0.20f;
            float elapsed = 0f;
            _infractionVignetteImage.gameObject.SetActive(true);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float alpha = Mathf.Sin(t * Mathf.PI) * 0.52f;
                _infractionVignetteImage.color = new Color(ColorCrimson.r, ColorCrimson.g, ColorCrimson.b, alpha);
                yield return null;
            }

            _infractionVignetteImage.color = new Color(ColorCrimson.r, ColorCrimson.g, ColorCrimson.b, 0f);
            _infractionVignetteImage.gameObject.SetActive(false);
            _vignetteFlashCoroutine = null;
        }

        /// <summary>
        /// Exibe a tela final de Demissão Sumária ao atingir 3 advertências de Kael.
        /// </summary>
        public void ShowSummaryDismissal(int currentStrikes, Action onRestartCallback)
        {
            BuildKaelCanvas();
            EnsureEventSystem();

            ConfigureModalStyle(isInfraction: true);
            _headerTitleText.text = $"DEMISSÃO SUMÁRIA — ({currentStrikes}/3 INFRAÇÕES)";
            _subtitleTagText.text = "ORDEM DA DIRETORIA — INSPETOR KAEL (07-K)";
            _bodyText.text =
                "<b>Auditor 404, seu vínculo com o Setor de Triagem 7 está encerrado.</b>\n\n" +
                "O acúmulo de 3 Autos de Infração comprova incapacidade de cumprir os protocolos " +
                "de pesagem, revelação e conformidade do Além-Burocracia.\n\n" +
                "Entregue seus carimbos e aguarde reclassificação imediata.";
            _actionButtonText.text = "REINICIAR DEMO ATO I";

            _pendingRestartAction = onRestartCallback;
            _awaitingConfirmation = false;
            SetModalOpen(true);
        }

        private IEnumerator WaitForButtonConfirmationRoutine()
        {
            _awaitingConfirmation = true;
            SetModalOpen(true);

            while (_awaitingConfirmation)
            {
                yield return null;
            }

            CloseModal();
        }

        private void HandleActionButtonClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            if (_pendingRestartAction != null)
            {
                Action restart = _pendingRestartAction;
                _pendingRestartAction = null;
                CloseModal();
                restart.Invoke();
                return;
            }

            _awaitingConfirmation = false;
        }

        private void SetModalOpen(bool open)
        {
            _isModalOpen = open;
            IsAnyModalOpen = open;

            if (_modalRoot != null)
            {
                _modalRoot.SetActive(open);
            }
        }

        public void CloseModal()
        {
            _awaitingConfirmation = false;
            SetModalOpen(false);
        }

        private static string BuildDayBriefingText(int dayNumber, int currentCredits, int totalCampaignErrors, AlignmentStance stance)
        {
            string stanceComment = string.Empty;
            if (dayNumber >= 2)
            {
                if (stance == AlignmentStance.Lucido)
                {
                    stanceComment = "\n\n<color=#FF9E9E><b>Kael observa seu olhar:</b> \"Notei sua hesitação e suas perguntas fora do roteiro. Curiosidade demais no Setor 7 tem consequências.\"</color>";
                }
                else if (stance == AlignmentStance.Corporativo)
                {
                    stanceComment = "\n\n<color=#D4AF37><b>Kael anota na prancheta:</b> \"Peça exemplar. A Diretoria aprecia eficiência fria sem perguntas desnecessárias.\"</color>";
                }
            }

            switch (dayNumber)
            {
                case 1:
                    return
                        "<b>Crachá entregue: ESCRIVÃO #07 — Auditor 404.</b>\n" +
                        "<i>\"Você acordou nesta cadeira sem nome e sem passado. Não pergunte sobre quem ocupava esta mesa antes — cumpra a cota e pague sua permanência no Limbo.\"</i>\n\n" +
                        "Hoje você operará o <b>fluxo base</b>: cruze a <b>Certidão de Passamento</b> com o <b>Extrato Anexo</b>, " +
                        "carimbe e acione a alavanca. Consulte o <b>Manual [M]</b> no topo esquerdo sempre que precisar.\n\n" +
                        $"<b>Economia e Glosas:</b> +{Act1UpgradeCatalog.BaseCorrectRewardCredits} CR/acerto (+5 CR no <b>RITMO x3+</b>). " +
                        "Multas progressivas nas 5 lâmpadas (0 / -5 / -10 / -20 / -30 CR) e <b>Taxa Diária de 20 CR</b> no fechamento.";

                case 2:
                    return
                        (totalCampaignErrors == 0
                            ? "Dia 1 sem glosas. Produtividade dentro do esperado.\n\n"
                            : $"Você fechou ontem com <b>{currentCredits} CR</b>. As Lâmpadas de Glosa zeraram para o novo turno.\n\n") +
                        "<b>Liberação do Dia 2/5 — BALANÇA DO PESAR & RELÍQUIAS:</b>\n" +
                        "A partir de hoje, toda alma com pendência traz uma relíquia física para aferição na Balança " +
                        "(<b>SOBE Dourado</b> = Altruísmo | <b>RETO</b> = Neutro | <b>CAI Púrpura</b> = Culpa)." +
                        stanceComment;

                case 3:
                    return
                        "<b>Liberação do Dia 3/5 — TINTA REVELADORA (3 gotas/dia):</b>\n" +
                        "Alguns dossiês chegam com trechos censurados sob tarja preta. Clique no frasco de Tinta e depois na tarja " +
                        "para expor provas ocultas — inclusive isenções pela <b>Regra DD-013</b>.\n\n" +
                        "Atenção: figuras influentes ligadas ao <b>Arquivo Municipal de 1968</b> começaram a passar pela fila." +
                        stanceComment;

                case 4:
                    return
                        "<b>Liberação do Dia 4/5 — INTERFONE & PORTARIA ESPECIAL 07-D:</b>\n" +
                        "O Interfone do guichê está operacional para interrogar almas (2ª pergunta abre após usar Balança ou Tinta).\n\n" +
                        "<color=#D4AF37><b>NOVA DIRETRIZ ATIVA:</b></color> A Diretoria promulgou a <b>Portaria 07-D</b> sobre " +
                        "dossiês do incêndio de 1968. O adendo já foi anexado ao seu <b>Manual [M]</b>." +
                        stanceComment;

                case 5:
                default:
                    return
                        $"<b>AUDITORIA GERAL — DIA 5/5 (SALDO ATUAL: {currentCredits} CR):</b>\n\n" +
                        "Todas as ferramentas e a Portaria 07-D estão ativas. Hoje o último registro de 1968 chegará à sua mesa — " +
                        "e o ciclo do Setor 7 se fecha ao término deste expediente." +
                        stanceComment;
            }
        }

        private static string BuildObjectiveInfractionReason(SoulCaseData caseData)
        {
            if (caseData == null)
            {
                return "O veredito carimbado divergiu das provas do dossiê.";
            }

            if (caseData.karmicWeight == KarmicWeightType.HeavyGuilt && caseData.expectedVerdict == VerdictType.Repouso)
            {
                return caseData.hasRedactedText
                    ? "A Balança indicou culpa grave, porém a Tinta Reveladora expunha uma justificativa nobre sob a tarja (Regra de Isenção DD-013 -> Repouso Eterno)."
                    : "A Balança indicou culpa pelo furto, porém o Recibo Anexo no dossiê comprovava emergência médica pela vida da filha (Regra de Isenção DD-013 -> Repouso Eterno).";
            }

            if (caseData.hasRedactedText && caseData.expectedVerdict == VerdictType.Expurgo)
            {
                return "O texto oculto sob a tarja preta revelava fraude/crime grave sem atenuante (Expurgo obrigatório).";
            }

            if (caseData.hasRedactedText && caseData.expectedVerdict == VerdictType.Repouso)
            {
                return "A evidência revelada sob a tarja preta inocentava ou atestava o mérito da alma (Repouso Eterno).";
            }

            switch (caseData.karmicWeight)
            {
                case KarmicWeightType.AltruisticLevitation:
                    return "A Balança do Pesar subiu em levitação dourada (-1), comprovando sacrifício altruísta -> Repouso Eterno.";
                case KarmicWeightType.HeavyGuilt:
                    return "A Balança do Pesar afundou com fuligem púrpura (+1), comprovando culpa grave sem isenção -> Expurgo.";
                default:
                    return caseData.expectedVerdict == VerdictType.Reencarnacao
                        ? "Vida comum e ficha equilibrada sem sacrifício extraordinário nem culpa grave -> Reencarnação."
                        : "As provas registradas no dossiê exigiam outro veredito conforme o Manual do Setor 7.";
            }
        }

        private static string FormatVerdictName(VerdictType verdict)
        {
            switch (verdict)
            {
                case VerdictType.Repouso: return "REPOUSO ETERNO";
                case VerdictType.Reencarnacao: return "REENCARNAÇÃO";
                case VerdictType.Expurgo: return "EXPURGO";
                default: return verdict.ToString().ToUpperInvariant();
            }
        }

        private void ConfigureModalStyle(bool isInfraction)
        {
            if (_frameBorderImage != null)
            {
                _frameBorderImage.color = isInfraction ? ColorCrimson : ColorSteelFrame;
            }

            if (_headerBarImage != null)
            {
                _headerBarImage.color = isInfraction ? ColorCrimson : ColorSteelFrame;
            }

            if (_actionButtonImage != null)
            {
                _actionButtonImage.color = isInfraction ? ColorCrimson : ColorButtonOlive;
            }
        }

        private void BuildKaelCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_KaelBriefingCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 120;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _modalRoot = new GameObject("Kael_ModalBackdrop");
            _modalRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform bgRect = _modalRoot.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            Image bgImg = _modalRoot.AddComponent<Image>();
            bgImg.color = ColorBackdrop;

            // Moldura externa
            GameObject borderObj = new GameObject("Kael_Border");
            borderObj.transform.SetParent(_modalRoot.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1060f, 650f);
            _frameBorderImage = borderObj.AddComponent<Image>();
            _frameBorderImage.color = ColorSteelFrame;

            // Painel sombrio (#1C2026)
            GameObject panelObj = new GameObject("Kael_DarkPanel");
            panelObj.transform.SetParent(borderObj.transform, false);
            RectTransform panelRect = panelObj.AddComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = new Vector2(8f, 8f);
            panelRect.offsetMax = new Vector2(-8f, -8f);
            Image panelImg = panelObj.AddComponent<Image>();
            panelImg.color = ColorDarkPanel;

            // Faixa de cabeçalho
            GameObject headerBarObj = new GameObject("Kael_HeaderBar");
            headerBarObj.transform.SetParent(panelObj.transform, false);
            RectTransform headerBarRect = headerBarObj.AddComponent<RectTransform>();
            headerBarRect.anchorMin = new Vector2(0f, 0.85f);
            headerBarRect.anchorMax = new Vector2(1f, 1f);
            headerBarRect.offsetMin = Vector2.zero;
            headerBarRect.offsetMax = Vector2.zero;
            _headerBarImage = headerBarObj.AddComponent<Image>();
            _headerBarImage.color = ColorSteelFrame;

            GameObject headerTitleObj = new GameObject("HeaderTitle");
            headerTitleObj.transform.SetParent(headerBarObj.transform, false);
            RectTransform htRect = headerTitleObj.AddComponent<RectTransform>();
            htRect.anchorMin = new Vector2(0.04f, 0.35f);
            htRect.anchorMax = new Vector2(0.96f, 0.92f);
            htRect.offsetMin = Vector2.zero;
            htRect.offsetMax = Vector2.zero;
            _headerTitleText = headerTitleObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_headerTitleText, "INSPETOR KAEL", 30f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white);

            GameObject subtagObj = new GameObject("SubtitleTag");
            subtagObj.transform.SetParent(headerBarObj.transform, false);
            RectTransform stRect = subtagObj.AddComponent<RectTransform>();
            stRect.anchorMin = new Vector2(0.04f, 0.04f);
            stRect.anchorMax = new Vector2(0.96f, 0.36f);
            stRect.offsetMin = Vector2.zero;
            stRect.offsetMax = Vector2.zero;
            _subtitleTagText = subtagObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_subtitleTagText, "CONFORMIDADE 07-K", 18f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorPaperCream);

            // Retrato procedural de Kael à esquerda (silhueta de chapéu + óculos brancos brilhantes)
            BuildKaelSilhouettePortrait(panelObj.transform);

            // Texto principal
            GameObject bodyObj = new GameObject("Kael_BodyText");
            bodyObj.transform.SetParent(panelObj.transform, false);
            RectTransform bodyRect = bodyObj.AddComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0.27f, 0.19f);
            bodyRect.anchorMax = new Vector2(0.95f, 0.81f);
            bodyRect.offsetMin = Vector2.zero;
            bodyRect.offsetMax = Vector2.zero;
            _bodyText = bodyObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_bodyText, string.Empty, 24f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorPaperCream);
            _bodyText.enableAutoSizing = true;
            _bodyText.fontSizeMin = 19f;
            _bodyText.fontSizeMax = 25f;

            // Botão único bloqueante de confirmação
            GameObject btnObj = new GameObject("Kael_ActionButton");
            btnObj.transform.SetParent(panelObj.transform, false);
            RectTransform btnRect = btnObj.AddComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0.045f);
            btnRect.anchorMax = new Vector2(0.5f, 0.045f);
            btnRect.pivot = new Vector2(0.5f, 0f);
            btnRect.sizeDelta = new Vector2(460f, 68f);

            _actionButtonImage = btnObj.AddComponent<Image>();
            _actionButtonImage.color = ColorButtonOlive;

            _actionButton = btnObj.AddComponent<Button>();
            _actionButton.targetGraphic = _actionButtonImage;
            _actionButton.onClick.AddListener(HandleActionButtonClicked);

            GameObject btnTextObj = new GameObject("Label");
            btnTextObj.transform.SetParent(btnObj.transform, false);
            RectTransform btnTextRect = btnTextObj.AddComponent<RectTransform>();
            btnTextRect.anchorMin = Vector2.zero;
            btnTextRect.anchorMax = Vector2.one;
            btnTextRect.offsetMin = new Vector2(10f, 4f);
            btnTextRect.offsetMax = new Vector2(-10f, -4f);

            _actionButtonText = btnTextObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_actionButtonText, "CIENTE / INICIAR EXPEDIENTE", 24f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);

            // Vinheta rápida em Carmim (#9E2A2B) para flash de impacto nos Autos de Infração (0.2s)
            GameObject vigObj = new GameObject("Kael_InfractionVignette");
            vigObj.transform.SetParent(canvasObj.transform, false);
            RectTransform vigRect = vigObj.AddComponent<RectTransform>();
            vigRect.anchorMin = Vector2.zero;
            vigRect.anchorMax = Vector2.one;
            vigRect.offsetMin = Vector2.zero;
            vigRect.offsetMax = Vector2.zero;
            _infractionVignetteImage = vigObj.AddComponent<Image>();
            _infractionVignetteImage.color = new Color(ColorCrimson.r, ColorCrimson.g, ColorCrimson.b, 0f);
            _infractionVignetteImage.raycastTarget = false;
            vigObj.SetActive(false);
        }

        private void BuildKaelSilhouettePortrait(Transform parent)
        {
            GameObject portraitFrame = new GameObject("Kael_PortraitFrame");
            portraitFrame.transform.SetParent(parent, false);
            RectTransform pfRect = portraitFrame.AddComponent<RectTransform>();
            pfRect.anchorMin = new Vector2(0.04f, 0.23f);
            pfRect.anchorMax = new Vector2(0.24f, 0.80f);
            pfRect.offsetMin = Vector2.zero;
            pfRect.offsetMax = Vector2.zero;
            _portraitFrameImage = portraitFrame.AddComponent<Image>();
            _portraitFrameImage.color = kaelPortraitSprite != null ? ColorGold : ColorSteelFrame;

            GameObject portraitBg = new GameObject("PortraitBg");
            portraitBg.transform.SetParent(portraitFrame.transform, false);
            RectTransform bgRect = portraitBg.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = new Vector2(4f, 4f);
            bgRect.offsetMax = new Vector2(-4f, -4f);
            Image bgImg = portraitBg.AddComponent<Image>();
            bgImg.color = new Color32(0x12, 0x15, 0x1A, 0xFF);

            if (kaelPortraitSprite != null)
            {
                GameObject artObj = new GameObject("Kael_PixelArtPortrait");
                artObj.transform.SetParent(portraitBg.transform, false);
                RectTransform artRect = artObj.AddComponent<RectTransform>();
                artRect.anchorMin = Vector2.zero;
                artRect.anchorMax = Vector2.one;
                artRect.offsetMin = new Vector2(4f, 4f);
                artRect.offsetMax = new Vector2(-4f, -4f);

                Image artImg = artObj.AddComponent<Image>();
                artImg.sprite = kaelPortraitSprite;
                artImg.preserveAspect = true;
                artImg.color = Color.white;
                return;
            }

            // Ombros / sobretudo escuro
            CreatePortraitRect("Shoulders", portraitBg.transform, new Vector2(0.12f, 0.0f), new Vector2(0.88f, 0.36f), ColorDarkPanel);
            // Cabeça na sombra
            CreatePortraitRect("Head", portraitBg.transform, new Vector2(0.28f, 0.34f), new Vector2(0.72f, 0.68f), ColorDarkPanel);
            // Aba e copa do chapéu fedora
            CreatePortraitRect("Hat_Crown", portraitBg.transform, new Vector2(0.26f, 0.68f), new Vector2(0.74f, 0.87f), new Color32(0x0A, 0x0C, 0x0F, 0xFF));
            CreatePortraitRect("Hat_Brim", portraitBg.transform, new Vector2(0.12f, 0.64f), new Vector2(0.88f, 0.71f), new Color32(0x2E, 0x23, 0x1E, 0xFF));

            // Óculos brancos característicos de Kael
            CreatePortraitRect("Glasses_Left", portraitBg.transform, new Vector2(0.32f, 0.50f), new Vector2(0.47f, 0.57f), Color.white);
            CreatePortraitRect("Glasses_Right", portraitBg.transform, new Vector2(0.53f, 0.50f), new Vector2(0.68f, 0.57f), Color.white);
            CreatePortraitRect("Glasses_Bridge", portraitBg.transform, new Vector2(0.47f, 0.53f), new Vector2(0.53f, 0.55f), Color.white);

            // Crachá 07-K dourado na lapela
            CreatePortraitRect("Lapel_Badge", portraitBg.transform, new Vector2(0.62f, 0.14f), new Vector2(0.76f, 0.22f), ColorGold);
        }

        private static void CreatePortraitRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Image img = obj.AddComponent<Image>();
            img.color = color;
        }

        private void ConfigureTmp(
            TextMeshProUGUI tmp,
            string content,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color,
            bool preferDocFont = false)
        {
            TMP_FontAsset docFont = Act1TypographyRuntime.DocumentFont != null ? Act1TypographyRuntime.DocumentFont : customFontAsset;
            TMP_FontAsset uiFont = Act1TypographyRuntime.UiFont != null ? Act1TypographyRuntime.UiFont : customFontAsset;
            TMP_FontAsset chosen = preferDocFont
                ? (docFont != null ? docFont : uiFont)
                : (uiFont != null ? uiFont : docFont);

            if (chosen != null)
            {
                tmp.font = chosen;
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
