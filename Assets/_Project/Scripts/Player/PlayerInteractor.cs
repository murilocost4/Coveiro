using OCoveiro.AI;
using OCoveiro.Core;
using OCoveiro.Data;
using OCoveiro.World;
using Unity.Netcode;
using UnityEngine;

namespace OCoveiro.Player
{
    /// <summary>
    /// Escolhe o interagível mais próximo (altar, parceiro caído...) e trata o botão de interagir.
    /// A escolha e o "segurar" rodam no DONO (resposta imediata); o efeito no mundo é pedido ao HOST
    /// por RPC, e o host confere tudo de novo (distância, estado) antes de aplicar.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerInteractor : NetworkBehaviour
    {
        private const string InteractAnimation = "Interact";

        [SerializeField] private PlayerStatsData stats;

        private PlayerInputReader input;
        private PlayerCombat combat;
        private CharacterAnimator anim;
        private float holdTimer;
        private bool waitRelease;

        public PlayerAppearance Appearance { get; private set; }
        public PlayerLife Life { get; private set; }

        /// <summary>O que está ao alcance agora (só no dono). Null = nada.</summary>
        public IInteractable Current { get; private set; }
        /// <summary>Por que não dá para interagir (ex.: "Inimigos por perto"). Null = liberado.</summary>
        public string BlockedReason { get; private set; }
        /// <summary>0..1 enquanto segura o botão numa interação demorada.</summary>
        public float HoldProgress => Current != null && Current.HoldTime > 0f ? Mathf.Clamp01(holdTimer / Current.HoldTime) : 0f;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            combat = GetComponent<PlayerCombat>();
            anim = GetComponent<CharacterAnimator>();
            Appearance = GetComponent<PlayerAppearance>();
            Life = GetComponent<PlayerLife>();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            bool busy = (Life != null && Life.IsDowned) || (combat != null && combat.State != PlayerState.Free);
            IInteractable best = null;
            string reason = null;
            if (!busy) best = FindBest(out reason);

            if (!ReferenceEquals(best, Current)) holdTimer = 0f;
            Current = best;
            BlockedReason = reason;

            if (!input.InteractHeld) waitRelease = false;
            if (Current == null || BlockedReason != null)
            {
                holdTimer = 0f;
                return;
            }

            if (Current.HoldTime <= 0f)
            {
                if (input.InteractPressed) Perform();
                return;
            }

            // Interação demorada: segurar parado. Andar ou soltar cancela.
            bool holding = input.InteractHeld && !waitRelease && input.Move.sqrMagnitude < 0.04f;
            if (!holding)
            {
                holdTimer = 0f;
                return;
            }

            if (holdTimer <= 0f) PlayInteractAnimation();
            holdTimer += Time.deltaTime;
            if (holdTimer >= Current.HoldTime)
            {
                holdTimer = 0f;
                waitRelease = true;
                Perform();
            }
        }

        private void Perform()
        {
            if (Current.HoldTime <= 0f) PlayInteractAnimation();
            Current.Interact(this);
        }

        /// <summary>O mais perto ao alcance; um liberado ganha de um bloqueado.</summary>
        private IInteractable FindBest(out string reason)
        {
            IInteractable best = null;
            reason = null;
            float distance = float.MaxValue;
            bool bestAllowed = false;

            foreach (var item in Interactables.All)
            {
                if (item == null) continue;
                if (item is Object unityObject && unityObject == null) continue; // destruído

                Vector3 offset = item.InteractionPoint - transform.position;
                offset.y = 0f;
                float d = offset.magnitude;
                if (d > item.InteractionRange) continue;

                bool allowed = item.CanInteract(this, out string why);
                if (!allowed && string.IsNullOrEmpty(why)) continue;

                bool better = (allowed && !bestAllowed) || (allowed == bestAllowed && d < distance);
                if (!better) continue;

                best = item;
                distance = d;
                bestAllowed = allowed;
                reason = allowed ? null : why;
            }

            return best;
        }

        private void PlayInteractAnimation()
        {
            if (anim != null && anim.HasAnimator) anim.Play(InteractAnimation, 0.1f);
            InteractAnimationRpc();
        }

        // ================================================================ pedidos ao host

        /// <summary>Pede ao host para descansar no altar.</summary>
        public void RequestRest(int altarId) => RestRpc(altarId);

        /// <summary>Pede ao host para reanimar o jogador caído.</summary>
        public void RequestRevive(PlayerLife target) => ReviveRpc(target.NetworkObjectId);

        /// <summary>Pede ao host uma ação da história (falar, escolher, viajar, tocar o sino).</summary>
        public void RequestStory(StoryAction action, int arg) => StoryRpc((byte)action, arg);

        [Rpc(SendTo.Server)]
        private void StoryRpc(byte action, int arg, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (StoryDirector.Instance != null) StoryDirector.Instance.HandleServer((StoryAction)action, arg, this);
        }

        /// <summary>Pede ao host para começar o rito do chefe ajoelhado.</summary>
        public void RequestRite(WidowBoss boss) => RiteRpc(boss.NetworkObjectId);

        [Rpc(SendTo.Server)]
        private void RiteRpc(ulong bossId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (Life != null && Life.IsDowned) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(bossId, out var bossObject)) return;
            if (!bossObject.TryGetComponent(out WidowBoss boss)) return;

            Vector3 offset = boss.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude > boss.InteractionRange + 1.5f) return;
            boss.BeginRiteServer();
        }

        [Rpc(SendTo.Server)]
        private void RestRpc(int altarId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (CheckpointManager.Instance != null) CheckpointManager.Instance.TryRest(altarId, this);
        }

        [Rpc(SendTo.Server)]
        private void ReviveRpc(ulong targetId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (Life != null && Life.IsDowned) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out var targetObject)) return;
            if (!targetObject.TryGetComponent(out PlayerLife target) || target == Life || !target.IsDowned) return;

            // Tolerância extra: a posição que o host vê está um pouco atrasada.
            float range = (stats != null ? stats.reviveRange : 1.8f) + 1.5f;
            Vector3 offset = target.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude > range) return;

            target.ReviveServer(Appearance != null ? Appearance.DisplayName : "Parceiro");
        }

        [Rpc(SendTo.NotOwner)]
        private void InteractAnimationRpc()
        {
            if (anim != null && anim.HasAnimator) anim.Play(InteractAnimation, 0.1f);
        }
    }
}
