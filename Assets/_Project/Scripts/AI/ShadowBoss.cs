using System.Collections.Generic;
using OCoveiro.Combat;
using OCoveiro.Core;
using OCoveiro.Data;
using OCoveiro.Player;
using OCoveiro.World;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace OCoveiro.AI
{
    public enum ShadowState : byte
    {
        Dormant,     // parada no meio da cripta, de costas
        Reveal,      // conta a verdade (invulnerável)
        Idle,
        Approach,
        Combo,       // 3 golpes leves, como o jogador
        Heavy,       // golpe pesado com aviso
        Dodge,       // esquiva para trás (invulnerável)
        PhaseShift,  // apaga a luz da cripta
        Fading,      // vencida: desfaz-se
        Laid,        // dissipada (a corda do sino aparece)
    }

    /// <summary>
    /// Chefe final: a Sombra do Coveiro. Mesma ideia da Viúva (FSM no host, estado por NetworkVariable),
    /// mas o moveset é o do jogador: combo de 3 golpes, golpe pesado e esquiva. Se apanhar duas vezes
    /// seguidas, esquiva para trás — como um jogador faria.
    /// Fase 2: apaga todas as luzes da cripta; ela só aparece sob a luz da lanterna.
    /// Vencida, não há rito: ela se desfaz e a corda do sino aparece (o final é do jogador).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class ShadowBoss : BossBase, IDamageFilter
    {
        [SerializeField] private ShadowData data;
        [SerializeField] private BossArena arena;
        [SerializeField] private float wallMargin = 1f;

        private readonly NetworkVariable<byte> netState = new NetworkVariable<byte>((byte)ShadowState.Dormant);
        private readonly NetworkVariable<byte> netPhase = new NetworkVariable<byte>(1);

        private Health health;
        private NetworkTransform networkTransform;
        private Collider[] colliders;
        private readonly Collider[] hitBuffer = new Collider[16];
        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();

        // Só no host.
        private Transform target;
        private float stateTime;
        private float recoverUntil;
        private int hitsDone;
        private float revealEndsAt;
        private float lastDodge = -100f;
        private float lastHitTaken = -100f;
        private int quickHits;
        private Vector3 dodgeDirection;
        private bool checkedSave;
        private Vector3 homePosition;
        private Quaternion homeRotation;

        public ShadowData Data => data;
        public ShadowState State => (ShadowState)netState.Value;
        public float StateChangedAt { get; private set; }

        public override string DisplayName => data != null ? data.displayName : name;
        public override Health Health => health;
        public override int Phase => netPhase.Value;
        public override bool IsLaid => State == ShadowState.Laid;
        public override bool IsEngaged => State != ShadowState.Dormant && State != ShadowState.Laid;
        public override bool ShowHealthBar => IsEngaged && State != ShadowState.Reveal && State != ShadowState.Fading;
        public override string PhaseTwoLabel => "SEM LUZ";

        private void Awake()
        {
            health = GetComponent<Health>();
            networkTransform = GetComponent<NetworkTransform>();
            colliders = GetComponentsInChildren<Collider>(true);
            if (arena == null) arena = GetComponentInParent<BossArena>();
        }

        public override void OnNetworkSpawn()
        {
            RegisterBoss();
            netState.OnValueChanged += OnStateChanged;
            StateChangedAt = Time.time;
            ApplyColliders();
            if (arena == null) arena = FindAnyObjectByType<BossArena>();
            if (data == null)
            {
                Debug.LogError($"[Chefe] {name} está sem ShadowData.");
                return;
            }
            if (!IsServer) return;

            homePosition = transform.position;
            homeRotation = transform.rotation;
            health.DamagedServer += OnDamagedServer;
            health.DiedServer += OnDiedServer;
            GameEvents.OnPlayerSpawned += OnPartyChanged;
            GameEvents.OnPlayerDespawned += OnPartyChanged;
            ApplyPartyScaling(true);
        }

        public override void OnNetworkDespawn()
        {
            UnregisterBoss();
            netState.OnValueChanged -= OnStateChanged;
            if (!IsServer) return;
            health.DamagedServer -= OnDamagedServer;
            health.DiedServer -= OnDiedServer;
            GameEvents.OnPlayerSpawned -= OnPartyChanged;
            GameEvents.OnPlayerDespawned -= OnPartyChanged;
        }

        private void OnStateChanged(byte previous, byte current)
        {
            StateChangedAt = Time.time;
            ApplyColliders();
        }

        private void ApplyColliders()
        {
            bool solid = State != ShadowState.Laid && State != ShadowState.Fading;
            foreach (var c in colliders)
                if (c != null) c.enabled = solid;
        }

        // ================================================================ loop do host

        private void Update()
        {
            if (!IsServer || !IsSpawned || data == null) return;
            if (!checkedSave) CheckSave();

            float dt = Time.deltaTime;
            stateTime += dt;

            switch (State)
            {
                case ShadowState.Dormant: TickDormant(); break;
                case ShadowState.Reveal:
                    if (Time.time >= revealEndsAt) EndAction(0.2f);
                    break;
                case ShadowState.Idle: TickIdle(dt); break;
                case ShadowState.Approach: TickApproach(dt); break;
                case ShadowState.Combo: TickCombo(dt); break;
                case ShadowState.Heavy: TickHeavy(dt); break;
                case ShadowState.Dodge: TickDodge(dt); break;
                case ShadowState.PhaseShift:
                    if (stateTime >= data.phaseShiftDuration) EndAction(0.3f);
                    break;
                case ShadowState.Fading:
                    if (stateTime >= data.fadeDuration) Lay();
                    break;
            }
        }

        private void CheckSave()
        {
            var checkpoint = CheckpointManager.Instance;
            if (checkpoint == null || !checkpoint.IsSpawned)
            {
                if (Time.timeSinceLevelLoad > 2f) checkedSave = true;
                return;
            }
            checkedSave = true;
            if (checkpoint.HasFlag(Progress.ShadowDefeated)) ChangeState(ShadowState.Laid);
        }

        private void ChangeState(ShadowState next)
        {
            netState.Value = (byte)next;
            StateChangedAt = Time.time;
            stateTime = 0f;
            hitsDone = 0;
            hitTargets.Clear();
        }

        private void EndAction(float? pause = null)
        {
            Vector2 range = Phase >= 2 ? data.phaseTwoRecoverTime : data.recoverTime;
            recoverUntil = Time.time + (pause ?? Random.Range(range.x, range.y));
            ChangeState(ShadowState.Idle);
        }

        private void TickDormant()
        {
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null || !IsValidTarget(player.transform)) continue;
                if (arena == null || arena.Contains(player.transform.position, 1f))
                {
                    Wake();
                    return;
                }
            }
        }

        /// <summary>A dupla entrou: quem ficou fora é puxado para dentro e a Sombra conta a verdade.</summary>
        private void Wake()
        {
            if (arena != null)
            {
                int slot = 0;
                foreach (var player in PlayerAppearance.All)
                {
                    if (player == null || arena.Contains(player.transform.position)) continue;
                    var life = player.GetComponent<PlayerLife>();
                    if (life == null) continue;
                    Vector3 spot = arena.EntryPoint + arena.transform.right * (slot++ == 0 ? 1f : -1f);
                    Vector3 look = transform.position - spot;
                    look.y = 0f;
                    life.PlaceAtServer(spot, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
                }
            }

            var checkpoint = CheckpointManager.Instance;
            bool seen = checkpoint != null && checkpoint.HasFlag(Progress.CryptRevealSeen);
            string[] lines = seen ? new[] { data.retryLine } : data.revealLines;
            float duration = StoryDirector.Instance != null
                ? StoryDirector.Instance.SayServer(data.speaker, lines, true, transform.position)
                : 2f;
            if (!seen && checkpoint != null) checkpoint.SetFlag(Progress.CryptRevealSeen);

            revealEndsAt = Time.time + duration + 0.3f;
            ChangeState(ShadowState.Reveal);
        }

        private void TickIdle(float dt)
        {
            if (!IsValidTarget(target)) target = FindTarget();
            if (target == null) return;
            FaceTowards(target.position, data.turnSpeed, dt);
            if (Time.time >= recoverUntil) Decide();
        }

        private void Decide()
        {
            target = FindTarget();
            if (target == null) return;
            float distance = PlanarDistanceTo(target.position);

            if (distance <= data.heavyRange && Random.value < data.heavyChance) ChangeState(ShadowState.Heavy);
            else if (distance <= data.comboRange) ChangeState(ShadowState.Combo);
            else ChangeState(ShadowState.Approach);
        }

        private void TickApproach(float dt)
        {
            if (!IsValidTarget(target))
            {
                EndAction(0f);
                return;
            }

            FaceTowards(target.position, data.turnSpeed, dt);
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float speed = Phase >= 2 ? data.phaseTwoMoveSpeed : data.moveSpeed;
            if (toTarget.sqrMagnitude > 0.01f) MoveBy(toTarget.normalized * speed * dt);

            float distance = PlanarDistanceTo(target.position);
            if (distance <= data.comboRange) ChangeState(Random.value < data.heavyChance ? ShadowState.Heavy : ShadowState.Combo);
            else if (stateTime >= data.approachTimeout) EndAction(0f);
        }

        /// <summary>Momento do impacto de cada golpe do combo (o visual usa os mesmos tempos).</summary>
        public float ComboHitTime(int index) => data.comboWindup + index * data.comboGap;

        private void TickCombo(float dt)
        {
            // Entre os golpes, ajusta a mira (o jogador também consegue).
            if (IsValidTarget(target)) FaceTowards(target.position, data.turnSpeed * 0.6f, dt);

            if (hitsDone < 3 && stateTime >= ComboHitTime(hitsDone))
            {
                hitTargets.Clear(); // cada golpe pode acertar de novo
                MoveBy(transform.forward * 0.35f); // um passinho a cada golpe
                ArcHit(data.comboReach, data.comboArc, data.comboDamage, data.comboKnockback, hitsDone == 2);
                hitsDone++;
            }

            if (stateTime >= ComboHitTime(2) + data.comboRecovery) EndAction();
        }

        private void TickHeavy(float dt)
        {
            if (stateTime < data.heavyWindup * 0.7f && IsValidTarget(target)) FaceTowards(target.position, data.turnSpeed, dt);
            if (hitsDone == 0 && stateTime >= data.heavyWindup)
            {
                hitsDone = 1;
                ArcHit(data.heavyReach, data.heavyArc, data.heavyDamage, data.heavyKnockback, true);
                ImpactRpc(0.35f);
            }
            if (stateTime >= data.heavyWindup + data.heavyRecovery) EndAction();
        }

        private void TickDodge(float dt)
        {
            float speed = data.dodgeDistance / data.dodgeDuration;
            if (stateTime < data.dodgeDuration) MoveBy(dodgeDirection * speed * dt);
            else EndAction(0.15f);
        }

        // ================================================================ dano (host)

        public bool CanReceive(in DamageInfo info)
        {
            switch (State)
            {
                case ShadowState.Idle:
                case ShadowState.Approach:
                case ShadowState.Combo:
                case ShadowState.Heavy:
                    return true;
                default:
                    return false; // esquivando, falando, trocando de fase ou vencida
            }
        }

        private void OnDamagedServer(DamageInfo info)
        {
            if (health.IsDead) return;

            if (Phase < 2 && health.Normalized <= data.phaseTwoAt)
            {
                netPhase.Value = 2;
                ChangeState(ShadowState.PhaseShift);
                DarkRpc();
                NoticeRpc(string.Empty, "\"Sem luz, você nunca me viu.\"");
                return;
            }

            // Apanhou duas vezes em sequência: esquiva para trás, como um jogador.
            quickHits = Time.time - lastHitTaken < 1.4f ? quickHits + 1 : 1;
            lastHitTaken = Time.time;
            bool canDodge = State == ShadowState.Idle || State == ShadowState.Approach ||
                            (State == ShadowState.Combo && hitsDone == 0);
            if (quickHits >= 2 && canDodge && Time.time - lastDodge >= data.dodgeCooldown)
            {
                Vector3 away = info.Direction.sqrMagnitude > 0.01f ? info.Direction : -transform.forward;
                away.y = 0f;
                dodgeDirection = away.normalized;
                if (dodgeDirection.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-dodgeDirection);
                lastDodge = Time.time;
                quickHits = 0;
                ChangeState(ShadowState.Dodge);
            }
        }

        private void OnDiedServer()
        {
            ChangeState(ShadowState.Fading);
            NoticeRpc("A SOMBRA SE DESFAZ", string.Empty);
        }

        private void Lay()
        {
            ChangeState(ShadowState.Laid);
            if (CheckpointManager.Instance != null) CheckpointManager.Instance.SetFlag(Progress.ShadowDefeated);
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null) continue;
                var life = player.GetComponent<PlayerLife>();
                if (life != null) life.RestoreServer(false, player.transform.position, player.transform.rotation);
            }
            NoticeRpc("A ÚLTIMA ÂNCORA", "A corda do sino espera");
        }

        public override void ResetServer()
        {
            if (!IsServer || data == null || State == ShadowState.Laid || State == ShadowState.Fading) return;
            netPhase.Value = 1;
            ApplyPartyScaling(true);
            target = null;
            quickHits = 0;
            Warp(homePosition, homeRotation);
            ChangeState(ShadowState.Dormant);
            RelightRpc();
        }

        // ================================================================ utilidades (host)

        private Transform FindTarget()
        {
            Transform best = null;
            float bestDistance = float.MaxValue;
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null || !IsValidTarget(player.transform)) continue;
                float d = PlanarDistanceTo(player.transform.position);
                if (d < bestDistance)
                {
                    best = player.transform;
                    bestDistance = d;
                }
            }
            return best;
        }

        private bool IsValidTarget(Transform candidate)
        {
            if (candidate == null) return false;
            var life = candidate.GetComponent<PlayerLife>();
            var targetHealth = candidate.GetComponent<Health>();
            if ((life != null && life.IsDowned) || (targetHealth != null && targetHealth.IsDead)) return false;
            return arena == null || arena.Contains(candidate.position, -1.5f);
        }

        private float PlanarDistanceTo(Vector3 point)
        {
            Vector3 offset = point - transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        private void FaceTowards(Vector3 point, float degreesPerSecond, float dt)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), degreesPerSecond * dt);
        }

        private void MoveBy(Vector3 delta)
        {
            Vector3 next = transform.position + delta;
            if (arena != null) next = arena.Clamp(next, wallMargin);
            transform.position = next;
        }

        private void Warp(Vector3 position, Quaternion rotation)
        {
            if (networkTransform != null && networkTransform.CanCommitToTransform)
                networkTransform.Teleport(position, rotation, transform.localScale);
            else
                transform.SetPositionAndRotation(position, rotation);
        }

        private void ArcHit(float reach, float arc, float damage, float knockback, bool heavy)
        {
            Vector3 origin = transform.position;
            int count = Physics.OverlapSphereNonAlloc(origin + Vector3.up, reach, hitBuffer,
                Physics.AllLayers, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                var victim = hitBuffer[i].GetComponentInParent<IDamageable>();
                if (victim == null || ReferenceEquals(victim, health) || victim.Team == health.Team) continue;
                if (!hitTargets.Add(victim)) continue;

                Vector3 toVictim = victim.transform.position - origin;
                toVictim.y = 0f;
                if (arc < 360f && toVictim.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, toVictim) > arc * 0.5f) continue;

                victim.ApplyDamage(new DamageInfo
                {
                    Amount = damage,
                    Direction = toVictim.sqrMagnitude > 0.01f ? toVictim.normalized : transform.forward,
                    Knockback = knockback,
                    Heavy = heavy,
                    SourceTeam = health.Team,
                    SourceObjectId = NetworkObjectId,
                });
            }
        }

        private void OnPartyChanged(PlayerAppearance player)
        {
            if (State != ShadowState.Laid) ApplyPartyScaling(false);
        }

        private void ApplyPartyScaling(bool refill)
        {
            int players = 0;
            foreach (var p in PlayerAppearance.All)
                if (p != null) players++;
            health.SetMax(data.maxHealth * (players >= 2 ? data.coopHealthMultiplier : 1f), refill);
        }

        // ================================================================ efeitos em todos os PCs

        [Rpc(SendTo.Everyone)]
        private void DarkRpc()
        {
            if (arena != null) arena.Darken();
            IsoCamera.Shake(0.3f, 0.8f);
        }

        [Rpc(SendTo.Everyone)]
        private void RelightRpc()
        {
            if (arena != null) arena.Relight();
        }

        [Rpc(SendTo.Everyone)]
        private void ImpactRpc(float strength) => IsoCamera.Shake(strength, 0.25f);

        [Rpc(SendTo.Everyone)]
        private void NoticeRpc(string title, string subtitle) => GameEvents.RaiseNotice(title, subtitle);
    }
}
