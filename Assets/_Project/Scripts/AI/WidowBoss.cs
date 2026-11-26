using System.Collections;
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
    public enum WidowState : byte
    {
        Dormant,     // ajoelhada ao lado do berço, esperando
        Waking,      // levanta (invulnerável)
        Idle,        // pausa entre ataques
        Approach,    // anda até o alvo
        Sweep,       // golpe amplo com as mãos
        Scream,      // grito: apaga as velas e empurra
        Teleport,    // fase 2: some e reaparece atrás do alvo
        Charge,      // fase 2: investida em linha reta
        PhaseShift,  // troca de fase: grita e chama os "filhos"
        Kneeling,    // vida zerada: de joelhos, esperando o rito
        Rite,        // cena do rito
        Laid,        // sepultada (para sempre, fica no save)
    }

    /// <summary>
    /// Chefe 1: a Viúva Morra. Máquina de estados que roda SÓ NO HOST (como os inimigos comuns);
    /// os clientes recebem a posição (NetworkTransform), o estado e a fase (NetworkVariables),
    /// e o WidowVisual transforma isso em animação, aviso vermelho e efeitos.
    ///
    /// Fase 1 (100–50%): golpes amplos e o grito que apaga as velas por 5 s.
    /// Fase 2 (50–0%): chama 2 Espectros "filhos" e alterna teleportes curtos e investidas.
    /// Vida zerada: ela não morre, cai de joelhos. Qualquer jogador aperta E para o rito;
    /// os dois veem a mesma cena, a âncora é sepultada e isso fica gravado no save.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class WidowBoss : BossBase, IDamageFilter, IInteractable
    {

        [SerializeField] private BossData data;
        [SerializeField] private BossArena arena;
        [SerializeField] private float riteRange = 3f;
        [Tooltip("Distância mínima das paredes da sala.")]
        [SerializeField] private float wallMargin = 1.2f;

        private readonly NetworkVariable<byte> netState = new NetworkVariable<byte>((byte)WidowState.Dormant);
        private readonly NetworkVariable<byte> netPhase = new NetworkVariable<byte>(1);

        private Collider[] colliders;
        private NetworkTransform networkTransform;
        private readonly Collider[] hitBuffer = new Collider[16];
        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private readonly List<NetworkObject> summons = new List<NetworkObject>();

        // Só no host.
        private Transform target;
        private float stateTime;
        private float recoverUntil;
        private float lastScream = -100f;
        private float lastTeleport = -100f;
        private float lastCharge = -100f;
        private bool actionDone;
        private Vector3 chargeDirection;
        private float chargeTravelled;
        private float chargeEndedAt = -1f;
        private float riteEndsAt;
        private bool checkedSave;
        private Vector3 homePosition;
        private Quaternion homeRotation;

        public BossData Data => data;
        public BossArena Arena => arena;
        private Health health;
        public override Health Health => health;
        public WidowState State => (WidowState)netState.Value;
        public override int Phase => netPhase.Value;
        /// <summary>Quando o estado atual começou (em todos os PCs; usado pelo visual).</summary>
        public float StateChangedAt { get; private set; }
        public override bool IsLaid => State == WidowState.Laid;
        public override bool IsEngaged => State != WidowState.Dormant && State != WidowState.Laid;
        public override bool ShowHealthBar => IsEngaged && State != WidowState.Rite;
        public override string DisplayName => data != null ? data.displayName : name;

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
            Interactables.Register(this);
            if (arena == null) arena = FindAnyObjectByType<BossArena>();

            if (data == null)
            {
                Debug.LogError($"[Chefe] {name} está sem BossData.");
                return;
            }
            if (!IsServer) return;

            homePosition = transform.position;
            homeRotation = transform.rotation;
            Health.DamagedServer += OnDamagedServer;
            Health.DiedServer += OnDiedServer;
            GameEvents.OnPlayerSpawned += OnPartyChanged;
            GameEvents.OnPlayerDespawned += OnPartyChanged;
            ApplyPartyScaling(true);
        }

        public override void OnNetworkDespawn()
        {
            UnregisterBoss();
            netState.OnValueChanged -= OnStateChanged;
            Interactables.Unregister(this);
            if (!IsServer) return;
            Health.DamagedServer -= OnDamagedServer;
            Health.DiedServer -= OnDiedServer;
            GameEvents.OnPlayerSpawned -= OnPartyChanged;
            GameEvents.OnPlayerDespawned -= OnPartyChanged;
        }

        private void OnStateChanged(byte previous, byte current)
        {
            StateChangedAt = Time.time;
            ApplyColliders();
        }

        /// <summary>Sepultada não bloqueia caminho nem leva golpe.</summary>
        private void ApplyColliders()
        {
            bool solid = State != WidowState.Laid;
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
                case WidowState.Dormant: TickDormant(); break;
                case WidowState.Waking:
                    if (stateTime >= data.wakeDuration) EndAction(0.3f);
                    break;
                case WidowState.Idle: TickIdle(dt); break;
                case WidowState.Approach: TickApproach(dt); break;
                case WidowState.Sweep: TickSweep(dt); break;
                case WidowState.Scream: TickScream(); break;
                case WidowState.Teleport: TickTeleport(); break;
                case WidowState.Charge: TickCharge(dt); break;
                case WidowState.PhaseShift: TickPhaseShift(); break;
                case WidowState.Rite:
                    if (Time.time >= riteEndsAt) Lay();
                    break;
            }
        }

        /// <summary>Se a âncora já foi sepultada num jogo anterior, ela continua sepultada.</summary>
        private void CheckSave()
        {
            var checkpoint = CheckpointManager.Instance;
            if (checkpoint == null || !checkpoint.IsSpawned)
            {
                if (Time.timeSinceLevelLoad > 2f) checkedSave = true; // cena sem save
                return;
            }
            if (checkpoint.Save == null) return;

            checkedSave = true;
            if (checkpoint.Save.HasFlag(data.defeatFlag)) ChangeState(WidowState.Laid);
        }

        private void ChangeState(WidowState next)
        {
            netState.Value = (byte)next;
            StateChangedAt = Time.time;
            stateTime = 0f;
            actionDone = false;
            hitTargets.Clear();
            chargeEndedAt = -1f;
            chargeTravelled = 0f;
        }

        /// <summary>Terminou um ataque: pausa e decide o próximo.</summary>
        private void EndAction(float? pause = null)
        {
            Vector2 range = Phase >= 2 ? data.phaseTwoRecoverTime : data.recoverTime;
            recoverUntil = Time.time + (pause ?? Random.Range(range.x, range.y));
            ChangeState(WidowState.Idle);
        }

        // ---------------------------------------------------------------- estados

        private void TickDormant()
        {
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null || !IsValidTarget(player.transform)) continue;
                if (arena == null || arena.Contains(player.transform.position, 0.8f))
                {
                    Wake();
                    return;
                }
            }
        }

        /// <summary>Alguém entrou no quarto: a luta começa e quem ficou de fora é puxado para dentro.</summary>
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

            ChangeState(WidowState.Waking);
            NoticeRpc(DisplayName.ToUpperInvariant(), "A âncora desperta");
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
            bool screamReady = Time.time - lastScream >= data.screamCooldown;

            if (Phase >= 2)
            {
                bool chargeReady = Time.time - lastCharge >= data.chargeCooldown;
                bool teleportReady = Time.time - lastTeleport >= data.teleportCooldown;

                if (chargeReady && distance >= data.chargeMinDistance && Random.value < 0.6f) ChangeState(WidowState.Charge);
                else if (teleportReady && Random.value < 0.4f) ChangeState(WidowState.Teleport);
                else if (screamReady && Random.value < 0.2f) ChangeState(WidowState.Scream);
                else if (distance <= data.sweepRange) ChangeState(WidowState.Sweep);
                else ChangeState(WidowState.Approach);
                return;
            }

            if (screamReady && Random.value < 0.3f) ChangeState(WidowState.Scream);
            else if (distance <= data.sweepRange) ChangeState(WidowState.Sweep);
            else ChangeState(WidowState.Approach);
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

            if (PlanarDistanceTo(target.position) <= data.sweepRange) ChangeState(WidowState.Sweep);
            else if (stateTime >= data.approachTimeout) EndAction(0f);
        }

        public float SweepWindup => Phase >= 2 ? data.phaseTwoSweepWindup : data.sweepWindup;

        private void TickSweep(float dt)
        {
            float windup = SweepWindup;
            if (stateTime < windup * 0.7f && IsValidTarget(target)) FaceTowards(target.position, data.turnSpeed, dt);

            if (!actionDone && stateTime >= windup)
            {
                actionDone = true;
                ArcHit(data.sweepReach, data.sweepArc, data.sweepDamage, data.sweepKnockback, true);
            }

            if (stateTime >= windup + data.sweepActive + data.sweepRecovery) EndAction();
        }

        private void TickScream()
        {
            if (!actionDone && stateTime >= data.screamWindup)
            {
                actionDone = true;
                lastScream = Time.time;
                ScreamRpc(data.candlesOutDuration);
                ArcHit(data.screamRadius, 360f, data.screamDamage, data.screamKnockback, false);
            }

            if (stateTime >= data.screamWindup + data.screamRecovery) EndAction();
        }

        private void TickTeleport()
        {
            // Some (invulnerável), reaparece atrás do alvo e emenda um golpe amplo.
            if (!actionDone && stateTime >= data.teleportVanish)
            {
                actionDone = true;
                if (!IsValidTarget(target)) target = FindTarget();
                if (target != null)
                {
                    Vector3 behind = target.position - target.forward * data.teleportBehindDistance;
                    behind = arena != null ? arena.Clamp(behind, wallMargin) : behind;
                    behind.y = transform.position.y;
                    Vector3 look = target.position - behind;
                    look.y = 0f;
                    Warp(behind, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : transform.rotation);
                }
            }

            if (stateTime >= data.teleportVanish + data.teleportAppear)
            {
                lastTeleport = Time.time;
                ChangeState(WidowState.Sweep);
            }
        }

        private void TickCharge(float dt)
        {
            // Aviso: mira no alvo (até 75% do aviso, depois trava a direção).
            if (stateTime < data.chargeWindup)
            {
                if (stateTime < data.chargeWindup * 0.75f && IsValidTarget(target))
                    FaceTowards(target.position, data.turnSpeed * 1.5f, dt);
                chargeDirection = transform.forward;
                return;
            }

            if (chargeEndedAt < 0f)
            {
                float step = data.chargeSpeed * dt;
                Vector3 before = transform.position;
                MoveBy(chargeDirection * step);
                float moved = Vector3.Distance(before, transform.position);
                chargeTravelled += moved;
                ChargeHit();

                bool hitWall = moved < step * 0.3f;
                if (chargeTravelled >= data.chargeMaxDistance || hitWall)
                {
                    chargeEndedAt = stateTime;
                    if (hitWall) ImpactRpc(0.35f);
                }
                return;
            }

            if (stateTime >= chargeEndedAt + data.chargeRecovery)
            {
                lastCharge = Time.time;
                EndAction();
            }
        }

        private void TickPhaseShift()
        {
            if (!actionDone && stateTime >= data.phaseShiftDuration * 0.6f)
            {
                actionDone = true;
                Summon();
            }
            if (stateTime >= data.phaseShiftDuration) EndAction(0.4f);
        }

        // ================================================================ dano (host)

        public bool CanReceive(in DamageInfo info)
        {
            switch (State)
            {
                case WidowState.Idle:
                case WidowState.Approach:
                case WidowState.Sweep:
                case WidowState.Scream:
                case WidowState.Charge:
                    return true;
                case WidowState.Teleport:
                    return actionDone; // sumida não apanha; reaparecendo, sim
                default:
                    return false;
            }
        }

        private void OnDamagedServer(DamageInfo info)
        {
            if (Health.IsDead || Phase >= 2) return;
            if (Health.Normalized > data.phaseTwoAt) return;

            netPhase.Value = 2;
            ChangeState(WidowState.PhaseShift);
            ScreamRpc(data.candlesOutDuration);
            NoticeRpc(string.Empty, "\"Meus filhos... venham para a mamãe.\"");
        }

        private void OnDiedServer()
        {
            DespawnSummons();
            ChangeState(WidowState.Kneeling);
            NoticeRpc("A ÂNCORA CEDE", "Aproxime-se e inicie o rito");
        }

        // ================================================================ rito

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRange => riteRange;
        public float HoldTime => 0f;
        public string Prompt => "Iniciar o rito";

        public bool CanInteract(PlayerInteractor who, out string reason)
        {
            reason = null;
            return IsSpawned && State == WidowState.Kneeling && who.Life != null && !who.Life.IsDowned;
        }

        public void Interact(PlayerInteractor who) => who.RequestRite(this);

        /// <summary>Host: um jogador começou o rito.</summary>
        public void BeginRiteServer()
        {
            if (!IsServer || State != WidowState.Kneeling) return;
            int lines = (data.riteLines != null ? data.riteLines.Length : 0) + 1;
            float total = lines * data.secondsPerLine + 1.5f;
            riteEndsAt = Time.time + total;
            ChangeState(WidowState.Rite);
            RiteRpc();
        }

        /// <summary>Em todos os PCs: câmera perto, falas, a terra, a luz subindo.</summary>
        [Rpc(SendTo.Everyone)]
        private void RiteRpc() => StartCoroutine(RiteRoutine());

        private IEnumerator RiteRoutine()
        {
            PlayerInputReader.InputBlocked = true;
            IsoCamera.SetCinematic(transform.position, 0.55f);

            if (data.riteLines != null)
            {
                foreach (string line in data.riteLines)
                {
                    GameEvents.RaiseDialogue(DisplayName, line, data.secondsPerLine);
                    yield return new WaitForSeconds(data.secondsPerLine);
                }
            }

            GameEvents.RaiseDialogue(string.Empty, data.riteEnding, data.secondsPerLine);
            RisingSoul.Spawn(transform.position + Vector3.up * 1.2f);
            yield return new WaitForSeconds(data.secondsPerLine + 1f);

            IsoCamera.ClearCinematic();
            PlayerInputReader.InputBlocked = false;
        }

        private void Lay()
        {
            ChangeState(WidowState.Laid);
            if (CheckpointManager.Instance != null) CheckpointManager.Instance.SetFlag(data.defeatFlag);

            // Recompensa: todos de pé e cheios.
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null) continue;
                var life = player.GetComponent<PlayerLife>();
                if (life != null) life.RestoreServer(false, player.transform.position, player.transform.rotation);
            }

            NoticeRpc("ÂNCORA SEPULTADA", $"{DisplayName} descansa");
        }

        // ================================================================ reset (altar / todos caídos)

        /// <summary>Host: volta a dormir ao lado do berço, com vida cheia. Sepultada continua sepultada.</summary>
        public override void ResetServer()
        {
            if (!IsServer || data == null || State == WidowState.Laid || State == WidowState.Rite) return;
            DespawnSummons();
            netPhase.Value = 1;
            ApplyPartyScaling(true);
            target = null;
            lastScream = lastTeleport = lastCharge = -100f;
            Warp(homePosition, homeRotation);
            ChangeState(WidowState.Dormant);
            RelightRpc();
        }

        // ================================================================ invocação

        private void Summon()
        {
            if (data.summonPrefab == null || data.summonCount <= 0) return;
            var points = arena != null ? arena.SummonPoints : null;

            for (int i = 0; i < data.summonCount; i++)
            {
                Vector3 position;
                if (points != null && points.Length > 0 && points[i % points.Length] != null)
                    position = points[i % points.Length].position;
                else
                    position = transform.position + Quaternion.Euler(0f, i * 360f / data.summonCount, 0f) * Vector3.forward * 3f;

                var instance = Instantiate(data.summonPrefab, position, Quaternion.LookRotation(transform.position - position));
                var networkObject = instance.GetComponent<NetworkObject>();
                if (networkObject == null)
                {
                    Destroy(instance);
                    Debug.LogError("[Chefe] O prefab invocado precisa de NetworkObject.");
                    return;
                }
                networkObject.Spawn(true);
                summons.Add(networkObject);

                // Já nascem caçando.
                var brain = instance.GetComponent<EnemyBrain>();
                var victim = FindTarget();
                if (brain != null && victim != null) brain.Alert(victim);
            }
        }

        private void DespawnSummons()
        {
            foreach (var summon in summons)
                if (summon != null && summon.IsSpawned) summon.Despawn(true);
            summons.Clear();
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
            var health = candidate.GetComponent<Health>();
            if ((life != null && life.IsDowned) || (health != null && health.IsDead)) return false;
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
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), degreesPerSecond * dt);
        }

        private void MoveBy(Vector3 delta)
        {
            Vector3 next = transform.position + delta;
            if (arena != null) next = arena.Clamp(next, wallMargin);
            transform.position = next;
        }

        /// <summary>Teleporte pela rede: nos clientes ela some e reaparece, sem deslizar.</summary>
        private void Warp(Vector3 position, Quaternion rotation)
        {
            if (networkTransform != null && networkTransform.CanCommitToTransform)
                networkTransform.Teleport(position, rotation, transform.localScale);
            else
                transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Golpe em arco (ou em volta, com arc = 360). Cada alvo leva no máximo uma vez.</summary>
        private void ArcHit(float reach, float arc, float damage, float knockback, bool heavy)
        {
            Vector3 origin = transform.position;
            int count = Physics.OverlapSphereNonAlloc(origin + Vector3.up, reach, hitBuffer,
                Physics.AllLayers, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                var victim = hitBuffer[i].GetComponentInParent<IDamageable>();
                if (victim == null || ReferenceEquals(victim, Health) || victim.Team == Health.Team) continue;
                if (!hitTargets.Add(victim)) continue;

                Vector3 toVictim = victim.transform.position - origin;
                toVictim.y = 0f;
                if (arc < 360f && toVictim.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, toVictim) > arc * 0.5f) continue;

                Hit(victim, toVictim, damage, knockback, heavy);
            }
        }

        private void ChargeHit()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, data.chargeWidth, hitBuffer,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var victim = hitBuffer[i].GetComponentInParent<IDamageable>();
                if (victim == null || ReferenceEquals(victim, Health) || victim.Team == Health.Team) continue;
                if (!hitTargets.Add(victim)) continue;
                Hit(victim, victim.transform.position - transform.position, data.chargeDamage, data.chargeKnockback, true);
            }
        }

        private void Hit(IDamageable victim, Vector3 direction, float damage, float knockback, bool heavy)
        {
            direction.y = 0f;
            victim.ApplyDamage(new DamageInfo
            {
                Amount = damage,
                Direction = direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward,
                Knockback = knockback,
                Heavy = heavy,
                SourceTeam = Health.Team,
                SourceObjectId = NetworkObjectId,
            });
        }

        private void OnPartyChanged(PlayerAppearance player)
        {
            if (State != WidowState.Laid) ApplyPartyScaling(false);
        }

        private void ApplyPartyScaling(bool refill)
        {
            int players = 0;
            foreach (var p in PlayerAppearance.All)
                if (p != null) players++;
            float multiplier = players >= 2 ? data.coopHealthMultiplier : 1f;
            Health.SetMax(data.maxHealth * multiplier, refill);
        }

        // ================================================================ efeitos em todos os PCs

        [Rpc(SendTo.Everyone)]
        private void ScreamRpc(float candlesOut)
        {
            if (arena != null) arena.Extinguish(candlesOut);
            IsoCamera.Shake(0.35f, 0.6f);
        }

        [Rpc(SendTo.Everyone)]
        private void ImpactRpc(float strength) => IsoCamera.Shake(strength, 0.25f);

        [Rpc(SendTo.Everyone)]
        private void RelightRpc()
        {
            if (arena != null) arena.Relight();
        }

        [Rpc(SendTo.Everyone)]
        private void NoticeRpc(string title, string subtitle) => GameEvents.RaiseNotice(title, subtitle);
    }
}
