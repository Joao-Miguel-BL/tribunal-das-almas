using System;
using System.Collections;
using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.Mechanics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Gerencia a distribuição das duas fontes do Bloco 6C em tempo de execução:
    /// - Special Elite: documentos físicos, tarjas, fragmentos/relíquias, marcas de carimbo e títulos de painéis.
    /// - Pixelify Sans: botões, HUD, falas das almas, Kael, Interfone, etiquetas de bancada e instruções curtas.
    /// </summary>
    public class Act1TypographyRuntime : MonoBehaviour
    {
        public static Act1TypographyRuntime Instance { get; private set; }

        [Header("Fontes TMP SDF (Bloco 6C)")]
        [SerializeField] private TMP_FontAsset specialEliteFont;
        [SerializeField] private TMP_FontAsset pixelifySansFont;

        private VerticalSliceGameManager _subscribedManager;
        private StampController _subscribedStamps;

        public TMP_FontAsset SpecialEliteFont
        {
            get => specialEliteFont;
            set => specialEliteFont = value;
        }

        public TMP_FontAsset PixelifySansFont
        {
            get => pixelifySansFont;
            set => pixelifySansFont = value;
        }

        public static TMP_FontAsset DocumentFont => Instance != null ? Instance.specialEliteFont : null;
        public static TMP_FontAsset UiFont => Instance != null ? Instance.pixelifySansFont : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Instance.specialEliteFont == null) Instance.specialEliteFont = specialEliteFont;
                if (Instance.pixelifySansFont == null) Instance.pixelifySansFont = pixelifySansFont;
                return;
            }

            Instance = this;
        }

        private void OnEnable()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            SubscribeRuntimeEvents();
        }

        private void Start()
        {
            SubscribeRuntimeEvents();
            ApplyToSceneAndActiveUI();
            StartCoroutine(ApplyDelayedPassRoutine());
        }

        private void OnDisable()
        {
            UnsubscribeRuntimeEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private IEnumerator ApplyDelayedPassRoutine()
        {
            yield return null;
            ApplyToSceneAndActiveUI();
        }

        public void ApplyToSceneAndActiveUI()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    ApplyToObjectHierarchy(roots[i]);
                }
            }
        }

        public void ApplyToObjectHierarchy(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                ApplyFontToText(texts[i], specialEliteFont, pixelifySansFont);
            }
        }

        public static void ApplyFontToText(TMP_Text tmp, TMP_FontAsset specialElite, TMP_FontAsset pixelifySans)
        {
            if (tmp == null)
            {
                return;
            }

            bool isInsideUiButton = tmp.GetComponentInParent<Button>(true) != null;
            bool isWorldAcceptButton = HasAncestorNamed(tmp.transform, "Bribe_AcceptButton") ||
                                       HasAncestorNamed(tmp.transform, "Accept_Label");

            if (isInsideUiButton || isWorldAcceptButton)
            {
                if (pixelifySans != null)
                {
                    tmp.font = pixelifySans;
                }

                if (isInsideUiButton)
                {
                    ApplyButtonAutoSizing(tmp);
                }
                return;
            }

            bool useSpecialElite = ShouldUseSpecialElite(tmp);
            TMP_FontAsset targetFont = useSpecialElite
                ? (specialElite != null ? specialElite : pixelifySans)
                : (pixelifySans != null ? pixelifySans : specialElite);

            if (targetFont != null)
            {
                tmp.font = targetFont;
            }
        }

        public static bool ShouldUseSpecialElite(TMP_Text tmp)
        {
            if (tmp == null)
            {
                return false;
            }

            if (tmp.GetComponentInParent<Button>(true) != null)
            {
                return false;
            }

            // Documentos físicos, tarjas, marcas de carimbo, bilhete e etiquetas de relíquias
            Transform current = tmp.transform;
            while (current != null)
            {
                string n = current.name;

                // Etiquetas de carimbo na bancada e instruções curtas usam Pixelify Sans
                if (ContainsCI(n, "Stamp_Label") ||
                    ContainsCI(n, "StampLabel_") ||
                    ContainsCI(n, "Stamps_StaticLabels") ||
                    ContainsCI(n, "Accept_Label") ||
                    ContainsCI(n, "Bribe_AcceptButton"))
                {
                    return false;
                }

                if (ContainsCI(n, "ActiveDocuments") ||
                    n.StartsWith("Doc1_", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Doc2_", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("AppliedStamp_", StringComparison.OrdinalIgnoreCase) ||
                    ContainsCI(n, "RedactedArea") ||
                    ContainsCI(n, "DocumentText") ||
                    string.Equals(n, "StampLabel", StringComparison.OrdinalIgnoreCase) ||
                    ContainsCI(n, "Relic_TooltipTag") ||
                    ContainsCI(n, "ZoneE_BribeNote") ||
                    ContainsCI(n, "Bribe_BodyText") ||
                    ContainsCI(n, "PF_DraggableDocument") ||
                    ContainsCI(n, "Fragment"))
                {
                    return true;
                }

                current = current.parent;
            }

            // Títulos e cabeçalhos de painéis usam Special Elite
            string objName = tmp.gameObject.name;
            if (IsTitleOrHeaderObjectName(objName) &&
                !HasAncestorNamed(tmp.transform, "ZoneA_BoothBackground") &&
                !HasAncestorNamed(tmp.transform, "ZoneB_WeighingScaleArea") &&
                !HasAncestorNamed(tmp.transform, "ZoneD_ToolsAndControls"))
            {
                return true;
            }

            return false;
        }

        private static bool IsTitleOrHeaderObjectName(string objName)
        {
            if (string.IsNullOrEmpty(objName))
            {
                return false;
            }

            return ContainsCI(objName, "Title") ||
                   ContainsCI(objName, "Header") ||
                   ContainsCI(objName, "Heading") ||
                   ContainsCI(objName, "SubtitleBanner") ||
                   ContainsCI(objName, "SheetTitle") ||
                   ContainsCI(objName, "BadgeTitle");
        }

        private static bool HasAncestorNamed(Transform target, string partialName)
        {
            Transform current = target;
            while (current != null)
            {
                if (ContainsCI(current.name, partialName))
                {
                    return true;
                }
                current = current.parent;
            }
            return false;
        }

        private static bool ContainsCI(string source, string value)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ApplyButtonAutoSizing(TMP_Text tmp)
        {
            float baseMax = (tmp.enableAutoSizing && tmp.fontSizeMax > 0.1f)
                ? tmp.fontSizeMax
                : tmp.fontSize;

            if (baseMax <= 0.1f)
            {
                return;
            }

            float minFloor = (tmp is TextMeshProUGUI) ? 10f : 1.0f;
            float computedMin = Mathf.Min(baseMax, Mathf.Max(minFloor, baseMax * 0.65f));

            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = baseMax;
            tmp.fontSizeMin = computedMin;
        }

        private void SubscribeRuntimeEvents()
        {
            if (_subscribedManager == null)
            {
                _subscribedManager = FindFirstObjectByType<VerticalSliceGameManager>();
            }

            if (_subscribedManager != null)
            {
                _subscribedManager.OnCaseLoaded -= HandleCaseLoaded;
                _subscribedManager.OnCaseLoaded += HandleCaseLoaded;
            }

            if (_subscribedStamps == null)
            {
                _subscribedStamps = FindFirstObjectByType<StampController>();
            }

            if (_subscribedStamps != null)
            {
                _subscribedStamps.OnStampAppliedToCertificate -= HandleStampApplied;
                _subscribedStamps.OnStampAppliedToCertificate += HandleStampApplied;
            }
        }

        private void UnsubscribeRuntimeEvents()
        {
            if (_subscribedManager != null)
            {
                _subscribedManager.OnCaseLoaded -= HandleCaseLoaded;
            }

            if (_subscribedStamps != null)
            {
                _subscribedStamps.OnStampAppliedToCertificate -= HandleStampApplied;
            }
        }

        private void HandleCaseLoaded(SoulCaseData caseData, int caseIndex)
        {
            if (_subscribedManager != null)
            {
                ApplyToObjectHierarchy(_subscribedManager.gameObject);
            }
        }

        private void HandleStampApplied(VerdictType verdict, DraggableDocument certificate)
        {
            if (certificate != null)
            {
                ApplyToObjectHierarchy(certificate.gameObject);
            }
        }
    }
}
