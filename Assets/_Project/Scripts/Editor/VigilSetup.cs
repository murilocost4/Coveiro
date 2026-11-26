using OCoveiro.Data;
using OCoveiro.Player;
using OCoveiro.UI;
using OCoveiro.World;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OCoveiro.EditorTools
{
    /// <summary>
    /// Semana 5: altares de vigília, CheckpointManager (save/despertar), HUD definitivo e reanimar.
    /// Pode rodar de novo: completa o que falta sem duplicar.
    /// </summary>
    public static class VigilSetup
    {
        private const string Root = "Assets/_Project";
        private const string TestScenePath = Root + "/Scenes/TesteRede.unity";
        private const string PlayerPrefabPath = Root + "/Prefabs/Player.prefab";
        private const string StatsPath = Root + "/Data/AtributosJogador.asset";
        private const string MaterialsFolder = Root + "/Art/Materials";
        private const string ShrineModel = "Assets/ThirdParty/KayKit/Halloween/shrine_candles.fbx";
        private const float ShrineHeight = 1.7f;

        [MenuItem("O Coveiro/8. Montar a vigília: altares, save, reanimar e HUD (Semana 5)", priority = 42)]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) == null)
            {
                EditorUtility.DisplayDialog("O Coveiro", "Cena TesteRede não encontrada. Rode o item 3 antes.", "OK");
                return;
            }

            UpgradePlayerPrefab();

            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);

            if (Object.FindAnyObjectByType<CheckpointManager>() == null)
            {
                var vigil = new GameObject("Vigilia (checkpoint e save)");
                vigil.AddComponent<NetworkObject>();
                vigil.AddComponent<CheckpointManager>();
            }

            if (Object.FindAnyObjectByType<GameHUD>() == null)
                new GameObject("HUD").AddComponent<GameHUD>();

            if (Object.FindAnyObjectByType<VigilAltar>() == null)
            {
                CreateAltar(0, "Altar do Portão", true, new Vector3(0f, 0f, -7f), new Vector3(0f, 0f, 1f));
                CreateAltar(1, "Altar da Cripta", false, new Vector3(20f, 0f, 25f), new Vector3(-1f, 0f, -0.6f));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[O Coveiro] Vigília montada: 2 altares, CheckpointManager, HUD e reanimar. Aperte Play.");
        }

        // ================================================================ jogador

        private static void UpgradePlayerPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Debug.LogWarning("[O Coveiro] Player.prefab não encontrado. Rode os itens 2 a 6 antes.");
                return;
            }

            var stats = AssetDatabase.LoadAssetAtPath<PlayerStatsData>(StatsPath);
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);

            var interactor = root.GetComponent<PlayerInteractor>();
            if (interactor == null) interactor = root.AddComponent<PlayerInteractor>();
            AssignStats(interactor, stats);
            AssignStats(root.GetComponent<PlayerLife>(), stats);

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void AssignStats(Component component, PlayerStatsData stats)
        {
            if (component == null || stats == null) return;
            var serialized = new SerializedObject(component);
            var property = serialized.FindProperty("stats");
            if (property == null || property.objectReferenceValue != null) return;
            property.objectReferenceValue = stats;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================ altar

        internal static GameObject CreateAltar(int id, string displayName, bool start, Vector3 position, Vector3 facing)
        {
            var altar = new GameObject($"Altar {id} - {displayName}");
            altar.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing.normalized, Vector3.up));

            Bounds bounds = BuildVisual(altar.transform);

            var collider = altar.AddComponent<BoxCollider>();
            collider.center = altar.transform.InverseTransformPoint(bounds.center);
            collider.size = new Vector3(bounds.size.x * 0.8f, bounds.size.y, bounds.size.z * 0.8f);

            var flameObject = new GameObject("Chama");
            flameObject.transform.SetParent(altar.transform, false);
            flameObject.transform.position = new Vector3(position.x, bounds.max.y + 0.3f, position.z) + altar.transform.forward * 0.3f;
            var flame = flameObject.AddComponent<Light>();
            flame.type = LightType.Point;
            flame.range = 7f;
            flame.intensity = 0.6f;
            flame.color = new Color(0.55f, 0.6f, 0.75f);
            flame.shadows = LightShadows.None;

            var component = altar.AddComponent<VigilAltar>();
            var serialized = new SerializedObject(component);
            serialized.FindProperty("altarId").intValue = id;
            serialized.FindProperty("displayName").stringValue = displayName;
            serialized.FindProperty("isStartAltar").boolValue = start;
            serialized.FindProperty("flame").objectReferenceValue = flame;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return altar;
        }

        /// <summary>Modelo do santuário com velas (KayKit Halloween); sem ele, formas simples.</summary>
        private static Bounds BuildVisual(Transform parent)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ShrineModel);
            if (model != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
                instance.name = "Modelo";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;

                Bounds raw = RendererBounds(instance);
                if (raw.size.y > 0.01f) instance.transform.localScale = Vector3.one * (ShrineHeight / raw.size.y);
                foreach (var c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                return RendererBounds(instance);
            }

            var stone = GetMaterial("AltarPedra", new Color(0.36f, 0.35f, 0.37f));
            var wax = GetMaterial("AltarVela", new Color(0.95f, 0.88f, 0.7f));
            Part("Base", parent, new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.25f, 1.6f), stone, PrimitiveType.Cylinder);
            Part("Pedra", parent, new Vector3(0f, 0.9f, 0f), new Vector3(0.9f, 1.1f, 0.6f), stone, PrimitiveType.Cube);
            Part("Vela", parent, new Vector3(0f, 1.6f, 0.1f), new Vector3(0.12f, 0.15f, 0.12f), wax, PrimitiveType.Cylinder);
            return RendererBounds(parent.gameObject);
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position + Vector3.up * 0.8f, new Vector3(1f, 1.6f, 1f));
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        private static void Part(string name, Transform parent, Vector3 position, Vector3 scale, Material material, PrimitiveType shape)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Material GetMaterial(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder(Root + "/Art", "Materials");
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
