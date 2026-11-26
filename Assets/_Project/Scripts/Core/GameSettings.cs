using UnityEngine;

namespace OCoveiro.Core
{
    /// <summary>
    /// Opções do jogador (volume, tela cheia, qualidade gráfica), guardadas no PlayerPrefs
    /// deste computador — cada jogador tem as suas, não vão pela rede.
    /// </summary>
    public static class GameSettings
    {
        private const string MusicKey = "opcoes_musica";
        private const string EffectsKey = "opcoes_efeitos";
        private const string FullscreenKey = "opcoes_tela_cheia";
        private const string QualityKey = "opcoes_qualidade";
        private const float MusicCeiling = 0.55f; // a música nunca encobre os efeitos

        public static float Music { get; private set; } = 1f;
        public static float Effects { get; private set; } = 1f;
        public static bool Fullscreen { get; private set; } = true;
        public static int Quality { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Load()
        {
            Music = PlayerPrefs.GetFloat(MusicKey, 1f);
            Effects = PlayerPrefs.GetFloat(EffectsKey, 1f);
            Fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
            Quality = PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel());
            Apply(false);
        }

        public static void SetMusic(float value)
        {
            Music = Mathf.Clamp01(value);
            Apply(true);
        }

        public static void SetEffects(float value)
        {
            Effects = Mathf.Clamp01(value);
            Apply(true);
        }

        public static void ToggleFullscreen()
        {
            Fullscreen = !Fullscreen;
            Apply(true);
        }

        /// <summary>Passa para o próximo nível de qualidade (volta ao primeiro depois do último).</summary>
        public static void CycleQuality()
        {
            int count = QualitySettings.names.Length;
            if (count == 0) return;
            Quality = (Quality + 1) % count;
            Apply(true);
        }

        public static string QualityName
        {
            get
            {
                var names = QualitySettings.names;
                return Quality >= 0 && Quality < names.Length ? names[Quality] : "Padrão";
            }
        }

        private static void Apply(bool save)
        {
            Sfx.MusicVolume = Music * MusicCeiling;
            Sfx.EffectsVolume = Effects;
#if !UNITY_EDITOR
            Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
#endif
            if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality)
                QualitySettings.SetQualityLevel(Quality, true);

            if (!save) return;
            PlayerPrefs.SetFloat(MusicKey, Music);
            PlayerPrefs.SetFloat(EffectsKey, Effects);
            PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(QualityKey, Quality);
            PlayerPrefs.Save();
        }
    }
}
