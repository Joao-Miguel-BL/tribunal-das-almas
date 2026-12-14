using System.Collections;
using TribunalDasAlmas.Core;
using UnityEngine;

namespace TribunalDasAlmas.Mechanics
{
    /// <summary>
    /// Exibição de retrato na cabine do guichê (Zona A — atrás do vidro aramado):
    /// - Se o caso possuir customPortrait (ex.: os 6 NPCs fixos da história), renderiza a arte exclusiva.
    /// - Caso contrário (almas procedurais), monta um retrato Paper-Doll em 5 camadas Pixel Art
    ///   determinístico a partir do modularPortraitSeed.
    /// </summary>
    public class ModularPortraitView : MonoBehaviour
    {
        public const string BoothSortingLayerName = "00_Background_Booth";

        // Paleta sóbria anos 1960 para composição modular
        private static readonly Color[] SkinTones =
        {
            new Color32(0xD8, 0xBE, 0xA6, 0xFF), // Clara pálida
            new Color32(0xC2, 0x9E, 0x7E, 0xFF), // Morena clara
            new Color32(0x9C, 0x76, 0x58, 0xFF), // Parda sóbria
            new Color32(0x6D, 0x4E, 0x3A, 0xFF)  // Retinta sob penumbra
        };

        private static readonly Color[] OutfitTones =
        {
            new Color32(0x34, 0x3C, 0x47, 0xFF), // Ardósia (#343C47)
            new Color32(0x4A, 0x54, 0x48, 0xFF), // Oliva (#4A5448)
            new Color32(0x2E, 0x23, 0x1E, 0xFF), // Mogno (#2E231E)
            new Color32(0x7C, 0x74, 0x67, 0xFF)  // Cinza burocrático
        };

        private static readonly Color[] HairTones =
        {
            new Color32(0x1C, 0x20, 0x26, 0xFF), // Preto carvão (#1C2026)
            new Color32(0x3B, 0x28, 0x20, 0xFF), // Castanho escuro
            new Color32(0x5E, 0x47, 0x38, 0xFF), // Castanho médio
            new Color32(0x8E, 0x8C, 0x86, 0xFF), // Grisalho
            new Color32(0xA6, 0x9B, 0x86, 0xFF)  // Loiro envelhecido / palha
        };

        [Header("Referências")]
        [SerializeField] private VerticalSliceGameManager gameManager;
        [SerializeField] private Transform slideContainer;
        [SerializeField] private SpriteRenderer customPortraitRenderer;

        [Header("Camadas Paper-Doll (5 Camadas Modulares)")]
        [SerializeField] private SpriteRenderer faceLayerRenderer;
        [SerializeField] private SpriteRenderer outfitLayerRenderer;
        [SerializeField] private SpriteRenderer eyesLayerRenderer;
        [SerializeField] private SpriteRenderer hairLayerRenderer;
        [SerializeField] private SpriteRenderer detailLayerRenderer;

        [Header("Sprites Modulares (31 Camadas em Assets/_Project/Art/Portraits/Modular/)")]
        [SerializeField] private Sprite[] baseFaces = new Sprite[0];
        [SerializeField] private Sprite[] outfits = new Sprite[0];
        [SerializeField] private Sprite[] eyesExpressions = new Sprite[0];
        [SerializeField] private Sprite[] hairAndHats = new Sprite[0];
        [SerializeField] private Sprite[] details = new Sprite[0];

        [Header("Enquadramento e Transição no Guichê")]
        [SerializeField] private float customPortraitMaxWidth = 7.8f;
        [SerializeField] private float customPortraitMaxHeight = 6.75f;
        [SerializeField] private float modularTargetHeight = 6.2f;
        [SerializeField] private bool alignBottomToSill = true;
        [SerializeField] private float sillLocalY = -3.55f;
        [SerializeField] private bool clipInsideWindowMask = true;
        [SerializeField] private float slideInOffsetX = -1.1f;
        [SerializeField] private float slideInDuration = 0.35f;
        [SerializeField] private float slideOutDuration = 0.22f;

        private Coroutine _transitionCoroutine;
        private float _currentAlpha = 1f;
        private Color _faceColor = Color.white;
        private Color _outfitColor = Color.white;
        private Color _hairColor = Color.white;
        private bool _isCustomMode;

        private void Awake()
        {
            ResolveDependencies();
            EnsureRenderersStructure();
            ApplyAlphaToActiveRenderers(0f);
        }

