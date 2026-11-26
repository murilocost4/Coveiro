using System.IO;
using System.Linq;
using OCoveiro.AI;
using OCoveiro.Combat;
using OCoveiro.Core;
using OCoveiro.Data;
using OCoveiro.World;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static OCoveiro.EditorTools.AreaOneBuilder;

namespace OCoveiro.EditorTools
{
    /// <summary>
    /// Menus 11 a 13: a capela (hub, cena do menu), a cripta com a Sombra do Coveiro e o final,
    /// e um atalho que recria todas as cenas do jogo de uma vez.
    /// Usa as mesmas peças da Área 1 (AreaOneBuilder) e o "vestir" do AreaDressing.
    /// </summary>
    public static class StoryScenesBuilder
    {
        private const string HubPath = Root + "/Scenes/Hub_Capela.unity";
        private const string CryptPath = Root + "/Scenes/Cripta_DoSino.unity";
        private const string ShadowPrefabPath = Root + "/Prefabs/Chefes/SombraDoCoveiro.prefab";
        private const string ShadowDataPath = Root + "/Data/Chefes/SombraDoCoveiro.asset";
        private const string ShadowControllerPath = ModelSetup.ControllerFolder + "/Sombra.controller";
        private const string ShadowMaterialPath = Root + "/Art/Materials/Sombra.mat";
        private const string GuardianMaterialPath = Root + "/Art/Materials/GuardiaoFantasma.mat";
        private const string UnlitBlackPath = Root + "/Art/Materials/SemLuz.mat";
        private const string BronzePath = Root + "/Art/Materials/BronzeDoSino.mat";

        private static readonly string[] ShadowActions =
        {
            "Melee_1H_Attack_Slice_Horizontal", "Melee_1H_Attack_Slice_Diagonal", "Melee_1H_Attack_Chop",
            "Melee_2H_Attack_Chop", "Dodge_Backward", "Skeletons_Awaken_Standing", "Skeletons_Taunt_Longer",
            "Death_A", "Hit_A",
        };

        [MenuItem("O Coveiro/11. Criar o Hub (Capela do Sino)", priority = 45)]
        public static void BuildHubFromMenu() => BuildHub(true);

        [MenuItem("O Coveiro/12. Criar a Cripta (Sombra do Coveiro e final)", priority = 46)]
        public static void BuildCryptFromMenu() => BuildCrypt(true);

        [MenuItem("O Coveiro/13. Recriar todas as cenas do jogo (capela, área 1, cripta)", priority = 47)]
        public static void BuildAll()
        {
            if (!EditorUtility.DisplayDialog("O Coveiro", "Recriar a capela, a Área 1 e a cripta do zero? (as três cenas são sobrescritas)", "Recriar", "Cancelar"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildCrypt(false);
            AreaOneBuilder.Build(false);
            BuildHub(false);
            Debug.Log("[O Coveiro] Jogo completo montado. Abra Hub_Capela e aperte Play.");
        }

        private static bool Confirm(string path, string title, bool ask)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                EditorUtility.DisplayDialog("O Coveiro", "Player.prefab não encontrado. Rode os itens 2 a 8 antes.", "OK");
                return false;
            }
            if (!ask) return true;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null &&
                !EditorUtility.DisplayDialog("O Coveiro", $"A cena {title} já existe. Recriar do zero?", "Recriar", "Cancelar"))
                return false;
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        // ================================================================ hub: a capela

