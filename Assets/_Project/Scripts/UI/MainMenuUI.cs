using System;
using System.Collections;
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
    /// Menu Principal brutalista anos 1960 e Cartão de Abertura do Ato I ("O Setor de Triagem 7").
    /// Inclui Selo de Classificação Indicativa 16+, subpainéis de Controles & Regras e Créditos,
    /// e transição por Cartão de Título (~2.5s com pulo por clique/Espaço) antes de iniciar o Dia 1.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        private static readonly Color ColorVoidBg = new Color32(0x1C, 0x20, 0x26, 0xFF);        // #1C2026
        private static readonly Color ColorSteelFrame = new Color32(0x34, 0x3C, 0x47, 0xFF);    // #343C47
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);    // #DFD5C0
        private static readonly Color ColorMimeograph = new Color32(0xC8, 0xB9, 0x9E, 0xFF);    // #C8B99E
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);          // #D4AF37
        private static readonly Color ColorOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);         // #4A5448
        private static readonly Color ColorMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF);      // #2E231E
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);       // #9E2A2B
        private static readonly Color ColorModalOverlay = new Color(0.04f, 0.05f, 0.07f, 0.90f);

        [Header("Configuração")]
        [SerializeField] private bool showOnAwake = true;
        [SerializeField] private float titleCardDurationSeconds = 2.5f;
        [SerializeField] private TMP_FontAsset customFontAsset;
        [SerializeField] private Sprite mainMenuBackgroundSprite;

        private Canvas _canvas;
        private GameObject _mainMenuRoot;
        private GameObject _controlsSubpanelRoot;
        private GameObject _creditsSubpanelRoot;
        private GameObject _titleCardRoot;

        private Action _onStartGameCallback;
        private Coroutine _titleCardCoroutine;

        public static bool IsMenuOrTitleCardOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsMenuOrTitleCardOpen = false;
        }

        private void Awake()
        {
            BuildCanvas();
            if (showOnAwake)
            {
                ShowMainMenu(_onStartGameCallback);
            }
            else
            {
                HideAll();
            }
        }

        private void Start()
        {
            if (_mainMenuRoot != null && _mainMenuRoot.activeSelf)
            {
                AudioManager.Instance?.PlayMenuMusic();
            }
        }

        private void OnDestroy()
        {
            if (_titleCardCoroutine != null)
            {
                StopCoroutine(_titleCardCoroutine);
                _titleCardCoroutine = null;
            }

            IsMenuOrTitleCardOpen = false;
        }

        /// <summary>
        /// Exibe o Menu Principal e registra o callback chamado após o Cartão de Título do Ato I.
        /// </summary>
        public void ShowMainMenu(Action onStartGameCallback)
        {
            BuildCanvas();
            EnsureEventSystem();

            if (_titleCardCoroutine != null)
            {
                StopCoroutine(_titleCardCoroutine);
                _titleCardCoroutine = null;
            }

            Time.timeScale = 1f;
            _onStartGameCallback = onStartGameCallback;

            _mainMenuRoot.SetActive(true);
            _controlsSubpanelRoot.SetActive(false);
            _creditsSubpanelRoot.SetActive(false);
            _titleCardRoot.SetActive(false);

            IsMenuOrTitleCardOpen = true;
            AudioManager.Instance?.PlayMenuMusic();
        }

        /// <summary>
        /// Oculta o Menu Principal, subpainéis e Cartão de Título.
        /// </summary>
        public void HideAll()
        {
            if (_titleCardCoroutine != null)
            {
                StopCoroutine(_titleCardCoroutine);
                _titleCardCoroutine = null;
            }

            if (_mainMenuRoot != null) _mainMenuRoot.SetActive(false);
            if (_controlsSubpanelRoot != null) _controlsSubpanelRoot.SetActive(false);
            if (_creditsSubpanelRoot != null) _creditsSubpanelRoot.SetActive(false);
            if (_titleCardRoot != null) _titleCardRoot.SetActive(false);

            IsMenuOrTitleCardOpen = false;
        }

        private void OnStartClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            if (_titleCardCoroutine != null)
            {
                StopCoroutine(_titleCardCoroutine);
            }

            _mainMenuRoot.SetActive(false);
            _controlsSubpanelRoot.SetActive(false);
            _creditsSubpanelRoot.SetActive(false);
            _titleCardCoroutine = StartCoroutine(PlayActTitleCardRoutine());
        }

        private IEnumerator PlayActTitleCardRoutine()
        {
            IsMenuOrTitleCardOpen = true;
            _titleCardRoot.SetActive(true);

            // Aguarda um frame para não consumir o próprio clique no botão INICIAR EXPEDIENTE.
            yield return null;

            float duration = Mathf.Max(0.5f, titleCardDurationSeconds);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (WasSkipPressed())
                {
                    break;
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            _titleCardRoot.SetActive(false);
            _titleCardCoroutine = null;
            IsMenuOrTitleCardOpen = false;

            _onStartGameCallback?.Invoke();
        }

        private void OnControlsClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            _creditsSubpanelRoot.SetActive(false);
            _controlsSubpanelRoot.SetActive(!_controlsSubpanelRoot.activeSelf);
        }

        private void OnCreditsClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            _controlsSubpanelRoot.SetActive(false);
            _creditsSubpanelRoot.SetActive(!_creditsSubpanelRoot.activeSelf);
        }

        private void OnQuitClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            Debug.Log("[MainMenuUI] Sair do Expediente acionado (Application.Quit).");
            Application.Quit();
        }

        private void BuildCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_MainMenuCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 160;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            BuildMainMenuView(canvasObj.transform);
            BuildControlsSubpanel(canvasObj.transform);
            BuildCreditsSubpanel(canvasObj.transform);
            BuildTitleCardView(canvasObj.transform);
        }

        private void BuildMainMenuView(Transform parent)
        {
            _mainMenuRoot = CreateFullRectObject("MainMenu_Root", parent);
            Image bgImg = _mainMenuRoot.AddComponent<Image>();

            if (mainMenuBackgroundSprite != null)
            {
                bgImg.sprite = mainMenuBackgroundSprite;
                bgImg.preserveAspect = false;
                bgImg.color = Color.white;

                // Título e subtítulo no terço superior esquerdo sobre a parede de concreto escura
                GameObject titleBox = new GameObject("Title_UpperLeft");
                titleBox.transform.SetParent(_mainMenuRoot.transform, false);
                RectTransform tbRect = titleBox.AddComponent<RectTransform>();
                tbRect.anchorMin = new Vector2(0.03f, 0.70f);
                tbRect.anchorMax = new Vector2(0.50f, 0.95f);
                tbRect.offsetMin = Vector2.zero;
                tbRect.offsetMax = Vector2.zero;
                titleBox.AddComponent<Image>().color = new Color(0.08f, 0.095f, 0.115f, 0.72f);

                CreateText(
                    "DossierTag",
                    titleBox.transform,
                    new Vector2(0.04f, 0.76f),
                    new Vector2(0.96f, 0.94f),
                    "DEPARTAMENTO DE TRIAGEM PÓS-ÓBITO — REGISTRO 1968",
                    17f,
                    FontStyles.Bold,
                    TextAlignmentOptions.MidlineLeft,
                    ColorGold);

                TextMeshProUGUI mainTitleTmp = CreateText(
                    "MainTitle",
                    titleBox.transform,
                    new Vector2(0.04f, 0.28f),
                    new Vector2(0.96f, 0.76f),
                    "O TRIBUNAL DAS ALMAS",
                    48f,
                    FontStyles.Bold,
                    TextAlignmentOptions.MidlineLeft,
                    ColorPaperCream);
                Shadow titleShadow = mainTitleTmp.gameObject.AddComponent<Shadow>();
                titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                titleShadow.effectDistance = new Vector2(3f, -3f);

                CreateText(
                    "MainSubtitle",
                    titleBox.transform,
                    new Vector2(0.04f, 0.04f),
                    new Vector2(0.96f, 0.28f),
                    "Ato I — Setor de Triagem 7 (Demo)",
                    23f,
                    FontStyles.Bold,
                    TextAlignmentOptions.MidlineLeft,
                    ColorGold);

                // Faixa metálica escura inferior abrigando Selo 16+ (esq.) e 4 botões 2x2 (dir.)
                GameObject bottomBar = new GameObject("MainMenu_BottomMetallicBar");
                bottomBar.transform.SetParent(_mainMenuRoot.transform, false);
                RectTransform bbRect = bottomBar.AddComponent<RectTransform>();
                bbRect.anchorMin = new Vector2(0f, 0f);
                bbRect.anchorMax = new Vector2(1f, 0.235f);
                bbRect.offsetMin = Vector2.zero;
                bbRect.offsetMax = Vector2.zero;
                bottomBar.AddComponent<Image>().color = new Color(0.08f, 0.09f, 0.11f, 0.92f);

                CreateColorBar("BottomBar_TopTrim", bottomBar.transform, new Vector2(0f, 0.97f), new Vector2(1f, 1f), ColorSteelFrame);

                // Selo Classificação Indicativa 16+ no canto inferior esquerdo dentro da faixa escura
                BuildAgeRatingBadge(bottomBar.transform, new Vector2(0.018f, 0.10f), new Vector2(0.41f, 0.88f));

                // Grade 2x2 de botões no lado direito da faixa escura
                CreateMenuButton(
                    "Btn_IniciarExpediente",
                    bottomBar.transform,
                    new Vector2(0.43f, 0.52f),
                    new Vector2(0.70f, 0.89f),
                    "INICIAR EXPEDIENTE",
                    ColorOlive,
                    ColorPaperCream,
                    22f,
                    OnStartClicked);

                CreateMenuButton(
                    "Btn_ControlesRegras",
                    bottomBar.transform,
                    new Vector2(0.715f, 0.52f),
                    new Vector2(0.982f, 0.89f),
                    "CONTROLES & REGRAS",
                    ColorSteelFrame,
                    ColorPaperCream,
                    20f,
                    OnControlsClicked);

                CreateMenuButton(
                    "Btn_Creditos",
                    bottomBar.transform,
                    new Vector2(0.43f, 0.10f),
                    new Vector2(0.70f, 0.47f),
                    "CRÉDITOS",
                    ColorSteelFrame,
                    ColorPaperCream,
                    20f,
                    OnCreditsClicked);

                CreateMenuButton(
                    "Btn_SairExpediente",
                    bottomBar.transform,
                    new Vector2(0.715f, 0.10f),
                    new Vector2(0.982f, 0.47f),
                    "SAIR DO EXPEDIENTE",
                    ColorCrimson,
                    Color.white,
                    20f,
                    OnQuitClicked);

                return;
            }

            bgImg.color = ColorVoidBg;

            // Moldura brutalista externa de arquivo (#343C47)
            GameObject outerFrame = new GameObject("MainMenu_OuterFrame");
            outerFrame.transform.SetParent(_mainMenuRoot.transform, false);
            RectTransform outerRect = outerFrame.AddComponent<RectTransform>();
            outerRect.anchorMin = new Vector2(0.03f, 0.04f);
            outerRect.anchorMax = new Vector2(0.97f, 0.96f);
            outerRect.offsetMin = Vector2.zero;
            outerRect.offsetMax = Vector2.zero;
            outerFrame.AddComponent<Image>().color = ColorSteelFrame;

            GameObject innerBg = CreateInsetPanel("MainMenu_InnerBg", outerFrame.transform, 4f, ColorVoidBg);

            // Faixa superior de dossiê
            GameObject topBar = new GameObject("TopDossierBar");
            topBar.transform.SetParent(innerBg.transform, false);
            RectTransform topBarRect = topBar.AddComponent<RectTransform>();
            topBarRect.anchorMin = new Vector2(0f, 0.90f);
            topBarRect.anchorMax = new Vector2(1f, 1f);
            topBarRect.offsetMin = Vector2.zero;
            topBarRect.offsetMax = Vector2.zero;
            topBar.AddComponent<Image>().color = ColorSteelFrame;

            CreateText(
                "DossierTag",
                topBar.transform,
                new Vector2(0.03f, 0.05f),
                new Vector2(0.97f, 0.95f),
                "DEPARTAMENTO DE TRIAGEM PÓS-ÓBITO — REGISTRO 1968",
                22f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                ColorGold);

            // Bloco central do título + botões
            GameObject centerPanel = new GameObject("CenterArchivePanel");
            centerPanel.transform.SetParent(innerBg.transform, false);
            RectTransform centerRect = centerPanel.AddComponent<RectTransform>();
            centerRect.anchorMin = new Vector2(0.18f, 0.24f);
            centerRect.anchorMax = new Vector2(0.82f, 0.86f);
            centerRect.offsetMin = Vector2.zero;
            centerRect.offsetMax = Vector2.zero;
            centerPanel.AddComponent<Image>().color = ColorMahogany;

            GameObject centerInner = CreateInsetPanel("CenterInner", centerPanel.transform, 3f, new Color32(0x16, 0x1A, 0x20, 0xFF));

            // Barra dourada acima do título
            CreateColorBar("GoldRuleTop", centerInner.transform, new Vector2(0.08f, 0.91f), new Vector2(0.92f, 0.925f), ColorGold);

            CreateText(
                "MainTitle",
                centerInner.transform,
                new Vector2(0.05f, 0.72f),
                new Vector2(0.95f, 0.90f),
                "O TRIBUNAL DAS ALMAS",
                58f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorPaperCream);

            CreateText(
                "MainSubtitle",
                centerInner.transform,
                new Vector2(0.08f, 0.62f),
                new Vector2(0.92f, 0.72f),
                "Ato I — Setor de Triagem 7 (Demo)",
                28f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorGold);

            CreateColorBar("GoldRuleMid", centerInner.transform, new Vector2(0.14f, 0.59f), new Vector2(0.86f, 0.60f), ColorSteelFrame);

            // 4 Botões principais em coluna alinhada
            CreateMenuButton(
                "Btn_IniciarExpediente",
                centerInner.transform,
                new Vector2(0.24f, 0.44f),
                new Vector2(0.76f, 0.55f),
                "INICIAR EXPEDIENTE",
                ColorOlive,
                ColorPaperCream,
                26f,
                OnStartClicked);

            CreateMenuButton(
                "Btn_ControlesRegras",
                centerInner.transform,
                new Vector2(0.24f, 0.31f),
                new Vector2(0.76f, 0.41f),
                "CONTROLES & REGRAS",
                ColorSteelFrame,
                ColorPaperCream,
                23f,
                OnControlsClicked);

            CreateMenuButton(
                "Btn_Creditos",
                centerInner.transform,
                new Vector2(0.24f, 0.18f),
                new Vector2(0.76f, 0.28f),
                "CRÉDITOS",
                ColorSteelFrame,
                ColorPaperCream,
                23f,
                OnCreditsClicked);

            CreateMenuButton(
                "Btn_SairExpediente",
                centerInner.transform,
                new Vector2(0.24f, 0.05f),
                new Vector2(0.76f, 0.15f),
                "SAIR DO EXPEDIENTE",
                ColorCrimson,
                Color.white,
                23f,
                OnQuitClicked);

            // Selo obrigatório de Classificação Indicativa 16+ no canto inferior esquerdo
            BuildAgeRatingBadge(innerBg.transform, new Vector2(0.025f, 0.03f), new Vector2(0.56f, 0.165f));

            // Nota discreta de versão no canto inferior direito
            CreateText(
                "BuildTag",
                innerBg.transform,
                new Vector2(0.72f, 0.03f),
                new Vector2(0.97f, 0.12f),
                "SETOR 7 — AUDITOR 404\nUNITY 6 LTS (2D URP)",
                18f,
                FontStyles.Normal,
                TextAlignmentOptions.BottomRight,
                ColorMimeograph);
        }

        private void BuildAgeRatingBadge(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject badgeGroup = new GameObject("AgeRating_16Plus_Badge");
            badgeGroup.transform.SetParent(parent, false);
            RectTransform groupRect = badgeGroup.AddComponent<RectTransform>();
            groupRect.anchorMin = anchorMin;
            groupRect.anchorMax = anchorMax;
            groupRect.offsetMin = Vector2.zero;
            groupRect.offsetMax = Vector2.zero;

            // Borda externa do bloco descritivo
            badgeGroup.AddComponent<Image>().color = ColorSteelFrame;
            GameObject infoBg = CreateInsetPanel("RatingInfoBg", badgeGroup.transform, 3f, ColorVoidBg);

            // Quadrado vermelho (#9E2A2B) com borda #DFD5C0 e número "16" em branco
            GameObject squareBorder = new GameObject("RatingSquare_Border");
            squareBorder.transform.SetParent(infoBg.transform, false);
            RectTransform sqBorderRect = squareBorder.AddComponent<RectTransform>();
            sqBorderRect.anchorMin = new Vector2(0.015f, 0.10f);
            sqBorderRect.anchorMax = new Vector2(0.125f, 0.90f);
            sqBorderRect.offsetMin = Vector2.zero;
            sqBorderRect.offsetMax = Vector2.zero;
            squareBorder.AddComponent<Image>().color = ColorPaperCream;

            GameObject squareFill = CreateInsetPanel("RatingSquare_Fill", squareBorder.transform, 3f, ColorCrimson);
            CreateText(
                "RatingNumber",
                squareFill.transform,
                Vector2.zero,
                Vector2.one,
                "16",
                46f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Color.white);

            // Texto lateral obrigatório
            CreateText(
                "RatingDescription",
                infoBg.transform,
                new Vector2(0.145f, 0.08f),
                new Vector2(0.985f, 0.92f),
                "<b>CLASSIFICAÇÃO INDICATIVA: 16+</b> — Não recomendado para menores de 16 anos.\n" +
                "Conteúdo: Dilemas Morais, Temas de Morte, Burocracia Opressiva e Corrupção.",
                19f,
                FontStyles.Normal,
                TextAlignmentOptions.MidlineLeft,
                ColorPaperCream);
        }

        private void BuildControlsSubpanel(Transform parent)
        {
            _controlsSubpanelRoot = CreateFullRectObject("MainMenu_ControlsSubpanel", parent);
            _controlsSubpanelRoot.AddComponent<Image>().color = ColorModalOverlay;

            GameObject cardBorder = new GameObject("Controls_Border");
            cardBorder.transform.SetParent(_controlsSubpanelRoot.transform, false);
            RectTransform borderRect = cardBorder.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1060f, 700f);
            cardBorder.AddComponent<Image>().color = ColorGold;

            GameObject card = CreateInsetPanel("Controls_Card", cardBorder.transform, 4f, ColorPaperCream);

            GameObject headerBar = new GameObject("Header");
            headerBar.transform.SetParent(card.transform, false);
            RectTransform hRect = headerBar.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 0.87f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.offsetMin = Vector2.zero;
            hRect.offsetMax = Vector2.zero;
            headerBar.AddComponent<Image>().color = ColorVoidBg;

            CreateText(
                "Title",
                headerBar.transform,
                new Vector2(0.04f, 0f),
                new Vector2(0.96f, 1f),
                "CONTROLES & REGRAS DO SETOR 7",
                28f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                ColorGold);

            string body =
                "<b>CONTROLES NA BANCADA</b>\n" +
                "• <b>Botão Esquerdo (Mouse0):</b> Arrasta documentos e relíquias; equipa Tinta Reveladora; aciona Carimbos, Interfone e Alavanca.\n" +
                "• <b>Botão Direito (Mouse1):</b> Aplica ou remove zoom de leitura (1.35x) no papel sob o cursor.\n" +
                "• <b>Tecla M (ou Tab):</b> Abre/fecha o Manual do Setor 7 durante o turno.\n" +
                "• <b>Tecla ESC:</b> Pausa o expediente e abre o Menu de Pausa.\n\n" +
                "<b>RESUMO DAS FERRAMENTAS & VEREDITOS</b>\n" +
                "• <b>Documentos (Zona C):</b> Leia a Certidão de Passamento (#DFD5C0) e o Extrato/Carta Anexa (#C8B99E).\n" +
                "• <b>Balança do Pesar (M2, Dia 2+):</b> Pese relíquias — <b>SOBE</b> (Dourado/Altruísmo) = Repouso; <b>RETO</b> = Reencarnação; <b>CAI</b> (Púrpura/Culpa) = Expurgo.\n" +
                "• <b>Tinta Reveladora (M3, Dia 3+):</b> Dissolve tarjas pretas; prova nobre sob a tarja aplica <b>Isenção DD-013 (Repouso Eterno)</b>.\n" +
                "• <b>Interfone (M5, Dia 4+) & Economia:</b> Acertos rendem <b>+15 CR</b> (+5 CR em <b>RITMO x3+</b>); erros geram multas progressivas nas <b>Lâmpadas de Glosa</b>. Feche o dia abaixo da Taxa de <b>20 CR</b> = Demissão.";

            CreateText(
                "ControlsBody",
                card.transform,
                new Vector2(0.05f, 0.16f),
                new Vector2(0.95f, 0.84f),
                body,
                21f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                ColorVoidBg);

            CreateMenuButton(
                "Btn_VoltarControles",
                card.transform,
                new Vector2(0.35f, 0.04f),
                new Vector2(0.65f, 0.13f),
                "VOLTAR",
                ColorMahogany,
                ColorPaperCream,
                24f,
                () => _controlsSubpanelRoot.SetActive(false));
        }

        private void BuildCreditsSubpanel(Transform parent)
        {
            _creditsSubpanelRoot = CreateFullRectObject("MainMenu_CreditsSubpanel", parent);
            _creditsSubpanelRoot.AddComponent<Image>().color = ColorModalOverlay;

            GameObject cardBorder = new GameObject("Credits_Border");
            cardBorder.transform.SetParent(_creditsSubpanelRoot.transform, false);
            RectTransform borderRect = cardBorder.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(920f, 540f);
            cardBorder.AddComponent<Image>().color = ColorGold;

            GameObject card = CreateInsetPanel("Credits_Card", cardBorder.transform, 4f, ColorVoidBg);

            GameObject headerBar = new GameObject("Header");
            headerBar.transform.SetParent(card.transform, false);
            RectTransform hRect = headerBar.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 0.82f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.offsetMin = Vector2.zero;
            hRect.offsetMax = Vector2.zero;
            headerBar.AddComponent<Image>().color = ColorSteelFrame;

            CreateText(
                "Title",
                headerBar.transform,
                new Vector2(0.05f, 0f),
                new Vector2(0.95f, 1f),
                "CRÉDITOS — O TRIBUNAL DAS ALMAS",
                28f,
                FontStyles.Bold,
                TextAlignmentOptions.MidlineLeft,
                ColorGold);

            string creditsBody =
                "<b>AUTORIA, DESIGN E PROGRAMAÇÃO</b>\n" +
                "João Miguel Barros de Lacerda — UFOP / ICEA — CSI507 Design e Desenvolvimento de Jogos 2026.2\n\n" +
                "<b>MOTOR GRÁFICO</b>\n" +
                "Unity 6 LTS (Universal Render Pipeline 2D)\n\n" +
                "<b>ESCOPO DA COMPILAÇÃO</b>\n" +
                "<color=#D4AF37><b>Fim do Ato I — Versão Demo</b></color>";

            CreateText(
                "CreditsBody",
                card.transform,
                new Vector2(0.08f, 0.22f),
                new Vector2(0.92f, 0.77f),
                creditsBody,
                23f,
                FontStyles.Normal,
                TextAlignmentOptions.Center,
                ColorPaperCream);

            CreateMenuButton(
                "Btn_VoltarCreditos",
                card.transform,
                new Vector2(0.35f, 0.06f),
                new Vector2(0.65f, 0.17f),
                "VOLTAR",
                ColorOlive,
                ColorPaperCream,
                24f,
                () => _creditsSubpanelRoot.SetActive(false));
        }

        private void BuildTitleCardView(Transform parent)
        {
            _titleCardRoot = CreateFullRectObject("ActTitleCard_Root", parent);
            _titleCardRoot.AddComponent<Image>().color = ColorVoidBg;

            CreateColorBar("TitleCard_GoldTop", _titleCardRoot.transform, new Vector2(0.18f, 0.65f), new Vector2(0.82f, 0.658f), ColorGold);
            CreateColorBar("TitleCard_GoldBottom", _titleCardRoot.transform, new Vector2(0.18f, 0.342f), new Vector2(0.82f, 0.35f), ColorGold);

            CreateText(
                "TitleCard_ActHeader",
                _titleCardRoot.transform,
                new Vector2(0.10f, 0.50f),
                new Vector2(0.90f, 0.63f),
                "ATO I — O SETOR DE TRIAGEM 7",
                50f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorGold);

            CreateText(
                "TitleCard_Quote",
                _titleCardRoot.transform,
                new Vector2(0.14f, 0.37f),
                new Vector2(0.86f, 0.49f),
                "\"Sua caneta e sua balança decidem quem merece o descanso eterno.\"",
                28f,
                FontStyles.Italic,
                TextAlignmentOptions.Center,
                ColorPaperCream);

            CreateText(
                "TitleCard_SkipHint",
                _titleCardRoot.transform,
                new Vector2(0.25f, 0.10f),
                new Vector2(0.75f, 0.18f),
                "Clique ou pressione Espaço para continuar",
                19f,
                FontStyles.Normal,
                TextAlignmentOptions.Center,
                ColorMimeograph);
        }

        private void CreateMenuButton(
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
            GameObject innerObj = CreateInsetPanel("Inner", btnObj.transform, 2f, bgColor);
            Image innerImg = innerObj.GetComponent<Image>();

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = innerImg;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(
                "Label",
                innerObj.transform,
                new Vector2(0.03f, 0f),
                new Vector2(0.97f, 1f),
                label,
                fontSize,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                textColor);
        }

        private static GameObject CreateFullRectObject(string name, Transform parent)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return obj;
        }

        private static GameObject CreateInsetPanel(string name, Transform parent, float inset, Color color)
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

        private static void CreateColorBar(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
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
            img.raycastTarget = false;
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

        private static bool WasSkipPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Space) ||
                   Input.GetKeyDown(KeyCode.Return) ||
                   Input.GetMouseButtonDown(0);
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
