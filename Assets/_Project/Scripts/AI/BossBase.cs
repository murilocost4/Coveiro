using System.Collections.Generic;
using OCoveiro.Combat;
using Unity.Netcode;
using UnityEngine;

namespace OCoveiro.AI
{
    /// <summary>
    /// O que todo chefe tem em comum (Viúva, Sombra do Coveiro, Sir Aldric no futuro):
    /// nome, vida, fase, se está em luta, se já foi vencido e como volta ao começo.
    /// HUD (barra de vida), música, arena e altares só conversam com esta classe — não precisam
    /// saber qual chefe é (polimorfismo).
    /// </summary>
    public abstract class BossBase : NetworkBehaviour
    {
        private static readonly List<BossBase> all = new List<BossBase>();

        public static IReadOnlyList<BossBase> All => all;

        /// <summary>O chefe em luta agora. Null = nenhum.</summary>
        public static BossBase Engaged
        {
            get
            {
                foreach (var boss in all)
                    if (boss != null && boss.IsEngaged) return boss;
                return null;
            }
        }

        public abstract string DisplayName { get; }
        public abstract Health Health { get; }
        public abstract int Phase { get; }
        /// <summary>Luta acontecendo (névoa fechada, música do chefe).</summary>
        public abstract bool IsEngaged { get; }
        /// <summary>Vencido para sempre (sepultado / dissipado).</summary>
        public abstract bool IsLaid { get; }
        /// <summary>Mostrar a barra de vida grande (some durante cenas).</summary>
        public virtual bool ShowHealthBar => IsEngaged;
        /// <summary>Texto ao lado do nome na fase 2.</summary>
        public virtual string PhaseTwoLabel => "FÚRIA";
        /// <summary>Host: volta ao começo da luta (todos caíram / descansaram no altar).</summary>
        public abstract void ResetServer();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => all.Clear();

        protected void RegisterBoss()
        {
            if (!all.Contains(this)) all.Add(this);
        }

        protected void UnregisterBoss() => all.Remove(this);
    }
}
