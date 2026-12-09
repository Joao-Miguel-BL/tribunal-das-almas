using System;
using System.IO;
using System.Text;
using TribunalDasAlmas.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Gerador procedural de 17 arquivos PCM .wav (16-bit, 44100Hz, mono) em Assets/_Project/Audio/
    /// e configurador seguro do _AudioManager + AudioListener único na cena Demo_Act1.unity (Bloco 4B).
    /// </summary>
    public static class Act1AudioGenerator
    {
        private const string LogPrefix = "[Act1AudioGenerator]";
        private const string AudioFolder = "Assets/_Project/Audio";
        private const string MusicFolder = "Assets/_Project/Audio/Music";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const int SampleRate = 44100;

        public struct AudioClipBundle
        {
            public AudioClip AmbFluorescentStation;
            public AudioClip SfxClockTick;
            public AudioClip SfxPaperPickup;
            public AudioClip SfxPaperDrop;
            public AudioClip SfxScaleClink;
            public AudioClip SfxScaleGolden;
            public AudioClip SfxScaleGuilt;
            public AudioClip SfxInkDrop;
            public AudioClip SfxStampHit;
            public AudioClip SfxLeverLocked;
            public AudioClip SfxLeverDispatch;
            public AudioClip SfxIntercomStatic;
            public AudioClip SfxTypewriterTick;
            public AudioClip SfxBribeSlide;
            public AudioClip SfxShiftBell;
            public AudioClip SfxKaelInfraction;
            public AudioClip SfxUiClick;
        }

        [MenuItem("Tools/Demo Ato 1/4. Gerar e Aplicar Audio Diegetico")]
        public static void GenerateAndApplyDiegeticAudio()
        {
            try
            {
                AudioClipBundle bundle = GenerateAllAudioClips();

                if (!File.Exists(Path.GetFullPath(DemoScenePath)))
                {
                    Debug.LogWarning(
                        $"{LogPrefix} 17 arquivos .wav gerados em '{AudioFolder}', mas '{DemoScenePath}' ainda não existe. " +
                        "Execute 'Tools/Demo Ato 1/2. Criar Cena Demo_Act1' para montá-la com o sistema de áudio.");
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                int connectedCount = ApplyAudioToOpenScene(scene, bundle);

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, DemoScenePath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (!saved)
                {
                    Debug.LogError($"{LogPrefix} Falha ao salvar '{DemoScenePath}' após configurar o áudio diegético.");
                    return;
                }

                Debug.Log(
                    $"{LogPrefix} Sucesso! 17 arquivos .wav PCM (16-bit, 44100Hz, mono) sintetizados em '{AudioFolder}' " +
                    $"e {connectedCount} clipes conectados em _AudioManager na cena '{DemoScenePath}' (AudioListener único validado).");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao gerar/aplicar áudio diegético: {ex}");
            }
        }

        [MenuItem("Tools/Demo Ato 1/5. Aplicar Ajustes Bloco 5A e Conectar Musicas")]
        public static void ApplyBloco5AAndConnectMusic()
        {
            try
            {
                EnsureMusicFolderAndReadme();

                // 1. Regenera sprites Pixel Art ajustados (mimeógrafo limpo + relíquias 32x32 transparentes) e .wav suavizados
                Act1PixelArtGenerator.PixelArtSpriteBundle pixelArtBundle = Act1PixelArtGenerator.GenerateAllSprites();
                AudioClipBundle audioBundle = GenerateAllAudioClips();

                if (!File.Exists(Path.GetFullPath(DemoScenePath)))
                {
                    Debug.LogWarning(
                        $"{LogPrefix} Assets do Bloco 5A gerados, mas '{DemoScenePath}' ainda não existe. " +
                        "Execute 'Tools/Demo Ato 1/2. Criar Cena Demo_Act1' primeiro.");
                    return;
                }

                // 2. Abre Demo_Act1.unity sem recriar do zero, aplica Pixel Art 5A + Áudio + BGMs e salva
                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                int appliedSprites = Act1PixelArtGenerator.ApplyPixelArtToOpenScene(scene, pixelArtBundle);
                int connectedAudio = ApplyAudioToOpenScene(scene, audioBundle);

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, DemoScenePath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (!saved)
                {
                    Debug.LogError($"{LogPrefix} Falha ao salvar '{DemoScenePath}' durante o Bloco 5A.");
                    return;
                }

                Debug.Log(
                    $"{LogPrefix} Bloco 5A aplicado com sucesso em '{DemoScenePath}'! " +
                    $"Sprites atualizados: {appliedSprites} | Áudios/BGMs conectados em _AudioManager: {connectedAudio}. " +
                    $"Coloque trilhas (.mp3/.wav/.ogg) em '{MusicFolder}' para conexão automática.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao aplicar Bloco 5A: {ex}");
            }
        }

        /// <summary>
        /// Sintetiza e importa todos os 17 arquivos .wav em Assets/_Project/Audio/.
        /// </summary>
        public static AudioClipBundle GenerateAllAudioClips()
        {
            EnsureFolderHierarchyExists(AudioFolder);

            AudioClipBundle bundle = new AudioClipBundle
            {
                AmbFluorescentStation = WriteAndImportWav("amb_fluorescent_station.wav", SynthesizeAmbientStationLoop(), isStreamingAmbient: true),
                SfxClockTick = WriteAndImportWav("sfx_clock_tick.wav", SynthesizeClockTick(), isStreamingAmbient: false),
                SfxPaperPickup = WriteAndImportWav("sfx_paper_pickup.wav", SynthesizePaperFriction(isPickup: true), isStreamingAmbient: false),
                SfxPaperDrop = WriteAndImportWav("sfx_paper_drop.wav", SynthesizePaperFriction(isPickup: false), isStreamingAmbient: false),
                SfxScaleClink = WriteAndImportWav("sfx_scale_clink.wav", SynthesizeScaleClink(), isStreamingAmbient: false),
                SfxScaleGolden = WriteAndImportWav("sfx_scale_golden.wav", SynthesizeScaleGolden(), isStreamingAmbient: false),
                SfxScaleGuilt = WriteAndImportWav("sfx_scale_guilt.wav", SynthesizeScaleGuilt(), isStreamingAmbient: false),
                SfxInkDrop = WriteAndImportWav("sfx_ink_drop.wav", SynthesizeInkDrop(), isStreamingAmbient: false),
                SfxStampHit = WriteAndImportWav("sfx_stamp_hit.wav", SynthesizeStampHit(), isStreamingAmbient: false),
                SfxLeverLocked = WriteAndImportWav("sfx_lever_locked.wav", SynthesizeLeverLocked(), isStreamingAmbient: false),
                SfxLeverDispatch = WriteAndImportWav("sfx_lever_dispatch.wav", SynthesizeLeverDispatch(), isStreamingAmbient: false),
                SfxIntercomStatic = WriteAndImportWav("sfx_intercom_static.wav", SynthesizeIntercomStatic(), isStreamingAmbient: false),
                SfxTypewriterTick = WriteAndImportWav("sfx_typewriter_tick.wav", SynthesizeTypewriterTick(), isStreamingAmbient: false),
                SfxBribeSlide = WriteAndImportWav("sfx_bribe_slide.wav", SynthesizeBribeSlide(), isStreamingAmbient: false),
                SfxShiftBell = WriteAndImportWav("sfx_shift_bell.wav", SynthesizeShiftBell(), isStreamingAmbient: false),
                SfxKaelInfraction = WriteAndImportWav("sfx_kael_infraction.wav", SynthesizeKaelInfraction(), isStreamingAmbient: false),
                SfxUiClick = WriteAndImportWav("sfx_ui_click.wav", SynthesizeUiClick(), isStreamingAmbient: false)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return bundle;
        }

        /// <summary>
        /// Tenta carregar os 17 AudioClips já existentes em Assets/_Project/Audio/.
        /// </summary>
        public static bool TryLoadExistingAudioClips(out AudioClipBundle bundle)
        {
            bundle = new AudioClipBundle
            {
                AmbFluorescentStation = LoadClip("amb_fluorescent_station.wav"),
                SfxClockTick = LoadClip("sfx_clock_tick.wav"),
                SfxPaperPickup = LoadClip("sfx_paper_pickup.wav"),
                SfxPaperDrop = LoadClip("sfx_paper_drop.wav"),
                SfxScaleClink = LoadClip("sfx_scale_clink.wav"),
                SfxScaleGolden = LoadClip("sfx_scale_golden.wav"),
                SfxScaleGuilt = LoadClip("sfx_scale_guilt.wav"),
                SfxInkDrop = LoadClip("sfx_ink_drop.wav"),
                SfxStampHit = LoadClip("sfx_stamp_hit.wav"),
                SfxLeverLocked = LoadClip("sfx_lever_locked.wav"),
                SfxLeverDispatch = LoadClip("sfx_lever_dispatch.wav"),
                SfxIntercomStatic = LoadClip("sfx_intercom_static.wav"),
                SfxTypewriterTick = LoadClip("sfx_typewriter_tick.wav"),
                SfxBribeSlide = LoadClip("sfx_bribe_slide.wav"),
                SfxShiftBell = LoadClip("sfx_shift_bell.wav"),
                SfxKaelInfraction = LoadClip("sfx_kael_infraction.wav"),
                SfxUiClick = LoadClip("sfx_ui_click.wav")
            };

            return bundle.AmbFluorescentStation != null &&
                   bundle.SfxStampHit != null &&
                   bundle.SfxShiftBell != null &&
                   bundle.SfxUiClick != null;
        }

        /// <summary>
        /// Configura _AudioManager, PauseMenuUI e garante AudioListener único na cena aberta,
        /// sem alterar referências existentes nem sprites Pixel Art.
        /// </summary>
        public static int ApplyAudioToOpenScene(Scene scene, AudioClipBundle bundle)
        {
            if (!scene.IsValid())
            {
                return 0;
            }

            // 1. Localiza ou cria _AudioManager na cena aberta
            AudioManager audioManager = FindInScene<AudioManager>(scene);
            if (audioManager == null)
            {
                GameObject audioObj = new GameObject("_AudioManager");
                SceneManager.MoveGameObjectToScene(audioObj, scene);
                audioManager = audioObj.AddComponent<AudioManager>();
            }

            SerializedObject so = new SerializedObject(audioManager);
            so.Update();

            int connected = 0;
            connected += AssignClip(so, "ambFluorescentStation", bundle.AmbFluorescentStation);
            connected += AssignClip(so, "sfxClockTick", bundle.SfxClockTick);
            connected += AssignClip(so, "sfxPaperPickup", bundle.SfxPaperPickup);
            connected += AssignClip(so, "sfxPaperDrop", bundle.SfxPaperDrop);
            connected += AssignClip(so, "sfxScaleClink", bundle.SfxScaleClink);
            connected += AssignClip(so, "sfxScaleGolden", bundle.SfxScaleGolden);
            connected += AssignClip(so, "sfxScaleGuilt", bundle.SfxScaleGuilt);
            connected += AssignClip(so, "sfxInkDrop", bundle.SfxInkDrop);
            connected += AssignClip(so, "sfxStampHit", bundle.SfxStampHit);
            connected += AssignClip(so, "sfxLeverLocked", bundle.SfxLeverLocked);
            connected += AssignClip(so, "sfxLeverDispatch", bundle.SfxLeverDispatch);
            connected += AssignClip(so, "sfxIntercomStatic", bundle.SfxIntercomStatic);
            connected += AssignClip(so, "sfxTypewriterTick", bundle.SfxTypewriterTick);
            connected += AssignClip(so, "sfxBribeSlide", bundle.SfxBribeSlide);
            connected += AssignClip(so, "sfxShiftBell", bundle.SfxShiftBell);
            connected += AssignClip(so, "sfxKaelInfraction", bundle.SfxKaelInfraction);
            connected += AssignClip(so, "sfxUiClick", bundle.SfxUiClick);

            // Conecta automaticamente trilhas musicais encontradas em Assets/_Project/Audio/Music/ (silencioso se ausentes)
            EnsureMusicFolderAndReadme();
            AudioClip bgmMenuClip = FindMusicClipByStem("bgm_menu");
            AudioClip bgmDeskClip = FindMusicClipByStem("bgm_desk_loop");
            AudioClip bgmFreedomClip = FindMusicClipByStem("bgm_ending_freedom");
            AudioClip bgmDarkClip = FindMusicClipByStem("bgm_ending_dark");

            connected += AssignClip(so, "bgmMenu", bgmMenuClip);
            connected += AssignClip(so, "bgmDesk", bgmDeskClip);
            connected += AssignClip(so, "bgmEndingFreedom", bgmFreedomClip);
            connected += AssignClip(so, "bgmEndingDark", bgmDarkClip);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(audioManager);

            // 2. Garante PauseMenuUI presente e vinculado (controles de volume vivem dentro do PauseMenuUI)
            PauseMenuUI pauseMenu = FindInScene<PauseMenuUI>(scene);
            if (pauseMenu == null)
            {
                GameObject pauseObj = new GameObject("UI_PauseMenu");
                SceneManager.MoveGameObjectToScene(pauseObj, scene);
                pauseMenu = pauseObj.AddComponent<PauseMenuUI>();
                EditorUtility.SetDirty(pauseMenu);
            }

            // 3. Garante exatamente 1 AudioListener ativo na Main Camera
            EnsureSingleAudioListenerOnMainCamera(scene);

            return connected;
        }

        private static void EnsureSingleAudioListenerOnMainCamera(Scene scene)
        {
            Camera mainCam = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Camera cam = roots[i].GetComponentInChildren<Camera>(true);
                if (cam != null && (cam.CompareTag("MainCamera") || cam.gameObject.name == "Main Camera"))
                {
                    mainCam = cam;
                    break;
                }
            }

            AudioListener primaryListener = null;
            if (mainCam != null)
            {
                primaryListener = mainCam.GetComponent<AudioListener>();
                if (primaryListener == null)
                {
                    primaryListener = mainCam.gameObject.AddComponent<AudioListener>();
                }
                primaryListener.enabled = true;
                EditorUtility.SetDirty(mainCam.gameObject);
            }

            for (int i = 0; i < roots.Length; i++)
            {
                AudioListener[] listeners = roots[i].GetComponentsInChildren<AudioListener>(true);
                for (int j = 0; j < listeners.Length; j++)
                {
                    if (listeners[j] == null)
                    {
                        continue;
                    }

                    if (primaryListener == null)
                    {
                        primaryListener = listeners[j];
                        primaryListener.enabled = true;
                    }
                    else if (listeners[j] != primaryListener)
                    {
                        GameObject owner = listeners[j].gameObject;
                        UnityEngine.Object.DestroyImmediate(listeners[j]);
                        EditorUtility.SetDirty(owner);
                    }
                }
            }
        }

        private static int AssignClip(SerializedObject so, string propName, AudioClip clip)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                Debug.LogWarning($"{LogPrefix} Propriedade '{propName}' não encontrada em AudioManager.");
                return 0;
            }

            prop.objectReferenceValue = clip;
            return clip != null ? 1 : 0;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T comp = roots[i].GetComponentInChildren<T>(true);
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        private static AudioClip LoadClip(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{fileName}");
        }

        private static void EnsureMusicFolderAndReadme()
        {
            EnsureFolderHierarchyExists(MusicFolder);
            string readmeAssetPath = $"{MusicFolder}/README.txt";
            string readmeFullPath = Path.GetFullPath(readmeAssetPath);

            if (!File.Exists(readmeFullPath))
            {
                const string readmeContent =
                    "# Trilhas Musicais (BGM) — O Tribunal das Almas (Setor de Triagem 7)\n\n" +
                    "Coloque nesta pasta (Assets/_Project/Audio/Music/) arquivos .mp3, .wav ou .ogg com os nomes:\n" +
                    "- bgm_menu\n" +
                    "- bgm_desk_loop\n" +
                    "- bgm_ending_freedom\n" +
                    "- bgm_ending_dark\n\n" +
                    "Depois rode na Unity: Tools/Demo Ato 1/5. Aplicar Ajustes Bloco 5A e Conectar Musicas\n";
                File.WriteAllText(readmeFullPath, readmeContent, Encoding.UTF8);
                AssetDatabase.ImportAsset(readmeAssetPath);
            }
        }

        private static AudioClip FindMusicClipByStem(string stem)
        {
            if (string.IsNullOrWhiteSpace(stem) || !AssetDatabase.IsValidFolder(MusicFolder))
            {
                return null;
            }

            string[] extensions = { ".mp3", ".wav", ".ogg" };
            for (int i = 0; i < extensions.Length; i++)
            {
                AudioClip direct = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicFolder}/{stem}{extensions[i]}");
                if (direct != null)
                {
                    return direct;
                }
            }

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { MusicFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string fileStem = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(fileStem, stem, StringComparison.OrdinalIgnoreCase))
                {
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }

            return null;
        }

        #region Sintetizadores PCM (16-bit, 44100Hz, Mono)

        private static float[] SynthesizeAmbientStationLoop()
        {
            // Loop perfeito de 6.0s: harmônicos múltiplos inteiros de 60Hz fecham fase exata em 6.0s
            const float duration = 6.0f;
            int totalSamples = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[totalSamples];

            float[] rawNoise = new float[totalSamples];
            System.Random rng = new System.Random(196801);
            float lp1 = 0f;
            float lp2 = 0f;

            // Pré-aquece filtro passa-baixa com wrap-around para evitar salto na costura do loop
            for (int i = 0; i < totalSamples; i++)
            {
                rawNoise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            }

            float[] filteredWind = new float[totalSamples];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < totalSamples; i++)
                {
                    float white = rawNoise[i];
                    lp1 = lp1 * 0.965f + white * 0.035f;
                    lp2 = lp2 * 0.992f + lp1 * 0.008f;
                    filteredWind[i] = lp2;
                }
            }

            int fadeSamples = Mathf.RoundToInt(0.18f * SampleRate);
            float[] windSeamless = new float[totalSamples];
            Array.Copy(filteredWind, windSeamless, totalSamples);
            for (int i = 0; i < fadeSamples; i++)
            {
                float alpha = (float)i / fadeSamples;
                int tailIdx = totalSamples - fadeSamples + i;
                windSeamless[i] = Mathf.Lerp(filteredWind[tailIdx], filteredWind[i], alpha);
            }

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                // Zumbido fluorescente 60Hz + 120Hz + 180Hz com leve pulsação de 1Hz (também período exato em 6s)
                float humEnv = 0.88f + 0.12f * Mathf.Sin(2f * Mathf.PI * 1.0f * t);
                float hum = (Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.14f +
                             Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.07f +
                             Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.025f) * humEnv;

                float rumbleMod = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (2f / 6f) * t);
                float wind = windSeamless[i] * 2.4f * rumbleMod;

                buf[i] = hum + wind;
            }

            NormalizeAndSoftLimit(buf, 0.34f);
            return buf;
        }

        private static float[] SynthesizeClockTick()
        {
            const float duration = 0.068f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196802);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = EnvelopeAR(t, 0.003f, duration, 62f);
                float body = Mathf.Sin(2f * Mathf.PI * 1240f * t) * 0.55f +
                             Mathf.Sin(2f * Mathf.PI * 2180f * t) * 0.25f;
                float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 240f) * 0.30f;
                buf[i] = (body + click) * env;
            }

            NormalizeAndSoftLimit(buf, 0.38f);
            return buf;
        }

        private static float[] SynthesizePaperFriction(bool isPickup)
        {
            float duration = isPickup ? 0.13f : 0.14f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(isPickup ? 196803 : 196804);

            float prev = 0f;
            float lp = 0f;
            float baseCutoff = isPickup ? 0.14f : 0.11f;
            float attack = isPickup ? 0.022f : 0.014f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Band-pass suave e quente para atrito discreto de papel sem estalo agudo
                float hp = white - prev * 0.68f;
                prev = white;
                lp = lp * (1f - baseCutoff) + hp * baseCutoff;

                float env = EnvelopeAR(t, attack, duration, 24f);
                float thump = isPickup ? 0f : Mathf.Sin(2f * Mathf.PI * 118f * t) * Mathf.Exp(-t * 50f) * 0.22f;
                buf[i] = lp * env * 1.4f + thump;
            }

            NormalizeAndSoftLimit(buf, isPickup ? 0.26f : 0.24f);
            return buf;
        }

        private static float[] SynthesizeScaleClink()
        {
            const float duration = 0.28f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = EnvelopeAR(t, 0.002f, duration, 18f);
                float metal = Mathf.Sin(2f * Mathf.PI * 1580f * t) * 0.45f +
                              Mathf.Sin(2f * Mathf.PI * 2390f * t) * 0.35f +
                              Mathf.Sin(2f * Mathf.PI * 3410f * t) * 0.20f;
                buf[i] = metal * env;
            }

            NormalizeAndSoftLimit(buf, 0.74f);
            return buf;
        }

        private static float[] SynthesizeScaleGolden()
        {
            // Acorde harmônico etéreo (Dó maior / quinta + oitava) para Levitação Altruísta (-1)
            const float duration = 0.95f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = EnvelopeAR(t, 0.04f, duration, 3.6f);
                float chord = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.40f +
                              Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.32f +
                              Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.28f +
                              Mathf.Sin(2f * Mathf.PI * 1046.50f * t) * 0.16f;
                float shimmer = 0.92f + 0.08f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
                buf[i] = chord * env * shimmer;
            }

            NormalizeAndSoftLimit(buf, 0.78f);
            return buf;
        }

        private static float[] SynthesizeScaleGuilt()
        {
            // Impacto grave + chiado sombrio dissonante para Culpa Grave (+1)
            const float duration = 0.65f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196807);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float thudEnv = EnvelopeAR(t, 0.004f, duration, 7.5f);
                float freqDrop = Mathf.Lerp(115f, 44f, Mathf.Clamp01(t * 4.5f));
                float thud = Mathf.Sin(2f * Mathf.PI * freqDrop * t) * 0.70f +
                             Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.30f;

                float hissWhite = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.88f + hissWhite * 0.12f;
                float hiss = lp * EnvelopeAR(t, 0.01f, duration, 6.0f) * 0.55f;

                buf[i] = (thud * thudEnv) + hiss;
            }

            NormalizeAndSoftLimit(buf, 0.84f);
            return buf;
        }

        private static float[] SynthesizeInkDrop()
        {
            // Gota líquida com pitch ascendente + chiado efervescente dissolvendo a tarja
            const float duration = 0.52f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196808);
            float prev = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;

                // Plop da gota nos primeiros 0.12s
                float dropEnv = t < 0.14f ? EnvelopeAR(t, 0.003f, 0.14f, 26f) : 0f;
                float dropFreq = Mathf.Lerp(420f, 1180f, Mathf.Clamp01(t / 0.11f));
                float drop = Mathf.Sin(2f * Mathf.PI * dropFreq * t) * dropEnv * 0.75f;

                // Chiado químico de revelação (0.04s -> 0.52s)
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float fizz = white - prev * 0.70f;
                prev = white;
                float fizzEnv = t > 0.03f ? EnvelopeAR(t - 0.03f, 0.025f, duration - 0.03f, 6.5f) : 0f;

                buf[i] = drop + fizz * fizzEnv * 0.38f;
            }

            NormalizeAndSoftLimit(buf, 0.78f);
            return buf;
        }

        private static float[] SynthesizeStampHit()
        {
            // Batida pesada e seca de carimbo de madeira/borracha no papel
            const float duration = 0.19f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196809);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float envBody = EnvelopeAR(t, 0.002f, duration, 28f);
                float fDrop = Mathf.Lerp(190f, 58f, Mathf.Clamp01(t * 14f));
                float woodThump = Mathf.Sin(2f * Mathf.PI * fDrop * t) * 0.78f +
                                  Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Exp(-t * 55f) * 0.30f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                float slap = lp * Mathf.Exp(-t * 70f) * 0.65f;

                buf[i] = woodThump * envBody + slap;
            }

            NormalizeAndSoftLimit(buf, 0.86f);
            return buf;
        }

        private static float[] SynthesizeLeverLocked()
        {
            // Dupla batida metálica emperrada (clack-clank)
            const float duration = 0.26f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float hit1 = EnvelopeAR(t, 0.002f, 0.12f, 40f);
                float hit2 = t > 0.085f ? EnvelopeAR(t - 0.085f, 0.002f, 0.17f, 34f) : 0f;

                float tone1 = Mathf.Sin(2f * Mathf.PI * 380f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 940f * t) * 0.45f;
                float tone2 = Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.60f + Mathf.Sin(2f * Mathf.PI * 810f * t) * 0.40f;

                buf[i] = tone1 * hit1 + tone2 * hit2;
            }

            NormalizeAndSoftLimit(buf, 0.80f);
            return buf;
        }

        private static float[] SynthesizeLeverDispatch()
        {
            // Clique mecânico inicial + sucção pneumática (whoosh filtrado)
            const float duration = 0.56f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196811);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;

                float latch = t < 0.08f
                    ? (Mathf.Sin(2f * Mathf.PI * 260f * t) + Mathf.Sin(2f * Mathf.PI * 690f * t) * 0.5f) * EnvelopeAR(t, 0.002f, 0.08f, 45f)
                    : 0f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = Mathf.Lerp(0.32f, 0.06f, Mathf.Clamp01(t / duration));
                lp = lp * (1f - cutoff) + white * cutoff;
                float whooshEnv = t > 0.04f ? EnvelopeAR(t - 0.04f, 0.04f, duration - 0.04f, 5.2f) : 0f;

                float tubeTone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(220f, 105f, t / duration) * t) * whooshEnv * 0.25f;
                buf[i] = latch * 0.6f + lp * whooshEnv * 1.9f + tubeTone;
            }

            NormalizeAndSoftLimit(buf, 0.82f);
            return buf;
        }

        private static float[] SynthesizeIntercomStatic()
        {
            // Estalo curto de rádio/interfone valvulado anos 1960
            const float duration = 0.22f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196812);
            float prev = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float click = Mathf.Sin(2f * Mathf.PI * 1850f * t) * Mathf.Exp(-t * 95f) * 0.45f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float crackle = (white - prev * 0.65f);
                prev = white;
                float squelchEnv = EnvelopeAR(t, 0.005f, duration, 15f);
                buf[i] = click + crackle * squelchEnv * 0.50f;
            }

            NormalizeAndSoftLimit(buf, 0.72f);
            return buf;
        }

        private static float[] SynthesizeTypewriterTick()
        {
            // Tick curtíssimo e discreto de máquina de escrever (30ms, suave e sem estalo)
            const float duration = 0.030f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196813);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = EnvelopeAR(t, 0.004f, duration, 150f);
                float strike = Mathf.Sin(2f * Mathf.PI * 1650f * t) * 0.50f +
                               Mathf.Sin(2f * Mathf.PI * 2600f * t) * 0.22f +
                               (float)(rng.NextDouble() * 2.0 - 1.0) * 0.28f;
                buf[i] = strike * env;
            }

            NormalizeAndSoftLimit(buf, 0.24f);
            return buf;
        }

        private static float[] SynthesizeBribeSlide()
        {
            // Deslize sombrio de papel na fresta + nota grave misteriosa de Valter Sombra
            const float duration = 0.62f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];
            System.Random rng = new System.Random(196814);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.85f + white * 0.15f;
                float slideEnv = EnvelopeAR(t, 0.03f, 0.35f, 8.5f);

                float toneEnv = EnvelopeAR(t, 0.06f, duration, 4.2f);
                float bassNote = Mathf.Sin(2f * Mathf.PI * 98.0f * t) * 0.55f +
                                 Mathf.Sin(2f * Mathf.PI * 146.83f * t) * 0.30f +
                                 Mathf.Sin(2f * Mathf.PI * 233.08f * t) * 0.16f;

                buf[i] = lp * slideEnv * 0.70f + bassNote * toneEnv;
            }

            NormalizeAndSoftLimit(buf, 0.78f);
            return buf;
        }

        private static float[] SynthesizeShiftBell()
        {
            // Sino metálico clássico de repartição pública (fundamentais inarmônicas leves)
            const float duration = 1.15f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float strike = EnvelopeAR(t, 0.002f, duration, 3.2f);
                float bell = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.52f +
                             Mathf.Sin(2f * Mathf.PI * 1760f * t) * Mathf.Exp(-t * 4.5f) * 0.30f +
                             Mathf.Sin(2f * Mathf.PI * 2420f * t) * Mathf.Exp(-t * 7.5f) * 0.20f +
                             Mathf.Sin(2f * Mathf.PI * 3310f * t) * Mathf.Exp(-t * 11f) * 0.10f;
                buf[i] = bell * strike;
            }

            NormalizeAndSoftLimit(buf, 0.80f);
            return buf;
        }

        private static float[] SynthesizeKaelInfraction()
        {
            // Alerta burocrático severo (duas notas graves tensas + batida de arquivo)
            const float duration = 0.68f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float toneFreq = t < 0.22f ? 220f : 155.56f;
                float env = t < 0.22f
                    ? EnvelopeAR(t, 0.008f, 0.22f, 8.0f)
                    : EnvelopeAR(t - 0.22f, 0.008f, duration - 0.22f, 5.2f);

                float buzz = Mathf.Sin(2f * Mathf.PI * toneFreq * t) * 0.60f +
                             Mathf.Sin(2f * Mathf.PI * (toneFreq * 2f) * t) * 0.25f +
                             Mathf.Sin(2f * Mathf.PI * (toneFreq * 3f) * t) * 0.12f;

                float slam = t > 0.21f && t < 0.32f
                    ? Mathf.Sin(2f * Mathf.PI * 85f * (t - 0.21f)) * Mathf.Exp(-(t - 0.21f) * 35f) * 0.60f
                    : 0f;

                buf[i] = buzz * env + slam;
            }

            NormalizeAndSoftLimit(buf, 0.84f);
            return buf;
        }

        private static float[] SynthesizeUiClick()
        {
            const float duration = 0.045f;
            int n = Mathf.RoundToInt(SampleRate * duration);
            float[] buf = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = EnvelopeAR(t, 0.006f, duration, 92f);
                float tone = Mathf.Sin(2f * Mathf.PI * 620f * t) * 0.65f +
                             Mathf.Sin(2f * Mathf.PI * 1140f * t) * 0.28f;
                buf[i] = tone * env;
            }

            NormalizeAndSoftLimit(buf, 0.22f);
            return buf;
        }

        private static float EnvelopeAR(float t, float attackSeconds, float totalDuration, float decayRate)
        {
            if (t < 0f || t > totalDuration)
            {
                return 0f;
            }

            float attack = attackSeconds > 0.0001f ? Mathf.Clamp01(t / attackSeconds) : 1f;
            float decay = Mathf.Exp(-t * decayRate);

            // Fade-out suave nos últimos 4ms para garantir zero estalo digital ao final do buffer
            float tailRemaining = totalDuration - t;
            float tailFade = tailRemaining < 0.004f ? Mathf.Clamp01(tailRemaining / 0.004f) : 1f;
            return attack * decay * tailFade;
        }

        private static void NormalizeAndSoftLimit(float[] samples, float targetPeak)
        {
            if (samples == null || samples.Length == 0)
            {
                return;
            }

            // Remove eventual DC offset
            double sum = 0.0;
            for (int i = 0; i < samples.Length; i++)
            {
                sum += samples[i];
            }
            float dc = (float)(sum / samples.Length);

            float maxAbs = 0.00001f;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] -= dc;
                float a = Mathf.Abs(samples[i]);
                if (a > maxAbs)
                {
                    maxAbs = a;
                }
            }

            float gain = Mathf.Clamp(targetPeak, 0.05f, 0.96f) / maxAbs;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = Mathf.Clamp(samples[i] * gain, -0.98f, 0.98f);
            }
        }

        #endregion

        #region Gravação PCM WAV & Importação

        private static AudioClip WriteAndImportWav(string fileName, float[] monoSamples, bool isStreamingAmbient)
        {
            string assetPath = $"{AudioFolder}/{fileName}";
            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            WritePcm16MonoWav(fullPath, monoSamples, SampleRate);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                importer.forceToMono = true;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = isStreamingAmbient
                    ? AudioClipLoadType.CompressedInMemory
                    : AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = isStreamingAmbient
                    ? AudioCompressionFormat.Vorbis
                    : AudioCompressionFormat.PCM;
                settings.quality = 0.85f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        private static void WritePcm16MonoWav(string fullFilePath, float[] samples, int sampleRate)
        {
            int sampleCount = samples != null ? samples.Length : 0;
            const short channels = 1;
            const short bitsPerSample = 16;
            int byteRate = sampleRate * channels * (bitsPerSample / 8);
            short blockAlign = (short)(channels * (bitsPerSample / 8));
            int dataByteSize = sampleCount * blockAlign;
            int chunkSize = 36 + dataByteSize;

            using (FileStream fs = new FileStream(fullFilePath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter writer = new BinaryWriter(fs, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(chunkSize);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));

                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write(channels);
                writer.Write(sampleRate);
                writer.Write(byteRate);
                writer.Write(blockAlign);
                writer.Write(bitsPerSample);

                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataByteSize);

                for (int i = 0; i < sampleCount; i++)
                {
                    float clamped = Mathf.Clamp(samples[i], -1f, 1f);
                    short pcm16 = (short)Mathf.RoundToInt(clamped * short.MaxValue);
                    writer.Write(pcm16);
                }
            }
        }

        private static void EnsureFolderHierarchyExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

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

        #endregion
    }
}
