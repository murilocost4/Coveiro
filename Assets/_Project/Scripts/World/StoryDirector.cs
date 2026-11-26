using System.Collections;
using OCoveiro.AI;
using OCoveiro.Core;
using OCoveiro.Network;
using OCoveiro.Player;
using OCoveiro.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OCoveiro.World
{
    public enum StoryAction : byte
    {
        Talk = 1,      // falar com o Guardião
        Choose = 2,    // escolher um upgrade (arg = 0 ou 1)
        Travel = 3,    // atravessar um portão para outra cena (arg = id do portão)
        RingBell = 4,  // tocar o sino (final)
    }

    /// <summary>
    /// A história em rede. Autoridade: o HOST. Fica no mesmo objeto do CheckpointManager.
    /// - Diálogos: o host decide as falas e manda para os dois PCs (legenda igual para ambos).
    /// - Escolha de upgrade: aparece para os dois; vale a de quem escolher primeiro (progresso da dupla).
    /// - Troca de cena: o host carrega a cena nova e o Netcode leva o convidado junto.
    /// - Final: tocar o sino, a Lia, as almas subindo e os créditos.
    /// </summary>
    public class StoryDirector : NetworkBehaviour
    {
        [SerializeField] private float secondsPerLine = 3.6f;

        private string[] choiceFlags;
        private string choiceDoneFlag;
        private string[] choiceTitles;
        private string[] choiceDescriptions;
        private float busyUntil;
        private bool ending;

        public static StoryDirector Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake() => Instance = this;

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn() => Instance = this;

        // ================================================================ pedidos (host)

        /// <summary>Host: pedido vindo do PlayerInteractor de um jogador (já conferido o remetente).</summary>
        public void HandleServer(StoryAction action, int arg, PlayerInteractor who)
        {
            if (!IsServer || who == null || ending) return;
            switch (action)
            {
                case StoryAction.Talk:
                    if (Time.time < busyUntil) return;
                    var guardian = BellGuardian.Instance;
                    if (guardian != null && Near(who, guardian.InteractionPoint, guardian.InteractionRange)) guardian.SpeakServer(this);
                    break;
                case StoryAction.Choose:
                    ChooseServer(arg);
                    break;
                case StoryAction.Travel:
                    TravelServer(arg, who);
                    break;
                case StoryAction.RingBell:
                    var rope = BellRope.Instance;
                    if (rope != null && rope.IsReady && Near(who, rope.InteractionPoint, rope.InteractionRange)) StartEndingServer();
                    break;
            }
        }

        private static bool Near(PlayerInteractor who, Vector3 point, float range)
        {
            if (who.Life != null && who.Life.IsDowned) return false;
            Vector3 offset = point - who.transform.position;
            offset.y = 0f;
            return offset.magnitude <= range + 1.5f; // folga: o host vê a posição um pouco atrasada
        }

        // ================================================================ diálogo

        /// <summary>
        /// Host: toca falas nos dois PCs. Uma fala pode trocar de personagem com "Nome|texto".
        /// Retorna quanto tempo vai durar.
        /// </summary>
        public float SayServer(string speaker, string[] lines, bool cinematic = false, Vector3 focus = default)
        {
            if (!IsServer || lines == null || lines.Length == 0) return 0f;
            float duration = lines.Length * secondsPerLine;
            busyUntil = Time.time + duration;
            DialogueRpc(speaker, string.Join("\n", lines), secondsPerLine, cinematic, focus);
            return duration;
        }

        [Rpc(SendTo.Everyone)]
        private void DialogueRpc(string speaker, string joined, float perLine, bool cinematic, Vector3 focus)
        {
            StartCoroutine(DialogueRoutine(speaker, joined.Split('\n'), perLine, cinematic, focus));
        }

        private static IEnumerator DialogueRoutine(string speaker, string[] lines, float perLine, bool cinematic, Vector3 focus)
        {
            if (cinematic)
            {
                PlayerInputReader.InputBlocked = true;
                IsoCamera.SetCinematic(focus, 0.6f);
            }

            foreach (string raw in lines)
            {
                string who = speaker, text = raw;
                int bar = raw.IndexOf('|');
                if (bar >= 0)
                {
                    who = raw.Substring(0, bar);
                    text = raw.Substring(bar + 1);
                }
                GameEvents.RaiseDialogue(who, text, perLine);
                yield return new WaitForSeconds(perLine);
            }

            if (cinematic)
            {
                IsoCamera.ClearCinematic();
                PlayerInputReader.InputBlocked = false;
            }
        }

        [Rpc(SendTo.Everyone)]
        private void NoticeRpc(string title, string subtitle) => GameEvents.RaiseNotice(title, subtitle);

        // ================================================================ escolha de upgrade

        /// <summary>Host: oferece duas opções (depois de `delay` segundos, para a fala terminar).</summary>
        public void OfferChoiceServer(string title, string[] labels, string[] descriptions, string[] flags, string doneFlag, float delay)
        {
            if (!IsServer) return;
            choiceFlags = flags;
            choiceDoneFlag = doneFlag;
            choiceTitles = labels;
            choiceDescriptions = descriptions;
            ChoiceRpc(title, labels[0], descriptions[0], labels[1], descriptions[1], delay);
        }

        [Rpc(SendTo.Everyone)]
        private void ChoiceRpc(string title, string labelA, string descA, string labelB, string descB, float delay)
        {
            StartCoroutine(ShowChoiceLater(title, new[] { labelA, labelB }, new[] { descA, descB }, delay));
        }

        private static IEnumerator ShowChoiceLater(string title, string[] labels, string[] descriptions, float delay)
        {
            yield return new WaitForSeconds(delay);
            GameHUD.ShowChoice(title, labels, descriptions, pick =>
            {
                var local = LocalInteractor();
                if (local != null) local.RequestStory(StoryAction.Choose, pick);
            });
        }

        private void ChooseServer(int option)
        {
            if (choiceFlags == null || option < 0 || option >= choiceFlags.Length) return;
            var checkpoint = CheckpointManager.Instance;
            if (checkpoint == null || checkpoint.HasFlag(choiceDoneFlag)) return;

            checkpoint.SetFlag(choiceFlags[option]);
            checkpoint.SetFlag(choiceDoneFlag);
            string title = choiceTitles[option], description = choiceDescriptions[option];
            choiceFlags = null;

            // Frasco extra / lanterna maior valem na hora.
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null) continue;
                var life = player.GetComponent<PlayerLife>();
                if (life != null) life.RestoreServer(false, player.transform.position, player.transform.rotation);
            }

            CloseChoiceRpc();
            NoticeRpc(title.ToUpperInvariant(), description);
        }

        [Rpc(SendTo.Everyone)]
        private void CloseChoiceRpc() => GameHUD.HideChoice();

        private static PlayerInteractor LocalInteractor()
        {
            foreach (var player in PlayerAppearance.All)
                if (player != null && player.IsOwner) return player.GetComponent<PlayerInteractor>();
            return null;
        }

        // ================================================================ troca de cena

        private void TravelServer(int gateId, PlayerInteractor who)
        {
            var gate = SceneGate.Find(gateId);
            if (gate == null || !gate.IsOpen || BossBase.Engaged != null) return;
            if (!Near(who, gate.InteractionPoint, gate.InteractionRange)) return;

            var sceneManager = NetworkManager.SceneManager;
            if (sceneManager == null)
            {
                Debug.LogError("[História] O NetworkManager está com 'Enable Scene Management' desligado.");
                return;
            }

            SceneGate.MarkDeparture(SceneManager.GetActiveScene().name);
            var status = sceneManager.LoadScene(gate.TargetScene, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
                Debug.LogError($"[História] Não foi possível carregar '{gate.TargetScene}': {status}. Ela está na lista da build?");
        }

        // ================================================================ final

        private void StartEndingServer()
        {
            if (ending) return;
            ending = true;
            if (CheckpointManager.Instance != null) CheckpointManager.Instance.SetFlag(Progress.Ending);
            var rope = BellRope.Instance;
            EndingRpc(rope != null ? rope.InteractionPoint : Vector3.zero);
        }

        [Rpc(SendTo.Everyone)]
        private void EndingRpc(Vector3 bellPoint)
        {
            ending = true;
            StartCoroutine(EndingRoutine(bellPoint));
        }

        private IEnumerator EndingRoutine(Vector3 bellPoint)
        {
            PlayerInputReader.InputBlocked = true;
            IsoCamera.SetCinematic(bellPoint, 0.55f);

            string[] lines =
            {
                "Lia|Pai?",
                "Lia|Você ficou segurando o sino esse tempo todo...",
                "Lia|Tá tudo bem. Pode me deixar ir.",
                "|O Coveiro segura a corda. Desta vez, puxa.",
            };
            foreach (string raw in lines)
            {
                int bar = raw.IndexOf('|');
                GameEvents.RaiseDialogue(raw.Substring(0, bar), raw.Substring(bar + 1), secondsPerLine);
                yield return new WaitForSeconds(secondsPerLine);
            }

            // O sino soa: três badaladas e as almas de Vaelmor sobem.
            for (int toll = 0; toll < 3; toll++)
            {
                Sfx.Play2D("bell_toll", 1f);
                IsoCamera.Shake(0.25f, 0.8f);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 offset = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.5f, 9f);
                    RisingSoul.Spawn(bellPoint + offset + Vector3.up * 0.5f);
                }
                if (toll == 0) GameEvents.RaiseNotice("O SINO DA VIGÍLIA SOA", "Os mortos de Vaelmor, enfim, partem");
                yield return new WaitForSeconds(3.2f);
            }

            yield return new WaitForSeconds(2f);
            float creditsTime = GameHUD.ShowCredits(Credits);
            yield return new WaitForSeconds(creditsTime);

            IsoCamera.ClearCinematic();
            PlayerInputReader.InputBlocked = false;
            if (ConnectionManager.Instance != null) ConnectionManager.Instance.Leave(); // volta ao menu
        }

        private static readonly string[] Credits =
        {
            "<size=72><b>O COVEIRO</b></size>",
            "",
            "Um jogo de Murilo Costa e Paulo Ricardo",
            "Engenharia de Software — Univates",
            "",
            "<b>Desenvolvimento, design e rede</b>",
            "Murilo Costa",
            "Paulo Ricardo",
            "",
            "<b>Arte 3D e animações</b>",
            "KayKit — Kay Lousberg (CC0)",
            "",
            "<b>Feito com</b>",
            "Unity 6 · URP · Netcode for GameObjects · Multiplayer Services",
            "Desenvolvido com apoio do Claude (Anthropic)",
            "",
            "<b>Sons e música</b>",
            "Sintetizados por código para este jogo",
            "",
            "",
            "<i>Para quem ainda segura o sino.</i>",
            "",
            "Obrigado por jogar.",
        };
    }
}
