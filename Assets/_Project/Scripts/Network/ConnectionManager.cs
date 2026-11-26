using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace OCoveiro.Network
{
    public enum ConnectionMode
    {
        None,
        Solo,          // host só na própria máquina
        OnlineHost,    // sala pela internet (Relay), com código
        OnlineClient,
        LanHost,       // rede local, por IP (plano B)
        LanClient,
    }

    /// <summary>
    /// Ponto único para iniciar e encerrar partidas.
    ///
    /// - Online (padrão): usa o Multiplayer Services da Unity. O host cria uma "sessão" com Relay e recebe
    ///   um código curto; o parceiro digita o código e entra. O Relay é um servidor da Unity que repassa os
    ///   pacotes, então funciona entre casas diferentes sem abrir porta no roteador.
    /// - Rede local por IP: conexão direta, mantida como plano B (ex.: internet ruim na apresentação).
    /// - Solo: um host que não aceita ninguém de fora.
    /// </summary>
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public class ConnectionManager : MonoBehaviour
    {
        public const int MaxPlayers = 2;

        [SerializeField] private ushort port = 7777;

        private NetworkManager networkManager;
        private UnityTransport transport;
        private ISession session;

        public static ConnectionManager Instance { get; private set; }

        public string Status { get; private set; } = "Desconectado";
        /// <summary>Código da sala online (só existe nos modos online).</summary>
        public string JoinCode { get; private set; }
        public ConnectionMode Mode { get; private set; }
        /// <summary>Esperando resposta dos serviços (login, criar ou entrar em sala).</summary>
        public bool IsBusy { get; private set; }
        public bool IsRunning => networkManager != null && networkManager.IsListening;

        public event Action<string> OnStatusChanged;

        private void Awake()
        {
            Instance = this;
            networkManager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();

            // Aprovação de conexão: limita a sala a 2 jogadores (vale também para o Relay).
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.ConnectionApprovalCallback = ApproveConnection;
        }

        private void OnEnable()
        {
            networkManager.OnClientConnectedCallback += HandleClientConnected;
            networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void OnDisable()
        {
            if (networkManager == null) return;
            networkManager.OnClientConnectedCallback -= HandleClientConnected;
            networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ================================================================ solo e rede local (IP)

        public bool StartSolo()
        {
            if (IsRunning || IsBusy) return false;
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            return Begin(networkManager.StartHost(), ConnectionMode.Solo, "Jogando sozinho");
        }

        /// <summary>Hospeda escutando em todas as interfaces (outro PC da mesma rede entra pelo IP).</summary>
        public bool StartLanHost()
        {
            if (IsRunning || IsBusy) return false;
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            return Begin(networkManager.StartHost(), ConnectionMode.LanHost, $"Hospedando na rede local (porta {port})");
        }

        public bool StartLanClient(string hostAddress)
        {
            if (IsRunning || IsBusy) return false;
            transport.SetConnectionData(hostAddress.Trim(), port);
            return Begin(networkManager.StartClient(), ConnectionMode.LanClient, $"Conectando a {hostAddress}...");
        }

        private bool Begin(bool started, ConnectionMode mode, string statusIfOk)
        {
            Mode = started ? mode : ConnectionMode.None;
            JoinCode = null;
            SetStatus(started ? statusIfOk : "Falha ao iniciar a rede (veja o Console)");
            return started;
        }

        // ================================================================ online (Relay)

        /// <summary>Cria uma sala pela internet. Em caso de sucesso, JoinCode tem o código para o parceiro.</summary>
        public async Task<bool> StartOnlineHostAsync()
        {
            if (IsRunning || IsBusy) return false;
            IsBusy = true;
            try
            {
                SetStatus("Conectando aos serviços da Unity...");
                await EnsureSignedInAsync();

                SetStatus("Criando a sala...");
                var options = new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true }.WithRelayNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(options);

                JoinCode = session.Code;
                Mode = ConnectionMode.OnlineHost;
                SetStatus($"Sala criada. Código: {JoinCode}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await CloseSessionAsync();
                Mode = ConnectionMode.None;
                SetStatus("Não foi possível criar a sala: " + Short(e));
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>Entra na sala de outro jogador pelo código.</summary>
        public async Task<bool> JoinOnlineAsync(string code)
        {
            if (IsRunning || IsBusy) return false;
            code = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                SetStatus("Digite o código da sala.");
                return false;
            }

            IsBusy = true;
            try
            {
                SetStatus("Conectando aos serviços da Unity...");
                await EnsureSignedInAsync();

                SetStatus($"Entrando na sala {code}...");
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);

                JoinCode = code;
                Mode = ConnectionMode.OnlineClient;
                SetStatus("Conectado como Aprendiz");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await CloseSessionAsync();
                Mode = ConnectionMode.None;
                SetStatus("Não foi possível entrar: " + Short(e));
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        // ================================================================ sair

        public async void Leave() => await LeaveAsync();

        public async Task LeaveAsync()
        {
            if (networkManager.IsListening) networkManager.Shutdown();
            await CloseSessionAsync();
            JoinCode = null;
            Mode = ConnectionMode.None;
            SetStatus("Desconectado");
        }

        private async Task CloseSessionAsync()
        {
            if (session == null) return;
            var current = session;
            session = null;
            try
            {
                await current.LeaveAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Rede] Erro ao sair da sessão: {e.Message}");
            }
        }

        private void OnApplicationQuit()
        {
            // Avisa o serviço que saímos (senão a sala fica "fantasma" por alguns segundos).
            if (session != null) _ = CloseSessionAsync();
        }

        // ================================================================ login anônimo

        /// <summary>
        /// Os serviços da Unity exigem um jogador logado. Usamos login anônimo (sem conta, sem senha).
        /// Cada execução usa um "perfil" diferente: no Multiplayer Play Mode as duas janelas rodam no
        /// mesmo computador e, com o mesmo perfil, seriam o mesmo jogador e não conseguiriam se encontrar.
        /// </summary>
        private static async Task EnsureSignedInAsync()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                options.SetProfile("p" + UnityEngine.Random.Range(100000, 999999));
                await UnityServices.InitializeAsync(options);
            }

            while (UnityServices.State == ServicesInitializationState.Initializing)
                await Task.Yield();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private static string Short(Exception e)
        {
            string message = e.InnerException != null ? e.InnerException.Message : e.Message;
            return message.Length > 120 ? message.Substring(0, 120) + "..." : message;
        }

        // ================================================================ eventos da rede

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
                                       NetworkManager.ConnectionApprovalResponse response)
        {
            bool hasRoom = networkManager.ConnectedClientsIds.Count < MaxPlayers;
            response.Approved = hasRoom;
            response.CreatePlayerObject = hasRoom;
            response.Reason = hasRoom ? string.Empty : "A sala já tem 2 jogadores.";
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (networkManager.IsServer)
                SetStatus($"Host — {networkManager.ConnectedClientsIds.Count} jogador(es) na sala");
            else if (clientId == networkManager.LocalClientId)
                SetStatus("Conectado como Aprendiz");
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (networkManager.IsServer)
            {
                SetStatus($"Host — {networkManager.ConnectedClientsIds.Count} jogador(es) na sala");
                return;
            }

            // Para o convidado: perdeu o host ou foi recusado.
            string reason = networkManager.DisconnectReason;
            _ = CloseSessionAsync();
            JoinCode = null;
            Mode = ConnectionMode.None;
            SetStatus(string.IsNullOrEmpty(reason) ? "Desconectado do host" : $"Desconectado: {reason}");
        }

        private void SetStatus(string status)
        {
            Status = status;
            OnStatusChanged?.Invoke(status);
            Debug.Log($"[Rede] {status}");
        }
    }
}
