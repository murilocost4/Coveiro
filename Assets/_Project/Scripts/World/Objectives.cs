using OCoveiro.AI;
using UnityEngine;

namespace OCoveiro.World
{
    /// <summary>Um objetivo: o texto do HUD e, se houver, onde ele fica (para o minimapa).</summary>
    public struct Objective
    {
        public string Text;
        public bool HasTarget;
        public Vector3 Target;

        public static Objective None => new Objective { Text = string.Empty };

        public static Objective At(string text, Vector3 target) => new Objective { Text = text, HasTarget = true, Target = target };
        public static Objective Only(string text) => new Objective { Text = text };
    }

    /// <summary>
    /// "O que eu faço agora?" Calculado em cada PC a partir do progresso sincronizado e do que existe
    /// na cena (Guardião = capela, Viúva = Área 1, Sombra = cripta). Nada disso vai pela rede.
    /// </summary>
    public static class Objectives
    {
        private const string Hub = "Hub_Capela";
        private const string AreaOne = "Area1_CasaDaViuva";
        private const string Crypt = "Cripta_DoSino";

        public static Objective Current()
        {
            if (BellGuardian.Instance != null) return InChapel();

            foreach (var boss in BossBase.All)
            {
                if (boss is WidowBoss widow) return InWidowHouse(widow);
                if (boss is ShadowBoss shadow) return InCrypt(shadow);
            }
            return Objective.None;
        }

        private static Objective InChapel()
        {
            var guardian = BellGuardian.Instance;
            Vector3 guardianSpot = guardian.InteractionPoint;

            if (!Progress.Has(Progress.IntroSeen)) return Objective.At("Fale com o Guardião do Sino, dentro da capela", guardianSpot);
            if (!Progress.Has(Progress.AnchorWidow)) return Gate(AreaOne, "Vá à Casa da Viúva pelo portão do pátio");
            if (!Progress.Has(Progress.ChoiceWidow)) return Objective.At("Fale com o Guardião e escolha uma bênção", guardianSpot);
            if (!Progress.Has(Progress.ShadowDefeated)) return Gate(Crypt, "Desça pela escada da cripta, no fundo da capela");
            return Gate(Crypt, "Desça à cripta e toque o sino");
        }

        private static Objective InWidowHouse(WidowBoss widow)
        {
            if (widow.IsLaid) return Gate(Hub, "Volte à capela pelo portão do cemitério");
            switch (widow.State)
            {
                case WidowState.Kneeling: return Objective.At("Aproxime-se da Viúva e inicie o rito (E)", widow.transform.position);
                case WidowState.Rite: return Objective.Only("...");
                case WidowState.Dormant: return Objective.At("Encontre a Viúva Morra no quarto do filho, no fundo da casa", widow.transform.position);
                default: return Objective.Only("Derrote a Viúva Morra");
            }
        }

        private static Objective InCrypt(ShadowBoss shadow)
        {
            if (shadow.IsLaid)
            {
                var rope = BellRope.Instance;
                return rope != null ? Objective.At("Toque o sino (segure E na corda)", rope.InteractionPoint) : Objective.Only("Toque o sino");
            }
            if (shadow.State == ShadowState.Dormant) return Objective.At("Atravesse a cripta até o sino", shadow.transform.position);
            if (shadow.State == ShadowState.Reveal) return Objective.Only("...");
            return Objective.Only(shadow.Phase >= 2 ? "Derrote a Sombra (só a lanterna a revela)" : "Derrote a Sombra do Coveiro");
        }

        private static Objective Gate(string scene, string text)
        {
            var gate = SceneGate.FindByTarget(scene);
            return gate != null ? Objective.At(text, gate.transform.position) : Objective.Only(text);
        }
    }
}
