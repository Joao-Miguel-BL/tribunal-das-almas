using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TribunalDasAlmas.Mechanics
{
    /// <summary>
    /// As 3 Lembranças físicas colecionáveis concedidas por escolhas compassivas / lúcidas.
    /// </summary>
    public enum KeepsakeId
    {
        ZulmiraButton = 0,
        ValdirHand = 1,
        ClaraKeychain = 2
    }

    /// <summary>
    /// Gerencia as Lembranças físicas pousadas na borda superior-esquerda da mesa (acima da Balança),
    /// aplicando bônus passivos reais na gameplay, brilho de desbloqueio e tooltip ao passar o mouse.
    /// </summary>
    public class DeskKeepsakesController : MonoBehaviour
    {
        private const string PropsSortingLayerName = "20_DeskProps_Fixed";
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);
        private static readonly Color ColorDarkBg = new Color32(0x1C, 0x20, 0x26, 0xF0);
        private static readonly Color ColorCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);

        [Header("Sprites Pixel Art das Lembranças (Bloco 7C)")]
        [SerializeField] private Sprite zulmiraButtonSprite;
        [SerializeField] private Sprite valdirHandSprite;
        [SerializeField] private Sprite claraKeychainSprite;

        [Header("Referências")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private TMP_FontAsset titleFontAsset;
        [SerializeField] private TMP_FontAsset uiFontAsset;

        private class KeepsakeSlot
        {
            public KeepsakeId Id;
            public string Title;
            public string BonusDescription;
            public GameObject Root;
            public SpriteRenderer Renderer;
            public SpriteRenderer GlowRenderer;
            public BoxCollider2D Collider;
            public Vector3 BaseScale;
        }

        private readonly KeepsakeSlot[] _slots = new KeepsakeSlot[3];
        private readonly bool[] _unlocked = new bool[3];
        private readonly List<UnityEngine.Object> _generatedResources = new List<UnityEngine.Object>();

        private Canvas _overlayCanvas;
        private GameObject _tooltipRoot;
        private RectTransform _tooltipRect;
        private TextMeshProUGUI _tooltipText;

        private GameObject _toastRoot;
        private TextMeshProUGUI _toastText;
        private Coroutine _toastCoroutine;
        private Sprite _fallbackGlowSprite;

        public bool HasZulmiraButton => _unlocked[(int)KeepsakeId.ZulmiraButton];
        public bool HasValdirHand => _unlocked[(int)KeepsakeId.ValdirHand];
        public bool HasClaraKeychain => _unlocked[(int)KeepsakeId.ClaraKeychain];

        public float SanityLossMultiplier => HasZulmiraButton ? 0.85f : 1.0f;
        public float BonusShiftSeconds => HasValdirHand ? 8f : 0f;
        public int BonusInkCharges => HasClaraKeychain ? 1 : 0;

        public int UnlockedCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _unlocked.Length; i++)
                {
                    if (_unlocked[i]) c++;
                }
                return c;
            }
        }

        public event Action<KeepsakeId> OnKeepsakeUnlocked;

        private void Awake()
        {
            EnsureSlotsBuilt();
            BuildOverlayCanvas();
            RefreshSlotVisuals();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _generatedResources.Count; i++)
            {
                if (_generatedResources[i] != null)
                {
                    Destroy(_generatedResources[i]);
                }
            }
            _generatedResources.Clear();
        }

        private void Update()
        {
            UpdateHoverTooltip();
        }

        public void ResetAllKeepsakes()
        {
            EnsureSlotsBuilt();
            for (int i = 0; i < _unlocked.Length; i++)
            {
                _unlocked[i] = false;
            }

            RefreshSlotVisuals();
            HideTooltip();
        }

        public int GetUnlockMask()
        {
            int mask = 0;
            for (int i = 0; i < _unlocked.Length; i++)
            {
                if (_unlocked[i]) mask |= (1 << i);
            }
            return mask;
        }

        public void RestoreUnlockMask(int mask)
        {
            EnsureSlotsBuilt();
            for (int i = 0; i < _unlocked.Length; i++)
            {
                _unlocked[i] = (mask & (1 << i)) != 0;
            }
            RefreshSlotVisuals();
        }

        public bool HasKeepsake(KeepsakeId id)
        {
            int idx = (int)id;
            return idx >= 0 && idx < _unlocked.Length && _unlocked[idx];
        }

        /// <summary>
        /// Concede uma Lembrança física na mesa, com brilho de desbloqueio e aviso curto.
        /// Retorna true somente na primeira vez que a lembrança é desbloqueada.
        /// </summary>
        public bool UnlockKeepsake(KeepsakeId id)
        {
            EnsureSlotsBuilt();
            BuildOverlayCanvas();

            int idx = (int)id;
            if (idx < 0 || idx >= _unlocked.Length || _unlocked[idx])
            {
                return false;
            }

            _unlocked[idx] = true;
            RefreshSlotVisuals();

            KeepsakeSlot slot = _slots[idx];
            if (slot != null && gameObject.activeInHierarchy)
            {
                StartCoroutine(PlayUnlockGlowRoutine(slot));
                ShowUnlockToast(slot);
            }

            AudioManager.Instance?.PlayScaleResult(KarmicWeightType.AltruisticLevitation);
            Debug.Log($"[DeskKeepsakesController] Lembrança obtida: {slot?.Title} ({slot?.BonusDescription}).");
            OnKeepsakeUnlocked?.Invoke(id);
            return true;
        }

        private void RefreshSlotVisuals()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null && _slots[i].Root != null)
                {
                    _slots[i].Root.SetActive(_unlocked[i]);
                }
            }
        }

        private IEnumerator PlayUnlockGlowRoutine(KeepsakeSlot slot)
        {
            if (slot == null || slot.Root == null)
            {
                yield break;
            }

            if (slot.GlowRenderer != null)
            {
                slot.GlowRenderer.enabled = true;
            }

            const float duration = 1.25f;
            float elapsed = 0f;
            while (elapsed < duration && slot.Root != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = Mathf.Sin(t * Mathf.PI);

                slot.Root.transform.localScale = slot.BaseScale * (1f + pulse * 0.28f);
                if (slot.GlowRenderer != null)
                {
                    slot.GlowRenderer.color = new Color(ColorGold.r, ColorGold.g, ColorGold.b, pulse * 0.75f);
                }
                yield return null;
            }

            if (slot.Root != null)
            {
                slot.Root.transform.localScale = slot.BaseScale;
            }

            if (slot.GlowRenderer != null)
            {
                slot.GlowRenderer.enabled = false;
            }
        }

        private void ShowUnlockToast(KeepsakeSlot slot)
        {
            if (_toastRoot == null || _toastText == null || slot == null)
            {
                return;
            }

            if (_toastCoroutine != null)
            {
                StopCoroutine(_toastCoroutine);
            }

            _toastText.text = $"LEMBRANÇA OBTIDA: <b>{slot.Title}</b>\n<color=#DFD5C0>{slot.BonusDescription}</color>";
            _toastCoroutine = StartCoroutine(ToastVisibilityRoutine());
        }

        private IEnumerator ToastVisibilityRoutine()
        {
            _toastRoot.SetActive(true);
            yield return new WaitForSecondsRealtime(3.6f);
            _toastRoot.SetActive(false);
            _toastCoroutine = null;
        }

        private void UpdateHoverTooltip()
        {
            if (_tooltipRoot == null)
            {
                return;
            }

            bool overlayBlocks =
                MainMenuUI.IsMenuOrTitleCardOpen ||
                PauseMenuUI.IsPaused ||
                GameOverUI.IsGameOverOpen ||
                EndingScreenUI.IsEndingOpen ||
                KaelBriefingController.IsAnyModalOpen ||
                AuditorManualUI.IsManualOpen ||
                IntercomController.IsPanelOpen ||
                EndOfDayLedgerUI.IsLedgerOpen ||
                Act1NarrativeBeatsController.IsInterludeOpen;

            if (overlayBlocks || !ResolveCameraIfNeeded() || !TryReadPointerScreenPos(out Vector2 screenPos))
            {
                HideTooltip();
                return;
            }

            float depth = Mathf.Abs(targetCamera.transform.position.z - transform.position.z);
            Vector3 worldPos = targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, depth));
            Vector2 point2D = new Vector2(worldPos.x, worldPos.y);

            KeepsakeSlot hovered = null;
            for (int i = 0; i < _slots.Length; i++)
            {
                KeepsakeSlot s = _slots[i];
                if (s != null && s.Root != null && s.Root.activeSelf && s.Collider != null && s.Collider.OverlapPoint(point2D))
                {
                    hovered = s;
                    break;
                }
            }

            if (hovered == null)
            {
                HideTooltip();
                return;
            }

            _tooltipRoot.SetActive(true);
            _tooltipText.text = $"<b>{hovered.Title}</b>\n{hovered.BonusDescription}";

            if (_tooltipRect != null)
            {
                Vector2 clamped = new Vector2(
                    Mathf.Clamp(screenPos.x + 18f, 16f, Mathf.Max(20f, Screen.width - 360f)),
                    Mathf.Clamp(screenPos.y - 14f, 100f, Mathf.Max(110f, Screen.height - 20f)));
                _tooltipRect.position = clamped;
            }
        }

        private void HideTooltip()
        {
            if (_tooltipRoot != null && _tooltipRoot.activeSelf)
            {
                _tooltipRoot.SetActive(false);
            }
        }

        private void EnsureSlotsBuilt()
        {
            if (_slots[0] != null)
            {
                return;
            }

            EnsureFallbackSprites();

            // Se a ferramenta Editor ainda não tiver posicionado sobre a mesa, auto-alinha na borda superior-esquerda da mesa
            if (transform.localPosition == Vector3.zero)
            {
                GameObject deskObj = GameObject.Find("ZoneC_DeskSurface/Desk_FeltSurface");
                SpriteRenderer deskSr = deskObj != null ? deskObj.GetComponent<SpriteRenderer>() : null;
                if (deskSr != null)
                {
                    Bounds b = deskSr.bounds;
                    transform.position = new Vector3(
                        Mathf.Lerp(b.min.x, b.max.x, 0.125f),
                        Mathf.Lerp(b.min.y, b.max.y, 0.875f),
                        0f);
                }
                else
                {
                    transform.position = new Vector3(-6.4f, 0.55f, 0f);
                }
            }

            (KeepsakeId id, string goName, string title, string bonus, Sprite sprite, float xOffset)[] defs =
            {
                (KeepsakeId.ZulmiraButton, "Keepsake_ZulmiraButton", "Botão de Latão da Zulmira", "Passivo: -15% de perda de sanidade.", zulmiraButtonSprite != null ? zulmiraButtonSprite : CreateFallbackKeepsakeSprite(KeepsakeId.ZulmiraButton), -0.95f),
                (KeepsakeId.ValdirHand, "Keepsake_ValdirHand", "Ponteiro Derretido do Valdir", "Passivo: +8s extras em cada expediente.", valdirHandSprite != null ? valdirHandSprite : CreateFallbackKeepsakeSprite(KeepsakeId.ValdirHand), 0.0f),
                (KeepsakeId.ClaraKeychain, "Keepsake_ClaraKeychain", "Chaveiro do Arquivo da Clara", "Passivo: +1 gota diária de Tinta Reveladora.", claraKeychainSprite != null ? claraKeychainSprite : CreateFallbackKeepsakeSprite(KeepsakeId.ClaraKeychain), 0.95f)
            };

            string sortingLayer = ResolveSortingLayerOrDefault(PropsSortingLayerName);

            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];
                Transform existing = transform.Find(def.goName);
                GameObject rootObj = existing != null ? existing.gameObject : new GameObject(def.goName);
                if (existing == null)
                {
                    rootObj.transform.SetParent(transform, false);
                }

                rootObj.transform.localPosition = new Vector3(def.xOffset, 0f, 0f);
                rootObj.transform.localRotation = Quaternion.identity;

                SpriteRenderer sr = rootObj.GetComponent<SpriteRenderer>();
                if (sr == null) sr = rootObj.AddComponent<SpriteRenderer>();
                sr.sprite = def.sprite;
                sr.sortingLayerName = sortingLayer;
                sr.sortingOrder = 6;
                sr.color = Color.white;

                float maxDim = 0.72f;
                Vector2 raw = sr.sprite != null ? sr.sprite.bounds.size : Vector2.one;
                float fit = Mathf.Min(
                    raw.x > 0.001f ? maxDim / raw.x : 1f,
                    raw.y > 0.001f ? maxDim / raw.y : 1f);
                Vector3 baseScale = new Vector3(fit, fit, 1f);
                rootObj.transform.localScale = baseScale;

                BoxCollider2D col = rootObj.GetComponent<BoxCollider2D>();
                if (col == null) col = rootObj.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(
                    Mathf.Max(0.75f, raw.x * 1.15f),
                    Mathf.Max(0.75f, raw.y * 1.15f));

                Transform glowTf = rootObj.transform.Find("UnlockGlow");
                GameObject glowObj = glowTf != null ? glowTf.gameObject : new GameObject("UnlockGlow");
                if (glowTf == null)
                {
                    glowObj.transform.SetParent(rootObj.transform, false);
                }
                glowObj.transform.localPosition = Vector3.zero;
                glowObj.transform.localScale = new Vector3(1.55f, 1.55f, 1f);

                SpriteRenderer glowSr = glowObj.GetComponent<SpriteRenderer>();
                if (glowSr == null) glowSr = glowObj.AddComponent<SpriteRenderer>();
                glowSr.sprite = _fallbackGlowSprite;
                glowSr.sortingLayerName = sortingLayer;
                glowSr.sortingOrder = 5;
                glowSr.color = ColorGold;
                glowSr.enabled = false;

                _slots[i] = new KeepsakeSlot
                {
                    Id = def.id,
                    Title = def.title,
                    BonusDescription = def.bonus,
                    Root = rootObj,
                    Renderer = sr,
                    GlowRenderer = glowSr,
                    Collider = col,
                    BaseScale = baseScale
                };
            }
        }

        private void BuildOverlayCanvas()
        {
            if (_overlayCanvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("UI_DeskKeepsakesCanvas");
            canvasObj.transform.SetParent(transform, false);

            _overlayCanvas = canvasObj.AddComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.sortingOrder = 85;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Tooltip de mouse
            _tooltipRoot = new GameObject("Keepsake_Tooltip");
            _tooltipRoot.transform.SetParent(canvasObj.transform, false);
            _tooltipRect = _tooltipRoot.AddComponent<RectTransform>();
            _tooltipRect.pivot = new Vector2(0f, 1f);
            _tooltipRect.sizeDelta = new Vector2(340f, 82f);
            Image tipBorder = _tooltipRoot.AddComponent<Image>();
            tipBorder.color = ColorGold;
            tipBorder.raycastTarget = false;

            GameObject tipInner = new GameObject("Inner");
            tipInner.transform.SetParent(_tooltipRoot.transform, false);
            RectTransform tiRect = tipInner.AddComponent<RectTransform>();
            tiRect.anchorMin = Vector2.zero;
            tiRect.anchorMax = Vector2.one;
            tiRect.offsetMin = new Vector2(2f, 2f);
            tiRect.offsetMax = new Vector2(-2f, -2f);
            Image tipBg = tipInner.AddComponent<Image>();
            tipBg.color = ColorDarkBg;
            tipBg.raycastTarget = false;

            GameObject tipTxtObj = new GameObject("Text");
            tipTxtObj.transform.SetParent(tipInner.transform, false);
            RectTransform ttRect = tipTxtObj.AddComponent<RectTransform>();
            ttRect.anchorMin = Vector2.zero;
            ttRect.anchorMax = Vector2.one;
            ttRect.offsetMin = new Vector2(10f, 6f);
            ttRect.offsetMax = new Vector2(-10f, -6f);
            _tooltipText = tipTxtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_tooltipText, string.Empty, 16f, TextAlignmentOptions.MidlineLeft, ColorCream);
            _tooltipRoot.SetActive(false);

            // Toast de desbloqueio
            _toastRoot = new GameObject("Keepsake_UnlockToast");
            _toastRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform toastRect = _toastRoot.AddComponent<RectTransform>();
            toastRect.anchorMin = new Vector2(0.32f, 0.845f);
            toastRect.anchorMax = new Vector2(0.68f, 0.915f);
            toastRect.offsetMin = Vector2.zero;
            toastRect.offsetMax = Vector2.zero;
            Image toastBorder = _toastRoot.AddComponent<Image>();
            toastBorder.color = ColorGold;
            toastBorder.raycastTarget = false;

            GameObject toastInner = new GameObject("Inner");
            toastInner.transform.SetParent(_toastRoot.transform, false);
            RectTransform tsiRect = toastInner.AddComponent<RectTransform>();
            tsiRect.anchorMin = Vector2.zero;
            tsiRect.anchorMax = Vector2.one;
            tsiRect.offsetMin = new Vector2(3f, 3f);
            tsiRect.offsetMax = new Vector2(-3f, -3f);
            Image toastBg = toastInner.AddComponent<Image>();
            toastBg.color = ColorDarkBg;
            toastBg.raycastTarget = false;

            GameObject toastTxtObj = new GameObject("Text");
            toastTxtObj.transform.SetParent(toastInner.transform, false);
            RectTransform tstRect = toastTxtObj.AddComponent<RectTransform>();
            tstRect.anchorMin = Vector2.zero;
            tstRect.anchorMax = Vector2.one;
            tstRect.offsetMin = new Vector2(12f, 4f);
            tstRect.offsetMax = new Vector2(-12f, -4f);
            _toastText = toastTxtObj.AddComponent<TextMeshProUGUI>();
            ConfigureTmp(_toastText, string.Empty, 17f, TextAlignmentOptions.Center, ColorGold);
            _toastRoot.SetActive(false);
        }

        private void ConfigureTmp(TextMeshProUGUI tmp, string text, float fontSize, TextAlignmentOptions align, Color color)
        {
            TMP_FontAsset uiFont = uiFontAsset != null ? uiFontAsset : Act1TypographyRuntime.UiFont;
            if (uiFont != null)
            {
                tmp.font = uiFont;
            }
            else if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 12f;
            tmp.fontSizeMax = fontSize;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = color;
            tmp.raycastTarget = false;
        }

        private void EnsureFallbackSprites()
        {
            if (_fallbackGlowSprite != null)
            {
                return;
            }

            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float r = size * 0.48f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(1f - (d / r));
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _fallbackGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            _generatedResources.Add(tex);
            _generatedResources.Add(_fallbackGlowSprite);
        }

        private Sprite CreateFallbackKeepsakeSprite(KeepsakeId id)
        {
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] px = new Color32[size * size];
            Color32 outline = new Color32(0x1C, 0x20, 0x26, 0xFF);
            Color32 gold = new Color32(0xD4, 0xAF, 0x37, 0xFF);
            Color32 goldDark = new Color32(0x8D, 0x6E, 0x1E, 0xFF);
            Color32 steel = new Color32(0x70, 0x7A, 0x88, 0xFF);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - 15.5f;
                    float dy = y - 15.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (id == KeepsakeId.ZulmiraButton)
                    {
                        if (dist <= 12f && dist >= 10f) px[y * size + x] = outline;
                        else if (dist < 10f)
                        {
                            bool hole = (Mathf.Abs(dx) > 2f && Mathf.Abs(dx) < 4.5f && Mathf.Abs(dy) > 2f && Mathf.Abs(dy) < 4.5f);
                            px[y * size + x] = hole ? outline : (dist > 7.5f ? goldDark : gold);
                        }
                    }
                    else if (id == KeepsakeId.ValdirHand)
                    {
                        bool hub = dist <= 4.5f;
                        bool needle = Mathf.Abs(dx) <= 1.8f && dy >= -2f && dy <= 12f;
                        if (hub || needle)
                        {
                            bool edge = (Mathf.Abs(dx) > 1.0f && !hub) || (dist > 3.2f && dist <= 4.5f);
                            px[y * size + x] = edge ? outline : gold;
                        }
                    }
                    else
                    {
                        bool ring = dist >= 7f && dist <= 10.5f && y >= 14;
                        bool tag = Mathf.Abs(dx) <= 4f && y >= 4 && y <= 14;
                        if (ring || tag)
                        {
                            bool edge = (Mathf.Abs(dx) >= 3.2f && y <= 14) || y == 4;
                            px[y * size + x] = edge ? outline : (ring ? steel : goldDark);
                        }
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
            _generatedResources.Add(tex);
            _generatedResources.Add(sp);
            return sp;
        }

        private bool ResolveCameraIfNeeded()
        {
            if (targetCamera != null)
            {
                return true;
            }

            targetCamera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            return targetCamera != null;
        }

        private static bool TryReadPointerScreenPos(out Vector2 screenPos)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                screenPos = Vector2.zero;
                return false;
            }
            screenPos = mouse.position.ReadValue();
            return true;
#else
            screenPos = Input.mousePosition;
            return true;
#endif
        }

        private static string ResolveSortingLayerOrDefault(string layerName)
        {
            return SortingLayer.NameToID(layerName) != 0 ? layerName : "Default";
        }
    }
}
