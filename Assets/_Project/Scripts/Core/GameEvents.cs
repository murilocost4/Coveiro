using System;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.Core
{
    /// <summary>
    /// Barramento de eventos do jogo (padrão Observer).
    /// Gameplay dispara, interface/áudio/save escutam — ninguém se referencia diretamente.
    /// Novos eventos (OnBossDefeated, OnRiteDone...) entram aqui nas próximas semanas.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<PlayerAppearance> OnPlayerSpawned;
        public static event Action<PlayerAppearance> OnPlayerDespawned;

        /// <summary>Aviso grande no meio da tela (título, subtítulo). Ex.: "VIGÍLIA RENOVADA".</summary>
        public static event Action<string, string> OnNotice;
        /// <summary>Os jogadores descansaram num altar (todos os PCs). Parâmetro: id do altar.</summary>
        public static event Action<int> OnAltarRest;

        /// <summary>Fala na legenda (personagem, frase, segundos). Personagem vazio = narração.</summary>
        public static event Action<string, string, float> OnDialogue;

        public static void RaiseDialogue(string speaker, string line, float seconds) => OnDialogue?.Invoke(speaker, line, seconds);
        public static void RaiseNotice(string title, string subtitle) => OnNotice?.Invoke(title, subtitle);
        public static void RaiseAltarRest(int altarId) => OnAltarRest?.Invoke(altarId);

        public static void RaisePlayerSpawned(PlayerAppearance player) => OnPlayerSpawned?.Invoke(player);
        public static void RaisePlayerDespawned(PlayerAppearance player) => OnPlayerDespawned?.Invoke(player);

        // Com "Enter Play Mode" rápido (sem recarregar o domínio), eventos estáticos sobreviveriam
        // entre um Play e outro. Isto limpa tudo a cada Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnPlayerSpawned = null;
            OnPlayerDespawned = null;
            OnNotice = null;
            OnAltarRest = null;
            OnDialogue = null;
        }
    }
}
