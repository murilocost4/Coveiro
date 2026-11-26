using OCoveiro.Core;

namespace OCoveiro.World
{
    /// <summary>
    /// Marcos do progresso da dupla. No save ficam como texto ("ancora_viuva"); na rede, como bits
    /// de um inteiro (NetworkVariable no CheckpointManager), para o convidado também saber.
    /// Para um marco novo: acrescente o nome no FIM da lista (a posição é o bit).
    /// </summary>
    public static class Progress
    {
        public const string AnchorWidow = "ancora_viuva";
        public const string AnchorAldric = "ancora_aldric";
        public const string UpgradeShovel = "up_pa";
        public const string UpgradeLantern = "up_lanterna";
        public const string UpgradeBreath = "up_folego";
        public const string UpgradeFlask = "up_frasco";
        public const string IntroSeen = "intro_visto";
        public const string ChoiceWidow = "escolha_viuva";
        public const string ShadowDefeated = "sombra_vencida";
        public const string Ending = "fim";
        public const string CryptRevealSeen = "revelacao_vista";

        private static readonly string[] Known =
        {
            AnchorWidow, AnchorAldric, UpgradeShovel, UpgradeLantern, UpgradeBreath, UpgradeFlask,
            IntroSeen, ChoiceWidow, ShadowDefeated, Ending, CryptRevealSeen,
        };

        /// <summary>Em qualquer PC: a dupla já tem este marco?</summary>
        public static bool Has(string flag)
        {
            var checkpoint = CheckpointManager.Instance;
            return checkpoint != null && checkpoint.IsSpawned && checkpoint.HasFlag(flag);
        }

        public static int ToMask(SaveData save)
        {
            int mask = 0;
            for (int i = 0; i < Known.Length; i++)
                if (save.HasFlag(Known[i])) mask |= 1 << i;
            return mask;
        }

        public static bool InMask(int mask, string flag)
        {
            int index = System.Array.IndexOf(Known, flag);
            return index >= 0 && (mask & (1 << index)) != 0;
        }

        // ---- efeitos dos upgrades (o Guardião oferece um depois de cada chefe)
        public static float ShovelDamageMultiplier => Has(UpgradeShovel) ? 1.3f : 1f;
        public static float ExtraOil => Has(UpgradeLantern) ? 40f : 0f;
        public static float LanternRadiusMultiplier => Has(UpgradeLantern) ? 1.25f : 1f;
        public static float ExtraStamina => Has(UpgradeBreath) ? 25f : 0f;
        public static int ExtraFlasks => Has(UpgradeFlask) ? 1 : 0;
    }
}
