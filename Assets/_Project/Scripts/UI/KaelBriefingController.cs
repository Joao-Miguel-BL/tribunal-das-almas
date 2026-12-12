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
        /// Exibe o briefing diário do Inspetor Kael e bloqueia o fluxo até o jogador clicar em
        /// "CIENTE / INICIAR EXPEDIENTE".
        /// </summary>
        public IEnumerator ShowDayBriefingAndWaitRoutine(int dayNumber, int currentStrikes)
        {
            BuildKaelCanvas();
            EnsureEventSystem();

            string header = $"INSPETOR KAEL — CONFORMIDADE 07-K  |  DIA {dayNumber}/3";
            string subtag = $"ADVERTÊNCIAS ACUMULADAS: {currentStrikes}/3";
            string body = BuildDayBriefingText(dayNumber, currentStrikes);

            ConfigureModalStyle(isInfraction: false);
            _headerTitleText.text = header;
            _subtitleTagText.text = subtag;
            _bodyText.text = body;
            _actionButtonText.text = "CIENTE / INICIAR EXPEDIENTE";
            _pendingRestartAction = null;

            yield return WaitForButtonConfirmationRoutine();
        }

        /// <summary>
        /// Exibe o cartão imediato de Auto de Infração (#X/3) em Carmim (#9E2A2B) explicando
        /// objetivamente o veredito correto e o motivo, aguardando clique em "CIENTE".
        /// </summary>
        public IEnumerator ShowInfractionNoticeAndWaitRoutine(
            SoulCaseData caseData,
            VerdictType submittedVerdict,
            int currentStrikes,
            int maxStrikes = 3)
        {
            BuildKaelCanvas();
            EnsureEventSystem();

            string soulName = caseData != null ? caseData.soulName : "Alma Não Identificada";
            string expectedLabel = FormatVerdictName(caseData != null ? caseData.expectedVerdict : VerdictType.Reencarnacao);
            string submittedLabel = FormatVerdictName(submittedVerdict);
            string reason = BuildObjectiveInfractionReason(caseData);

            ConfigureModalStyle(isInfraction: true);
            _headerTitleText.text = $"AUTO DE INFRAÇÃO — ({currentStrikes}/{maxStrikes})";
            _subtitleTagText.text = "ASSINADO: INSPETOR KAEL — CONFORMIDADE 07-K";
            _bodyText.text =
                $"<b>Alma Julgada:</b> {soulName}\n" +
                $"<b>Seu Carimbo:</b> {submittedLabel}   |   <b>Veredito Correto:</b> <color=#D4AF37>{expectedLabel}</color>\n\n" +
                $"<b>Parecer da Auditoria:</b> {reason}\n\n" +
                $"<b>Situação Funcional:</b> {currentStrikes} de {maxStrikes} Autos de Infração registrados. " +
                (currentStrikes >= maxStrikes
                    ? "<color=#FF9E9E>Limite atingido. Demissão sumária decretada.</color>"
                    : "Mais desvios resultarão em desligamento imediato do Setor 7.");
            _actionButtonText.text = "CIENTE";
            _pendingRestartAction = null;

            AudioManager.Instance?.PlayKaelInfraction();
            TriggerInfractionVignetteFlash();
            yield return WaitForButtonConfirmationRoutine();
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

        private static string BuildDayBriefingText(int dayNumber, int currentStrikes)
        {
            switch (dayNumber)
            {
                case 1:
                    return
                        "<b>Bem-vindo ao Setor de Triagem 7, Auditor 404.</b>\n\n" +
                        "Sou o <b>Inspetor Kael (Conformidade 07-K)</b>. Hoje a Diretoria liberou apenas os " +
                        "documentos escritos: cruze a <b>Certidão de Passamento</b> com o <b>Extrato Anexo</b> " +
                        "(busque contradições, sacrifícios comprovados ou vidas comuns) e consulte o " +
                        "<b>Manual [M]</b> no canto superior esquerdo antes de carimbar.\n\n" +
                        "A Balança, a Tinta e o Interfone só entram em operação amanhã. Lembre-se: " +
                        "<b>3 Autos de Infração resultam em demissão sumária</b>.";

                case 2:
                    string strikeCommentDay2 = currentStrikes == 0
                        ? "Ontem você cumpriu o protocolo sem deslizes. Eficiência aceitável — não a transforme em complacência."
                        : (currentStrikes == 1
                            ? "Você já carrega <b>1 Auto de Infração</b> de ontem. A Diretoria tolera falhas iniciais apenas uma vez."
                            : $"Você já acumula <b>{currentStrikes}/3 Autos de Infração</b>. Mais um erro e rebaixaremos seu registro ao nível de alma comum.");

                    return
                        $"{strikeCommentDay2}\n\n" +
                        "A partir deste expediente, libero simultaneamente os três instrumentos avançados do Setor 7: " +
                        "a <b>Balança do Pesar (com Relíquias físicas)</b>, a <b>Tinta Reveladora</b> (3 gotas/dia " +
                        "para trechos tarjados) e o <b>Interfone</b> do guichê.\n\n" +
                        "Nem tudo o que está riscado nos papéis esconde culpa — cruze Balança, Tinta e Manual [M] antes de julgar.";

                case 3:
                default:
                    string strikeCommentDay3 = currentStrikes == 0
                        ? "Zero infrações até aqui. Sua precisão chamou atenção lá em cima — o que torna hoje ainda mais delicado."
                        : (currentStrikes == 1
                            ? "Com <b>1 advertência</b> em sua ficha, exijo precisão absoluta neste último turno."
                            : $"Você inicia o turno por um fio (<b>{currentStrikes}/3 advertências</b>). Qualquer desvio hoje encerrará sua existência funcional.");

                    return
                        $"{strikeCommentDay3}\n\n" +
                        "A Diretoria abriu uma <b>auditoria excepcional nos registros do Arquivo Municipal de 1968</b>. " +
                        "O fluxo será mais intenso e nomes ligados àquele incêndio passarão pela sua janela.\n\n" +
                        "Cumpra o protocolo. Ignore qualquer interferência externa.";
            }
        }

        private static string BuildObjectiveInfractionReason(SoulCaseData caseData)
        {
            if (caseData == null)
            {
                return "O veredito carimbado divergiu das provas do dossiê.";
            }

            if (caseData.hasRedactedText && caseData.karmicWeight == KarmicWeightType.HeavyGuilt && caseData.expectedVerdict == VerdictType.Repouso)
            {
                return "A Balança indicou culpa grave, porém a Tinta Reveladora expunha uma justificativa nobre sob a tarja (Regra de Isenção DD-013 -> Repouso Eterno).";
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