        private void OnEnable()
        {
            ResolveDependencies();
            SubscribeEvents();
        }

        private void Start()
        {
            ResolveDependencies();
            SubscribeEvents();

            if (gameManager != null && gameManager.CurrentCase != null)
            {
                ShowPortraitForCase(gameManager.CurrentCase, instant: true);
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        /// <summary>
        /// Exibe o retrato exclusivo ou monta a combinação modular do caso informado.
        /// </summary>
        public void ShowPortraitForCase(SoulCaseData caseData, bool instant = false)
        {
            if (caseData == null)
            {
                HidePortraitImmediate();
                return;
            }

            EnsureRenderersStructure();

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            if (caseData.customPortrait != null)
            {
                ConfigureCustomPortrait(caseData.customPortrait);
            }
            else
            {
                int seed = caseData.modularPortraitSeed != 0
                    ? caseData.modularPortraitSeed
                    : (!string.IsNullOrEmpty(caseData.soulName) ? caseData.soulName.GetHashCode() : 1968);
                ConfigureModularPortrait(seed);
            }

            if (instant || !gameObject.activeInHierarchy)
            {
                if (slideContainer != null)
                {
                    slideContainer.localPosition = Vector3.zero;
                }
                ApplyAlphaToActiveRenderers(1f);
            }
            else
            {
                _transitionCoroutine = StartCoroutine(AnimatePortraitInRoutine());
            }
        }

        /// <summary>
        /// Oculta o retrato com transição suave ao despachar a alma.
        /// </summary>
        public void HidePortraitAnimated()
        {
            if (!gameObject.activeInHierarchy)
            {
                HidePortraitImmediate();
                return;
            }

            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
            }

            _transitionCoroutine = StartCoroutine(AnimatePortraitOutRoutine());
        }

        public void HidePortraitImmediate()
        {
            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            if (slideContainer != null)
            {
                slideContainer.localPosition = Vector3.zero;
            }

            ApplyAlphaToActiveRenderers(0f);
            SetAllRenderersEnabled(false);
        }

        private void ConfigureCustomPortrait(Sprite portraitSprite)
        {
            _isCustomMode = true;
            SetModularRenderersEnabled(false);

            if (customPortraitRenderer != null)
            {
                customPortraitRenderer.gameObject.SetActive(true);
                customPortraitRenderer.sprite = portraitSprite;
                customPortraitRenderer.enabled = true;
                customPortraitRenderer.flipX = false;
                customPortraitRenderer.sortingLayerName = SortingLayer.NameToID(BoothSortingLayerName) != 0
                    ? BoothSortingLayerName
                    : "Default";
                customPortraitRenderer.sortingOrder = -15;
                customPortraitRenderer.maskInteraction = clipInsideWindowMask
                    ? SpriteMaskInteraction.VisibleInsideMask
                    : SpriteMaskInteraction.None;

                Vector2 spriteSize = portraitSprite.bounds.size;
                float scaleX = spriteSize.x > 0.001f ? customPortraitMaxWidth / spriteSize.x : 1f;
                float scaleY = spriteSize.y > 0.001f ? customPortraitMaxHeight / spriteSize.y : 1f;
                float fitScale = Mathf.Min(scaleX, scaleY);
                float scaledHeight = spriteSize.y * fitScale;
                float targetLocalY = alignBottomToSill
                    ? (sillLocalY + (scaledHeight * 0.5f) - 0.06f)
                    : 0.35f;

                customPortraitRenderer.transform.localRotation = Quaternion.identity;
                customPortraitRenderer.transform.localScale = new Vector3(fitScale, fitScale, 1f);
                customPortraitRenderer.transform.localPosition = new Vector3(0f, targetLocalY, 0f);
            }
        }

        private void ConfigureModularPortrait(int seed)
        {
            _isCustomMode = false;
            if (customPortraitRenderer != null)
            {
                customPortraitRenderer.enabled = false;
                customPortraitRenderer.gameObject.SetActive(false);
            }

            System.Random rng = new System.Random(seed);

            Sprite faceSprite = PickArraySprite(baseFaces, rng);
            Sprite outfitSprite = PickArraySprite(outfits, rng);
            Sprite eyesSprite = PickArraySprite(eyesExpressions, rng);
            Sprite hairSprite = PickArraySprite(hairAndHats, rng);
            Sprite detailSprite = PickArraySprite(details, rng);

            _faceColor = SkinTones[rng.Next(0, SkinTones.Length)];
            _outfitColor = OutfitTones[rng.Next(0, OutfitTones.Length)];
            _hairColor = HairTones[rng.Next(0, HairTones.Length)];

            float modularScale = 1f;
            Sprite refSprite = faceSprite != null ? faceSprite : outfitSprite;
            if (refSprite != null && refSprite.bounds.size.y > 0.001f)
            {
                modularScale = modularTargetHeight / refSprite.bounds.size.y;
            }

            SetupModularLayer(faceLayerRenderer, faceSprite, modularScale);
            SetupModularLayer(outfitLayerRenderer, outfitSprite, modularScale);
            SetupModularLayer(eyesLayerRenderer, eyesSprite, modularScale);
            SetupModularLayer(hairLayerRenderer, hairSprite, modularScale);
            SetupModularLayer(detailLayerRenderer, detailSprite, modularScale);
        }

        private void SetupModularLayer(SpriteRenderer sr, Sprite sprite, float uniformScale)
        {
            if (sr == null)
            {
                return;
            }

            bool hasSprite = sprite != null;
            sr.gameObject.SetActive(hasSprite);
            sr.sprite = sprite;
            sr.enabled = hasSprite;
            sr.maskInteraction = clipInsideWindowMask
                ? SpriteMaskInteraction.VisibleInsideMask
                : SpriteMaskInteraction.None;

            float targetLocalY = alignBottomToSill
                ? (sillLocalY + (modularTargetHeight * 0.5f) - 0.06f)
                : 0.35f;

            sr.transform.localPosition = new Vector3(0f, targetLocalY, 0f);
            sr.transform.localScale = new Vector3(uniformScale, uniformScale, 1f);
        }

        private static Sprite PickArraySprite(Sprite[] array, System.Random rng)
        {
            if (array == null || array.Length == 0)
            {
                return null;
            }

            int idx = rng.Next(0, array.Length);
            return array[idx];
        }

        private IEnumerator AnimatePortraitInRoutine()
        {
            float dur = Mathf.Max(0.05f, slideInDuration);
            float elapsed = 0f;
            Vector3 startPos = new Vector3(slideInOffsetX, 0f, 0f);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                if (slideContainer != null)
                {
                    slideContainer.localPosition = Vector3.Lerp(startPos, Vector3.zero, t);
                }
                ApplyAlphaToActiveRenderers(t);
                yield return null;
            }

            if (slideContainer != null)
            {
                slideContainer.localPosition = Vector3.zero;
            }
            ApplyAlphaToActiveRenderers(1f);
            _transitionCoroutine = null;
        }

