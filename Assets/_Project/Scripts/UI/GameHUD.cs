using System.Collections.Generic;
using OCoveiro.AI;
using OCoveiro.Combat;
using OCoveiro.Core;
using OCoveiro.Player;
using OCoveiro.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OCoveiro.UI
{
    /// <summary>
    /// HUD definitivo (uGUI, montado por código). Substitui o DebugHUD provisório.
    /// - Canto inferior esquerdo: vida (com rastro do dano), stamina, óleo da lanterna e frascos.
    /// - Canto superior esquerdo: o parceiro (vida e se está caído).
    /// - Embaixo no centro: a ação disponível ("[E] Descansar no altar"), com barra ao segurar.
    /// - Centro: avisos grandes ("VIGÍLIA RENOVADA"), que chegam pelo GameEvents.OnNotice.
    /// - Caído: tela escurece em vermelho com a instrução do que fazer.
    /// - Sobre os inimigos feridos: barra de vida; "!" quando o Vigia grita.
    /// O HUD só LÊ o estado do jogo (padrão Observer): nenhuma regra de gameplay mora aqui.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        private static readonly Color HealthColor = new Color(0.74f, 0.15f, 0.13f);
        private static readonly Color StaminaColor = new Color(0.42f, 0.66f, 0.32f);
        private static readonly Color OilColor = new Color(0.95f, 0.62f, 0.2f);
        private static readonly Color OilLitColor = new Color(1f, 0.8f, 0.4f);
        private static readonly Color FlaskFull = new Color(0.85f, 0.32f, 0.22f);
        private static readonly Color FlaskEmpty = new Color(0.2f, 0.17f, 0.15f, 0.9f);

        private const float NoticeFadeIn = 0.25f;
        private const float NoticeHold = 2.4f;
        private const float NoticeFadeOut = 0.7f;
        private const int MaxFlaskIcons = 6;

        public static bool Exists { get; private set; }

        private GameObject root;

        // jogador
        private Text playerName;
        private Bar healthBar;
        private Bar staminaBar;
        private Bar oilBar;
        private readonly List<Image> flaskIcons = new List<Image>();

        // parceiro
        private GameObject partnerPanel;
        private Text partnerName;
        private Bar partnerBar;
        private Text partnerStatus;

        // interação
        private GameObject promptPanel;
        private Text promptText;
        private RectTransform promptHold;
        private GameObject promptHoldBack;

        // avisos e caído
        private CanvasGroup notice;
        private Text noticeTitle;
        private Text noticeSubtitle;
        private float noticeStart = -100f;
        private Image downedOverlay;
        private Text downedTitle;
        private Text downedHint;

        // chefe e falas
        private GameObject bossPanel;
        private Text bossName;
        private Bar bossBar;
        private CanvasGroup dialogue;
        private Text dialogueSpeaker;
        private Text dialogueLine;
        private float dialogueStart = -100f;
        private float dialogueDuration;

        // inimigos
        private RectTransform enemyLayer;
        private readonly List<EnemyMarker> markers = new List<EnemyMarker>();

        // objetivo e minimapa
        private Minimap minimap;
        private GameObject objectivePanel;
        private Text objectiveText;
        private string lastObjective;
        private float objectiveChangedAt;

        // controles
        private GameObject help;
        private float helpUntil;
        private bool wasInGame;

        private class EnemyMarker
        {
            public RectTransform Root;
            public Bar Bar;
            public Text Alert;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Exists = false;

        private static GameHUD instance;
        private bool cinemaMode;

        // escolha de upgrade e créditos
        private GameObject choicePanel;
        private Text choiceTitle;
        private readonly Text[] choiceLabels = new Text[2];
        private readonly Text[] choiceDescriptions = new Text[2];
        private System.Action<int> choiceCallback;
        private RectTransform creditsText;
        private CanvasGroup credits;
        private float creditsStart = -1f;
        private float creditsDuration;

        private void Awake()
        {
            instance = this;
            Exists = true;
            Build();
            GameEvents.OnNotice += ShowNotice;
            GameEvents.OnDialogue += ShowDialogue;
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            Exists = false;
            GameEvents.OnNotice -= ShowNotice;
            GameEvents.OnDialogue -= ShowDialogue;
        }

        private void ShowDialogue(string speaker, string line, float seconds)
        {
            dialogueSpeaker.text = string.IsNullOrEmpty(speaker) ? string.Empty : speaker.ToUpperInvariant();
            dialogueLine.text = line;
            dialogueLine.fontStyle = string.IsNullOrEmpty(speaker) ? FontStyle.Italic : FontStyle.Normal;
            dialogueStart = Time.unscaledTime;
            dialogueDuration = Mathf.Max(0.5f, seconds);
        }

        private void ShowNotice(string title, string subtitle)
        {
            noticeTitle.text = title;
            noticeSubtitle.text = subtitle;
            noticeStart = Time.unscaledTime;
        }

        // ================================================================ atualização

        private void Update()
        {
            FindPlayers(out var local, out var partner);
            bool inGame = local != null;
            // "Modo cinema" para gravar o trailer: U (ou F10) esconde e mostra o HUD.
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.uKey.wasPressedThisFrame || keyboard.f10Key.wasPressedThisFrame)) cinemaMode = !cinemaMode;
            root.SetActive(inGame && !cinemaMode);
            if (!inGame)
            {
                wasInGame = false;
                return;
            }

            if (!wasInGame)
            {
                wasInGame = true;
                helpUntil = Time.unscaledTime + 25f; // mostra os controles no começo
            }

            UpdateObjective(local, partner);
            UpdatePlayer(local);
            UpdatePartner(partner);
            UpdatePrompt(local);
            UpdateDowned(local, partner);
            UpdateNotice();
            UpdateBoss();
            UpdateDialogue();
            UpdateEnemies();
            UpdateChoice();
            UpdateCredits();

            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
                helpUntil = help.activeSelf ? 0f : float.MaxValue;
            help.SetActive(Time.unscaledTime < helpUntil);
        }

        // ================================================================ escolha de upgrade

        /// <summary>Mostra duas opções (mouse, ou teclas 1 e 2). O personagem fica parado enquanto isso.</summary>
        public static void ShowChoice(string title, string[] labels, string[] descriptions, System.Action<int> onPick)
        {
            if (instance == null) return;
            instance.choiceTitle.text = title.ToUpperInvariant();
            for (int i = 0; i < 2; i++)
            {
                instance.choiceLabels[i].text = labels[i];
                instance.choiceDescriptions[i].text = descriptions[i];
            }
            instance.choiceCallback = onPick;
            instance.choicePanel.SetActive(true);
            PlayerInputReader.InputBlocked = true;
        }

        public static void HideChoice()
        {
            if (instance == null || !instance.choicePanel.activeSelf) return;
            instance.choicePanel.SetActive(false);
            instance.choiceCallback = null;
            PlayerInputReader.InputBlocked = false;
        }

        private void Pick(int option)
        {
            var callback = choiceCallback;
            HideChoice();
            callback?.Invoke(option);
        }

        private void UpdateChoice()
        {
            if (!choicePanel.activeSelf || Keyboard.current == null) return;
            if (Keyboard.current.digit1Key.wasPressedThisFrame) Pick(0);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) Pick(1);
        }

        // ================================================================ créditos

        /// <summary>Créditos subindo numa tela preta. Retorna quanto tempo duram.</summary>
        public static float ShowCredits(string[] lines)
        {
            if (instance == null) return 0f;
            var text = instance.creditsText.GetComponent<Text>();
            text.text = string.Join("\n", lines);
            instance.creditsDuration = 8f + lines.Length * 1.1f;
            instance.creditsStart = Time.unscaledTime;
            instance.credits.gameObject.SetActive(true);
            return instance.creditsDuration;
        }

        private void UpdateCredits()
        {
            if (creditsStart < 0f) return;
            float t = (Time.unscaledTime - creditsStart) / creditsDuration;
            credits.alpha = Mathf.Clamp01(Mathf.Min(t * 6f, (1f - t) * 8f));
            float travel = creditsText.rect.height + 1200f;
            creditsText.anchoredPosition = new Vector2(0f, -600f + travel * Mathf.Clamp01(t * 1.05f));
            if (t >= 1f)
            {
                creditsStart = -1f;
                credits.gameObject.SetActive(false);
            }
        }

        private static void FindPlayers(out PlayerAppearance local, out PlayerAppearance partner)
        {
            local = null;
            partner = null;
            foreach (var player in PlayerAppearance.All)
            {
                if (player == null) continue;
                if (player.IsOwner) local = player;
                else partner = player;
            }
        }

        private void UpdatePlayer(PlayerAppearance local)
        {
            playerName.text = local.DisplayName.ToUpperInvariant();

            if (local.TryGetComponent(out Health health))
            {
                healthBar.Set(health.Normalized);
                healthBar.Label.text = $"{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Max)}";
            }

            if (local.TryGetComponent(out PlayerStamina stamina)) staminaBar.Set(stamina.Normalized);

            if (local.TryGetComponent(out Lantern lantern))
            {
                oilBar.Set(lantern.NormalizedOil);
                oilBar.FillImage.color = lantern.IsOn ? OilLitColor : OilColor;
                oilBar.Label.text = lantern.IsOn ? "lanterna acesa" : (lantern.Oil <= 0f ? "sem óleo" : string.Empty);
            }

            if (local.TryGetComponent(out PlayerCombat combat))
            {
                for (int i = 0; i < flaskIcons.Count; i++)
                {
                    flaskIcons[i].gameObject.SetActive(i < combat.MaxFlasks);
                    flaskIcons[i].color = i < combat.Flasks ? FlaskFull : FlaskEmpty;
                }
            }
        }

        /// <summary>O que fazer agora (canto superior direito) + o minimapa com o objetivo marcado.</summary>
        private void UpdateObjective(PlayerAppearance local, PlayerAppearance partner)
        {
            var objective = Objectives.Current();
            minimap.Tick(local, partner, objective);

            bool show = !string.IsNullOrEmpty(objective.Text);
            objectivePanel.SetActive(show);
            if (!show) return;

            if (objective.Text != lastObjective)
            {
                lastObjective = objective.Text;
                objectiveChangedAt = Time.unscaledTime;
                objectiveText.text = objective.Text;
            }
            // Objetivo novo pisca em laranja por um instante.
            float fresh = Mathf.Clamp01(1f - (Time.unscaledTime - objectiveChangedAt) / 2.5f);
            objectiveText.color = Color.Lerp(UiKit.Ink, UiKit.Ember, fresh * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)));
        }

        private void UpdatePartner(PlayerAppearance partner)
        {
            partnerPanel.SetActive(partner != null);
            if (partner == null) return;

            partnerName.text = partner.DisplayName.ToUpperInvariant();
            if (partner.TryGetComponent(out Health health)) partnerBar.Set(health.Normalized);

            bool downed = partner.TryGetComponent(out PlayerLife life) && life.IsDowned;
            partnerStatus.text = downed ? "CAÍDO — vá até lá e segure interagir" : string.Empty;
            partnerStatus.color = Color.Lerp(UiKit.Ember, UiKit.Blood, Mathf.PingPong(Time.unscaledTime * 2f, 1f));
        }

        private void UpdatePrompt(PlayerAppearance local)
        {
            var interactor = local.GetComponent<PlayerInteractor>();
            var current = interactor != null ? interactor.Current : null;
            promptPanel.SetActive(current != null);
            if (current == null) return;

            bool gamepad = local.TryGetComponent(out PlayerInputReader input) && input.LastDeviceWasGamepad;
            string key = gamepad ? "A" : "E";
            bool hold = current.HoldTime > 0f;

            if (interactor.BlockedReason != null)
            {
                promptText.text = $"{current.Prompt}   <color=#b04a3a>({interactor.BlockedReason})</color>";
                promptText.color = UiKit.Quiet;
            }
            else
            {
                promptText.text = $"<color=#ffb060><b>[{key}]</b></color>  {(hold ? "Segure: " : string.Empty)}{current.Prompt}";
                promptText.color = UiKit.Ink;
            }

            promptHoldBack.SetActive(hold && interactor.BlockedReason == null);
            var max = promptHold.anchorMax;
            max.x = interactor.HoldProgress;
            promptHold.anchorMax = max;
        }

        private void UpdateDowned(PlayerAppearance local, PlayerAppearance partner)
        {
            bool downed = local.TryGetComponent(out PlayerLife life) && life.IsDowned;
            float target = downed ? 0.5f : 0f;
            var color = downedOverlay.color;
            color.a = Mathf.MoveTowards(color.a, target, Time.unscaledDeltaTime * 1.5f);
            downedOverlay.color = color;
            downedOverlay.enabled = color.a > 0.001f;

            downedTitle.gameObject.SetActive(downed);
            downedHint.gameObject.SetActive(downed);
            if (!downed) return;

            bool partnerUp = partner != null && partner.TryGetComponent(out PlayerLife partnerLife) && !partnerLife.IsDowned;
            downedTitle.text = "CAÍDO";
            downedHint.text = partnerUp
                ? $"Aguente firme — {partner.DisplayName} pode te reanimar"
                : "Despertando no último altar...";
        }

        private void UpdateNotice()
        {
            float t = Time.unscaledTime - noticeStart;
            float alpha;
            if (t < NoticeFadeIn) alpha = t / NoticeFadeIn;
            else if (t < NoticeFadeIn + NoticeHold) alpha = 1f;
            else alpha = 1f - (t - NoticeFadeIn - NoticeHold) / NoticeFadeOut;
            notice.alpha = Mathf.Clamp01(alpha);
            notice.gameObject.SetActive(notice.alpha > 0.001f);
        }

        private void UpdateBoss()
        {
            var boss = BossBase.Engaged;
            bool show = boss != null && boss.ShowHealthBar;
            bossPanel.SetActive(show);
            if (!show) return;
            bossName.text = boss.Phase >= 2 ? $"{boss.DisplayName.ToUpperInvariant()}  ·  {boss.PhaseTwoLabel}" : boss.DisplayName.ToUpperInvariant();
            bossBar.Set(boss.Health.Normalized);
        }

        private void UpdateDialogue()
        {
            float t = Time.unscaledTime - dialogueStart;
            float alpha = t < 0.25f ? t / 0.25f : 1f - Mathf.Clamp01((t - dialogueDuration + 0.3f) / 0.3f);
            dialogue.alpha = Mathf.Clamp01(alpha);
            dialogue.gameObject.SetActive(dialogue.alpha > 0.001f);
        }

        /// <summary>Barra de vida sobre inimigos feridos e "!" no grito de alerta.</summary>
        private void UpdateEnemies()
        {
            var cam = Camera.main;
            int used = 0;

            if (cam != null)
            {
                foreach (var enemy in EnemyBrain.All)
                {
                    if (enemy == null || enemy.Data == null || enemy.StateId == EnemyStateId.Dead) continue;
                    if (enemy.Data.spectral && !Lantern.IsLit(enemy.transform.position)) continue;

                    var health = enemy.Health;
                    bool hurt = health != null && health.Current < health.Max;
                    bool alert = enemy.StateId == EnemyStateId.Alert;
                    if (!hurt && !alert) continue;

                    Vector3 screen = cam.WorldToScreenPoint(enemy.transform.position + Vector3.up * 2.5f);
                    if (screen.z <= 0f) continue;

                    var marker = GetMarker(used++);
                    marker.Root.gameObject.SetActive(true);
                    marker.Root.position = screen; // canvas em Overlay: posição de tela = posição do mundo da UI
                    marker.Bar.Root.gameObject.SetActive(hurt);
                    if (hurt) marker.Bar.Set(health.Normalized);
                    marker.Alert.gameObject.SetActive(alert);
                }
            }

            for (int i = used; i < markers.Count; i++) markers[i].Root.gameObject.SetActive(false);
        }

        private EnemyMarker GetMarker(int index)
        {
            while (markers.Count <= index)
            {
                var markerRoot = UiKit.Anchored(enemyLayer, "Inimigo", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 40f));
                markerRoot.anchorMin = markerRoot.anchorMax = Vector2.zero;
                var bar = UiKit.MakeBar(markerRoot, "Vida", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 9f), HealthColor);
                bar.Label.gameObject.SetActive(false);
                var alertRect = UiKit.Anchored(markerRoot, "Alerta", new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(40f, 40f));
                var alert = UiKit.AddText(alertRect, "!", 40, new Color(1f, 0.8f, 0.25f), TextAnchor.MiddleCenter, FontStyle.Bold);
                markers.Add(new EnemyMarker { Root = markerRoot, Bar = bar, Alert = alert });
            }
            return markers[index];
        }

        // ================================================================ montagem

        private void BuildChoice(Transform parent)
        {
            var panel = UiKit.Anchored(parent, "Escolha", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(980f, 400f));
            UiKit.AddImage(panel, new Color(0.05f, 0.045f, 0.04f, 0.95f));
            choicePanel = panel.gameObject;
            choiceTitle = UiKit.AddText(UiKit.Anchored(panel, "Título", new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(900f, 50f)),
                                        string.Empty, 36, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            for (int i = 0; i < 2; i++)
            {
                int option = i;
                var card = UiKit.Anchored(panel, "Opção " + (i + 1), new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? -230f : 230f, -30f), new Vector2(420f, 230f));
                var image = card.gameObject.AddComponent<Image>();
                image.color = Color.white;
                var button = card.gameObject.AddComponent<Button>();
                var colors = button.colors;
                colors.normalColor = new Color(0.16f, 0.14f, 0.12f);
                colors.highlightedColor = new Color(0.38f, 0.23f, 0.12f);
                colors.pressedColor = new Color(0.55f, 0.32f, 0.14f);
                colors.selectedColor = colors.normalColor;
                button.colors = colors;
                button.onClick.AddListener(() => Pick(option));

                UiKit.AddText(UiKit.Anchored(card, "Tecla", new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(400f, 30f)),
                              $"[{i + 1}]", 22, UiKit.Ember, TextAnchor.MiddleCenter, FontStyle.Bold);
                choiceLabels[i] = UiKit.AddText(UiKit.Anchored(card, "Nome", new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(400f, 50f)),
                                                string.Empty, 32, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                choiceDescriptions[i] = UiKit.AddText(UiKit.Anchored(card, "Efeito", new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(380f, 60f)),
                                                      string.Empty, 22, UiKit.Quiet, TextAnchor.MiddleCenter, FontStyle.Italic);
                choiceDescriptions[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            choicePanel.SetActive(false);
        }

        /// <summary>Créditos num canvas próprio, por cima de tudo (até do menu).</summary>
        private void BuildCredits()
        {
            var canvas = UiKit.CreateCanvas(transform, "Canvas dos Créditos", 300);
            var screen = UiKit.Fill(canvas.transform, "Créditos");
            UiKit.AddImage(screen, Color.black);
            credits = screen.gameObject.AddComponent<CanvasGroup>();
            credits.blocksRaycasts = false;
            creditsText = UiKit.Anchored(screen, "Texto", new Vector2(0.5f, 0f), new Vector2(0f, -600f), new Vector2(1400f, 1800f));
            creditsText.pivot = new Vector2(0.5f, 1f);
            var text = UiKit.AddText(creditsText, string.Empty, 32, UiKit.Ink, TextAnchor.UpperCenter);
            text.supportRichText = true;
            text.lineSpacing = 1.4f;
            credits.gameObject.SetActive(false);
        }

        private void Build()
        {
            var canvas = UiKit.CreateCanvas(transform, "Canvas do HUD", 50);
            canvas.gameObject.AddComponent<GraphicRaycaster>(); // botões da escolha de upgrade
            BuildChoice(canvas.transform);
            BuildCredits();
            root = UiKit.Fill(canvas.transform, "HUD").gameObject;
            var r = root.transform;

            // Fica atrás de tudo: escurece a tela quando o jogador cai.
            downedOverlay = UiKit.AddImage(UiKit.Fill(r, "Caído (tela)"), new Color(0.25f, 0.02f, 0.02f, 0f));

            enemyLayer = UiKit.Fill(r, "Inimigos");

            // ---- minimapa e objetivo (canto superior direito)
            minimap = gameObject.AddComponent<Minimap>();
            minimap.Build(r);
            var objectiveRect = UiKit.Anchored(r, "Objetivo", new Vector2(1f, 1f), new Vector2(-28f, -290f), new Vector2(520f, 74f));
            objectivePanel = objectiveRect.gameObject;
            UiKit.AddText(UiKit.Anchored(objectiveRect, "Rótulo", new Vector2(1f, 1f), Vector2.zero, new Vector2(520f, 24f)),
                          "OBJETIVO", 18, UiKit.Ember, TextAnchor.MiddleRight, FontStyle.Bold);
            objectiveText = UiKit.AddText(UiKit.Anchored(objectiveRect, "Texto", new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(520f, 50f)),
                                          string.Empty, 22, UiKit.Ink, TextAnchor.UpperRight);
            objectiveText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // ---- jogador (canto inferior esquerdo)
            var bottomLeft = new Vector2(0f, 0f);
            playerName = UiKit.AddText(UiKit.Anchored(r, "Nome", bottomLeft, new Vector2(40f, 136f), new Vector2(300f, 34f)),
                                       string.Empty, 26, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            healthBar = UiKit.MakeBar(r, "Vida", bottomLeft, new Vector2(40f, 102f), new Vector2(440f, 26f), HealthColor);
            staminaBar = UiKit.MakeBar(r, "Stamina", bottomLeft, new Vector2(40f, 84f), new Vector2(360f, 12f), StaminaColor);
            staminaBar.Label.gameObject.SetActive(false);
            oilBar = UiKit.MakeBar(r, "Óleo", bottomLeft, new Vector2(40f, 54f), new Vector2(300f, 22f), OilColor);

            var flasks = UiKit.Anchored(r, "Frascos", bottomLeft, new Vector2(354f, 54f), new Vector2(200f, 22f));
            for (int i = 0; i < MaxFlaskIcons; i++)
            {
                var icon = UiKit.Anchored(flasks, "Frasco", new Vector2(0f, 0.5f), new Vector2(i * 22f, 0f), new Vector2(16f, 22f));
                flaskIcons.Add(UiKit.AddImage(icon, FlaskFull));
            }

            // ---- parceiro (canto superior esquerdo)
            var topLeft = new Vector2(0f, 1f);
            var partner = UiKit.Anchored(r, "Parceiro", topLeft, new Vector2(40f, -40f), new Vector2(420f, 80f));
            partnerPanel = partner.gameObject;
            partnerName = UiKit.AddText(UiKit.Anchored(partner, "Nome", topLeft, Vector2.zero, new Vector2(300f, 28f)),
                                        string.Empty, 22, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            partnerBar = UiKit.MakeBar(partner, "Vida", topLeft, new Vector2(0f, -30f), new Vector2(280f, 14f), HealthColor);
            partnerBar.Label.gameObject.SetActive(false);
            partnerStatus = UiKit.AddText(UiKit.Anchored(partner, "Estado", topLeft, new Vector2(0f, -48f), new Vector2(420f, 26f)),
                                          string.Empty, 20, UiKit.Ember, TextAnchor.MiddleLeft, FontStyle.Bold);

            // ---- interação (embaixo, no centro)
            var bottom = new Vector2(0.5f, 0f);
            var prompt = UiKit.Anchored(r, "Interação", bottom, new Vector2(0f, 150f), new Vector2(700f, 58f));
            UiKit.AddImage(prompt, UiKit.Panel);
            promptPanel = prompt.gameObject;
            var promptLabel = UiKit.Fill(prompt, "Texto");
            promptLabel.offsetMin = new Vector2(16f, 8f);
            promptText = UiKit.AddText(promptLabel, string.Empty, 24, UiKit.Ink, TextAnchor.MiddleCenter);
            promptText.supportRichText = true;
            var holdBack = UiKit.Anchored(prompt, "Segurar", bottom, new Vector2(0f, 6f), new Vector2(660f, 5f));
            UiKit.AddImage(holdBack, UiKit.BarBack);
            promptHoldBack = holdBack.gameObject;
            promptHold = UiKit.Fill(holdBack, "Progresso");
            UiKit.AddImage(promptHold, UiKit.Ember);

            // ---- chefe (barra grande embaixo)
            var bossRect = UiKit.Anchored(r, "Chefe", bottom, new Vector2(0f, 46f), new Vector2(860f, 64f));
            bossPanel = bossRect.gameObject;
            bossName = UiKit.AddText(UiKit.Anchored(bossRect, "Nome", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(860f, 32f)),
                                     string.Empty, 26, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            bossBar = UiKit.MakeBar(bossRect, "Vida", bottom, Vector2.zero, new Vector2(860f, 22f), new Color(0.62f, 0.12f, 0.2f));
            bossBar.Label.gameObject.SetActive(false);
            bossPanel.SetActive(false);

            // ---- falas (legenda do rito)
            var dialogueRect = UiKit.Anchored(r, "Fala", bottom, new Vector2(0f, 230f), new Vector2(1300f, 120f));
            UiKit.AddImage(dialogueRect, new Color(0f, 0f, 0f, 0.55f));
            dialogue = dialogueRect.gameObject.AddComponent<CanvasGroup>();
            dialogue.blocksRaycasts = false;
            dialogueSpeaker = UiKit.AddText(UiKit.Anchored(dialogueRect, "Quem", new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(1240f, 32f)),
                                            string.Empty, 22, UiKit.Ember, TextAnchor.MiddleCenter, FontStyle.Bold);
            dialogueLine = UiKit.AddText(UiKit.Anchored(dialogueRect, "Frase", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1240f, 60f)),
                                         string.Empty, 30, UiKit.Ink, TextAnchor.MiddleCenter);
            dialogue.gameObject.SetActive(false);

            // ---- aviso central
            var noticeRect = UiKit.Anchored(r, "Aviso", new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1400f, 150f));
            notice = noticeRect.gameObject.AddComponent<CanvasGroup>();
            notice.blocksRaycasts = false;
            noticeTitle = UiKit.AddText(UiKit.Anchored(noticeRect, "Título", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1400f, 86f)),
                                        string.Empty, 66, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            noticeSubtitle = UiKit.AddText(UiKit.Anchored(noticeRect, "Subtítulo", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1400f, 40f)),
                                           string.Empty, 28, UiKit.Ember, TextAnchor.MiddleCenter, FontStyle.Italic);
            notice.gameObject.SetActive(false);

            // ---- caído (texto)
            downedTitle = UiKit.AddText(UiKit.Anchored(r, "Caído", new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(900f, 70f)),
                                        "CAÍDO", 52, new Color(0.9f, 0.35f, 0.3f), TextAnchor.MiddleCenter, FontStyle.Bold);
            downedHint = UiKit.AddText(UiKit.Anchored(r, "Caído (dica)", new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(1200f, 40f)),
                                       string.Empty, 26, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Italic);

            // ---- controles (canto inferior direito; H mostra/esconde)
            var helpRect = UiKit.Anchored(r, "Controles", new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(430f, 210f));
            UiKit.AddImage(helpRect, UiKit.Panel);
            var helpText = UiKit.Fill(helpRect, "Texto");
            helpText.offsetMin = new Vector2(18f, 12f);
            helpText.offsetMax = new Vector2(-18f, -12f);
            var helpLabel = UiKit.AddText(helpText,
                "WASD andar · mouse mirar\n" +
                "Clique: golpe (combo de 3) · direito: pesado\n" +
                "Espaço: esquiva · F: lanterna · Q: frasco\n" +
                "E: interagir (segure para reanimar)\n" +
                "Esc: pausa · H: esconder esta ajuda\n" +
                "Teste: K = levar dano · O = recarregar",
                19, UiKit.Quiet, TextAnchor.UpperLeft);
            helpLabel.lineSpacing = 1.25f;
            help = helpRect.gameObject;
        }
    }
}
