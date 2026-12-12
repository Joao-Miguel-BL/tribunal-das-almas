using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramenta Editor do Bloco 6A (Menu 7):
    /// - Escaneia Assets/_Project/Art/Portraits/RandomNPCs/ por imagens (.png, .jpg, .jpeg) em ordem alfabética;
    /// - Separa prefixos npc_m_ -> maleNpcPortraits e npc_f_ -> femaleNpcPortraits;
    /// - Remove fundo branco opaco via Flood-Fill BFS a partir das bordas quando os 4 cantos são brancos opacos;
    /// - Configura TextureImporter (Sprite, Point, Uncompressed, FullRect);
    /// - Classifica todos os primeiros nomes do NPCCatalog_Act1.asset entre Male e Female (>= 15 de cada)
    ///   sem apagar nem recriar Demo_Act1.unity.
    /// </summary>
    public static class Act1NpcPortraitSyncTool
    {
        private const string LogPrefix = "[Act1NpcPortraitSyncTool]";
        private const string RandomNpcsFolder = "Assets/_Project/Art/Portraits/RandomNPCs";
        private const string CleanRandomNpcsFolder = "Assets/_Project/Art/Portraits/RandomNPCs/Clean";
        private const string CatalogAssetPath = "Assets/_Project/ScriptableObjects/Act1/NPCCatalog_Act1.asset";

        private static readonly HashSet<string> MaleBrazilianNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Joaquim", "Sebastião", "Antônio", "Geraldo", "Raimundo", "Osvaldo", "Vicente", "Hélio",
            "Cláudio", "Eurico", "Waldemar", "Ademar", "Nivaldo", "Orlando", "Afonso", "Arlindo",
            "Benedito", "Manoel", "José", "Pedro", "Carlos", "João", "Luís", "Mário", "Henrique", "Francisco"
        };

        private static readonly HashSet<string> FemaleBrazilianNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Benedita", "Teresinha", "Conceição", "Margarida", "Lourdes", "Alzira", "Neusa", "Iracema",
            "Dalva", "Eunice", "Marlene", "Zilda", "Sônia", "Célia", "Aparecida", "Nair",
            "Maria", "Rosa", "Helena", "Clara", "Madalena", "Carmem", "Ilda", "Raimunda", "Antônia"
        };

        private static readonly (string name, float weight)[] ExtraMaleDefaults =
        {
            ("Benedito", 1.0f),
            ("Manoel", 1.1f),
            ("Francisco", 1.1f)
        };

        private static readonly (string name, float weight)[] ExtraFemaleDefaults =
        {
            ("Aparecida", 1.1f),
            ("Nair", 1.0f),
            ("Carmem", 1.0f)
        };

        [MenuItem("Tools/Demo Ato 1/7. Sincronizar Retratos de NPCs Aleatorios")]
        public static void SyncRandomNpcPortraits()
        {
            try
            {
                EnsureFolderHierarchyExists(RandomNpcsFolder);
                EnsureFolderHierarchyExists(CleanRandomNpcsFolder);

                NPCCatalogSO catalog = AssetDatabase.LoadAssetAtPath<NPCCatalogSO>(CatalogAssetPath);
                if (catalog == null)
                {
                    Debug.LogError(
                        $"{LogPrefix} Catálogo '{CatalogAssetPath}' não encontrado! " +
                        "Execute 'Tools/Demo Ato 1/1. Gerar Catalogo Ponderado e Casos de Historia' primeiro.");
                    return;
                }

                SyncIntoCatalog(catalog, runBfsCleanupAndImport: true, out int maleCount, out int femaleCount, out int bfsCleanedCount, out int maleNames, out int femaleNames);

                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log(
                    $"{LogPrefix} Sincronização Bloco 6A concluída! " +
                    $"Retratos Masculinos: {maleCount} | Retratos Femininos: {femaleCount} | " +
                    $"Cópias limpas via BFS: {bfsCleanedCount} | " +
                    $"Nomes classificados: {maleNames} Male / {femaleNames} Female em '{CatalogAssetPath}'.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao sincronizar retratos de NPCs aleatórios: {ex}");
            }
        }

        /// <summary>
        /// Reutilizável por outras ferramentas Editor para classificar gêneros e vincular retratos já existentes.
        /// </summary>
        public static void SyncIntoCatalog(
            NPCCatalogSO catalog,
            bool runBfsCleanupAndImport,
            out int malePortraitCount,
            out int femalePortraitCount,
            out int bfsCleanedCount,
            out int maleNameCount,
            out int femaleNameCount)
        {
            malePortraitCount = 0;
            femalePortraitCount = 0;
            bfsCleanedCount = 0;
            maleNameCount = 0;
            femaleNameCount = 0;

            if (catalog == null)
            {
                return;
            }

            if (catalog.maleNpcPortraits == null) catalog.maleNpcPortraits = new List<Sprite>();
            if (catalog.femaleNpcPortraits == null) catalog.femaleNpcPortraits = new List<Sprite>();

            catalog.maleNpcPortraits.Clear();
            catalog.femaleNpcPortraits.Clear();

            string fullDir = Path.GetFullPath(RandomNpcsFolder);
            if (Directory.Exists(fullDir))
            {
                string[] files = Directory.GetFiles(fullDir, "*.*", SearchOption.TopDirectoryOnly);
                Array.Sort(files, (a, b) => string.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));

                for (int i = 0; i < files.Length; i++)
                {
                    string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                    if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                    {
                        continue;
                    }

                    string fileName = Path.GetFileName(files[i]);
                    string stem = Path.GetFileNameWithoutExtension(files[i]);
                    bool isMale = fileName.StartsWith("npc_m_", StringComparison.OrdinalIgnoreCase);
                    bool isFemale = fileName.StartsWith("npc_f_", StringComparison.OrdinalIgnoreCase);
                    if (!isMale && !isFemale)
                    {
                        continue;
                    }

                    string assetPath = $"{RandomNpcsFolder}/{fileName}";
                    Sprite sprite = runBfsCleanupAndImport
                        ? ImportPortraitAsset(assetPath, stem, ref bfsCleanedCount)
                        : LoadExistingPortraitOrClean(assetPath, stem);

                    if (sprite == null)
                    {
                        continue;
                    }

                    if (isMale)
                    {
                        catalog.maleNpcPortraits.Add(sprite);
                    }
                    else
                    {
                        catalog.femaleNpcPortraits.Add(sprite);
                    }
                }
            }
            else
            {
                Debug.LogWarning($"{LogPrefix} Pasta '{RandomNpcsFolder}' não encontrada.");
            }

            ClassifyAndBalanceFirstNames(catalog, out maleNameCount, out femaleNameCount);
            malePortraitCount = catalog.maleNpcPortraits.Count;
            femalePortraitCount = catalog.femaleNpcPortraits.Count;
        }

        public static void ClassifyAndBalanceFirstNames(NPCCatalogSO catalog, out int maleCount, out int femaleCount)
        {
            maleCount = 0;
            femaleCount = 0;

            if (catalog == null)
            {
                return;
            }

            if (catalog.firstNames == null)
            {
                catalog.firstNames = new List<WeightedNameEntry>();
            }

            HashSet<string> existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < catalog.firstNames.Count; i++)
            {
                WeightedNameEntry entry = catalog.firstNames[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.value))
                {
                    continue;
                }

                string trimmed = entry.value.Trim();
                entry.value = trimmed;
                existingNames.Add(trimmed);

                PortraitGender inferred = ClassifyFirstName(trimmed, entry.gender);
                entry.gender = inferred;

                if (inferred == PortraitGender.Male) maleCount++;
                else if (inferred == PortraitGender.Female) femaleCount++;
            }

            for (int i = 0; i < ExtraMaleDefaults.Length && maleCount < 15; i++)
            {
                if (!existingNames.Contains(ExtraMaleDefaults[i].name))
                {
                    catalog.firstNames.Add(new WeightedNameEntry(ExtraMaleDefaults[i].name, ExtraMaleDefaults[i].weight, PortraitGender.Male));
                    existingNames.Add(ExtraMaleDefaults[i].name);
                    maleCount++;
                }
            }

            for (int i = 0; i < ExtraFemaleDefaults.Length && femaleCount < 15; i++)
            {
                if (!existingNames.Contains(ExtraFemaleDefaults[i].name))
                {
                    catalog.firstNames.Add(new WeightedNameEntry(ExtraFemaleDefaults[i].name, ExtraFemaleDefaults[i].weight, PortraitGender.Female));
                    existingNames.Add(ExtraFemaleDefaults[i].name);
                    femaleCount++;
                }
            }
        }

        public static PortraitGender ClassifyFirstName(string firstName, PortraitGender fallback = PortraitGender.Any)
        {
            if (string.IsNullOrWhiteSpace(firstName))
            {
                return fallback;
            }

            string trimmed = firstName.Trim();
            if (MaleBrazilianNames.Contains(trimmed))
            {
                return PortraitGender.Male;
            }

            if (FemaleBrazilianNames.Contains(trimmed))
            {
                return PortraitGender.Female;
            }

            if (fallback != PortraitGender.Any)
            {
                return fallback;
            }

            return trimmed.EndsWith("a", StringComparison.OrdinalIgnoreCase)
                ? PortraitGender.Female
                : PortraitGender.Male;
        }

        private static Sprite LoadExistingPortraitOrClean(string sourcePath, string stem)
        {
            string cleanPath = $"{CleanRandomNpcsFolder}/{stem}_clean.png";
            Sprite cleanSprite = AssetDatabase.LoadAssetAtPath<Sprite>(cleanPath);
            return cleanSprite != null ? cleanSprite : AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
        }

        private static Sprite ImportPortraitAsset(string sourcePath, string stem, ref int bfsCleanedCount)
        {
            string fullSourcePath = Path.GetFullPath(sourcePath);
            byte[] rawBytes = File.ReadAllBytes(fullSourcePath);
            Texture2D readableTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            if (!readableTex.LoadImage(rawBytes))
            {
                UnityEngine.Object.DestroyImmediate(readableTex);
                ConfigureSpriteImporter(sourcePath, pixelsPerUnit: 100f);
                return AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
            }

            int w = readableTex.width;
            int h = readableTex.height;
            Color32[] pixels = readableTex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(readableTex);

            if (HasAllFourOpaqueWhiteCorners(pixels, w, h))
            {
                RemoveExternalWhiteBackgroundViaBfs(pixels, w, h);

                string cleanAssetPath = $"{CleanRandomNpcsFolder}/{stem}_clean.png";
                string cleanFullPath = Path.GetFullPath(cleanAssetPath);

                Texture2D cleanTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                cleanTex.SetPixels32(pixels);
                cleanTex.Apply();
                byte[] cleanPng = cleanTex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(cleanTex);

                File.WriteAllBytes(cleanFullPath, cleanPng);
                AssetDatabase.ImportAsset(cleanAssetPath, ImportAssetOptions.ForceSynchronousImport);
                ConfigureSpriteImporter(cleanAssetPath, pixelsPerUnit: 100f);

                bfsCleanedCount++;
                return AssetDatabase.LoadAssetAtPath<Sprite>(cleanAssetPath);
            }

            ConfigureSpriteImporter(sourcePath, pixelsPerUnit: 100f);
            return AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
        }

        private static bool HasAllFourOpaqueWhiteCorners(Color32[] pixels, int w, int h)
        {
            if (pixels == null || w < 2 || h < 2)
            {
                return false;
            }

            int[] corners =
            {
                0,
                w - 1,
                (h - 1) * w,
                (h - 1) * w + (w - 1)
            };

            for (int i = 0; i < corners.Length; i++)
            {
                Color c = pixels[corners[i]];
                if (!(c.a > 0.90f && c.r > 0.94f && c.g > 0.94f && c.b > 0.94f))
                {
                    return false;
                }
            }

            return true;
        }

        private static void RemoveExternalWhiteBackgroundViaBfs(Color32[] pixels, int w, int h)
        {
            bool[] visited = new bool[w * h];
            Queue<int> queue = new Queue<int>(w * 4);

            for (int x = 0; x < w; x++)
            {
                EnqueueIfBackgroundWhite(pixels, visited, queue, x);
                EnqueueIfBackgroundWhite(pixels, visited, queue, (h - 1) * w + x);
            }

            for (int y = 1; y < h - 1; y++)
            {
                EnqueueIfBackgroundWhite(pixels, visited, queue, y * w);
                EnqueueIfBackgroundWhite(pixels, visited, queue, y * w + (w - 1));
            }

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                pixels[idx] = new Color32(pixels[idx].r, pixels[idx].g, pixels[idx].b, 0);

                int cx = idx % w;
                int cy = idx / w;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                    {
                        EnqueueIfBackgroundWhite(pixels, visited, queue, ny * w + nx);
                    }
                }
            }
        }

        private static void EnqueueIfBackgroundWhite(Color32[] pixels, bool[] visited, Queue<int> queue, int idx)
        {
            if (visited[idx])
            {
                return;
            }

            Color32 c = pixels[idx];
            if (c.a < 15)
            {
                visited[idx] = true;
                queue.Enqueue(idx);
                return;
            }

            float r = c.r / 255f;
            float g = c.g / 255f;
            float b = c.b / 255f;
            float maxC = Mathf.Max(r, Mathf.Max(g, b));
            float minC = Mathf.Min(r, Mathf.Min(g, b));

            if (r > 0.90f && g > 0.90f && b > 0.90f && (maxC - minC) < 0.08f)
            {
                visited[idx] = true;
                queue.Enqueue(idx);
            }
        }

        private static void ConfigureSpriteImporter(string assetPath, float pixelsPerUnit)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            bool needsReimport =
                importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit) ||
                importer.filterMode != FilterMode.Point ||
                importer.wrapMode != TextureWrapMode.Clamp ||
                importer.mipmapEnabled ||
                !importer.alphaIsTransparency ||
                importer.textureCompression != TextureImporterCompression.Uncompressed;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                needsReimport = true;
            }

            if (!needsReimport)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = pixelsPerUnit;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        private static void EnsureFolderHierarchyExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string[] segments = folderPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }
                current = next;
            }
        }
    }
}
