using System.Collections.Generic;
using OCoveiro.Combat;
using OCoveiro.Core;
using OCoveiro.Data;
using Unity.Netcode;
using UnityEngine;

namespace OCoveiro.Player
{
    /// <summary>
    /// Caído, reanimar e despertar no altar. Autoridade: o HOST.
    ///
    /// Regras (GDD):
    /// - Vida zerada = CAÍDO (não morre na hora). Inimigos ignoram quem está caído.
    /// - O parceiro reanima segurando o botão de interagir ao lado (o caído levanta com 40% da vida).
    /// - Todos caídos = a vigília falha: os dois despertam no último altar e os inimigos voltam
    ///   (quem decide isso é o CheckpointManager).
    ///
    /// O próprio jogador caído é um "interagível": é assim que o parceiro encontra quem reanimar.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerLife : NetworkBehaviour, IInteractable
    {
        [SerializeField] private PlayerStatsData stats;

        private readonly NetworkVariable<bool> downed = new NetworkVariable<bool>(false);

        private Health health;
        private CharacterAnimator anim;
        private PlayerAppearance appearance;
        private PlayerController mover;
        private PlayerCombat combat;
        private PlayerStamina stamina;
        private Lantern lantern;
        private readonly List<Transform> bodies = new List<Transform>();
        private float tilt;

        public bool IsDowned => downed.Value;
        /// <summary>Quando caiu (em todos os PCs; usado pelo HUD).</summary>
        public float DownedAt { get; private set; }
        public string DisplayName => appearance != null ? appearance.DisplayName : name;

        private bool Animated => anim != null && anim.HasAnimator;

        private void Awake()
        {
            health = GetComponent<Health>();
            anim = GetComponent<CharacterAnimator>();
            appearance = GetComponent<PlayerAppearance>();
            mover = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
            stamina = GetComponent<PlayerStamina>();
            lantern = GetComponent<Lantern>();

            // Os corpos de formas simples (Visual_Coveiro / Visual_Aprendiz) tombam por código.
            foreach (Transform child in transform)
                if (child.name.StartsWith("Visual_")) bodies.Add(child);
        }

        public override void OnNetworkSpawn()
        {
            downed.OnValueChanged += OnDownedChanged;
            if (IsServer) health.DiedServer += OnDiedServer;
            Interactables.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            downed.OnValueChanged -= OnDownedChanged;
            if (IsServer) health.DiedServer -= OnDiedServer;
            Interactables.Unregister(this);
        }

        /// <summary>Em todos os PCs: cai (animação de morte) ou levanta.</summary>
        private void OnDownedChanged(bool previous, bool current)
        {
            if (current) DownedAt = Time.time;
            if (current) Sfx.Play("downed", transform.position, 1f);
            else if (previous) Sfx.Play("revive", transform.position + Vector3.up, 0.8f);
            if (Animated) anim.Play(current ? ShovelVisual.Death : ShovelVisual.StandUp, 0.1f);
        }

        private void OnDiedServer() => downed.Value = true;

        // ================================================================ host

        /// <summary>Host: o parceiro terminou de reanimar.</summary>
        public void ReviveServer(string reviverName)
        {
            if (!IsServer || !downed.Value) return;
            health.SetFraction(stats != null ? stats.reviveHealthFraction : 0.4f);
            downed.Value = false;
            RevivedRpc(reviverName);
        }

        /// <summary>
        /// Host: vida e frascos cheios, de pé. O dono recarrega óleo e stamina
        /// e, se teleport = true, aparece no ponto indicado (altar).
        /// </summary>
        public void RestoreServer(bool teleport, Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;
            health.RestoreFull();
            if (combat != null) combat.RefillFlasks();
            downed.Value = false;
            OwnerRestoreRpc(teleport, position, rotation);
        }

        /// <summary>Host: só reposiciona o jogador (ex.: entrou na partida, nasce no altar ativo).</summary>
        public void PlaceAtServer(Vector3 position, Quaternion rotation)
        {
            if (IsServer) PlaceRpc(position, rotation);
        }

        [Rpc(SendTo.Owner)]
        private void OwnerRestoreRpc(bool teleport, Vector3 position, Quaternion rotation)
        {
            if (lantern != null) lantern.Refill(float.MaxValue);
            if (stamina != null) stamina.RefillFull();
            if (teleport) Place(position, rotation);
        }

        [Rpc(SendTo.Owner)]
        private void PlaceRpc(Vector3 position, Quaternion rotation) => Place(position, rotation);

        private void Place(Vector3 position, Quaternion rotation)
        {
            if (mover != null) mover.Teleport(position, rotation);
            else transform.SetPositionAndRotation(position, rotation);
        }

        [Rpc(SendTo.Owner)]
        private void RevivedRpc(string reviverName)
        {
            GameEvents.RaiseNotice("DE PÉ", $"{reviverName} te reanimou");
        }

        // ================================================================ interagível (o parceiro reanima)

        public Vector3 InteractionPoint => transform.position;
        public float InteractionRange => stats != null ? stats.reviveRange : 1.8f;
        public float HoldTime => stats != null ? stats.reviveHoldTime : 2.5f;
        public string Prompt => $"Reanimar {DisplayName}";

        public bool CanInteract(PlayerInteractor who, out string reason)
        {
            reason = null;
            return IsSpawned && IsDowned && who.Life != this && who.Life != null && !who.Life.IsDowned;
        }

        public void Interact(PlayerInteractor who) => who.RequestRevive(this);

        // ================================================================ visual sem modelo

        private void Update()
        {
            if (!IsSpawned || Animated) return; // com modelo, quem tomba é a animação

            tilt = Mathf.MoveTowards(tilt, downed.Value ? 1f : 0f, Time.deltaTime * 4f);
            var rotation = Quaternion.Euler(tilt * 80f, 0f, 0f);
            foreach (var body in bodies) body.localRotation = rotation;
        }
    }
}
