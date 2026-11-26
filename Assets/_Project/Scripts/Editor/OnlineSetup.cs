using OCoveiro.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OCoveiro.EditorTools
{
    /// <summary>
    /// Semana 4: coloca o menu principal (jogar sozinho / online com código / rede local) na cena de teste.
    /// Pode rodar de novo sem problema: se o menu já existe, não duplica.
    /// </summary>
    public static class OnlineSetup
    {
        private const string TestScenePath = "Assets/_Project/Scenes/TesteRede.unity";

        [MenuItem("O Coveiro/7. Adicionar menu principal (Semana 4)", priority = 41)]
        public static void AddMainMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) == null)
            {
                EditorUtility.DisplayDialog("O Coveiro", "Cena TesteRede não encontrada. Rode o item 3 antes.", "OK");
                return;
            }

            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);

            if (Object.FindAnyObjectByType<MainMenu>() == null)
            {
                var menu = new GameObject("MenuPrincipal");
                menu.AddComponent<MainMenu>();
                EditorSceneManager.MarkSceneDirty(scene);
            }

            EditorSceneManager.SaveScene(scene);
            Debug.Log("[O Coveiro] Menu principal adicionado à cena TesteRede. Aperte Play.");
        }
    }
}
