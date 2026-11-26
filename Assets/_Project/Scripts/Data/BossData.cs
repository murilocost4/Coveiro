using UnityEngine;

namespace OCoveiro.Data
{
    /// <summary>
    /// Atributos e falas de um chefe (âncora). Tudo que é número de balanceamento fica aqui,
    /// para ajustar a luta sem mexer no código.
    /// </summary>
    [CreateAssetMenu(menuName = "O Coveiro/Chefe", fileName = "Chefe")]
    public class BossData : ScriptableObject
    {
        [Header("Identidade")]
        public string displayName = "Viúva Morra";
        [Tooltip("Marco gravado no save quando a âncora é sepultada.")]
        public string defeatFlag = "ancora_viuva";

        [Header("Vida")]
        public float maxHealth = 420f;
        [Tooltip("Vida extra com 2 jogadores.")]
        public float coopHealthMultiplier = 1.6f;
        [Tooltip("Abaixo desta fração da vida começa a fase 2.")]
        [Range(0.1f, 0.9f)] public float phaseTwoAt = 0.5f;

        [Header("Movimento")]
        public float moveSpeed = 2.3f;
        public float phaseTwoMoveSpeed = 3.2f;
        public float turnSpeed = 300f;
        [Tooltip("Pausa entre um ataque e a próxima decisão (fase 1 / fase 2).")]
        public Vector2 recoverTime = new Vector2(0.9f, 1.4f);
        public Vector2 phaseTwoRecoverTime = new Vector2(0.5f, 0.9f);
        [Tooltip("Tempo máximo andando atrás do alvo antes de decidir outra coisa.")]
        public float approachTimeout = 3f;

        [Header("Golpe amplo (mãos)")]
        public float sweepRange = 2.8f;
        public float sweepReach = 3.3f;
        [Range(30f, 360f)] public float sweepArc = 200f;
        public float sweepWindup = 0.9f;
        public float phaseTwoSweepWindup = 0.65f;
        public float sweepActive = 0.2f;
        public float sweepRecovery = 0.7f;
        public float sweepDamage = 22f;
        public float sweepKnockback = 8f;

        [Header("Grito (apaga as velas)")]
        public float screamWindup = 1.1f;
        public float screamRecovery = 0.6f;
        public float screamCooldown = 14f;
        public float screamRadius = 5f;
        public float screamDamage = 8f;
        public float screamKnockback = 10f;
        [Tooltip("Segundos com as velas apagadas (obriga a usar a lanterna).")]
        public float candlesOutDuration = 5f;

        [Header("Fase 2: teleporte curto")]
        public float teleportVanish = 0.4f;
        public float teleportAppear = 0.35f;
        public float teleportCooldown = 6f;
        [Tooltip("Reaparece a esta distância, atrás do alvo.")]
        public float teleportBehindDistance = 2.4f;

        [Header("Fase 2: investida")]
        public float chargeWindup = 0.85f;
        public float chargeSpeed = 13f;
        public float chargeMaxDistance = 13f;
        public float chargeWidth = 1.3f;
        public float chargeDamage = 26f;
        public float chargeKnockback = 12f;
        public float chargeRecovery = 0.9f;
        public float chargeCooldown = 4f;
        [Tooltip("Só investe se o alvo estiver pelo menos a esta distância.")]
        public float chargeMinDistance = 4.5f;

        [Header("Fase 2: os filhos")]
        public float phaseShiftDuration = 2.4f;
        [Tooltip("Inimigo invocado na troca de fase (Espectro). Precisa estar na lista do NetworkPrefabRegistrar.")]
        public GameObject summonPrefab;
        public int summonCount = 2;

        [Header("Animações")]
        public string dormantAnimation = "Sit_Floor_Idle";
        public string wakeAnimation = "Sit_Floor_StandUp";
        public float wakeDuration = 2.2f;
        public string sweepAnimation = "Melee_2H_Attack_Slice";
        public string screamAnimation = "Skeletons_Taunt_Longer";
        public string chargeWindupAnimation = "Skeletons_Taunt";
        public string chargeAnimation = "Melee_1H_Attack_Stab";
        public string appearAnimation = "Spawn_Air";
        public string kneelAnimation = "Sit_Floor_Down";

        [Header("Rito")]
        [TextArea(1, 3)]
        public string[] riteLines =
        {
            "...Ele ainda está com febre.",
            "Se eu sair, quem vai cuidar dele?",
            "Você também não deixou ir, não é, coveiro?",
            "...Então cuide dele por mim.",
        };
        public float secondsPerLine = 3.6f;
        [Tooltip("Frase final, sem personagem (narração).")]
        public string riteEnding = "O Coveiro cobre o berço com terra. Uma luz sobe.";
    }
}
