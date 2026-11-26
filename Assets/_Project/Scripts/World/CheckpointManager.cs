using System.Collections.Generic;
using OCoveiro.AI;
using OCoveiro.Core;
using OCoveiro.Player;
using Unity.Netcode;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>
    /// O "juiz" da vigília. Autoridade: o HOST.
    /// - Guarda qual é o altar ativo (sincronizado para os dois verem a chama acesa).
    /// - Descansar no altar: restaura os jogadores, devolve os inimigos aos postos e salva.
    /// - Todos caídos: depois de alguns segundos, todos despertam no altar ativo e os inimigos voltam.
    /// - Carrega o save ao abrir a partida e coloca os jogadores no último altar.
    /// Fica num objeto da cena com NetworkObject (criado pelo menu O Coveiro → 8).
    /// </summary>
    public class CheckpointManager : NetworkBehaviour
    {
        [SerializeField] private float wipeDelay = 3.5f;
        [SerializeField] private float restCooldown = 1.5f;

        private readonly NetworkVariable<int> activeAltarId = new NetworkVariable<int>(-1);
        /// <summary>Progresso da dupla (âncoras, upgrades...) em bits, para os dois PCs saberem. Ver Progress.</summary>
        private readonly NetworkVariable<int> progressMask = new NetworkVariable<int>(0);

        private SaveData save;
        private float wipeAt = -1f;
        private float lastRest = -100f;

        public static CheckpointManager Instance { get; private set; }

        public int ActiveAltarId => activeAltarId.Value;
        public VigilAltar ActiveAltar => VigilAltar.Find(activeAltarId.Value);
        /// <summary>Host: progresso carregado (para outros sistemas marcarem flags, ex.: âncora sepultada).</summary>
        public SaveData Save => save;
        public int ProgressMask => progressMask.Value;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake() => Instance = this;

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (!IsServer) return;

            save = SaveSystem.Load();
            progressMask.Value = Progress.ToMask(save);
            var altar = VigilAltar.Find(save.altarId) ?? VigilAltar.StartAltar;
            activeAltarId.Value = altar != null ? altar.Id : -1;

            GameEvents.OnPlayerSpawned += OnPlayerSpawned;
            foreach (var player in PlayerAppearance.All) OnPlayerSpawned(player); // quem já nasceu
            SceneGate.ClearArrival(); // quem entrar depois nasce no altar
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer) return;
            GameEvents.OnPlayerSpawned -= OnPlayerSpawned;
            PersistPlayTime();
        }

        private void OnApplicationQuit()
        {
            if (IsServer) PersistPlayTime();
        }

        /// <summary>Só grava o tempo de jogo se já existir um progresso (descansou ou avançou na história).</summary>
        private void PersistPlayTime()
        {
            if (save != null && (save.altarId >= 0 || save.flags.Count > 0)) SaveSystem.Save(save);
        }

        /// <summary>Host: quem entra na partida nasce na frente do altar ativo.</summary>
        private void OnPlayerSpawned(PlayerAppearance player)
        {
            if (!IsServer || player == null) return;
            var life = player.GetComponent<PlayerLife>();
            if (life == null) return;

            // Chegou de outra cena: aparece no portão que leva de volta para lá.
            var gate = SceneGate.ArrivalGate;
            if (gate != null)
            {
                life.PlaceAtServer(gate.ArrivalPoint(SlotOf(player)), gate.ArrivalRotation);
                return;
            }

            var altar = ActiveAltar;
            if (altar != null) life.PlaceAtServer(altar.SpawnPoint(SlotOf(player)), altar.SpawnRotation);
        }

        private static int SlotOf(PlayerAppearance player) => player.IsCoveiro ? 0 : 1;

        // ================================================================ loop do host

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;
            if (save != null) save.playSeconds += Time.unscaledDeltaTime;

            if (wipeAt < 0f)
            {
                if (EveryoneDowned(out int count))
                {
                    wipeAt = Time.time + wipeDelay;
                    NoticeRpc(count > 1 ? "A VIGÍLIA FALHOU" : "VOCÊ CAIU", "Os mortos não partem...");
                }
            }
            else if (Time.time >= wipeAt)
            {
                wipeAt = -1f;
                Awaken();
            }
        }

        private static bool EveryoneDowned(out int count)
        {
            count = 0;
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null) continue;
                count++;
                var life = player.GetComponent<PlayerLife>();
                if (life == null || !life.IsDowned) return false;
            }
            return count > 0;
        }

        /// <summary>Todos caíram: despertam no altar ativo e o mundo volta ao que era.</summary>
        private void Awaken()
        {
            var altar = ActiveAltar;
            RestorePlayers(altar, teleport: true);
            ResetEnemies();
            NoticeRpc("DESPERTAR", altar != null ? altar.DisplayName : "A vigília continua");
        }

        // ================================================================ descansar

        /// <summary>Host: pedido de descanso vindo do PlayerInteractor de um jogador.</summary>
        public void TryRest(int altarId, PlayerInteractor who)
        {
            if (!IsServer || who == null) return;
            if (wipeAt >= 0f || Time.time - lastRest < restCooldown) return;
            if (BossBase.Engaged != null) return; // não se descansa no meio da luta
            if (who.Life != null && who.Life.IsDowned) return;

            var altar = VigilAltar.Find(altarId);
            if (altar == null) return;

            Vector3 offset = altar.transform.position - who.transform.position;
            offset.y = 0f;
            if (offset.magnitude > altar.InteractionRange + 1.5f) return; // longe demais (ou trapaça)
            if (altar.EnemiesNearby()) return;

            lastRest = Time.time;
            activeAltarId.Value = altar.Id;
            RestorePlayers(altar, teleport: false);
            ResetEnemies();

            save.altarId = altar.Id;
            save.altarName = altar.DisplayName;
            SaveSystem.Save(save);

            RestedRpc(altar.Id, altar.DisplayName);
        }

        /// <summary>Host: marca um marco do progresso e salva (ex.: "ancora_viuva" ao sepultar a Viúva).</summary>
        public void SetFlag(string flag)
        {
            if (!IsServer || save == null) return;
            save.SetFlag(flag);
            progressMask.Value = Progress.ToMask(save);
            SaveSystem.Save(save);
        }

        /// <summary>Em qualquer PC: a dupla já tem este marco? (âncoras, upgrades, intro...)</summary>
        public bool HasFlag(string flag) => Progress.InMask(progressMask.Value, flag);

        private static void RestorePlayers(VigilAltar altar, bool teleport)
        {
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null) continue;
                var life = player.GetComponent<PlayerLife>();
                if (life == null) continue;

                bool move = teleport && altar != null;
                Vector3 position = move ? altar.SpawnPoint(SlotOf(player)) : player.transform.position;
                Quaternion rotation = move ? altar.SpawnRotation : player.transform.rotation;
                life.RestoreServer(move, position, rotation);
            }
        }

        private static void ResetEnemies()
        {
            // Chefes primeiro: somem com os "filhos" invocados antes de resetar os inimigos comuns.
            foreach (var boss in new List<BossBase>(BossBase.All))
                if (boss != null && boss.IsSpawned) boss.ResetServer();

            var enemies = new List<EnemyBrain>(EnemyBrain.All);
            foreach (var enemy in enemies)
                if (enemy != null && enemy.IsSpawned) enemy.ResetToSpawn();
        }

        // ================================================================ avisos

        [Rpc(SendTo.Everyone)]
        private void NoticeRpc(string title, string subtitle) => GameEvents.RaiseNotice(title, subtitle);

        [Rpc(SendTo.Everyone)]
        private void RestedRpc(int altarId, string altarName)
        {
            GameEvents.RaiseAltarRest(altarId);
            GameEvents.RaiseNotice("VIGÍLIA RENOVADA", altarName);
        }
    }
}
