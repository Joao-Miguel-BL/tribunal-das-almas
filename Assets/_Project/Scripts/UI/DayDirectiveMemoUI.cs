using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Memorando de Diretriz do Dia fixado no topo direito do campo visual (papel creme #DFD5C0),
    /// exibindo objetivamente a regra-chave do expediente corrente (Dia 1, 2 ou 3) sem cobrir
    /// os documentos da bancada nem a Balança do Pesar.
    /// </summary>
    public class DayDirectiveMemoUI : MonoBehaviour
    {
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xF5);   // #DFD5C0
        private static readonly Color ColorBorderMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF); // #2E231E
        private static readonly Color ColorInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);      // #1C2026
        private static readonly Color ColorPinGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);      // #D4AF37

        [Header("Referências (Opcional)")]
        [SerializeField] private TMP_FontAsset customFontAsset;

        private Canvas _canvas;
        private GameObject _memoRoot;
        private TextMeshProUGUI _memoText;
        private int _currentDay = 1;

        private void Awake()
        {
            BuildCanvas();
            SetDay(_currentDay);
        }

        private void Update()
        {
            if (_memoRoot == null)
            {
                return;
            }

            bool shouldHide = MainMenuUI.IsMenuOrTitleCardOpen ||
                              PauseMenuUI.IsPaused ||
                              GameOverUI.IsGameOverOpen ||
                              EndingScreenUI.IsEndingOpen ||
                              EndOfDayLedgerUI.IsLedgerOpen;

            if (_memoRoot.activeSelf == shouldHide)
            {
                _memoRoot.SetActive(!shouldHide);
            }
        }

        /// <summary>
        /// Atualiza o texto da diretriz para o dia especificado (1, 2 ou 3).
        /// </summary>
        public void SetDay(int dayNumber)
        {
            _currentDay = Mathf.Clamp(dayNumber, 1, 3);
            BuildCanvas();

            if (_memoText != null)
            {
                _memoText.text = GetDirectiveText(_currentDay);
            }
        }

        private static string GetDirectiveText(int day)
        {
            return day switch
            {
                1 => "<b>DIRETRIZ DIA 1:</b> Cruze Certidão × Extrato Anexo. Contradição = Expurgo | Sacrifício comprovado = Repouso | Comum = Reencarnação.",
                2 => "<b>DIRETRIZ DIA 2:</b> Balança, Relíquias, Tinta e Interfone ativos. Consulte o Manual [M] antes de carimbar.",
                _ => "<b>DIRETRIZ DIA 3:</b> Auditoria 1968. Verifique tarjas com Tinta antes de despachar qualquer dossiê ligado ao incêndio."
            };
        }

        private void BuildCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("UI_DayDirectiveMemoCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 72;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _memoRoot = new GameObject("Memo_Border");
            _memoRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform borderRect = _memoRoot.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.605f, 0.912f);
            borderRect.anchorMax = new Vector2(0.988f, 0.988f);
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;
            Image borderImg = _memoRoot.AddComponent<Image>();
            borderImg.color = ColorBorderMahogany;
            borderImg.raycastTarget = false;

            GameObject paperObj = new GameObject("Memo_CreamPaper");
            paperObj.transform.SetParent(_memoRoot.transform, false);
            RectTransform paperRect = paperObj.AddComponent<RectTransform>();
            paperRect.anchorMin = Vector2.zero;
            paperRect.anchorMax = Vector2.one;
            paperRect.offsetMin = new Vector2(3f, 3f);
            paperRect.offsetMax = new Vector2(-3f, -3f);
            Image paperImg = paperObj.AddComponent<Image>();
            paperImg.color = ColorPaperCream;
            paperImg.raycastTarget = false;

            // Pino dourado simulando bilhete pregado
            GameObject pinObj = new GameObject("Memo_Pin");
            pinObj.transform.SetParent(paperObj.transform, false);
            RectTransform pinRect = pinObj.AddComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(0.01f, 0.72f);
            pinRect.anchorMax = new Vector2(0.024f, 0.92f);
            pinRect.offsetMin = Vector2.zero;
            pinRect.offsetMax = Vector2.zero;
            Image pinImg = pinObj.AddComponent<Image>();
            pinImg.color = ColorPinGold;
            pinImg.raycastTarget = false;

            GameObject textObj = new GameObject("Memo_Text");
            textObj.transform.SetParent(paperObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0.032f, 0.06f);
            textRect.anchorMax = new Vector2(0.985f, 0.94f);
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            _memoText = textObj.AddComponent<TextMeshProUGUI>();
            if (customFontAsset != null)
            {
                _memoText.font = customFontAsset;
            }
            else if (_memoText.font == null && TMP_Settings.defaultFontAsset != null)
            {
                _memoText.font = TMP_Settings.defaultFontAsset;
            }

            _memoText.text = GetDirectiveText(_currentDay);
            _memoText.fontSize = 17f;
            _memoText.enableAutoSizing = true;
            _memoText.fontSizeMin = 13f;
            _memoText.fontSizeMax = 18f;
            _memoText.fontStyle = FontStyles.Normal;
            _memoText.alignment = TextAlignmentOptions.MidlineLeft;
            _memoText.textWrappingMode = TextWrappingModes.Normal;
            _memoText.color = ColorInkDark;
            _memoText.raycastTarget = false;
        }
    }
}