        private IEnumerator AnimatePortraitOutRoutine()
        {
            float dur = Mathf.Max(0.05f, slideOutDuration);
            float elapsed = 0f;
            float startAlpha = _currentAlpha;
            Vector3 startPos = slideContainer != null ? slideContainer.localPosition : Vector3.zero;
            Vector3 endPos = new Vector3(-slideInOffsetX, 0f, 0f);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                if (slideContainer != null)
                {
                    slideContainer.localPosition = Vector3.Lerp(startPos, endPos, t);
                }
                ApplyAlphaToActiveRenderers(Mathf.Lerp(startAlpha, 0f, t));
                yield return null;
            }

            HidePortraitImmediate();
        }

        private void ApplyAlphaToActiveRenderers(float alpha)
        {
            _currentAlpha = Mathf.Clamp01(alpha);

            if (_isCustomMode)
            {
                if (customPortraitRenderer != null)
                {
                    customPortraitRenderer.color = new Color(1f, 1f, 1f, _currentAlpha);
                }
                return;
            }

            ApplyColorWithAlpha(faceLayerRenderer, _faceColor, _currentAlpha);
            ApplyColorWithAlpha(outfitLayerRenderer, _outfitColor, _currentAlpha);
            ApplyColorWithAlpha(eyesLayerRenderer, Color.white, _currentAlpha);
            ApplyColorWithAlpha(hairLayerRenderer, _hairColor, _currentAlpha);
            ApplyColorWithAlpha(detailLayerRenderer, Color.white, _currentAlpha);
        }

        private static void ApplyColorWithAlpha(SpriteRenderer sr, Color baseCol, float alpha)
        {
            if (sr != null && sr.enabled)
            {
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
            }
        }

