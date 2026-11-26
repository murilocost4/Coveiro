using OCoveiro.Combat;
using OCoveiro.Core;
using OCoveiro.Data;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.AI
{
    /// <summary>
    /// Visual da Sombra em cada PC: anima os golpes do jogador nos mesmos tempos da IA,
    /// avisa o golpe pesado em vermelho e, na fase 2, só aparece onde a lanterna ilumina.
    /// </summary>
    [RequireComponent(typeof(ShadowBoss))]
    public class ShadowVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private const float ImpactMoment = 0.42f;

        [SerializeField] private Color telegraphColor = new Color(1f, 0.15f, 0.1f);
        [SerializeField] private float flashIntensity = 2.2f;

        private ShadowBoss boss;
        private Health health;
        private CharacterAnimator anim;
        private Renderer[] renderers;
        private Color[] baseColors;
        private MaterialPropertyBlock block;
        private ShadowState lastState = (ShadowState)255;
        private float lastChange = -1f;
        private int comboPlayed;
        private float flashUntil;
        private float alpha = 1f;
        private bool visible = true;

        private bool Animated => anim != null && anim.HasAnimator;

        private void Awake()
        {
            boss = GetComponent<ShadowBoss>();
            health = GetComponent<Health>();
            anim = GetComponent<CharacterAnimator>();
            renderers = GetComponentsInChildren<Renderer>(true);
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var material = renderers[i].sharedMaterial;
                baseColors[i] = material == null ? Color.black
                    : material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : material.color;
            }
            block = new MaterialPropertyBlock();
        }

        private void OnEnable() => health.Damaged += OnDamaged;
        private void OnDisable() => health.Damaged -= OnDamaged;
        private void OnDamaged(float amount, Vector3 direction, bool heavy) => flashUntil = Time.time + 0.08f;

        private void Update()
        {
            var data = boss.Data;
            if (data == null || !boss.IsSpawned) return;

            var state = boss.State;
            float t = Time.time - boss.StateChangedAt;

            if (state != lastState || !Mathf.Approximately(boss.StateChangedAt, lastChange))
            {
                bool first = lastState == (ShadowState)255;
                lastState = state;
                lastChange = boss.StateChangedAt;
                comboPlayed = 0;
                if (Animated) PlayStateAnimation(state, data);
                if (!first) PlayStateSound(state, data);
            }

            if (state == ShadowState.Combo && Animated) PlayComboStep(data, t);

            // Opacidade: some ao ser vencida; na fase 2, só sob a lanterna.
            float targetAlpha = 1f;
            if (state == ShadowState.Laid) targetAlpha = 0f;
            else if (state == ShadowState.Fading) targetAlpha = Mathf.Clamp01(1f - t / data.fadeDuration);
            else if (boss.Phase >= 2 && !Lantern.IsLit(transform.position + Vector3.up)) targetAlpha = 0.12f; // um vulto, para não ser injusto
            alpha = state == ShadowState.Laid && Time.timeSinceLevelLoad < 3f ? 0f : Mathf.MoveTowards(alpha, targetAlpha, Time.deltaTime * 4f);

            SetVisible(alpha > 0.02f);
            if (!visible) return;

            Color tint = Color.white;
            float amount = 0f;
            if (state == ShadowState.Heavy && t < data.heavyWindup)
            {
                tint = telegraphColor;
                amount = (t / data.heavyWindup) * (0.7f + 0.3f * Mathf.Sin(t * 30f));
            }
            ApplyColors(tint, amount);
        }

        /// <summary>Golpe 1 começa com o estado; o 2 e o 3 começam no impacto do anterior.</summary>
        private void PlayComboStep(ShadowData data, float t)
        {
            if (comboPlayed >= 3) return;
            float start = comboPlayed == 0 ? 0f : boss.ComboHitTime(comboPlayed - 1);
            if (t < start) return;
            string clip = comboPlayed == 0 ? data.lightAttack1 : comboPlayed == 1 ? data.lightAttack2 : data.lightAttack3;
            float toImpact = comboPlayed == 0 ? data.comboWindup : data.comboGap;
            anim.PlayToMoment(clip, ImpactMoment, toImpact);
            Sfx.Play("swing_light", transform.position + Vector3.up, 0.7f, toImpact * 0.8f, 0.85f);
            comboPlayed++;
        }

        private void PlayStateAnimation(ShadowState state, ShadowData data)
        {
            switch (state)
            {
                case ShadowState.Reveal:
                    anim.Play(data.wakeAnimation, 0.2f);
                    break;
                case ShadowState.Heavy:
                    anim.PlayToMoment(data.heavyAttack, ImpactMoment, data.heavyWindup);
                    break;
                case ShadowState.Dodge:
                    anim.PlayFitted(data.dodgeAnimation, data.dodgeDuration + 0.1f, 0.05f);
                    break;
                case ShadowState.PhaseShift:
                    anim.PlayFitted(data.shiftAnimation, data.phaseShiftDuration);
                    break;
                case ShadowState.Fading:
                    anim.Play(data.deathAnimation, 0.1f);
                    break;
                case ShadowState.Combo:
                case ShadowState.Laid:
                case ShadowState.Dormant:
                    break;
                default:
                    anim.ReturnToLocomotion();
                    break;
            }
        }

        private void PlayStateSound(ShadowState state, ShadowData data)
        {
            Vector3 position = transform.position + Vector3.up;
            switch (state)
            {
                case ShadowState.Heavy:
                    Sfx.Play("swing_heavy", position, 1f, data.heavyWindup * 0.85f, 0.85f);
                    break;
                case ShadowState.Dodge:
                    Sfx.Play("dodge", position, 0.7f, 0f, 0.8f);
                    break;
                case ShadowState.PhaseShift:
                    Sfx.Play("widow_scream", position, 0.8f, 0.1f, 0.6f);
                    break;
                case ShadowState.Fading:
                    Sfx.Play("widow_teleport", position, 0.9f, 0f, 0.7f);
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
                color.a = baseColors[i].a * alpha;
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
