using System;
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
    /// Dados contábeis consolidados ao término de um expediente do Ato I.
    /// </summary>
    [Serializable]
    public struct EndOfDayLedgerSummary
    {
        public int dayNumber;
        public int maxDays;
        public int previousBalance;
        public int soulsProcessed;
        public int correctVerdicts;
        public int wrongVerdicts;
        public int legalCreditsEarned;
        public int bribeCreditsEarned;
        public int maintenanceTax;
        public bool wasTaxDefaulted;
        public int currentBalance;
        public int kaelStrikes;
        public int lucidityLevel;
        public int bribesAcceptedCount;
    }

    /// <summary>
    /// Balancete de Fim de Dia estilo Papers, Please ("BALANCETE DO EXPEDIENTE — SETOR 7"),
    /// exibindo resumo financeiro (com taxa obrigatória de 15 CR) e Loja de Requisições & Memória
    /// (Créditos de Conformidade & Lucidez).
    /// </summary>
    public class EndOfDayLedgerUI : MonoBehaviour
    {
        private static readonly Color ColorBackdrop = new Color(0.05f, 0.06f, 0.08f, 0.90f);
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);   // #DFD5C0
        private static readonly Color ColorBorderMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF); // #2E231E
        private static readonly Color ColorHeaderDark = new Color32(0x1C, 0x20, 0x26, 0xFF);   // #1C2026
        private static readonly Color ColorInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);      // #1C2026
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);         // #D4AF37
        private static readonly Color ColorOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);        // #4A5448
        private static readonly Color ColorViolet = new Color32(0x6C, 0x34, 0x83, 0xFF);       // #6C3483
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);      // #9E2A2B
        private static readonly Color ColorDisabled = new Color32(0x34, 0x3C, 0x47, 0xFF);     // #343C47

        [Header("Referências (Opcional)")]
        [SerializeField] private TMP_FontAsset customFontAsset;
        [SerializeField] private Sprite ledgerBackgroundSprite;

        private Canvas _canvas;
        private GameObject _root;
        private TextMeshProUGUI _headerTitleText;
        private TextMeshProUGUI _balanceHeaderBadge;
        private TextMeshProUGUI _financialSummaryText;
        private TextMeshProUGUI _storeTitleText;

        private GameObject _storeListContainer;
        private GameObject _epilogueContainer;
        private TextMeshProUGUI _epilogueText;

        private Button _ampouleButton;
        private Image _ampouleImage;
        private TextMeshProUGUI _ampouleText;

        private Button _counterweightButton;
        private Image _counterweightImage;
        private TextMeshProUGUI _counterweightText;

        private Button _valveButton;
        private Image _valveImage;
        private TextMeshProUGUI _valveText;

        private Button _tonicButton;
        private Image _tonicImage;
        private TextMeshProUGUI _tonicText;

        private Button _lucidityButton;
        private Image _lucidityImage;
        private TextMeshProUGUI _lucidityText;

        private TextMeshProUGUI _feedbackText;
        private Button _signAndContinueButton;
        private TextMeshProUGUI _signAndContinueText;

        // Modal de Memória Recuperada de Gabriel Lacerda (Fragmentos de 1968)
        private GameObject _memoryModalRoot;
        private TextMeshProUGUI _memoryBodyText;

        private Act1ShiftManager _shiftManager;
        private EndOfDayLedgerSummary _latestSummary;
        private Action _onSignedCallback;
        private bool _isOpen;

        public static bool IsLedgerOpen { get; private set; }
        public bool IsOpen => _isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsLedgerOpen = false;
        }

        private void Awake()
        {
            BuildLedgerCanvas();
            HideLedger();
        }

        private void OnDisable()
        {
            HideLedger();
        }

        private void OnDestroy()
        {
            if (_isOpen)
            {
                IsLedgerOpen = false;
            }
        }

        /// <summary>
        /// Exibe o Balancete do Expediente com o resumo financeiro e a Loja de Requisições & Memória.
        /// </summary>
        public void ShowLedger(Act1ShiftManager shiftManager, EndOfDayLedgerSummary summary, Action onSignedAndContinue)
        {
            BuildLedgerCanvas();
            EnsureEventSystem();

            _shiftManager = shiftManager;
            _latestSummary = summary;
            _onSignedCallback = onSignedAndContinue;

            if (_memoryModalRoot != null)
            {
                _memoryModalRoot.SetActive(false);
            }

            if (_feedbackText != null)
            {
                _feedbackText.text = string.Empty;
            }

            RefreshAllDisplays();
            SetLedgerVisible(true);
        }

        /// <summary>
        /// Oculta o Balancete do Expediente.
        /// </summary>
        public void HideLedger()
        {
            if (_memoryModalRoot != null)
            {
                _memoryModalRoot.SetActive(false);
            }

            SetLedgerVisible(false);
        }

        private void SetLedgerVisible(bool visible)
        {
            _isOpen = visible;
            IsLedgerOpen = visible;

            if (_root != null)
            {
                _root.SetActive(visible);
            }
        }

        private void RefreshAllDisplays()
        {
            if (_shiftManager == null)
            {
                return;
            }

            int currentBalance = _shiftManager.TotalCredits;
            int currentStrikes = _shiftManager.KaelStrikes;
            int currentLucidity = _shiftManager.LucidityLevel;
            bool isFinalDay = _latestSummary.dayNumber >= _latestSummary.maxDays;

            _headerTitleText.text = $"BALANCETE DO EXPEDIENTE — SETOR 7  |  DIA {_latestSummary.dayNumber}/{_latestSummary.maxDays}";
            _balanceHeaderBadge.text = $"SALDO: {currentBalance} CR  |  STRIKES: {currentStrikes}/3  |  LUCIDEZ: {currentLucidity}/2";

            string bribeLine = _latestSummary.bribeCreditsEarned > 0
                ? $"<color=#6C3483><b>Pagamentos Clandestinos:</b> +{_latestSummary.bribeCreditsEarned} CR</color>\n"
                : string.Empty;

            string taxStatusLine = _latestSummary.wasTaxDefaulted
                ? "<color=#9E2A2B><b>INADIMPLÊNCIA DE TAXA:</b> Saldo zerado! Kael aplicará +1 Auto de Infração amanhã.</color>\n"
                : string.Empty;

            _financialSummaryText.text =
                $"<b>RESUMO CONTÁBIL DO TURNO</b>\n" +
                $"──────────────────────────────\n" +
                $"<b>Saldo Anterior:</b> {_latestSummary.previousBalance} CR\n" +
                $"<b>Vereditos Corretos ({_latestSummary.correctVerdicts} × 10 CR):</b> +{_latestSummary.legalCreditsEarned} CR\n" +
                bribeLine +
                $"<color=#9E2A2B><b>Taxa Obrigatória (Manutenção & Arquivo):</b> -{_latestSummary.maintenanceTax} CR</color>\n" +
                $"──────────────────────────────\n" +
                $"<b>SALDO DISPONÍVEL ATUAL:</b> <color=#2B5B84><b>{currentBalance} CR</b></color>\n\n" +
                taxStatusLine +
                $"<b>Almas Julgadas Hoje:</b> {_latestSummary.soulsProcessed}  (Acertos: {_latestSummary.correctVerdicts} | Erros: {_latestSummary.wrongVerdicts})\n" +
                $"<b>Autos de Infração (Kael):</b> {currentStrikes}/3\n" +
                $"<b>Nível de Lucidez:</b> {currentLucidity}/2\n" +
                $"<b>Acordos Clandestinos Cumpridos:</b> {_shiftManager.BribesAcceptedCount}";

            _storeListContainer.SetActive(!isFinalDay);
            _epilogueContainer.SetActive(isFinalDay);

            if (isFinalDay)
            {
                _storeTitleText.text = "FECHAMENTO CONTÁBIL — FIM DO ATO I";
                _epilogueText.text = BuildFinalAct1Assessment(currentBalance, currentStrikes, currentLucidity, _shiftManager.BribesAcceptedCount);
                _signAndContinueText.text = "ASSINAR FOLHA E VER DESFECHO DO ATO I";
            }
            else
            {
                _storeTitleText.text = "REQUISIÇÕES & MEMÓRIA (CRÉDITOS & LUCIDEZ)";
                _signAndContinueText.text = "ASSINAR FOLHA E INICIAR PRÓXIMO DIA";
                RefreshStoreButtons(currentBalance, currentStrikes, currentLucidity);
            }
        }

        private void RefreshStoreButtons(int balance, int strikes, int lucidity)
        {
            // 1. Ampola Reforçada (20 CR)
            ConfigureUpgradeButton(
                _ampouleButton,
                _ampouleImage,
                _ampouleText,
                owned: _shiftManager.HasReinforcedInkAmpoule,
                canAfford: balance >= Act1ShiftManager.CostReinforcedAmpoule,
                availableLabel: $"<b>Ampola Reforçada ({Act1ShiftManager.CostReinforcedAmpoule} CR)</b>\nTinta Reveladora sobe de 3 para 4 gotas permanentes por dia.",
                ownedTag: "ADQUIRIDO",
                accentColor: ColorViolet);

            // 2. Contrapeso de Latão Calibrado (25 CR)
            ConfigureUpgradeButton(
                _counterweightButton,
                _counterweightImage,
                _counterweightText,
                owned: _shiftManager.HasCalibratedCounterweight,
                canAfford: balance >= Act1ShiftManager.CostCalibratedCounterweight,
                availableLabel: $"<b>Contrapeso de Latão Calibrado ({Act1ShiftManager.CostCalibratedCounterweight} CR)</b>\nAo pesar relíquia, destaca a cláusula decisiva na Certidão.",
                ownedTag: "ADQUIRIDO",
                accentColor: ColorOlive);

            // 3. Válvula Pneumática de Alta Pressão (20 CR)
            ConfigureUpgradeButton(
                _valveButton,
                _valveImage,
                _valveText,
                owned: _shiftManager.HasHighPressureValve,
                canAfford: balance >= Act1ShiftManager.CostHighPressureValve,
                availableLabel: $"<b>Válvula Pneumática de Alta Pressão ({Act1ShiftManager.CostHighPressureValve} CR)</b>\nReduz pela metade o intervalo de despacho/chegada entre almas.",
                ownedTag: "ADQUIRIDO",
                accentColor: ColorOlive);

            // 4. Tônico de Esquecimento da Diretoria (0 CR, 1x por dia, requer strikes > 0)
            if (_shiftManager.UsedAmnesiaTonicToday)
            {
                _tonicButton.interactable = false;
                _tonicImage.color = ColorDisabled;
                _tonicText.text = "<b>Tônico de Esquecimento (0 CR)</b> — <color=#D4AF37>CONSUMIDO HOJE</color>";
            }
            else if (strikes <= 0)
            {
                _tonicButton.interactable = false;
                _tonicImage.color = ColorDisabled;
                _tonicText.text = "<b>Tônico de Esquecimento (0 CR)</b> — SEM INFRAÇÕES PARA REMOVER";
            }
            else
            {
                _tonicButton.interactable = true;
                _tonicImage.color = ColorCrimson;
                _tonicText.text = "<b>Tônico de Esquecimento da Diretoria (GRÁTIS — 1x/dia)</b>\nRemove 1 Auto de Infração de Kael, mas reduz sua Lucidez (-1).";
            }

            // 5. Resgatar Fragmento de 1968 — Lucidez (25 CR, travado por dia: Nível 1 após Dia 1, Nível 2 após Dia 2)
            int maxAllowedLucidity = _shiftManager.GetMaxAllowedLucidityForDay(_latestSummary.dayNumber);
            if (lucidity >= 2)
            {
                _lucidityButton.interactable = false;
                _lucidityImage.color = ColorDisabled;
                _lucidityText.text = "<b>Fragmento de 1968 — Lucidez</b> — <color=#D4AF37>MÁXIMO (2/2)</color>";
            }
            else if (lucidity >= maxAllowedLucidity)
            {
                _lucidityButton.interactable = false;
                _lucidityImage.color = ColorDisabled;
                _lucidityText.text = "<b>Fragmento de 1968 — Lucidez</b>\n<color=#D4AF37><b>FRAGMENTO 2 LIBERADO APÓS O DIA 2</b></color>";
            }
            else if (balance < Act1ShiftManager.CostLucidityFragment)
            {
                _lucidityButton.interactable = false;
                _lucidityImage.color = ColorDisabled;
                _lucidityText.text = $"<b>Resgatar Fragmento de 1968 ({Act1ShiftManager.CostLucidityFragment} CR)</b> — <color=#FF9E9E>CR INSUFICIENTE</color>";
            }
            else
            {
                int nextLevel = Mathf.Clamp(lucidity + 1, 1, 2);
                _lucidityButton.interactable = true;
                _lucidityImage.color = ColorViolet;
                _lucidityText.text = $"<b>Resgatar Fragmento de 1968 ({Act1ShiftManager.CostLucidityFragment} CR) — Nível {nextLevel}/2</b>\nRecupera memória de Gabriel Lacerda e libera confronto extra no Dia 3.";
            }
        }

        private static void ConfigureUpgradeButton(
            Button btn,
            Image img,
            TextMeshProUGUI txt,
            bool owned,
            bool canAfford,
            string availableLabel,
            string ownedTag,
            Color accentColor)
        {
            if (owned)
            {
                btn.interactable = false;
                img.color = ColorDisabled;
                txt.text = $"{availableLabel}\n<color=#D4AF37><b>[{ownedTag}]</b></color>";
            }
            else if (!canAfford)
            {
                btn.interactable = false;
                img.color = ColorDisabled;
                txt.text = $"{availableLabel}\n<color=#FF9E9E><b>[CR INSUFICIENTE]</b></color>";
            }
            else
            {
                btn.interactable = true;
                img.color = accentColor;
                txt.text = availableLabel;
            }
        }

        private static string BuildFinalAct1Assessment(int balance, int strikes, int lucidity, int bribes)
        {
            return
                "<b>EXPEDIENTE DO DIA 3 ENCERRADO.</b>\n\n" +
                "Os livros contábeis do Setor de Triagem 7 foram lacrados para apuração final do Ato I.\n\n" +
                $"• <b>Saldo Final Apurado:</b> {balance} CR\n" +
                $"• <b>Autos de Infração:</b> {strikes}/3\n" +
                $"• <b>Lucidez Alcançada:</b> {lucidity}/2\n" +
                $"• <b>Acordos Clandestinos:</b> {bribes}\n\n" +
                "<i>Assine a folha final para conferir o desfecho das suas decisões no Setor 7.</i>";
        }

        private void OnBuyAmpouleClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            if (_shiftManager != null && _shiftManager.TryBuyReinforcedAmpoule())
            {
                SetFeedback("Ampola Reforçada instalada: Tinta Reveladora agora possui 4 gotas diárias.", ColorViolet);
                RefreshAllDisplays();
            }
        }

        private void OnBuyCounterweightClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            if (_shiftManager != null && _shiftManager.TryBuyCalibratedCounterweight())
            {
                SetFeedback("Contrapeso de Latão calibrado: cláusulas decisivas serão destacadas ao pesar relíquias.", ColorOlive);
                RefreshAllDisplays();
            }
        }

        private void OnBuyValveClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            if (_shiftManager != null && _shiftManager.TryBuyHighPressureValve())
            {
                SetFeedback("Válvula de Alta Pressão instalada: despacho de documentos 2x mais rápido.", ColorOlive);
                RefreshAllDisplays();
            }
        }

        private void OnUseTonicClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            if (_shiftManager != null && _shiftManager.TryUseDirectorateTonic())
            {
                SetFeedback("Tônico consumido: -1 Advertência de Kael, porém sua Lucidez diminuiu (-1).", ColorCrimson);
                RefreshAllDisplays();
            }
        }

        private void OnBuyLucidityClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            if (_shiftManager != null && _shiftManager.TryBuyLucidityFragment(out string recoveredMemory))
            {
                SetFeedback($"Fragmento de 1968 recuperado! Lucidez aumentada para {_shiftManager.LucidityLevel}/2.", ColorViolet);
                RefreshAllDisplays();

                if (_memoryModalRoot != null && _memoryBodyText != null)
                {
                    _memoryBodyText.text = recoveredMemory;
                    _memoryModalRoot.SetActive(true);
                }
            }
        }

        private void OnSignAndContinueClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            Action callback = _onSignedCallback;
            _onSignedCallback = null;
            HideLedger();
            callback?.Invoke();
        }

        private void SetFeedback(string message, Color color)
        {
            if (_feedbackText != null)
            {
                _feedbackText.text = message;
                _feedbackText.color = color;
            }
        }

        private void BuildLedgerCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_EndOfDayLedgerCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 110;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _root = new GameObject("Ledger_Backdrop");
            _root.transform.SetParent(canvasObj.transform, false);
            RectTransform bgRect = _root.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            Image bgImg = _root.AddComponent<Image>();

            if (ledgerBackgroundSprite != null)
            {
                bgImg.sprite = ledgerBackgroundSprite;
                bgImg.preserveAspect = false;
                bgImg.color = Color.white;

                // Faixa discreta no topo escuro de madeira
                GameObject topHeader = new GameObject("Ledger_Header");
                topHeader.transform.SetParent(_root.transform, false);
                RectTransform thRect = topHeader.AddComponent<RectTransform>();
                thRect.anchorMin = new Vector2(0.06f, 0.91f);
                thRect.anchorMax = new Vector2(0.94f, 0.985f);
                thRect.offsetMin = Vector2.zero;
                thRect.offsetMax = Vector2.zero;
                topHeader.AddComponent<Image>().color = new Color(0.08f, 0.07f, 0.06f, 0.78f);

                _headerTitleText = CreateText("HeaderTitle", topHeader.transform, new Vector2(0.02f, 0.05f), new Vector2(0.56f, 0.95f), "BALANCETE DO EXPEDIENTE — SETOR 7", 25f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorGold);
                _balanceHeaderBadge = CreateText("BalanceBadge", topHeader.transform, new Vector2(0.57f, 0.05f), new Vector2(0.98f, 0.95f), "SALDO: 0 CR", 21f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, ColorPaperCream);

                // Folha esquerda envelhecida (#1C2026 sobre a arte do papel)
                GameObject artLeftCol = new GameObject("LeftSheet_Accounting");
                artLeftCol.transform.SetParent(_root.transform, false);
                RectTransform alRect = artLeftCol.AddComponent<RectTransform>();
                alRect.anchorMin = new Vector2(0.105f, 0.095f);
                alRect.anchorMax = new Vector2(0.455f, 0.785f);
                alRect.offsetMin = Vector2.zero;
                alRect.offsetMax = Vector2.zero;

                _financialSummaryText = CreateText("FinancialSummary", artLeftCol.transform, new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.97f), string.Empty, 22f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorInkDark);
                _financialSummaryText.enableAutoSizing = true;
                _financialSummaryText.fontSizeMin = 17f;
                _financialSummaryText.fontSizeMax = 23f;

                // Folha direita envelhecida: Requisições, Feedback e Botão Assinar
                GameObject artRightCol = new GameObject("RightSheet_Store");
                artRightCol.transform.SetParent(_root.transform, false);
                RectTransform arRect = artRightCol.AddComponent<RectTransform>();
                arRect.anchorMin = new Vector2(0.542f, 0.095f);
                arRect.anchorMax = new Vector2(0.892f, 0.785f);
                arRect.offsetMin = Vector2.zero;
                arRect.offsetMax = Vector2.zero;

                _storeTitleText = CreateText("StoreTitle", artRightCol.transform, new Vector2(0.02f, 0.91f), new Vector2(0.98f, 0.99f), "REQUISIÇÕES & MEMÓRIA", 21f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorInkDark);

                _storeListContainer = new GameObject("StoreButtonsList");
                _storeListContainer.transform.SetParent(artRightCol.transform, false);
                RectTransform artListRect = _storeListContainer.AddComponent<RectTransform>();
                artListRect.anchorMin = new Vector2(0.02f, 0.19f);
                artListRect.anchorMax = new Vector2(0.98f, 0.90f);
                artListRect.offsetMin = Vector2.zero;
                artListRect.offsetMax = Vector2.zero;

                (_ampouleButton, _ampouleImage, _ampouleText) = CreateStoreRowButton("Btn_Ampoule", _storeListContainer.transform, new Vector2(0f, 0.81f), new Vector2(1f, 0.99f), OnBuyAmpouleClicked);
                (_counterweightButton, _counterweightImage, _counterweightText) = CreateStoreRowButton("Btn_Counterweight", _storeListContainer.transform, new Vector2(0f, 0.61f), new Vector2(1f, 0.79f), OnBuyCounterweightClicked);
                (_valveButton, _valveImage, _valveText) = CreateStoreRowButton("Btn_Valve", _storeListContainer.transform, new Vector2(0f, 0.41f), new Vector2(1f, 0.59f), OnBuyValveClicked);
                (_tonicButton, _tonicImage, _tonicText) = CreateStoreRowButton("Btn_Tonic", _storeListContainer.transform, new Vector2(0f, 0.21f), new Vector2(1f, 0.39f), OnUseTonicClicked);
                (_lucidityButton, _lucidityImage, _lucidityText) = CreateStoreRowButton("Btn_Lucidity", _storeListContainer.transform, new Vector2(0f, 0.01f), new Vector2(1f, 0.19f), OnBuyLucidityClicked);

                _epilogueContainer = new GameObject("EpilogueSummary");
                _epilogueContainer.transform.SetParent(artRightCol.transform, false);
                RectTransform artEpiRect = _epilogueContainer.AddComponent<RectTransform>();
                artEpiRect.anchorMin = new Vector2(0.02f, 0.19f);
                artEpiRect.anchorMax = new Vector2(0.98f, 0.90f);
                artEpiRect.offsetMin = Vector2.zero;
                artEpiRect.offsetMax = Vector2.zero;
                _epilogueText = CreateText("EpilogueText", _epilogueContainer.transform, new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.97f), string.Empty, 22f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorInkDark);
                _epilogueContainer.SetActive(false);

                _feedbackText = CreateText("StoreFeedback", artRightCol.transform, new Vector2(0.02f, 0.12f), new Vector2(0.98f, 0.185f), string.Empty, 16f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorInkDark);

                var (artSignBtn, artSignImg, artSignTxt) = CreateStoreRowButton(
                    "Button_SignAndContinue",
                    artRightCol.transform,
                    new Vector2(0.06f, 0.01f),
                    new Vector2(0.94f, 0.11f),
                    OnSignAndContinueClicked);
                artSignImg.color = ColorOlive;
                artSignTxt.alignment = TextAlignmentOptions.Center;
                artSignTxt.fontSize = 21f;
                _signAndContinueButton = artSignBtn;
                _signAndContinueText = artSignTxt;

                BuildMemoryModal(_root.transform);
                return;
            }

            bgImg.color = ColorBackdrop;

            // Moldura principal
            GameObject borderObj = new GameObject("Ledger_Border");
            borderObj.transform.SetParent(_root.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1580f, 920f);
            Image borderImg = borderObj.AddComponent<Image>();
            borderImg.color = ColorBorderMahogany;

            GameObject paperObj = new GameObject("Ledger_Paper");
            paperObj.transform.SetParent(borderObj.transform, false);
            RectTransform paperRect = paperObj.AddComponent<RectTransform>();
            paperRect.anchorMin = Vector2.zero;
            paperRect.anchorMax = Vector2.one;
            paperRect.offsetMin = new Vector2(10f, 10f);
            paperRect.offsetMax = new Vector2(-10f, -10f);
            Image paperImg = paperObj.AddComponent<Image>();
            paperImg.color = ColorPaperCream;

            // Faixa de cabeçalho (#1C2026)
            GameObject headerObj = new GameObject("Ledger_Header");
            headerObj.transform.SetParent(paperObj.transform, false);
            RectTransform headerRect = headerObj.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 0.89f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.offsetMin = Vector2.zero;
            headerRect.offsetMax = Vector2.zero;
            Image headerImg = headerObj.AddComponent<Image>();
            headerImg.color = ColorHeaderDark;

            _headerTitleText = CreateText("HeaderTitle", headerObj.transform, new Vector2(0.03f, 0.1f), new Vector2(0.58f, 0.9f), "BALANCETE DO EXPEDIENTE — SETOR 7", 30f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorGold);
            _balanceHeaderBadge = CreateText("BalanceBadge", headerObj.transform, new Vector2(0.58f, 0.1f), new Vector2(0.97f, 0.9f), "SALDO: 0 CR", 23f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, ColorPaperCream);

            // Coluna Esquerda: Resumo Contábil
            GameObject leftCol = new GameObject("LeftColumn_Accounting");
            leftCol.transform.SetParent(paperObj.transform, false);
            RectTransform leftRect = leftCol.AddComponent<RectTransform>();
            leftRect.anchorMin = new Vector2(0.03f, 0.14f);
            leftRect.anchorMax = new Vector2(0.45f, 0.86f);
            leftRect.offsetMin = Vector2.zero;
            leftRect.offsetMax = Vector2.zero;
            Image leftBg = leftCol.AddComponent<Image>();
            leftBg.color = new Color32(0xC8, 0xB9, 0x9E, 0xFF); // #C8B99E

            _financialSummaryText = CreateText("FinancialSummary", leftCol.transform, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.96f), string.Empty, 23f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorInkDark);
            _financialSummaryText.enableAutoSizing = true;
            _financialSummaryText.fontSizeMin = 18f;
            _financialSummaryText.fontSizeMax = 24f;

            // Coluna Direita: Loja de Requisições & Memória / Fechamento Ato I
            GameObject rightCol = new GameObject("RightColumn_Store");
            rightCol.transform.SetParent(paperObj.transform, false);
            RectTransform rightRect = rightCol.AddComponent<RectTransform>();
            rightRect.anchorMin = new Vector2(0.47f, 0.14f);
            rightRect.anchorMax = new Vector2(0.97f, 0.86f);
            rightRect.offsetMin = Vector2.zero;
            rightRect.offsetMax = Vector2.zero;

            _storeTitleText = CreateText("StoreTitle", rightCol.transform, new Vector2(0f, 0.91f), new Vector2(1f, 1f), "REQUISIÇÕES & MEMÓRIA", 24f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorInkDark);

            _storeListContainer = new GameObject("StoreButtonsList");
            _storeListContainer.transform.SetParent(rightCol.transform, false);
            RectTransform listRect = _storeListContainer.AddComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0f, 0.08f);
            listRect.anchorMax = new Vector2(1f, 0.90f);
            listRect.offsetMin = Vector2.zero;
            listRect.offsetMax = Vector2.zero;

            (_ampouleButton, _ampouleImage, _ampouleText) = CreateStoreRowButton("Btn_Ampoule", _storeListContainer.transform, new Vector2(0f, 0.81f), new Vector2(1f, 0.99f), OnBuyAmpouleClicked);
            (_counterweightButton, _counterweightImage, _counterweightText) = CreateStoreRowButton("Btn_Counterweight", _storeListContainer.transform, new Vector2(0f, 0.61f), new Vector2(1f, 0.79f), OnBuyCounterweightClicked);
            (_valveButton, _valveImage, _valveText) = CreateStoreRowButton("Btn_Valve", _storeListContainer.transform, new Vector2(0f, 0.41f), new Vector2(1f, 0.59f), OnBuyValveClicked);
            (_tonicButton, _tonicImage, _tonicText) = CreateStoreRowButton("Btn_Tonic", _storeListContainer.transform, new Vector2(0f, 0.21f), new Vector2(1f, 0.39f), OnUseTonicClicked);
            (_lucidityButton, _lucidityImage, _lucidityText) = CreateStoreRowButton("Btn_Lucidity", _storeListContainer.transform, new Vector2(0f, 0.01f), new Vector2(1f, 0.19f), OnBuyLucidityClicked);

            // Painel de epílogo (usado apenas no Dia 3)
            _epilogueContainer = new GameObject("EpilogueSummary");
            _epilogueContainer.transform.SetParent(rightCol.transform, false);
            RectTransform epiRect = _epilogueContainer.AddComponent<RectTransform>();
            epiRect.anchorMin = new Vector2(0f, 0.08f);
            epiRect.anchorMax = new Vector2(1f, 0.90f);
            epiRect.offsetMin = Vector2.zero;
            epiRect.offsetMax = Vector2.zero;
            Image epiBg = _epilogueContainer.AddComponent<Image>();
            epiBg.color = new Color32(0xC8, 0xB9, 0x9E, 0xFF);
            _epilogueText = CreateText("EpilogueText", _epilogueContainer.transform, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), string.Empty, 24f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorInkDark);
            _epilogueContainer.SetActive(false);

            _feedbackText = CreateText("StoreFeedback", rightCol.transform, new Vector2(0f, 0f), new Vector2(1f, 0.08f), string.Empty, 19f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorOlive);

            // Botão principal no rodapé
            var (signBtn, signImg, signTxt) = CreateStoreRowButton(
                "Button_SignAndContinue",
                paperObj.transform,
                new Vector2(0.28f, 0.025f),
                new Vector2(0.72f, 0.115f),
                OnSignAndContinueClicked);
            signImg.color = ColorOlive;
            signTxt.alignment = TextAlignmentOptions.Center;
            signTxt.fontSize = 26f;
            _signAndContinueButton = signBtn;
            _signAndContinueText = signTxt;

            // Sub-modal de Memória Recuperada (Fragmento de 1968)
            BuildMemoryModal(paperObj.transform);
        }

        private void BuildMemoryModal(Transform parent)
        {
            _memoryModalRoot = new GameObject("MemoryFragment_Modal");
            _memoryModalRoot.transform.SetParent(parent, false);
            RectTransform mRect = _memoryModalRoot.AddComponent<RectTransform>();
            mRect.anchorMin = Vector2.zero;
            mRect.anchorMax = Vector2.one;
            mRect.offsetMin = Vector2.zero;
            mRect.offsetMax = Vector2.zero;
            Image mBg = _memoryModalRoot.AddComponent<Image>();
            mBg.color = new Color(0.06f, 0.07f, 0.09f, 0.86f);

            GameObject cardBorder = new GameObject("MemoryBorder");
            cardBorder.transform.SetParent(_memoryModalRoot.transform, false);
            RectTransform cbRect = cardBorder.AddComponent<RectTransform>();
            cbRect.anchorMin = new Vector2(0.5f, 0.5f);
            cbRect.anchorMax = new Vector2(0.5f, 0.5f);
            cbRect.sizeDelta = new Vector2(940f, 480f);
            Image cbImg = cardBorder.AddComponent<Image>();
            cbImg.color = ColorViolet;

            GameObject cardInner = new GameObject("MemoryCard");
            cardInner.transform.SetParent(cardBorder.transform, false);
            RectTransform ciRect = cardInner.AddComponent<RectTransform>();
            ciRect.anchorMin = Vector2.zero;
            ciRect.anchorMax = Vector2.one;
            ciRect.offsetMin = new Vector2(6f, 6f);
            ciRect.offsetMax = new Vector2(-6f, -6f);
            Image ciImg = cardInner.AddComponent<Image>();
            ciImg.color = ColorHeaderDark;

            CreateText("MemoryTitle", cardInner.transform, new Vector2(0.06f, 0.80f), new Vector2(0.94f, 0.94f), "MEMÓRIA RECUPERADA — ARQUIVO DE 1968", 28f, FontStyles.Bold, TextAlignmentOptions.Center, ColorGold);
            _memoryBodyText = CreateText("MemoryBody", cardInner.transform, new Vector2(0.06f, 0.22f), new Vector2(0.94f, 0.78f), string.Empty, 23f, FontStyles.Italic, TextAlignmentOptions.MidlineLeft, ColorPaperCream);

            var (_, closeImg, closeTxt) = CreateStoreRowButton(
                "Btn_CloseMemory",
                cardInner.transform,
                new Vector2(0.32f, 0.05f),
                new Vector2(0.68f, 0.17f),
                () => _memoryModalRoot.SetActive(false));
            closeImg.color = ColorViolet;
            closeTxt.text = "FECHAR MEMÓRIA";
            closeTxt.alignment = TextAlignmentOptions.Center;

            _memoryModalRoot.SetActive(false);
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
            ConfigureTmp(tmp, content, fontSize, style, alignment, color);
            return tmp;
        }

        private (Button btn, Image img, TextMeshProUGUI txt) CreateStoreRowButton(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image img = obj.AddComponent<Image>();
            img.color = ColorOlive;

            Button btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(obj.transform, false);
            RectTransform txtRect = txtObj.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(16f, 6f);
            txtRect.offsetMax = new Vector2(-16f, -6f);

            TextMeshProUGUI txt = txtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(txt, string.Empty, 19f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, Color.white);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 15f;
            txt.fontSizeMax = 21f;

            return (btn, img, txt);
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