        private void SetModularRenderersEnabled(bool enabled)
        {
            ToggleLayerRenderer(faceLayerRenderer, enabled);
            ToggleLayerRenderer(outfitLayerRenderer, enabled);
            ToggleLayerRenderer(eyesLayerRenderer, enabled);
            ToggleLayerRenderer(hairLayerRenderer, enabled);
            ToggleLayerRenderer(detailLayerRenderer, enabled);
        }

        private void SetAllRenderersEnabled(bool enabled)
        {
            if (customPortraitRenderer != null)
            {
                customPortraitRenderer.enabled = enabled && _isCustomMode;
                customPortraitRenderer.gameObject.SetActive(enabled && _isCustomMode);
            }
            SetModularRenderersEnabled(enabled && !_isCustomMode);
        }

        private static void ToggleLayerRenderer(SpriteRenderer sr, bool enabled)
        {
            if (sr == null)
            {
                return;
            }

            sr.enabled = enabled;
            if (sr.gameObject.activeSelf != enabled)
            {
                sr.gameObject.SetActive(enabled);
            }
        }

        private void EnsureRenderersStructure()
        {
            string boothLayer = SortingLayer.NameToID(BoothSortingLayerName) != 0 ? BoothSortingLayerName : "Default";

            if (slideContainer == null)
            {
                Transform existing = transform.Find("Portrait_SlideRoot");
                if (existing != null)
                {
                    slideContainer = existing;
                }
                else
                {
                    GameObject slideObj = new GameObject("Portrait_SlideRoot");
                    slideObj.transform.SetParent(transform, false);
                    slideContainer = slideObj.transform;
                }
            }

            if (customPortraitRenderer == null)
            {
                customPortraitRenderer = GetOrCreateChildRenderer("CustomPortraitSprite", slideContainer, boothLayer, -15);
            }

            if (faceLayerRenderer == null) faceLayerRenderer = GetOrCreateChildRenderer("ModularLayer_Face", slideContainer, boothLayer, -19);
            if (outfitLayerRenderer == null) outfitLayerRenderer = GetOrCreateChildRenderer("ModularLayer_Outfit", slideContainer, boothLayer, -18);
            if (eyesLayerRenderer == null) eyesLayerRenderer = GetOrCreateChildRenderer("ModularLayer_Eyes", slideContainer, boothLayer, -17);
            if (hairLayerRenderer == null) hairLayerRenderer = GetOrCreateChildRenderer("ModularLayer_Hair", slideContainer, boothLayer, -16);
            if (detailLayerRenderer == null) detailLayerRenderer = GetOrCreateChildRenderer("ModularLayer_Detail", slideContainer, boothLayer, -15);
        }

        private static SpriteRenderer GetOrCreateChildRenderer(string childName, Transform parent, string sortingLayer, int sortingOrder)
        {
            Transform existing = parent.Find(childName);
            GameObject obj = existing != null ? existing.gameObject : new GameObject(childName);
            if (existing == null)
            {
                obj.transform.SetParent(parent, false);
            }

            SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = obj.AddComponent<SpriteRenderer>();
            }

            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private void HandleCaseLoaded(SoulCaseData caseData, int index)
        {
            ShowPortraitForCase(caseData, instant: false);
        }

        private void HandleCaseCompleted(SoulCaseData caseData, VerdictType verdict, bool wasCorrect)
        {
            HidePortraitAnimated();
        }

        private void HandleAllCasesCompleted(int correct, int total)
        {
            HidePortraitAnimated();
        }

        private void ResolveDependencies()
        {
            if (gameManager == null)
            {
                gameManager = FindFirstObjectByType<VerticalSliceGameManager>();
            }
        }

        private void SubscribeEvents()
        {
            if (gameManager == null)
            {
                return;
            }

            gameManager.OnCaseLoaded -= HandleCaseLoaded;
            gameManager.OnCaseLoaded += HandleCaseLoaded;
            gameManager.OnCaseCompleted -= HandleCaseCompleted;
            gameManager.OnCaseCompleted += HandleCaseCompleted;
            gameManager.OnAllCasesCompleted -= HandleAllCasesCompleted;
            gameManager.OnAllCasesCompleted += HandleAllCasesCompleted;
        }

        private void UnsubscribeEvents()
        {
            if (gameManager == null)
            {
                return;
            }

            gameManager.OnCaseLoaded -= HandleCaseLoaded;
            gameManager.OnCaseCompleted -= HandleCaseCompleted;
            gameManager.OnAllCasesCompleted -= HandleAllCasesCompleted;
        }
    }
}
