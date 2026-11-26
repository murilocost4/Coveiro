using UnityEngine;

namespace OCoveiro.Data
{
    /// <summary>Números e falas da Sombra do Coveiro (chefe final). Ela usa os golpes do próprio jogador.</summary>
    [CreateAssetMenu(menuName = "O Coveiro/Sombra do Coveiro", fileName = "SombraDoCoveiro")]
    public class ShadowData : ScriptableObject
    {
        [Header("Identidade")]
        public string displayName = "A Sombra do Coveiro";

        [Header("Vida")]
        public float maxHealth = 430f;
        public float coopHealthMultiplier = 1.7f;
        [Range(0.1f, 0.9f)] public float phaseTwoAt = 0.5f;

        [Header("Movimento")]
        public float moveSpeed = 3.0f;
        public float phaseTwoMoveSpeed = 3.5f;
        public float turnSpeed = 540f;
        public Vector2 recoverTime = new Vector2(0.8f, 1.25f);
        public Vector2 phaseTwoRecoverTime = new Vector2(0.55f, 0.9f);
        public float approachTimeout = 2.5f;

        [Header("Combo leve (3 golpes, como o do jogador)")]
        public float comboRange = 2.2f;
        public float comboReach = 2.4f;
        [Range(30f, 360f)] public float comboArc = 120f;
        public float comboWindup = 0.5f;
        [Tooltip("Tempo entre um golpe e o próximo.")]
        public float comboGap = 0.48f;
        public float comboDamage = 10f;
        public float comboKnockback = 4f;
        public float comboRecovery = 0.65f;

        [Header("Golpe pesado")]
        public float heavyRange = 2.6f;
        public float heavyReach = 2.9f;
        [Range(30f, 360f)] public float heavyArc = 150f;
        public float heavyWindup = 1.15f;
        public float heavyDamage = 24f;
        public float heavyKnockback = 10f;
        public float heavyRecovery = 0.9f;
        [Range(0f, 1f)] public float heavyChance = 0.35f;

        [Header("Esquiva (depois de apanhar 2 vezes seguidas)")]
        public float dodgeDistance = 4.5f;
        public float dodgeDuration = 0.4f;
        public float dodgeCooldown = 4f;

        [Header("Fase 2: escuridão")]
        public float phaseShiftDuration = 2.2f;

        [Header("Derrota")]
        public float fadeDuration = 3f;

        [Header("Animações")]
        public string lightAttack1 = "Melee_1H_Attack_Slice_Horizontal";
        public string lightAttack2 = "Melee_1H_Attack_Slice_Diagonal";
        public string lightAttack3 = "Melee_1H_Attack_Chop";
        public string heavyAttack = "Melee_2H_Attack_Chop";
        public string dodgeAnimation = "Dodge_Backward";
        public string wakeAnimation = "Skeletons_Awaken_Standing";
        public string shiftAnimation = "Skeletons_Taunt_Longer";
        public string deathAnimation = "Death_A";

        [Header("A revelação (antes da luta)")]
        [TextArea(1, 3)]
        public string[] revealLines =
        {
            "Você demorou, coveiro.",
            "Lembra da torre? Da noite em que a febre levou a Lia?",
            "Você subiu e segurou o badalo com as duas mãos, para ela não partir.",
            "O sino se partiu. E você enterrou essa lembrança mais fundo que qualquer corpo.",
            "Eu sou o que não deixou ela ir. A última âncora.",
        };
        [Tooltip("Fala curta quando a dupla volta para tentar de novo.")]
        public string retryLine = "De novo? Você nunca soube soltar.";
        public string speaker = "A Sombra";
    }
}
