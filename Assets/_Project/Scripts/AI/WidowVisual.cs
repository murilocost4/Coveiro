using OCoveiro.Combat;
using OCoveiro.Core;
using OCoveiro.Data;
using UnityEngine;

namespace OCoveiro.AI
{
    /// <summary>
    /// Visual da Viúva em todos os PCs, a partir do estado sincronizado pelo WidowBoss
    /// (mesma ideia do EnemyVisual): cada estado vira uma animação, o corpo fica vermelho no aviso
    /// do golpe, amarelado antes do grito, some no teleporte e desvanece ao ser sepultada.
    /// </summary>
    [RequireComponent(typeof(WidowBoss))]
    public class WidowVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private const float ImpactMoment = 0.42f;

        [SerializeField] private Color telegraphColor = new Color(1f, 0.2f, 0.08f);
        [SerializeField] private Color screamColor = new Color(1f, 0.85f, 0.4f);
        [SerializeField] private Color phaseTwoTint = new Color(0.75f, 0.55f, 1f);
        [SerializeField] private float flashIntensity = 2.5f;
        [SerializeField] private float flashDuration = 0.08f;

        private WidowBoss boss;
        private Health health;
        private CharacterAnimator anim;
        private Renderer[] renderers;
        private Color[] baseColors;
        private MaterialPropertyBlock block;
        private WidowState lastState = (WidowState)255;
        private float lastChange = -1f;
        private float flashUntil;
        private float fade = 1f;
        private bool visible = true;
        private bool chargeRunStarted;

        private bool Animated => anim != null && anim.HasAnimator;

        private void Awake()
        {
            boss = GetComponent<WidowBoss>();
            health = GetComponent<Health>();
            anim = GetComponent<CharacterAnimator>();
            renderers = GetComponentsInChildren<Renderer>(true);
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var material = renderers[i].sharedMaterial;
                baseColors[i] = material == null ? Color.gray
                    : material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : material.color;
            }
            block = new MaterialPropertyBlock();
        }

        private void OnEnable() => health.Damaged += OnDamaged;
        private void OnDisable() => health.Damaged -= OnDamaged;

        private void OnDamaged(float amount, Vector3 direction, bool heavy) => flashUntil = Time.time + flashDuration;

        private void Update()
        {
            var data = boss.Data;
            if (data == null || !boss.IsSpawned) return;

            var state = boss.State;
            float t = Time.time - boss.StateChangedAt;

            if (state != lastState || !Mathf.Approximately(boss.StateChangedAt, lastChange))
            {
                bool firstState = lastState == (WidowState)255;
                lastState = state;
                lastChange = boss.StateChangedAt;
                chargeRunStarted = false;
                if (!firstState) PlayStateSound(state, data);
                if (Animated) PlayStateAnimation(state, data);
            }

            // Investida: depois do aviso, corre (a locomoção pega a velocidade sozinha).
            if (state == WidowState.Charge && !chargeRunStarted && t >= data.chargeWindup && Animated)
            {
                chargeRunStarted = true;
                anim.Play(data.chargeAnimation, 0.05f, 0.8f);
            }

            // Sumida no começo do teleporte; sepultada desvanece.
            bool hidden = state == WidowState.Teleport && t < data.teleportVanish;
            if (state == WidowState.Laid)
                fade = Time.timeSinceLevelLoad < 3f ? 0f : Mathf.MoveTowards(fade, 0f, Time.deltaTime * 0.5f); // do save: some na hora
            else
                fade = 1f;
            SetVisible(!hidden && fade > 0.01f);
            if (!visible) return;

            Color tint = Color.white;
            float amount = 0f;
            if (state == WidowState.Sweep && t < boss.SweepWindup)
            {
                tint = telegraphColor;
                amount = (t / boss.SweepWindup) * (0.65f + 0.35f * Mathf.Sin(t * 28f));
            }
            else if (state == WidowState.Charge && t < data.chargeWindup)
            {
                tint = telegraphColor;
                amount = (t / data.chargeWindup) * (0.7f + 0.3f * Mathf.Sin(t * 34f));
            }
            else if ((state == WidowState.Scream && t < data.screamWindup) || state == WidowState.PhaseShift)
            {
                tint = screamColor;
                amount = 0.55f * (0.6f + 0.4f * Mathf.Sin(t * 20f));
            }
            else if (boss.Phase >= 2)
            {
                tint = phaseTwoTint;
                amount = 0.25f;
            }

            ApplyColors(tint, amount);
        }

        private void PlayStateSound(WidowState state, BossData data)
        {
            Vector3 position = transform.position + Vector3.up * 1.5f;
            switch (state)
            {
                case WidowState.Waking:
                    Sfx.Play("widow_scream", position, 0.6f, data.wakeDuration * 0.5f, 0.8f);
                    break;
                case WidowState.Sweep:
                    Sfx.Play("swing_heavy", position, 1f, boss.SweepWindup * 0.85f, 0.75f);
                    break;
                case WidowState.Scream:
                    Sfx.Play("widow_scream", position, 1f, Mathf.Max(0f, data.screamWindup - 0.4f));
                    break;
                case WidowState.PhaseShift:
                    Sfx.Play("widow_scream", position, 1f, 0.2f, 0.85f);
                    break;
                case WidowState.Charge:
                    Sfx.Play("widow_charge", position, 1f, data.chargeWindup);
                    break;
                case WidowState.Teleport:
                    Sfx.Play("widow_teleport", position, 0.9f);
                    break;
                case WidowState.Kneeling:
                    Sfx.Play("downed", position, 1f, 0.2f, 0.8f);
                    break;
            }
        }

        private void PlayStateAnimation(WidowState state, BossData data)
        {
            switch (state)
            {
                case WidowState.Dormant:
                    anim.Play(data.dormantAnimation, 0.2f);
                    break;
                case WidowState.Waking:
                    anim.PlayFitted(data.wakeAnimation, data.wakeDuration, 0.1f);
                    break;
                case WidowState.Sweep:
                    anim.PlayToMoment(data.sweepAnimation, ImpactMoment, boss.SweepWindup + data.sweepActive * 0.5f);
                    break;
                case WidowState.Scream:
                    anim.PlayFitted(data.screamAnimation, data.screamWindup + data.screamRecovery);
                    break;
                case WidowState.PhaseShift:
                    anim.PlayFitted(data.screamAnimation, data.phaseShiftDuration);
                    break;
                case WidowState.Charge:
                    anim.PlayFitted(data.chargeWindupAnimation, data.chargeWindup);
                    break;
                case WidowState.Teleport:
                    anim.PlayFitted(data.appearAnimation, data.teleportVanish + data.teleportAppear, 0.02f);
                    break;
                case WidowState.Kneeling:
                    anim.Play(data.kneelAnimation, 0.1f);
                    break;
                case WidowState.Rite:
                case WidowState.Laid:
                    break; // continua ajoelhada
                default:
                    anim.ReturnToLocomotion();
                    break;
            }
        }

        private void ApplyColors(Color tint, float amount)
        {
            bool flash = Time.time < flashUntil;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                Color color = flash ? Color.white * flashIntensity : Color.Lerp(baseColors[i], tint, amount);
                color.a = baseColors[i].a * fade;
                block.Clear();
                block.SetColor(BaseColorId, color);
                block.SetColor(ColorId, color);
                r.SetPropertyBlock(block);
            }
        }

        private void SetVisible(bool value)
        {
            if (visible == value) return;
            visible = value;
            foreach (var r in renderers)
                if (r != null) r.enabled = value;
        }
    }
}