        public static void BuildHub(bool ask)
        {
            if (!Confirm(HubPath, "da capela", ask)) return;

            var scene = BeginScene();
            BuildInfrastructure();
            Ground(new Vector3(0f, 0f, 4f), new Vector2(80f, 70f), AreaDressing.GroundMaterial());

            var yard = Group("Patio da Capela");
            // Cerca do pátio, com o portão do cemitério no sul.
            Fence(yard, -16f, -14f, -16f, 20f);
            Fence(yard, 16f, -14f, 16f, 20f);
            Fence(yard, -16f, 20f, 16f, 20f);
            Fence(yard, -16f, -14f, -2.5f, -14f);
            Fence(yard, 2.5f, -14f, 16f, -14f);
            Prop(yard, Halloween + "arch_gate.fbx", new Vector3(0f, 0f, -14f), 0f, 1f, false);
            Blocker(yard, "Portao (bloqueio)", new Vector3(0f, 1.5f, -14f), new Vector3(5.4f, 3f, 0.6f)); // o arco é só visual
            AreaDressing.TileAlong(yard, Halloween + "path_A.fbx", new Vector3(0f, 0f, -13f), new Vector3(0f, 0f, 4f));

            Gate(yard, "Area1_CasaDaViuva", "Ir para a Casa da Viúva", "", "", new Vector3(0f, 0f, -12.5f), Vector3.forward);

            // ---- a capela
            var chapel = Group("Capela");
            const float low = 1.1f;
            string lowWall = Dungeon + "wall_half.fbx";
            string highWall = Dungeon + "wall.fbx";
            Wall(chapel, -8f, 4f, -1.6f, 4f, low, darkStone, lowWall, null, low);
            Wall(chapel, 1.6f, 4f, 8f, 4f, low, darkStone, lowWall, null, low);
            Wall(chapel, -8f, 4f, -8f, 17f, low, darkStone, lowWall, null, low);
            Wall(chapel, 8f, 4f, 8f, 17f, 4f, darkStone, highWall);
            Wall(chapel, -8f, 17f, 8f, 17f, 4f, darkStone, highWall);
            Prop(chapel, Dungeon + "pillar_decorated.fbx", new Vector3(-2.3f, 0f, 4f), 0f, 1f, true);
            Prop(chapel, Dungeon + "pillar_decorated.fbx", new Vector3(2.3f, 0f, 4f), 0f, 1f, true);
            AreaDressing.TileRect(chapel, Dungeon + "floor_tile_large.fbx", new Vector3(0f, 0f, 10.5f), new Vector2(16f, 13f));

            Prop(chapel, Halloween + "bench_decorated.fbx", new Vector3(-3.5f, 0f, 9.5f), 90f, 1f, true);
            Prop(chapel, Halloween + "bench.fbx", new Vector3(3.5f, 0f, 8f), 270f, 1f, true);
            Prop(chapel, Dungeon + "shelf_small_candles.fbx", new Vector3(7.3f, 0f, 9f), 270f, 1f, true);
            Prop(chapel, Halloween + "plaque_candles.fbx", new Vector3(0f, 0f, 16.4f), 180f, 1f, false);
            Candle(chapel, new Vector3(0f, 1.6f, 16f), 2f);
            Candle(chapel, new Vector3(7f, 1.6f, 9f), 1.4f);
            Candle(chapel, new Vector3(-7f, 1.4f, 14f), 1.2f);

            CreateAltar(10, "Altar da Capela", true, new Vector3(-5f, 0f, 7f), Vector3.right);

            // O laço de cabelo (pista do twist), esquecido no banco.
            Inscribe(chapel, "Laço no banco", new Vector3(-3.5f, 0.6f, 9.5f), "Examinar o banco", "", new[]
            {
                "Um laço de fita vermelha, de criança, esquecido no banco.",
                "Você o guarda no bolso. Não lembra de quem é.",
            });

            BuildGuardian(chapel, new Vector3(3f, 0f, 13f));

            // Alçapão da cripta: um buraco escuro no chão com grade (fechada até a primeira âncora).
            var cryptGate = Gate(chapel, "Cripta_DoSino", "Descer à cripta", OCoveiro.World.Progress.AnchorWidow,
                 "Uma grade fechada. Algo ainda prende o sino.", new Vector3(5f, 0f, 14.2f), Vector3.back);
            BuildHatch(chapel, cryptGate, new Vector3(5f, 0f, 14.2f), 2.4f);

            // ---- a torre do sino (ao fundo) e o sino rachado
            var tower = Group("Torre do Sino");
            var towerBlock = Cube(tower, "Torre", new Vector3(0f, 7f, 19.5f), new Vector3(4f, 14f, 3f), darkStone);
            Object.DestroyImmediate(towerBlock.GetComponent<Collider>());
            var bell = Bell(tower, new Vector3(0f, 15.2f, 19.5f), 1.4f);
            var bellLight = Candle(tower, new Vector3(0f, 14.5f, 17.5f), 2.5f);
            bellLight.color = new Color(0.6f, 0.7f, 1f);
            bellLight.range = 8f;

            // O túmulo pequeno, sem nome, que a lanterna não ilumina (material sem luz).
            var grave = Prop(yard, Halloween + "gravemarker_B.fbx", new Vector3(-11f, 0f, 9f), 160f, 0.6f, true);
            if (grave != null)
                foreach (var r in grave.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = Enumerable.Repeat(UnlitBlack(), r.sharedMaterials.Length).ToArray();
            Inscribe(yard, "Túmulo sem nome", new Vector3(-11f, 0.5f, 9f), "Examinar o túmulo", "", new[]
            {
                "Um túmulo pequeno. Sem nome.",
                "A luz da lanterna escorrega por ele, como se não quisesse tocar.",
            });

            // ---- o resto do pátio
            var random = new System.Random(4242);
            string[] graves = { "grave_A", "grave_B", "gravestone", "gravemarker_A", "grave_A_destroyed" };
            foreach (var spot in new[]
            {
                new Vector3(-12f, 0f, -8f), new Vector3(-9f, 0f, -9f), new Vector3(-12.5f, 0f, -3f), new Vector3(-9.5f, 0f, -1f),
                new Vector3(10f, 0f, -9f), new Vector3(12.5f, 0f, -6f), new Vector3(9.5f, 0f, -3f), new Vector3(12f, 0f, 1f),
                new Vector3(-12.5f, 0f, 14f), new Vector3(11.5f, 0f, 13f), new Vector3(12.5f, 0f, 8f),
            })
                Prop(yard, Halloween + graves[random.Next(graves.Length)] + ".fbx", spot, 180f + random.Next(-15, 15), 1f, true);

            Prop(yard, Halloween + "tree_dead_large_decorated.fbx", new Vector3(-13.5f, 0f, -12f), 30f, 1f, true);
            Prop(yard, Halloween + "tree_dead_medium.fbx", new Vector3(13.5f, 0f, -12.5f), 200f, 1f, true);
            Prop(yard, Halloween + "pumpkin_orange_jackolantern.fbx", new Vector3(-2.5f, 0f, -12f), 160f, 1f, false);
            Candle(yard, new Vector3(-2.5f, 0.5f, -12f), 1.1f).range = 4f;
            LampPost(yard, new Vector3(-3f, 0f, -5f));
            LampPost(yard, new Vector3(3f, 0f, 1.5f));
            Frame(new Vector2(-30f, 30f), new Vector2(-26f, 34f), new Rect(-17f, -15f, 34f, 36f), 60);

            var air = Group("Atmosfera (particulas)");
            AreaDressing.GroundMist(air, new Vector3(0f, 0.3f, 2f), new Vector3(32f, 0.4f, 34f));
            AreaDressing.Fireflies(air, new Vector3(0f, 1.3f, -4f), new Vector3(30f, 2f, 18f), new Color(0.8f, 1f, 0.55f), 4f);
            AreaDressing.Fireflies(air, new Vector3(0f, 1.8f, 10.5f), new Vector3(14f, 2.4f, 12f), new Color(1f, 0.78f, 0.5f), 2f);

            // A câmera do menu já mostra a capela.
            var cam = Camera.main;
            if (cam != null) cam.transform.position = new Vector3(-12f, 15f, -10f);
            if (cam != null) cam.transform.LookAt(new Vector3(0f, 1f, 8f));

            SetupWizard.EnsureNavMesh();
            EditorSceneManager.SaveScene(scene, HubPath);
            FinalizeNetworkObjects(HubPath);
            ApplySceneOrder();
            Debug.Log($"[O Coveiro] Capela criada em {HubPath} (primeira cena da build: é a cena do menu).");
        }

        private static void BuildGuardian(Transform parent, Vector3 position)
        {
            var root = new GameObject("Guardiao do Sino");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.back));
            var body = new GameObject("Corpo").transform;
            body.SetParent(root.transform, false);
            body.localPosition = Vector3.up * 0.35f;

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelSetup.KayKit + "/Characters/Knight.fbx");
            if (asset != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, body);
                ModelSetup.FitModel(model.transform, 2.1f);
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ModelSetup.ControllerFolder + "/Jogador.controller");
                if (controller != null) ModelSetup.SetupAnimator(model, controller);
                var material = GetMaterial(GuardianMaterialPath, () => MakeTransparent(
                    AssetDatabase.LoadAssetAtPath<Texture2D>(ModelSetup.KayKit + "/Characters/knight_texture.png"),
                    new Color(0.7f, 0.85f, 1f, 0.7f), new Color(0.2f, 0.32f, 0.5f)));
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            var glow = Candle(root.transform, position + Vector3.up * 1.6f, 1.6f);
            glow.color = new Color(0.6f, 0.75f, 1f);
            glow.range = 5f;

            var guardian = root.AddComponent<BellGuardian>();
            SetRef(guardian, "body", body);
        }

        // ================================================================ a cripta

        public static void BuildCrypt(bool ask)
        {
            if (!Confirm(CryptPath, "da cripta", ask)) return;

            var data = GetOrCreateShadowData();
            var shadowPrefab = GetOrCreateShadowPrefab(data);

            var scene = BeginScene();
            BuildInfrastructure();
            Ground(new Vector3(0f, 0f, 24f), new Vector2(40f, 70f), darkStone);
            // Sob a terra: quase nada da lua chega aqui.
            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional) light.intensity = 0.2f;
            RenderSettings.ambientSkyColor *= 0.6f;
            RenderSettings.ambientEquatorColor *= 0.6f;
            RenderSettings.fogDensity = 0.03f;

            var halls = Group("Galerias");
            string lowWall = Dungeon + "wall_half.fbx";
            string highWall = Dungeon + "wall.fbx";
            const float low = 1.1f;
            // Entrada (z 0–14)
            Wall(halls, -5f, -3f, 5f, -3f, low, darkStone, lowWall, null, low);
            Wall(halls, -5f, -3f, -5f, 14f, low, darkStone, lowWall, null, low);
            Wall(halls, 5f, -3f, 5f, 14f, 4f, darkStone, highWall);
            Wall(halls, -5f, 14f, -3f, 14f, low, darkStone, lowWall, null, low);
            Wall(halls, 3f, 14f, 5f, 14f, 4f, darkStone, highWall);
            // Corredor (z 14–30)
            Wall(halls, -3f, 14f, -3f, 30f, low, darkStone, lowWall, null, low);
            Wall(halls, 3f, 14f, 3f, 30f, 4f, darkStone, highWall);
            AreaDressing.TileRect(halls, Dungeon + "floor_tile_large.fbx", new Vector3(0f, 0f, 5.5f), new Vector2(10f, 17f));
            AreaDressing.TileRect(halls, Dungeon + "floor_tile_small_broken_A.fbx", new Vector3(0f, 0f, 22f), new Vector2(6f, 16f));

            Prop(halls, Dungeon + "stairs_walled.fbx", new Vector3(0f, 0f, -2.2f), 0f, 1f, true);
            Gate(halls, "Hub_Capela", "Subir à capela", "", "", new Vector3(0f, 0f, -1.5f), Vector3.forward);
            CreateAltar(20, "Escada da Cripta", true, new Vector3(-2.5f, 0f, 4f), Vector3.right);

            Prop(halls, Halloween + "coffin_decorated.fbx", new Vector3(3.6f, 0f, 7f), 90f, 1f, true);
            Prop(halls, Halloween + "coffin.fbx", new Vector3(3.6f, 0f, 10.5f), 90f, 1f, true);
            Prop(halls, Halloween + "ribcage.fbx", new Vector3(-1.5f, 0f, 18f), 40f, 1f, false);
            Prop(halls, Dungeon + "rubble_half.fbx", new Vector3(1.8f, 0f, 25f), 120f, 1f, true);
            Candle(halls, new Vector3(4.2f, 1.6f, 4f), 1.4f);
            Candle(halls, new Vector3(-4.2f, 1.4f, 12f), 1.1f);
            Candle(halls, new Vector3(2.4f, 1.6f, 20f), 1f);

            Inscribe(halls, "Inscrição", new Vector3(2.5f, 1f, 18f), "Ler a inscrição", "", new[]
            {
                "\"A Ordem da Vigília toca o sino por cada morto. Por todos.\"",
                "\"Sem exceção.\"",
            });
            Inscribe(halls, "Laço", new Vector3(-2f, 0.3f, 27f), "Examinar", "", new[]
            {
                "Outro laço de fita vermelha, igual ao do banco da capela.",
                "Desta vez você lembra: foi você quem amarrou.",
            });

            // ---- a arena: a cripta sob a capela, com o sino suspenso
            var parent = Group("Arena da Sombra");
            Wall(parent, -10f, 30f, -1.6f, 30f, low, darkStone, lowWall, null, low);
            Wall(parent, 1.6f, 30f, 10f, 30f, low, darkStone, lowWall, null, low);
            Wall(parent, -10f, 30f, -10f, 50f, low, darkStone, lowWall, null, low);
            Wall(parent, 10f, 30f, 10f, 50f, 4f, darkStone, highWall);
            Wall(parent, -10f, 50f, 10f, 50f, 4f, darkStone, highWall);
            AreaDressing.TileRect(parent, Dungeon + "floor_tile_large_rocks.fbx", new Vector3(0f, 0f, 40f), new Vector2(20f, 20f));

            var arenaObject = new GameObject("Arena (cripta)");
            arenaObject.transform.SetParent(parent, false);
            arenaObject.transform.position = new Vector3(0f, 0f, 40f);
            var arena = arenaObject.AddComponent<BossArena>();
            var entry = Marker(arenaObject.transform, "Entrada", new Vector3(0f, 0f, 32.5f));

            var lights = new System.Collections.Generic.List<Light>();
            foreach (var spot in new[]
            {
                new Vector3(-9.2f, 1.5f, 34f), new Vector3(-9.2f, 1.5f, 40f), new Vector3(-9.2f, 1.5f, 46f),
                new Vector3(9.2f, 1.7f, 34f), new Vector3(9.2f, 1.7f, 40f), new Vector3(9.2f, 1.7f, 46f),
                new Vector3(-5f, 1.7f, 49.2f), new Vector3(5f, 1.7f, 49.2f),
            })
            {
                Prop(parent, Halloween + "candle_triple.fbx", new Vector3(spot.x, 0f, spot.z), 0f, 1f, false);
                lights.Add(Candle(parent, spot, 1.7f));
            }

            // O sino suspenso e a corda (que só aparece no fim).
            var bell = Bell(parent, new Vector3(0f, 7.5f, 42f), 2.2f);
            var bellLight = Candle(parent, new Vector3(0f, 5.5f, 40f), 1.5f);
            bellLight.color = new Color(0.55f, 0.6f, 0.9f);
            bellLight.range = 9f;
            BuildRope(parent, new Vector3(0f, 0f, 42f));

            var gate = Cube(parent, "Nevoa da Porta", new Vector3(0f, 1.5f, 30f), new Vector3(3.2f, 3f, 0.3f), GetFogMaterial());
            gate.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            gate.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            gate.SetActive(false);

            var so = new SerializedObject(arena);
            so.FindProperty("size").vector3Value = new Vector3(19f, 4f, 19f);
            so.FindProperty("entryPoint").objectReferenceValue = entry;
            so.FindProperty("gate").objectReferenceValue = gate;
            SetArray(so.FindProperty("candles"), lights.Cast<Object>().ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            var air = Group("Atmosfera (particulas)");
            AreaDressing.GroundMist(air, new Vector3(0f, 0.3f, 40f), new Vector3(19f, 0.4f, 19f));
            AreaDressing.Fireflies(air, new Vector3(0f, 2f, 40f), new Vector3(18f, 3f, 18f), new Color(0.75f, 0.8f, 1f), 3f);

            // ---- inimigos e a Sombra (raiz da cena: objetos de rede)
            var errante = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/Errante.prefab");
            var espectro = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/Espectro.prefab");
            Enemy(errante, "Errante (entrada)", new Vector3(1.5f, 0f, 11f), 180f);
            Enemy(espectro, "Espectro (corredor)", new Vector3(0f, 0f, 20f), 180f);
            Enemy(errante, "Errante (corredor)", new Vector3(-1f, 0f, 26f), 180f);

            var shadow = (GameObject)PrefabUtility.InstantiatePrefab(shadowPrefab);
            shadow.name = "Sombra do Coveiro";
            shadow.transform.SetPositionAndRotation(new Vector3(0f, 0f, 38f), Quaternion.LookRotation(Vector3.back));
            var boss = shadow.GetComponent<ShadowBoss>();
            SetRef(boss, "arena", arena);
            SetRef(arena, "boss", boss);

            SetupWizard.EnsureNavMesh();
            EditorSceneManager.SaveScene(scene, CryptPath);
            FinalizeNetworkObjects(CryptPath);
            ApplySceneOrder();
            Debug.Log($"[O Coveiro] Cripta criada em {CryptPath}.");
        }

        private static void BuildRope(Transform parent, Vector3 position)
        {
            var root = new GameObject("Corda do Sino");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var rope = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rope.name = "Corda";
            Object.DestroyImmediate(rope.GetComponent<Collider>());
            rope.transform.SetParent(visual.transform, false);
            rope.transform.localPosition = new Vector3(0f, 3.4f, 0f);
            rope.transform.localScale = new Vector3(0.08f, 3.2f, 0.08f);
            rope.GetComponent<Renderer>().sharedMaterial = wood;
            visual.SetActive(false);

            var glow = Candle(root.transform, position + Vector3.up * 1.2f, 0f);
            glow.color = new Color(1f, 0.85f, 0.6f);
            glow.range = 6f;

            var component = root.AddComponent<BellRope>();
            SetRef(component, "visual", visual);
            SetRef(component, "glow", glow);
        }

        // ================================================================ a Sombra: dados, controller e prefab

        private static ShadowData GetOrCreateShadowData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ShadowData>(ShadowDataPath);
            if (data != null) return data;
            EnsureFolder(Path.GetDirectoryName(ShadowDataPath));
            data = ScriptableObject.CreateInstance<ShadowData>();
            AssetDatabase.CreateAsset(data, ShadowDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static GameObject GetOrCreateShadowPrefab(ShadowData data)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(ShadowPrefabPath);
            if (existing != null) return existing;
            EnsureFolder(Path.GetDirectoryName(ShadowPrefabPath));

            var root = new GameObject("SombraDoCoveiro");
            root.AddComponent<NetworkObject>();
            var netTransform = root.AddComponent<NetworkTransform>();
            netTransform.SyncRotAngleX = false;
            netTransform.SyncRotAngleZ = false;
            netTransform.SyncScaleX = netTransform.SyncScaleY = netTransform.SyncScaleZ = false;

            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.95f, 0f);
            collider.height = 1.9f;
            collider.radius = 0.45f;
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            var health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemies;
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            SetRef(root.AddComponent<ShadowBoss>(), "data", data);
            root.AddComponent<CharacterAnimator>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var material = GetMaterial(ShadowMaterialPath, () => MakeTransparent(null,
                new Color(0.04f, 0.03f, 0.06f, 0.93f), new Color(0.14f, 0.03f, 0.2f)));

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelSetup.KayKit + "/Characters/Rogue_Hooded.fbx");
            if (asset != null)
            {
                ModelSetup.ReimportIfNeeded();
                var controller = ModelSetup.BuildController(ShadowControllerPath, ModelSetup.LoadClips(),
                    "Idle_A", "Walking_A", "Running_A", 1.8f, 5f, ShadowActions);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, visual);
                model.name = "Modelo";
                ModelSetup.FitModel(model.transform, 1.95f);
                ModelSetup.SetupAnimator(model, controller);
            }

            // A mesma pá do jogador, na mão direita.
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var shovel = player != null ? ModelSetup.FindDeep(player.transform, "Pa") : null;
            if (shovel != null)
            {
                var copy = Object.Instantiate(shovel.gameObject, root.transform);
                copy.name = "Pa";
                foreach (var c in copy.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                var attachment = root.AddComponent<HandAttachment>();
                var so = new SerializedObject(attachment);
                so.FindProperty("item").objectReferenceValue = copy.transform;
                so.FindProperty("boneName").stringValue = "handslot.r";
                so.FindProperty("localEuler").vector3Value = new Vector3(-90f, 0f, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            root.AddComponent<ShadowVisual>(); // depois do modelo: guarda as cores dos materiais
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ShadowPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ================================================================ peças

        /// <summary>Collider invisível (fecha uma passagem que o modelo deixa aberta).</summary>
        private static void Blocker(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>
        /// Alçapão para descer: um buraco preto no chão (material sem luz), grade fechada ou aberta conforme
        /// o progresso, uma luz que pulsa quando abre e um collider para ninguém "cair" dentro.
        /// </summary>
        private static void BuildHatch(Transform parent, SceneGate gate, Vector3 center, float size)
        {
            var root = new GameObject("Alcapao da Cripta");
            root.transform.SetParent(parent, false);
            root.transform.position = center;

            var pit = Cube(root.transform, "Buraco", center + Vector3.up * 0.02f, new Vector3(size, 0.02f, size), UnlitBlack());
            Object.DestroyImmediate(pit.GetComponent<Collider>());

            var closed = new GameObject("Grade fechada");
            closed.transform.SetParent(root.transform, false);
            AreaDressing.TileRect(closed.transform, Dungeon + "floor_tile_big_grate.fbx", center, new Vector2(size, size), 0.06f);
            var open = new GameObject("Grade aberta");
            open.transform.SetParent(root.transform, false);
            AreaDressing.TileRect(open.transform, Dungeon + "floor_tile_big_grate_open.fbx", center, new Vector2(size, size), 0.06f);
            open.SetActive(false);

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.6f, 0f);
            box.size = new Vector3(size, 1.2f, size);

            var glow = Candle(root.transform, center + Vector3.up * 1.4f, 0f);
            glow.color = new Color(0.6f, 0.75f, 1f);
            glow.range = 5f;

            var visual = root.AddComponent<GateVisual>();
            var so = new SerializedObject(visual);
            so.FindProperty("gate").objectReferenceValue = gate;
            so.FindProperty("closedVisual").objectReferenceValue = closed;
            so.FindProperty("openVisual").objectReferenceValue = open;
            so.FindProperty("glow").objectReferenceValue = glow;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Ground(Vector3 center, Vector2 size, Material material)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Chao";
            ground.transform.position = center;
            ground.transform.localScale = new Vector3(size.x / 10f, 1f, size.y / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static GameObject Cube(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube;
        }

        /// <summary>Sino de bronze feito de formas simples (corpo, boca e badalo).</summary>
        private static GameObject Bell(Transform parent, Vector3 position, float size)
        {
            var bronze = GetMaterial(BronzePath, () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", new Color(0.45f, 0.32f, 0.16f));
                m.SetFloat("_Metallic", 0.85f);
                m.SetFloat("_Smoothness", 0.45f);
                return m;
            });
            var root = new GameObject("Sino");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            void Part(PrimitiveType type, Vector3 local, Vector3 scale)
            {
                var part = GameObject.CreatePrimitive(type);
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = local * size;
                part.transform.localScale = scale * size;
                part.GetComponent<Renderer>().sharedMaterial = bronze;
            }

            Part(PrimitiveType.Sphere, new Vector3(0f, 0.35f, 0f), new Vector3(0.8f, 0.6f, 0.8f));
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.85f, 0.35f, 0.85f));
            Part(PrimitiveType.Cylinder, new Vector3(0f, -0.38f, 0f), new Vector3(1.05f, 0.05f, 1.05f));
            Part(PrimitiveType.Sphere, new Vector3(0f, -0.55f, 0f), new Vector3(0.22f, 0.22f, 0.22f)); // badalo
            return root;
        }

        private static void Inscribe(Transform parent, string name, Vector3 position, string prompt, string speaker, string[] lines)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var inscription = go.AddComponent<Inscription>();
            var so = new SerializedObject(inscription);
            so.FindProperty("prompt").stringValue = prompt;
            so.FindProperty("speaker").stringValue = speaker;
            SetStrings(so.FindProperty("lines"), lines);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetStrings(SerializedProperty property, string[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        /// <summary>Árvores de outono fora da área jogável (moldura), evitando o retângulo do pátio.</summary>
        private static void Frame(Vector2 xRange, Vector2 zRange, Rect keepOut, int count)
        {
            var parent = Group("Moldura (arvores)");
            var random = new System.Random(99);
            string[] trees =
            {
                "tree_pine_orange_large", "tree_pine_orange_medium", "tree_pine_yellow_large",
                "tree_pine_yellow_medium", "tree_dead_large", "tree_dead_medium",
            };
            int placed = 0, attempts = 0;
            while (placed < count && attempts++ < count * 20)
            {
                float x = Mathf.Lerp(xRange.x, xRange.y, (float)random.NextDouble());
                float z = Mathf.Lerp(zRange.x, zRange.y, (float)random.NextDouble());
                if (keepOut.Contains(new Vector2(x, z))) continue;
                if (Mathf.Abs(x) < 4f && z > 16f && z < 24f) continue; // não cobrir a torre
                Prop(parent, Halloween + trees[random.Next(trees.Length)] + ".fbx", new Vector3(x, 0f, z),
                     (float)random.NextDouble() * 360f, 0.9f + (float)random.NextDouble() * 0.6f, false);
                placed++;
            }
        }

        private static Material UnlitBlack() => GetMaterial(UnlitBlackPath, () =>
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", new Color(0.015f, 0.015f, 0.02f));
            return m;
        });

        private static Material GetMaterial(string path, System.Func<Material> create)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = create();
            EnsureFolder(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
