using System.Collections.Generic;
using OCoveiro.Core;
using OCoveiro.Network;
using OCoveiro.Player;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OCoveiro.UI
{
    /// <summary>
    /// Menu principal, aviso do código da sala e pausa (uGUI).
    /// A interface é montada por código ao abrir a cena: não depende de nenhum prefab de UI.
    ///
    /// Fluxo:
    /// - Menu: Jogar sozinho / Hospedar online / Entrar com código / Rede local (IP).
    /// - Ao hospedar online, o código da sala aparece no topo da tela até o parceiro entrar.
    /// - Esc abre a pausa (mostra o código, copiar, sair da partida) e bloqueia o controle do personagem.
    /// - Se a conexão cair, volta para o menu com o motivo.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.93f, 0.88f, 0.78f);
        private static readonly Color Quiet = new Color(0.62f, 0.57f, 0.5f);
        private static readonly Color Ember = new Color(1f, 0.62f, 0.28f);
        private static readonly Color Backdrop = new Color(0f, 0f, 0f, 0.62f);
        private static readonly Color PanelColor = new Color(0.06f, 0.055f, 0.05f, 0.94f);
        private static readonly Color ButtonColor = new Color(0.16f, 0.14f, 0.12f, 1f);
        private static readonly Color ButtonHover = new Color(0.38f, 0.23f, 0.12f, 1f);
        private static readonly Color ButtonPressed = new Color(0.55f, 0.32f, 0.14f, 1f);
        private static readonly Color FieldColor = new Color(0.1f, 0.09f, 0.08f, 1f);

        public static bool Exists { get; private set; }

        private ConnectionManager connection;
        private Font font;

        private GameObject menuRoot;
        private GameObject lanPanel;
        private GameObject pausePanel;
        private GameObject codeBanner;
        private Text statusText;
        private Text bannerText;
        private Text pauseCodeText;
        private InputField codeField;
        private InputField ipField;
        private Button copyButton;
        private Text saveText;
        private Button deleteSaveButton;
        private float deleteConfirmUntil;
        private readonly List<Button> menuButtons = new List<Button>();

        private bool inGame;
        private float bannerHideAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Exists = false;

        private void Awake()
        {
            Exists = true;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            instance = this;
            EnsureEventSystem();
            BuildInterface();
        }

        private void Start()
        {
            connection = ConnectionManager.Instance;
            if (connection == null) connection = FindAnyObjectByType<ConnectionManager>();
            if (connection != null) connection.OnStatusChanged += OnStatusChanged;
            ShowMenu();
        }

        private static MainMenu instance;

        private void OnDestroy()
        {
            if (instance != this) return; // cópia descartada ao trocar de cena
            instance = null;
            Exists = false;
            PlayerInputReader.InputBlocked = false;
            if (connection != null) connection.OnStatusChanged -= OnStatusChanged;
        }

        private void Update()
        {
            if (connection == null) return;

            bool running = connection.IsRunning;
            if (!inGame && running) EnterGame();
            else if (inGame && !running && !connection.IsBusy)
            {
                ShowMenu();
                ReturnToFirstScene();
            }

            if (inGame)
            {
                bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                bool start = Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
                if (escape || start) SetPaused(!pausePanel.activeSelf);
                UpdateBanner();
            }

            bool canStart = !connection.IsBusy && !running;
            foreach (var button in menuButtons) button.interactable = canStart;

            if (deleteConfirmUntil > 0f && Time.unscaledTime > deleteConfirmUntil)
            {
                deleteConfirmUntil = 0f;
                SetButtonLabel(deleteSaveButton, "Apagar progresso salvo");
            }
        }

        // ================================================================ estados da tela

        private void ShowMenu()
        {
            inGame = false;
            menuRoot.SetActive(true);
            codeBanner.SetActive(false);
            RefreshSave();
            SetPaused(false);
            if (connection != null && connection.Mode == ConnectionMode.None && connection.Status != "Desconectado")
                statusText.text = connection.Status; // mostra por que voltou ao menu
        }

        private void EnterGame()
        {
            inGame = true;
            menuRoot.SetActive(false);
            bannerHideAt = -1f;
        }

        private void SetPaused(bool paused)
        {
            pausePanel.SetActive(paused);
            if (!paused && optionsPanel != null) optionsPanel.SetActive(false);
            PlayerInputReader.InputBlocked = paused;
            if (!paused || connection == null) return;

            bool online = !string.IsNullOrEmpty(connection.JoinCode);
            pauseCodeText.text = online ? $"Código da sala: {connection.JoinCode}" : DescribeMode(connection.Mode);
            copyButton.gameObject.SetActive(online);
        }

        /// <summary>No topo da tela: o código da sala, até o parceiro entrar.</summary>
        private void UpdateBanner()
        {
            if (connection.Mode != ConnectionMode.OnlineHost || string.IsNullOrEmpty(connection.JoinCode))
            {
                codeBanner.SetActive(false);
                return;
            }

            int players = PlayerAppearance.All.Count;
            if (players < 2)
            {
                bannerHideAt = -1f;
                codeBanner.SetActive(true);
                bannerText.text = $"Código da sala: <b>{connection.JoinCode}</b>   ·   passe para o seu parceiro (Esc mostra de novo)";
                return;
            }

            if (bannerHideAt < 0f)
            {
                bannerHideAt = Time.time + 4f;
                bannerText.text = "A Aprendiz chegou. Boa vigília.";
            }
            codeBanner.SetActive(Time.time < bannerHideAt);
        }

        private static string DescribeMode(ConnectionMode mode)
        {
            switch (mode)
            {
                case ConnectionMode.Solo: return "Jogando sozinho";
                case ConnectionMode.LanHost: return "Partida na rede local (você é o host)";
                case ConnectionMode.LanClient: return "Conectado pela rede local";
                default: return string.Empty;
            }
        }

        private void OnStatusChanged(string status)
        {
            if (statusText != null) statusText.text = status;
        }

        // ================================================================ ações dos botões

        private void OnSolo() => connection?.StartSolo();

        private async void OnHostOnline()
        {
            if (connection != null) await connection.StartOnlineHostAsync();
        }

        private async void OnJoinOnline()
        {
            if (connection != null) await connection.JoinOnlineAsync(codeField.text);
        }

        /// <summary>O save fica no PC de quem hospeda. Clicar duas vezes para confirmar.</summary>
        private void OnDeleteSave()
        {
            if (Time.unscaledTime > deleteConfirmUntil)
            {
                deleteConfirmUntil = Time.unscaledTime + 3f;
                SetButtonLabel(deleteSaveButton, "Clique de novo para apagar");
                return;
            }
            SaveSystem.Delete();
            deleteConfirmUntil = 0f;
            RefreshSave();
            statusText.text = "Progresso apagado. A próxima partida começa do início.";
        }

        private void RefreshSave()
        {
            bool has = SaveSystem.HasSave;
            saveText.text = has ? SaveSystem.Describe() : "Nenhum progresso salvo (descanse num altar para salvar)";
            deleteSaveButton.gameObject.SetActive(has);
            SetButtonLabel(deleteSaveButton, "Apagar progresso salvo");
        }

        private static void SetButtonLabel(Button button, string text)
        {
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.text = text;
        }

        private void OnToggleLan() => lanPanel.SetActive(!lanPanel.activeSelf);

        private void OnLanHost() => connection?.StartLanHost();

        private void OnLanJoin()
        {
            string ip = string.IsNullOrWhiteSpace(ipField.text) ? "127.0.0.1" : ipField.text;
            connection?.StartLanClient(ip);
        }

        private void OnCopyCode()
        {
            if (connection == null || string.IsNullOrEmpty(connection.JoinCode)) return;
            GUIUtility.systemCopyBuffer = connection.JoinCode;
            pauseCodeText.text = $"Código da sala: {connection.JoinCode}  (copiado)";
        }

        private async void OnLeave()
        {
            SetPaused(false);
            if (connection != null) await connection.LeaveAsync();
        }

        private static void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ================================================================ montagem da interface

        private void BuildInterface()
        {
            var canvasObject = new GameObject("Canvas do Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasObject.transform;

            // ---- menu principal
            menuRoot = Stretch(root, "Menu", Backdrop).gameObject;
            var panel = Panel(menuRoot.transform, "Painel", 600f);
            Label(panel, "O COVEIRO", 64, Ink, FontStyle.Bold);
            Label(panel, "Os mortos não partem. O sino está mudo.", 22, Quiet, FontStyle.Italic);
            Space(panel, 12f);

            menuButtons.Add(MakeButton(panel, "Jogar sozinho", OnSolo));
            menuButtons.Add(MakeButton(panel, "Hospedar partida online", OnHostOnline));

            var joinRow = Row(panel, 56f);
            codeField = Field(joinRow, "CÓDIGO DA SALA", 12, uppercase: true);
            menuButtons.Add(MakeButton(joinRow, "Entrar", OnJoinOnline, width: 170f));

            Space(panel, 4f);
            MakeButton(panel, "Rede local (por IP)", OnToggleLan, small: true);

            lanPanel = Column(panel, "Rede local").gameObject;
            ipField = Field(lanPanel.transform, "IP do host (ex.: 192.168.0.15)", 40, uppercase: false);
            var lanRow = Row(lanPanel.transform, 48f);
            menuButtons.Add(MakeButton(lanRow, "Hospedar na rede local", OnLanHost, small: true));
            menuButtons.Add(MakeButton(lanRow, "Entrar pelo IP", OnLanJoin, small: true));
            lanPanel.SetActive(false);

            Space(panel, 4f);
            statusText = Label(panel, string.Empty, 20, Ember, FontStyle.Normal);
            saveText = Label(panel, string.Empty, 18, Quiet, FontStyle.Italic);
            deleteSaveButton = MakeButton(panel, "Apagar progresso salvo", OnDeleteSave, small: true);
            menuButtons.Add(deleteSaveButton);
            var bottomRow = Row(panel, 44f);
            MakeButton(bottomRow, "Opções", () => SetOptions(true), small: true);
            MakeButton(bottomRow, "Sair do jogo", OnQuit, small: true);

            // ---- aviso do código (topo da tela)
            var banner = NewRect(root, "Aviso do Código");
            banner.anchorMin = banner.anchorMax = new Vector2(0.5f, 1f);
            banner.pivot = new Vector2(0.5f, 1f);
            banner.anchoredPosition = new Vector2(0f, -24f);
            banner.sizeDelta = new Vector2(980f, 64f);
            banner.gameObject.AddComponent<Image>().color = PanelColor;
            var bannerLabel = NewRect(banner, "Texto");
            StretchInside(bannerLabel, 16f);
            bannerText = AddText(bannerLabel.gameObject, string.Empty, 26, Ink, FontStyle.Normal);
            bannerText.supportRichText = true;
            codeBanner = banner.gameObject;
            codeBanner.SetActive(false);

            // ---- pausa
            pausePanel = Stretch(root, "Pausa", Backdrop).gameObject;
            var pause = Panel(pausePanel.transform, "Painel", 520f);
            Label(pause, "PAUSA", 44, Ink, FontStyle.Bold);
            pauseCodeText = Label(pause, string.Empty, 24, Ember, FontStyle.Normal);
            copyButton = MakeButton(pause, "Copiar código", OnCopyCode);
            MakeButton(pause, "Continuar", () => SetPaused(false));
            MakeButton(pause, "Opções", () => SetOptions(true));
            MakeButton(pause, "Sair da partida", OnLeave);
            pausePanel.SetActive(false);

            BuildOptions(root);
        }

        // ================================================================ opções

        private GameObject optionsPanel;
        private Text fullscreenLabel;
        private Text qualityLabel;

        private void BuildOptions(Transform root)
        {
            optionsPanel = Stretch(root, "Opções", Backdrop).gameObject;
            var panel = Panel(optionsPanel.transform, "Painel", 560f);
            Label(panel, "OPÇÕES", 44, Ink, FontStyle.Bold);
            Space(panel, 6f);
            MakeSlider(panel, "Música", GameSettings.Music, GameSettings.SetMusic);
            MakeSlider(panel, "Efeitos", GameSettings.Effects, value =>
            {
                GameSettings.SetEffects(value);
                Sfx.Play2D("ui_click", 0.6f); // dá para ouvir o volume escolhido
            });
            fullscreenLabel = MakeButton(panel, string.Empty, () => { GameSettings.ToggleFullscreen(); RefreshOptions(); }, small: true)
                .GetComponentInChildren<Text>();
            qualityLabel = MakeButton(panel, string.Empty, () => { GameSettings.CycleQuality(); RefreshOptions(); }, small: true)
                .GetComponentInChildren<Text>();
            var controls = Label(panel, "Controles: WASD · mouse · clique (golpe) · direito (pesado) · espaço (esquiva) · F (lanterna) · Q (frasco) · E (interagir) · H (ajuda)",
                                 16, Quiet, FontStyle.Italic);
            controls.GetComponent<LayoutElement>().minHeight = 48f;
            Space(panel, 4f);
            MakeButton(panel, "Voltar", () => SetOptions(false));
            optionsPanel.SetActive(false);
        }

        private void SetOptions(bool open)
        {
            if (open) RefreshOptions();
            optionsPanel.SetActive(open);
        }

        private void RefreshOptions()
        {
            fullscreenLabel.text = $"Tela cheia: {(GameSettings.Fullscreen ? "sim" : "não")}";
            qualityLabel.text = $"Gráficos: {GameSettings.QualityName}";
        }

        /// <summary>Linha "Nome ———●———" com um Slider de 0 a 1 montado por código.</summary>
        private void MakeSlider(Transform parent, string label, float value, UnityAction<float> onChange)
        {
            var row = Row(parent, 44f);
            var nameRect = NewRect(row, "Nome");
            AddText(nameRect.gameObject, label, 22, Ink, FontStyle.Normal).alignment = TextAnchor.MiddleLeft;
            var nameLayout = nameRect.gameObject.AddComponent<LayoutElement>();
            nameLayout.minWidth = nameLayout.preferredWidth = 130f;

            var sliderRect = NewRect(row, "Slider");
            sliderRect.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var background = NewRect(sliderRect, "Fundo");
            background.anchorMin = new Vector2(0f, 0.4f);
            background.anchorMax = new Vector2(1f, 0.6f);
            background.offsetMin = background.offsetMax = Vector2.zero;
            background.gameObject.AddComponent<Image>().color = FieldColor;

            var fillArea = NewRect(sliderRect, "Área");
            fillArea.anchorMin = new Vector2(0f, 0.4f);
            fillArea.anchorMax = new Vector2(1f, 0.6f);
            fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
            var fill = NewRect(fillArea, "Preenchimento");
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<Image>().color = Ember;

            var handleArea = NewRect(sliderRect, "Área do Botão");
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(10f, 0f);
            handleArea.offsetMax = new Vector2(-10f, 0f);
            var handle = NewRect(handleArea, "Botão");
            handle.sizeDelta = new Vector2(20f, 0f);
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = Ink;

            var slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(onChange);
        }

        /// <summary>Saiu da partida em outra cena (área, cripta): volta para a capela, que é a cena do menu.</summary>
        private static void ReturnToFirstScene()
        {
            if (UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings == 0) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex == 0) return;
            UnityEngine.SceneManagement.SceneManager.LoadScene(0);
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var system = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            system.transform.SetParent(transform, false); // acompanha o menu entre as cenas
            system.GetComponent<InputSystemUIInputModule>().AssignDefaultActions(); // mouse, teclado e controle
        }

        // ---- peças

        private static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void StretchInside(RectTransform rect, float padding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, 4f);
            rect.offsetMax = new Vector2(-padding, -4f);
        }

        private static RectTransform Stretch(Transform parent, string name, Color color)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        private static Transform Panel(Transform parent, string name, float width)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, 0f);
            rect.gameObject.AddComponent<Image>().color = PanelColor;

            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(40, 40, 36, 36);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rect;
        }

        private static Transform Column(Transform parent, string name)
        {
            var rect = NewRect(parent, name);
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        private static Transform Row(Transform parent, float height)
        {
            var rect = NewRect(parent, "Linha");
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            return rect;
        }

        private static void Space(Transform parent, float height)
        {
            var rect = NewRect(parent, "Espaço");
            rect.gameObject.AddComponent<LayoutElement>().minHeight = height;
        }

        private Text AddText(GameObject go, string text, int size, Color color, FontStyle style)
        {
            var label = go.AddComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private Text Label(Transform parent, string text, int size, Color color, FontStyle style)
        {
            var rect = NewRect(parent, "Texto");
            var label = AddText(rect.gameObject, text, size, color, style);
            rect.gameObject.AddComponent<LayoutElement>().minHeight = size * 1.4f;
            return label;
        }

        private Button MakeButton(Transform parent, string text, UnityAction action, float width = -1f, bool small = false)
        {
            var rect = NewRect(parent, "Botão " + text);
            rect.gameObject.AddComponent<Image>().color = Color.white;

            var button = rect.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = ButtonHover;
            colors.selectedColor = ButtonColor;
            colors.pressedColor = ButtonPressed;
            colors.disabledColor = new Color(0.12f, 0.11f, 0.1f, 0.6f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(action);
            button.onClick.AddListener(() => Sfx.Play2D("ui_click", 0.5f));

            float height = small ? 44f : 56f;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            if (width > 0f)
            {
                element.minWidth = width;
                element.preferredWidth = width;
                element.flexibleWidth = 0f;
            }
            else
            {
                element.flexibleWidth = 1f;
            }

            var labelRect = NewRect(rect, "Texto");
            StretchInside(labelRect, 12f);
            AddText(labelRect.gameObject, text, small ? 20 : 24, Ink, FontStyle.Normal);
            return button;
        }

        private InputField Field(Transform parent, string placeholder, int limit, bool uppercase)
        {
            var rect = NewRect(parent, "Campo");
            rect.gameObject.AddComponent<Image>().color = FieldColor;
            var field = rect.gameObject.AddComponent<InputField>();

            var textRect = NewRect(rect, "Texto");
            StretchInside(textRect, 14f);
            var text = AddText(textRect.gameObject, string.Empty, 26, Ember, FontStyle.Bold);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;

            var hintRect = NewRect(rect, "Dica");
            StretchInside(hintRect, 14f);
            var hint = AddText(hintRect.gameObject, placeholder, 20, Quiet, FontStyle.Italic);

            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = limit;
            field.caretColor = Ember;
            field.selectionColor = new Color(1f, 0.6f, 0.3f, 0.35f);
            if (uppercase)
                field.onValidateInput += (current, index, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';

            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = 56f;
            element.preferredHeight = 56f;
            element.flexibleWidth = 1f;
            return field;
        }
    }
}
