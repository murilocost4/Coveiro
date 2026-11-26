using System.Collections.Generic;
using System.IO;
using System.Linq;
using OCoveiro.AI;
using OCoveiro.Combat;
using OCoveiro.Core;
using OCoveiro.Data;
using OCoveiro.Network;
using OCoveiro.UI;
using OCoveiro.World;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OCoveiro.EditorTools
{
    /// <summary>
    /// Menu "O Coveiro / 9. Criar a Área 1 (Casa da Viúva)".
    /// Monta, por código, a primeira área jogável de ponta a ponta:
    /// cemitério (altar inicial) → caminho → casa da Viúva (altar da sala) → quarto do filho (chefe e rito).
    /// Também cria a Viúva Morra (prefab, dados e Animator Controller).
    /// É um "greybox com arte": paredes simples + props do KayKit. Pode ser ajustado à mão depois;
    /// rodar de novo RECRIA a cena (pergunta antes).
    /// </summary>
    public static class AreaOneBuilder
    {
        internal const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/Area1_CasaDaViuva.unity";
        internal const string PlayerPrefabPath = Root + "/Prefabs/Player.prefab";
        internal const string EnemyFolder = Root + "/Prefabs/Inimigos";
        private const string BossPrefabPath = Root + "/Prefabs/Chefes/ViuvaMorra.prefab";
        private const string BossDataPath = Root + "/Data/Chefes/ViuvaMorra.asset";
        private const string BossControllerPath = ModelSetup.ControllerFolder + "/Viuva.controller";
        private const string BossMaterialPath = Root + "/Art/Materials/ViuvaFantasma.mat";
        private const string FogMaterialPath = Root + "/Art/Materials/NevoaDaPorta.mat";
        internal const string Halloween = ModelSetup.KayKit + "/Halloween/";
        internal const string Dungeon = ModelSetup.KayKit + "/Dungeon/";

        private static readonly string[] BossActions =
        {
            "Sit_Floor_StandUp", "Sit_Floor_Down", "Melee_2H_Attack_Slice", "Skeletons_Taunt_Longer",
            "Skeletons_Taunt", "Melee_1H_Attack_Stab", "Spawn_Air", "Hit_A",
        };

        internal static Material stone;
        internal static Material darkStone;
        internal static Material wood;
        internal static Transform scenery;

        [MenuItem("O Coveiro/9. Criar a Área 1 (Casa da Viúva)", priority = 43)]
        public static void BuildFromMenu() => Build(true);

        public static void Build(bool ask)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                EditorUtility.DisplayDialog("O Coveiro", "Player.prefab não encontrado. Rode os itens 2 a 8 antes.", "OK");
                return;
            }
            if (ask && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("O Coveiro", "A cena da Área 1 já existe. Recriar do zero?", "Recriar", "Cancelar"))
                return;
            if (ask && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var espectro = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/Espectro.prefab");
            var bossData = GetOrCreateBossData(espectro);
            var bossPrefab = GetOrCreateBossPrefab(bossData);

            var scene = BeginScene();
            BuildInfrastructure();

            // ---- mundo
            BuildGround();
            BuildCemetery();
            BuildPath();
            BuildHouse();
            var arena = BuildChildRoom();
            FrameTrees();
            Atmosphere();

            // Volta para a capela (atrás do altar inicial).
            Gate(scenery, "Hub_Capela", "Voltar à capela", "", "", new Vector3(0f, 0f, -9.2f), Vector3.forward);
            Prop(scenery, Halloween + "fence_gate.fbx", new Vector3(0f, 0f, -10f), 0f, 1f, false);

            // ---- inimigos e chefe (na raiz da cena: objetos de rede)
            PlaceEnemies();
            var boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
            boss.name = "Viúva Morra";
            boss.transform.SetPositionAndRotation(new Vector3(0f, 0f, 72f), Quaternion.LookRotation(Vector3.back));
            var widow = boss.GetComponent<WidowBoss>();
            SetRef(widow, "arena", arena);
            SetRef(arena, "boss", widow);

            SetupWizard.EnsureNavMesh();

            EditorSceneManager.SaveScene(scene, ScenePath);
            FinalizeNetworkObjects(ScenePath);
            ApplySceneOrder();
            Debug.Log($"[O Coveiro] Área 1 criada em {ScenePath}. Aperte Play.");
        }

        // ================================================================ peças comuns a todas as cenas do jogo

        /// <summary>Cena vazia nova + materiais básicos + raiz "Cenario".</summary>
        internal static UnityEngine.SceneManagement.Scene BeginScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            stone = SetupWizard.GetOrCreateMaterial("Pedra", new Color(0.32f, 0.32f, 0.34f));
            darkStone = SetupWizard.GetOrCreateMaterial("PedraEscura", new Color(0.2f, 0.2f, 0.22f));
            wood = SetupWizard.GetOrCreateMaterial("Madeira", new Color(0.28f, 0.2f, 0.14f));
            scenery = new GameObject("Cenario").transform;
            return scene;
        }

        /// <summary>
        /// Câmera, luz, rede, menu, HUD e o objeto da vigília (checkpoint + história).
        /// Rede, menu e HUD passam de uma cena para a outra (PersistAcrossScenes): toda cena tem os seus,
        /// para dar Play direto nela, mas a cópia que chega de outra cena vence.
        /// </summary>
        internal static void BuildInfrastructure()
        {
            SetupWizard.BuildAtmosphere();
            SetupWizard.BuildCamera();
            AreaDressing.SetupLighting();

            SetupWizard.BuildNetworkManager(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
            var networkManager = Object.FindAnyObjectByType<NetworkManager>();
            networkManager.NetworkConfig.EnableSceneManagement = true;
            var espectro = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/Espectro.prefab");
            var registrar = networkManager.gameObject.AddComponent<NetworkPrefabRegistrar>();
            SetArray(registrar, "prefabs", espectro != null ? new Object[] { espectro } : new Object[0]);
            Persist(networkManager.gameObject, "rede");

            var menu = new GameObject("MenuPrincipal");
            Persist(menu, "menu");
            menu.AddComponent<MainMenu>();
            var hud = new GameObject("HUD");
            Persist(hud, "hud");
            hud.AddComponent<GameHUD>();

            var vigil = new GameObject("Vigilia (checkpoint, save e historia)");
            vigil.AddComponent<NetworkObject>();
            vigil.AddComponent<CheckpointManager>();
            vigil.AddComponent<StoryDirector>();
        }

        private static void Persist(GameObject go, string key)
        {
            var persist = go.AddComponent<PersistAcrossScenes>();
            var so = new SerializedObject(persist);
            so.FindProperty("key").stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Objetos de rede criados numa cena ainda não salva ficam com a identidade (GlobalObjectIdHash) zerada,
        /// e o Netcode não os reconhece como "colocados na cena". Depois de salvar, reabre a cena e pede
        /// a cada NetworkObject para recalcular a identidade (o mesmo que a Unity faz ao editar no Inspector).
        /// </summary>
        internal static void FinalizeNetworkObjects(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var validate = typeof(NetworkObject).GetMethod("OnValidate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            foreach (var networkObject in Object.FindObjectsByType<NetworkObject>())
            {
                validate?.Invoke(networkObject, null);
                EditorUtility.SetDirty(networkObject);
                if (PrefabUtility.IsPartOfPrefabInstance(networkObject))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(networkObject);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Portão para outra cena (com chegada à frente dele).</summary>
        internal static SceneGate Gate(Transform parent, string targetScene, string prompt, string requiredFlag,
                                       string lockedReason, Vector3 position, Vector3 facing)
        {
            var go = new GameObject($"Portao para {targetScene}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var gate = go.AddComponent<SceneGate>();
            var so = new SerializedObject(gate);
            so.FindProperty("targetScene").stringValue = targetScene;
            so.FindProperty("prompt").stringValue = prompt;
            so.FindProperty("requiredFlag").stringValue = requiredFlag;
            so.FindProperty("lockedReason").stringValue = lockedReason;
            so.ApplyModifiedPropertiesWithoutUndo();
            return gate;
        }

        /// <summary>Ordem da build: capela (menu) → Área 1 → cripta → cena de teste.</summary>
        internal static void ApplySceneOrder()
        {
            string[] order =
            {
                Root + "/Scenes/Hub_Capela.unity", ScenePath, Root + "/Scenes/Cripta_DoSino.unity", Root + "/Scenes/TesteRede.unity",
            };
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (string path in order)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) scenes.Add(new EditorBuildSettingsScene(path, true));
            foreach (var existing in EditorBuildSettings.scenes)
                if (scenes.All(s => s.path != existing.path)) scenes.Add(existing);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================ chefe: dados, controller e prefab

        private static BossData GetOrCreateBossData(GameObject summon)
        {
            var data = AssetDatabase.LoadAssetAtPath<BossData>(BossDataPath);
            if (data == null)
            {
                EnsureFolder(Path.GetDirectoryName(BossDataPath));
                data = ScriptableObject.CreateInstance<BossData>();
                AssetDatabase.CreateAsset(data, BossDataPath);
            }
            if (data.summonPrefab == null) data.summonPrefab = summon;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static GameObject GetOrCreateBossPrefab(BossData data)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            if (existing != null) return existing;
            EnsureFolder(Path.GetDirectoryName(BossPrefabPath));

            var root = new GameObject("ViuvaMorra");
            root.AddComponent<NetworkObject>();
            var netTransform = root.AddComponent<NetworkTransform>();
            netTransform.SyncRotAngleX = false;
            netTransform.SyncRotAngleZ = false;
            netTransform.SyncScaleX = netTransform.SyncScaleY = netTransform.SyncScaleZ = false;

            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 1.3f, 0f);
            collider.height = 2.6f;
            collider.radius = 0.7f;
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            var health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemies;
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            SetRef(root.AddComponent<WidowBoss>(), "data", data);
            root.AddComponent<CharacterAnimator>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            BuildBossModel(visual);

            root.AddComponent<WidowVisual>(); // depois do modelo: guarda as cores dos materiais
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, BossPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>A Viúva: a Maga do KayKit sem o chapéu, alta e pálida como um fantasma.</summary>
        private static void BuildBossModel(Transform visual)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelSetup.KayKit + "/Characters/Mage.fbx");
            if (asset == null)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(visual, false);
                body.transform.localPosition = Vector3.up * 1.3f;
                body.transform.localScale = new Vector3(1.1f, 1.3f, 1.1f);
                body.GetComponent<Renderer>().sharedMaterial = GetBossMaterial(null);
                return;
            }

            ModelSetup.ReimportIfNeeded();
            var clips = ModelSetup.LoadClips();
            var controller = ModelSetup.BuildController(BossControllerPath, clips,
                "Idle_B", "Walking_C", "Running_B", 1.6f, 6f, BossActions);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, visual);
            model.name = "Modelo";
            var hat = ModelSetup.FindDeep(model.transform, "Mage_Hat");
            if (hat != null) hat.gameObject.SetActive(false);
            ModelSetup.FitModel(model.transform, 2.5f);
            ModelSetup.SetupAnimator(model, controller);

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelSetup.KayKit + "/Characters/mage_texture.png");
            var material = GetBossMaterial(texture);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static Material GetBossMaterial(Texture2D texture)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(BossMaterialPath);
            if (existing != null) return existing;
            var material = MakeTransparent(texture, new Color(0.85f, 0.88f, 1f, 0.82f), new Color(0.22f, 0.26f, 0.42f));
            AssetDatabase.CreateAsset(material, BossMaterialPath);
            return material;
        }

        internal static Material GetFogMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(FogMaterialPath);
            if (existing != null) return existing;
            var material = MakeTransparent(null, new Color(0.7f, 0.75f, 0.85f, 0.35f), new Color(0.35f, 0.4f, 0.55f));
            AssetDatabase.CreateAsset(material, FogMaterialPath);
            return material;
        }

        /// <summary>URP Lit transparente com brilho próprio (fantasmas e névoa).</summary>
        internal static Material MakeTransparent(Texture2D texture, Color color, Color emission)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (texture != null) material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (texture != null) material.SetTexture("_EmissionMap", texture);
            material.SetColor("_EmissionColor", emission);
            return material;
        }

        // ================================================================ mundo

        private static void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Chao";
            ground.transform.position = new Vector3(0f, 0f, 35f);
            ground.transform.localScale = new Vector3(8f, 1f, 12f);
            ground.GetComponent<Renderer>().sharedMaterial = AreaDressing.GroundMaterial();
        }

        /// <summary>Seção A: o cemitério, com o altar inicial.</summary>
        private static void BuildCemetery()
        {
            var parent = Group("A - Cemiterio");

            // Muros baixos de pedra (o collider é mais alto: ninguém pula para fora).
            Fence(parent, -15f, -10f, -15f, 22f);
            Fence(parent, 15f, -10f, 15f, 22f);
            Fence(parent, -15f, -10f, 15f, -10f);
            Fence(parent, -15f, 22f, -5f, 22f);
            Fence(parent, 5f, 22f, 15f, 22f);
            AreaDressing.TileAlong(parent, Halloween + "path_A.fbx", new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, 22f));

            CreateAltar(0, "Portão do Cemitério", true, new Vector3(0f, 0f, -5f), Vector3.forward);

            var random = new System.Random(1234);
            string[] graves = { "grave_A", "grave_B", "gravestone", "gravemarker_A", "gravemarker_B", "grave_A_destroyed" };
            float[] columns = { -12f, -9f, -6f, 6f, 9f, 12f };
            float[] rows = { -1f, 3f, 17f, 20f };
            foreach (float x in columns)
                foreach (float z in rows)
                {
                    float jitterX = (float)(random.NextDouble() - 0.5) * 1.2f;
                    float jitterZ = (float)(random.NextDouble() - 0.5) * 1.2f;
                    string model = graves[random.Next(graves.Length)];
                    Prop(parent, Halloween + model + ".fbx", new Vector3(x + jitterX, 0f, z + jitterZ),
                         180f + (float)(random.NextDouble() - 0.5) * 30f, 1f, true);
                }

            Prop(parent, Halloween + "crypt.fbx", new Vector3(-11f, 0f, 10f), 90f, 1f, true);
            Prop(parent, Halloween + "tree_dead_large.fbx", new Vector3(-13f, 0f, -7f), 20f, 1f, true);
            Prop(parent, Halloween + "tree_dead_medium.fbx", new Vector3(12.5f, 0f, 4f), 140f, 1f, true);
            Prop(parent, Halloween + "tree_dead_large_decorated.fbx", new Vector3(12f, 0f, 15f), 260f, 1f, true);
            Prop(parent, Halloween + "bench.fbx", new Vector3(4f, 0f, -6f), 0f, 1f, true);

            LampPost(parent, new Vector3(-2.5f, 0f, 2f));
            LampPost(parent, new Vector3(2.5f, 0f, 13f));
            LampPost(parent, new Vector3(-13f, 0f, 20.5f));
        }

        /// <summary>Seção B: o caminho estreito até a casa (o Vigia guarda o meio).</summary>
        private static void BuildPath()
        {
            var parent = Group("B - Caminho");
            Fence(parent, -5f, 22f, -5f, 44f);
            Fence(parent, 5f, 22f, 5f, 44f);
            AreaDressing.TileAlong(parent, Halloween + "path_B.fbx", new Vector3(0f, 0f, 22f), new Vector3(0f, 0f, 44f));

            Prop(parent, Halloween + "arch.fbx", new Vector3(0f, 0f, 22f), 0f, 1f, false);
            Prop(parent, Halloween + "tree_dead_small.fbx", new Vector3(-6.5f, 0f, 28f), 60f, 1f, true);
            Prop(parent, Halloween + "tree_dead_medium.fbx", new Vector3(6.5f, 0f, 36f), 200f, 1f, true);
            Prop(parent, Halloween + "gravestone.fbx", new Vector3(-3.6f, 0f, 31f), 90f, 1f, true);
            Prop(parent, Halloween + "bone_A.fbx", new Vector3(1.5f, 0f, 30f), 30f, 1f, false);
            Prop(parent, Halloween + "skull.fbx", new Vector3(-1.2f, 0f, 36f), 120f, 1f, false);
            LampPost(parent, new Vector3(-4f, 0f, 26f));
            LampPost(parent, new Vector3(4f, 0f, 41f));
        }

        /// <summary>Seção C: a casa. Paredes do sul e do oeste são baixas para a câmera isométrica enxergar dentro.</summary>
        private static void BuildHouse()
        {
            var parent = Group("C - Casa da Viuva");
            const float low = 1.1f;
            const float high = 4f;

            string lowWall = Dungeon + "wall_half.fbx";
            string highWall = Dungeon + "wall.fbx";
            // Fachada (sul), com a porta no meio.
            Wall(parent, -12f, 44f, -2f, 44f, low, darkStone, lowWall, null, low);
            Wall(parent, 2f, 44f, 12f, 44f, low, darkStone, lowWall, null, low);
            // Laterais e fundo.
            Wall(parent, -12f, 44f, -12f, 80f, low, darkStone, lowWall, null, low);
            Wall(parent, 12f, 44f, 12f, 80f, high, darkStone, highWall);
            Wall(parent, -12f, 80f, 12f, 80f, high, darkStone, highWall);
            // Divisória sala / quarto, com a porta (a névoa fica ali).
            Wall(parent, -12f, 62f, -1.6f, 62f, low, darkStone, lowWall, null, low);
            Wall(parent, 1.6f, 62f, 12f, 62f, low, darkStone, lowWall, null, low);
            Prop(parent, Dungeon + "pillar_decorated.fbx", new Vector3(-2.4f, 0f, 44f), 0f, 1f, true);
            Prop(parent, Dungeon + "pillar_decorated.fbx", new Vector3(2.4f, 0f, 44f), 0f, 1f, true);

            // Pisos: madeira escura na sala, madeira clara no quarto do filho.
            AreaDressing.TileRect(parent, Dungeon + "floor_wood_large_dark.fbx", new Vector3(0f, 0f, 53f), new Vector2(24f, 18f));
            AreaDressing.TileRect(parent, Dungeon + "floor_wood_large.fbx", new Vector3(0f, 0f, 71f), new Vector2(24f, 18f));

            // Detalhes quentes: comida esquecida na mesa, garrafas, um baú.
            Prop(parent, Dungeon + "plate_food_A.fbx", new Vector3(-6f, 0.95f, 52f), 0f, 1f, false);
            Prop(parent, Dungeon + "bottle_A_green.fbx", new Vector3(-5.8f, 0.95f, 54.2f), 0f, 1f, false);
            Prop(parent, Dungeon + "crates_stacked.fbx", new Vector3(10.4f, 0f, 45.6f), 15f, 1f, true);
            Prop(parent, Dungeon + "chest.fbx", new Vector3(-10.6f, 0f, 57f), 90f, 1f, true);
            Prop(parent, Dungeon + "keg_decorated.fbx", new Vector3(10.6f, 0f, 60.3f), 0f, 1f, true);

            // Sala: mesa posta para alguém que não volta.
            Prop(parent, Dungeon + "table_long_tablecloth_decorated_A.fbx", new Vector3(-6f, 0f, 53f), 90f, 1f, true);
            Prop(parent, Dungeon + "chair.fbx", new Vector3(-7.4f, 0f, 51f), 90f, 1f, true);
            Prop(parent, Dungeon + "chair.fbx", new Vector3(-4.6f, 0f, 55f), 270f, 1f, true);
            Prop(parent, Dungeon + "shelf_small_candles.fbx", new Vector3(11.3f, 0f, 49f), 270f, 1f, true);
            Prop(parent, Dungeon + "shelves.fbx", new Vector3(11.3f, 0f, 54f), 270f, 1f, true);
            Prop(parent, Dungeon + "barrel_small_stack.fbx", new Vector3(-10.5f, 0f, 46f), 0f, 1f, true);
            Prop(parent, Dungeon + "candle_lit.fbx", new Vector3(-6f, 0.9f, 53f), 0f, 1f, false);

            Candle(parent, new Vector3(-6f, 1.6f, 53f), 1.6f);
            Candle(parent, new Vector3(10.6f, 1.8f, 49f), 1.2f);
            Candle(parent, new Vector3(-10.5f, 1.4f, 60f), 1f);

            CreateAltar(1, "Vigília da Sala", false, new Vector3(8f, 0f, 59.5f), Vector3.left);
        }

        /// <summary>O quarto do filho: a arena da Viúva (berço no centro, velas nas paredes).</summary>
        private static BossArena BuildChildRoom()
        {
            var parent = Group("D - Quarto do Filho (arena)");
            var arenaObject = new GameObject("Arena da Viuva");
            arenaObject.transform.SetParent(parent, false);
            arenaObject.transform.position = new Vector3(0f, 0f, 71f);
            var arena = arenaObject.AddComponent<BossArena>();

            Prop(parent, Dungeon + "bed_decorated.fbx", new Vector3(0f, 0f, 75.5f), 180f, 0.55f, true); // o berço
            Prop(parent, Dungeon + "bed_frame.fbx", new Vector3(-9f, 0f, 77f), 90f, 1f, true);
            Prop(parent, Dungeon + "trunk_small_A.fbx", new Vector3(9f, 0f, 78f), 200f, 1f, true);
            Prop(parent, Dungeon + "chair.fbx", new Vector3(1.6f, 0f, 75f), 220f, 1f, false);

            var lights = new List<Light>();
            Vector3[] spots =
            {
                new Vector3(-11.2f, 1.5f, 66f), new Vector3(-11.2f, 1.5f, 71f), new Vector3(-11.2f, 1.5f, 76f),
                new Vector3(11.2f, 1.7f, 66f), new Vector3(11.2f, 1.7f, 71f), new Vector3(11.2f, 1.7f, 76f),
                new Vector3(-6f, 1.7f, 79.2f), new Vector3(0f, 1.7f, 79.2f), new Vector3(6f, 1.7f, 79.2f),
            };
            foreach (var spot in spots)
            {
                Prop(parent, Halloween + "candle_triple.fbx", new Vector3(spot.x, 0f, spot.z), 0f, 1f, false);
                lights.Add(Candle(parent, spot, 1.8f));
            }

            var entry = Marker(arenaObject.transform, "Entrada", new Vector3(0f, 0f, 64.5f));
            var summonA = Marker(arenaObject.transform, "Filho 1", new Vector3(-7f, 0f, 75f));
            var summonB = Marker(arenaObject.transform, "Filho 2", new Vector3(7f, 0f, 75f));

            // Névoa na porta: ligada durante a luta.
            var gate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gate.name = "Nevoa da Porta";
            gate.transform.SetParent(parent, false);
            gate.transform.position = new Vector3(0f, 1.5f, 62f);
            gate.transform.localScale = new Vector3(3.2f, 3f, 0.3f);
            gate.GetComponent<Renderer>().sharedMaterial = GetFogMaterial();
            gate.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            gate.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            gate.SetActive(false);

            // Túmulo: aparece quando a Viúva é sepultada.
            var tomb = Prop(parent, Halloween + "grave_B.fbx", new Vector3(2.8f, 0f, 73.5f), 180f, 1f, false);
            if (tomb != null) tomb.SetActive(false);

            var so = new SerializedObject(arena);
            so.FindProperty("size").vector3Value = new Vector3(23f, 4f, 17f);
            so.FindProperty("entryPoint").objectReferenceValue = entry;
            so.FindProperty("gate").objectReferenceValue = gate;
            so.FindProperty("tomb").objectReferenceValue = tomb;
            SetArray(so.FindProperty("candles"), lights.Cast<Object>().ToArray());
            SetArray(so.FindProperty("summonPoints"), new Object[] { summonA, summonB });
            so.ApplyModifiedPropertiesWithoutUndo();
            return arena;
        }

        private static void PlaceEnemies()
        {
            var errante = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/Errante.prefab");
            var vigia = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/ErranteVigia.prefab");
            var espectro = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyFolder}/Espectro.prefab");

            // Cemitério: dois Errantes para aquecer.
            Enemy(errante, "Errante (cemitério 1)", new Vector3(-7f, 0f, 9f), 150f);
            Enemy(errante, "Errante (cemitério 2)", new Vector3(7f, 0f, 13f), 210f);
            // Caminho: o Vigia no meio, um Espectro escondido no escuro.
            Enemy(espectro, "Espectro (caminho)", new Vector3(3f, 0f, 28f), 180f);
            Enemy(vigia, "Errante Vigia (caminho)", new Vector3(0f, 0f, 35f), 180f);
            Enemy(errante, "Errante (caminho)", new Vector3(-2f, 0f, 40f), 170f);
            // Sala: dois Errantes e um Espectro antes do altar.
            Enemy(errante, "Errante (sala 1)", new Vector3(-7f, 0f, 48f), 120f);
            Enemy(errante, "Errante (sala 2)", new Vector3(6f, 0f, 51f), 240f);
            Enemy(espectro, "Espectro (sala)", new Vector3(0f, 0f, 56f), 180f);
        }

        // ================================================================ peças

        internal static Transform Group(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(scenery, false);
            return go.transform;
        }

        internal static Transform Marker(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        /// <summary>Parede entre dois pontos do chão. O collider tem no mínimo 3 m (ninguém passa por cima).</summary>
        internal static void Wall(Transform parent, float x1, float z1, float x2, float z2, float height, Material material,
                                 string dressPath = null, string capPath = null, float dressHeight = 0f)
        {
            var a = new Vector3(x1, 0f, z1);
            var b = new Vector3(x2, 0f, z2);
            float length = Vector3.Distance(a, b) + 0.6f;

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Parede";
            wall.transform.SetParent(parent, false);
            wall.transform.position = (a + b) * 0.5f + Vector3.up * height * 0.5f;
            wall.transform.rotation = Quaternion.LookRotation(b - a);
            wall.transform.localScale = new Vector3(0.6f, height, length);
            wall.GetComponent<Renderer>().sharedMaterial = material;

            float colliderHeight = Mathf.Max(3f, height);
            var box = wall.GetComponent<BoxCollider>();
            box.size = new Vector3(1f, colliderHeight / height, 1f);
            box.center = new Vector3(0f, (colliderHeight / height - 1f) * 0.5f, 0f);

            // Com modelo: o bloco vira só o collider (invisível) e o modelo do KayKit faz o visual.
            if (dressPath == null) return;
            wall.GetComponent<Renderer>().enabled = false;
            AreaDressing.TileAlong(parent, dressPath, a, b, dressHeight, capPath);
        }

        private static void Floor(Transform parent, string name, Vector3 center, Vector2 size, Material material)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = name;
            floor.transform.SetParent(parent, false);
            floor.transform.position = center;
            floor.transform.localScale = new Vector3(size.x, 0.02f, size.y);
            Object.DestroyImmediate(floor.GetComponent<Collider>()); // só visual; quem segura é o chão
            floor.GetComponent<Renderer>().sharedMaterial = material;
        }

        /// <summary>Prop do KayKit. solid = vira obstáculo (collider da malha). Sem o modelo, nada é criado.</summary>
        internal static GameObject Prop(Transform parent, string path, Vector3 position, float yaw, float scale, bool solid)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning($"[O Coveiro] Modelo não encontrado: {path}");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            instance.transform.localScale = Vector3.one * scale;
            instance.isStatic = true;

            if (solid)
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
                    if (filter.GetComponent<Collider>() == null) filter.gameObject.AddComponent<MeshCollider>();
            return instance;
        }

        /// <summary>Cerca de ferro do cemitério (o collider continua sendo o muro invisível).</summary>
        internal static void Fence(Transform parent, float x1, float z1, float x2, float z2)
        {
            Wall(parent, x1, z1, x2, z2, 0.8f, stone, Halloween + "fence.fbx", Halloween + "fence_pillar.fbx");
        }

        /// <summary>Árvores de outono e secas fora dos limites: emolduram o mapa e dão cor.</summary>
        private static void FrameTrees()
        {
            var parent = Group("Moldura (arvores)");
            var random = new System.Random(77);
            string[] trees =
            {
                "tree_pine_orange_large", "tree_pine_orange_medium", "tree_pine_yellow_large",
                "tree_pine_yellow_medium", "tree_dead_large", "tree_dead_medium", "tree_pine_orange_small",
            };

            void Band(float xMin, float xMax, float zMin, float zMax, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float x = Mathf.Lerp(xMin, xMax, (float)random.NextDouble());
                    float z = Mathf.Lerp(zMin, zMax, (float)random.NextDouble());
                    string tree = trees[random.Next(trees.Length)];
                    float scale = 0.9f + (float)random.NextDouble() * 0.6f;
                    Prop(parent, Halloween + tree + ".fbx", new Vector3(x, 0f, z), (float)random.NextDouble() * 360f, scale, false);
                }
            }

            Band(-30f, -17f, -16f, 44f, 22);  // oeste do cemitério e do caminho
            Band(17f, 30f, -16f, 44f, 22);    // leste
            Band(-14f, 14f, -24f, -12.5f, 12); // atrás do portão
            Band(-26f, -14f, 44f, 86f, 12);   // em volta da casa
            Band(14f, 26f, 44f, 86f, 12);
            Band(-14f, 14f, 82f, 92f, 10);    // atrás da casa
            Band(-15f, -6.5f, 23.5f, 43f, 6); // entre o cemitério e a casa
            Band(6.5f, 15f, 23.5f, 43f, 6);

            // Uns toques de cor: abóboras perto das covas, uma acesa no portão.
            Prop(parent, Halloween + "pumpkin_orange.fbx", new Vector3(-10.5f, 0f, 1.2f), 30f, 1f, false);
            Prop(parent, Halloween + "pumpkin_yellow_small.fbx", new Vector3(9.6f, 0f, 18.4f), 80f, 1f, false);
            Prop(parent, Halloween + "pumpkin_orange_jackolantern.fbx", new Vector3(2.2f, 0f, -7.5f), 200f, 1f, false);
            var glow = Candle(parent, new Vector3(2.2f, 0.5f, -7.5f), 1.2f);
            glow.range = 4f;
        }

        private static void Atmosphere()
        {
            var parent = Group("Atmosfera (particulas)");
            AreaDressing.GroundMist(parent, new Vector3(0f, 0.3f, 6f), new Vector3(30f, 0.4f, 32f));
            AreaDressing.GroundMist(parent, new Vector3(0f, 0.3f, 33f), new Vector3(10f, 0.4f, 22f));
            AreaDressing.Fireflies(parent, new Vector3(0f, 1.3f, 6f), new Vector3(28f, 2f, 30f), new Color(0.8f, 1f, 0.55f), 5f);
            AreaDressing.Fireflies(parent, new Vector3(0f, 1.3f, 33f), new Vector3(9f, 2f, 20f), new Color(0.8f, 1f, 0.55f), 2f);
            AreaDressing.Fireflies(parent, new Vector3(0f, 1.6f, 62f), new Vector3(22f, 2.2f, 34f), new Color(1f, 0.78f, 0.5f), 3f);
        }

        internal static Light Candle(Transform parent, Vector3 position, float intensity)
        {
            var go = new GameObject("Luz de Vela");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.28f);
            light.range = 6f;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        internal static void LampPost(Transform parent, Vector3 position)
        {
            Prop(parent, Halloween + "post_lantern.fbx", position, 0f, 1f, true);
            var light = Candle(parent, position + Vector3.up * 2.2f, 1.8f);
            light.range = 9f;
            light.color = new Color(1f, 0.7f, 0.4f);
        }

        internal static void Enemy(GameObject prefab, string name, Vector3 position, float yaw)
        {
            if (prefab == null) return;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = name;
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        internal static void CreateAltar(int id, string displayName, bool start, Vector3 position, Vector3 facing)
        {
            // Reaproveita o altar da semana 5 (modelo, chama e configuração).
            var altar = VigilSetup.CreateAltar(id, displayName, start, position, facing);
            altar.transform.SetParent(scenery, true);
        }

        // ================================================================ utilitários

        internal static void SetRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetArray(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            SetArray(so.FindProperty(property), values);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        internal static void EnsureFolder(string path)
        {
            path = path?.Replace('\\', '/');
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

    }
}
