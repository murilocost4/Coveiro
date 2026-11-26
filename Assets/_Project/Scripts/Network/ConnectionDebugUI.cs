using OCoveiro.UI;
using UnityEngine;

namespace OCoveiro.Network
{
    /// <summary>
    /// Menu de conexão PROVISÓRIO (OnGUI) da semana 1. Some sozinho quando existe o MainMenu na cena;
    /// fica no projeto só como reserva para testes rápidos.
    /// </summary>
    [RequireComponent(typeof(ConnectionManager))]
    public class ConnectionDebugUI : MonoBehaviour
    {
        private ConnectionManager connection;
        private string hostAddress = "127.0.0.1";

        private void Awake() => connection = GetComponent<ConnectionManager>();

        private void OnGUI()
        {
            if (MainMenu.Exists) return;

            GUILayout.BeginArea(new Rect(16, 16, 260, 220), GUI.skin.box);
            GUILayout.Label("O Coveiro — teste de rede");

            if (!connection.IsRunning)
            {
                if (GUILayout.Button("Jogar solo")) connection.StartSolo();
                if (GUILayout.Button("Hospedar (Coveiro)")) connection.StartLanHost();

                GUILayout.Space(8);
                GUILayout.Label("IP do host:");
                hostAddress = GUILayout.TextField(hostAddress);
                if (GUILayout.Button("Entrar (Aprendiz)")) connection.StartLanClient(hostAddress.Trim());
            }
            else if (GUILayout.Button("Sair da partida"))
            {
                connection.Leave();
            }

            GUILayout.Space(8);
            GUILayout.Label(connection.Status);
            GUILayout.EndArea();
        }
    }
}
