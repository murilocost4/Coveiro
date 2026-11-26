using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OCoveiro.EditorTools
{
    /// <summary>
    /// "Vestir" o greybox: troca blocos cinza por modelos do KayKit encaixados automaticamente,
    /// cria o chão com textura, a luz, o pós-processamento e as partículas (névoa e vaga-lumes).
    /// Os colliders continuam sendo os blocos simples (invisíveis); os modelos são só visuais.
    /// </summary>
    public static class AreaDressing
    {
        private const string ArtFolder = "Assets/_Project/Art";
        private const string VolumePath = ArtFolder + "/Atmosfera_Area1.asset";

        /// <summary>Aplica a mesma luz e pós-processamento na cena aberta (ex.: a cena de teste).</summary>
        [MenuItem("O Coveiro/10. Aplicar atmosfera (luz e pós) na cena aberta", priority = 44)]
        public static void ApplyToOpenScene()
        {
            if (Object.FindAnyObjectByType<Volume>() == null) SetupLighting();
            else Debug.Log("[O Coveiro] A cena já tem um Volume de pós-processamento.");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        // ================================================================ modelos em fileira / em grade

        private struct Footprint
        {
            public Vector3 Size;
            public Vector3 Center; // centro dos renderers em relação ao pivô do modelo
        }

        private static Footprint Measure(GameObject asset)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            temp.transform.localScale = Vector3.one;
            var renderers = temp.GetComponentsInChildren<Renderer>();
            var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            Object.DestroyImmediate(temp);
            return new Footprint { Size = bounds.size, Center = bounds.center };
        }

        /// <summary>
        /// Enfileira um modelo de A até B (parede, cerca, caminho), esticando um pouco para fechar
        /// certinho. height &gt; 0 ajusta a altura. Descobre sozinho para que lado o modelo é comprido.
        /// </summary>
        public static void TileAlong(Transform parent, string path, Vector3 a, Vector3 b, float height = 0f,
                                     string capPath = null, float sideOffset = 0f)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning($"[O Coveiro] Modelo não encontrado: {path}");
                return;
            }

            a.y = b.y = 0f;
            Vector3 direction = b - a;
            float length = direction.magnitude;
            if (length < 0.1f) return;
            direction /= length;

            var footprint = Measure(asset);
            bool alongX = footprint.Size.x >= footprint.Size.z;
            float piece = Mathf.Max(0.2f, alongX ? footprint.Size.x : footprint.Size.z);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / piece));
            float stretch = length / (count * piece);
            float heightScale = height > 0f && footprint.Size.y > 0.01f ? height / footprint.Size.y : 1f;

            // Gira o modelo para o lado comprido dele apontar de A para B.
            Quaternion rotation = Quaternion.LookRotation(direction) * (alongX ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.identity);
            Vector3 scale = alongX ? new Vector3(stretch, heightScale, 1f) : new Vector3(1f, heightScale, stretch);
            Vector3 side = Vector3.Cross(Vector3.up, direction) * sideOffset;

            var row = new GameObject(Path.GetFileNameWithoutExtension(path) + " (fileira)").transform;
            row.SetParent(parent, false);

            for (int i = 0; i < count; i++)
            {
                Vector3 center = a + direction * (piece * stretch * (i + 0.5f)) + side;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, row);
                instance.transform.localScale = scale;
                instance.transform.rotation = rotation;
                // Corrige o pivô: o centro do modelo vai para o centro do trecho, apoiado no chão.
                Vector3 offset = rotation * Vector3.Scale(footprint.Center, scale);
                float bottom = (footprint.Center.y - footprint.Size.y * 0.5f) * heightScale;
                instance.transform.position = new Vector3(center.x - offset.x, -bottom, center.z - offset.z);
                instance.isStatic = true;
            }

            if (string.IsNullOrEmpty(capPath)) return;
            var cap = AssetDatabase.LoadAssetAtPath<GameObject>(capPath);
            if (cap == null) return;
            for (int i = 0; i <= count; i++)
            {
                Vector3 point = a + direction * (piece * stretch * i) + side;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(cap, row);
                instance.transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
                instance.isStatic = true;
            }
        }

        /// <summary>Cobre um retângulo do chão com um piso (madeira, pedra...).</summary>
        public static void TileRect(Transform parent, string path, Vector3 center, Vector2 size, float y = 0.03f)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning($"[O Coveiro] Modelo não encontrado: {path}");
                return;
            }

            var footprint = Measure(asset);
            float tileX = Mathf.Max(0.5f, footprint.Size.x);
            float tileZ = Mathf.Max(0.5f, footprint.Size.z);
            int countX = Mathf.Max(1, Mathf.RoundToInt(size.x / tileX));
            int countZ = Mathf.Max(1, Mathf.RoundToInt(size.y / tileZ));
            var scale = new Vector3(size.x / (countX * tileX), 1f, size.y / (countZ * tileZ));

            var grid = new GameObject(Path.GetFileNameWithoutExtension(path) + " (piso)").transform;
            grid.SetParent(parent, false);
            Vector3 origin = center - new Vector3(size.x, 0f, size.y) * 0.5f;

            for (int x = 0; x < countX; x++)
                for (int z = 0; z < countZ; z++)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, grid);
                    instance.transform.localScale = scale;
                    Vector3 cell = origin + new Vector3((x + 0.5f) * tileX * scale.x, 0f, (z + 0.5f) * tileZ * scale.z);
                    Vector3 offset = Vector3.Scale(footprint.Center, scale);
                    float top = footprint.Center.y + footprint.Size.y * 0.5f; // a face de cima do piso fica rente ao chão
                    instance.transform.position = new Vector3(cell.x - offset.x, y - top, cell.z - offset.z);
                    instance.isStatic = true;
                    foreach (var c in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                }
        }

        // ================================================================ chão

        /// <summary>Textura de chão gerada por ruído (musgo, terra e folhas secas), salva como PNG no projeto.</summary>
        public static Material GroundMaterial()
        {
            string texturePath = ArtFolder + "/Textures/ChaoCemiterio.png";
            string materialPath = ArtFolder + "/Materials/ChaoCemiterio.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (existing != null) return existing;

            EnsureFolder(ArtFolder + "/Textures");
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true);
            var moss = new Color(0.15f, 0.19f, 0.11f);
            var dirt = new Color(0.24f, 0.18f, 0.12f);
            var leaves = new Color(0.42f, 0.22f, 0.09f);
            var stoneColor = new Color(0.3f, 0.3f, 0.3f);

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float big = Tileable(u, v, 4f, 0.3f);
                    float mid = Tileable(u, v, 12f, 7.1f);
                    float fine = Tileable(u, v, 48f, 13.7f);
                    Color c = Color.Lerp(dirt, moss, Mathf.SmoothStep(0.35f, 0.65f, big * 0.7f + mid * 0.3f));
                    float leaf = Tileable(u, v, 24f, 21.3f);
                    if (leaf > 0.68f) c = Color.Lerp(c, leaves, Mathf.InverseLerp(0.68f, 0.8f, leaf) * 0.8f);
                    float pebble = Tileable(u, v, 64f, 33.3f);
                    if (pebble > 0.78f) c = Color.Lerp(c, stoneColor, 0.6f);
                    c *= 0.85f + fine * 0.3f;
                    texture.SetPixel(x, y, c);
                }
            texture.Apply();
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);

            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetTextureScale("_BaseMap", new Vector2(14f, 20f));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, materialPath);
            return material;
        }

        /// <summary>Ruído que se repete sem emenda (para a textura poder ladrilhar).</summary>
        private static float Tileable(float u, float v, float frequency, float seed)
        {
            float a = Mathf.PerlinNoise(u * frequency + seed, v * frequency + seed);
            float b = Mathf.PerlinNoise((u - 1f) * frequency + seed, v * frequency + seed);
            float c = Mathf.PerlinNoise(u * frequency + seed, (v - 1f) * frequency + seed);
            float d = Mathf.PerlinNoise((u - 1f) * frequency + seed, (v - 1f) * frequency + seed);
            float top = Mathf.Lerp(a, b, u);
            float bottom = Mathf.Lerp(c, d, u);
            return Mathf.Lerp(top, bottom, v);
        }

        // ================================================================ luz e pós-processamento

        /// <summary>Lua azul e fria, ambiente em três tons, névoa roxa — e as velas fazem o contraste quente.</summary>
        public static void SetupLighting()
        {
            Light moon = null;
            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional) moon = light;
            if (moon != null)
            {
                moon.color = new Color(0.55f, 0.65f, 1f);
                moon.intensity = 0.55f;
                moon.shadows = LightShadows.Soft;
                moon.shadowStrength = 0.85f;
                moon.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.1f, 0.12f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.07f, 0.12f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.04f, 0.035f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.fogColor = new Color(0.07f, 0.075f, 0.13f);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = RenderSettings.fogColor;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }

            var volumeObject = new GameObject("Atmosfera (pós-processamento)");
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = GetVolumeProfile();
        }

        private static VolumeProfile GetVolumeProfile()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (existing != null) return existing;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.7f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.7f));

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.45f);
            color.contrast.Override(18f);
            color.saturation.Override(12f);

            // Sombras azuladas, luzes alaranjadas: o "frio da noite x calor da vela".
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.32f, 0.42f, 0.62f));
            split.highlights.Override(new Color(0.95f, 0.72f, 0.48f));
            split.balance.Override(-15f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.38f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.03f, 0.02f, 0.05f));

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.18f);

            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ================================================================ partículas

        /// <summary>Névoa baixa e lenta sobre o chão.</summary>
        public static void GroundMist(Transform parent, Vector3 center, Vector3 size)
        {
            var ps = NewParticles(parent, "Névoa", center, size, additive: false);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startColor = new Color(0.55f, 0.6f, 0.75f, 0.07f);
            main.maxParticles = 220;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = size.x * size.z / 60f;
            FadeInOut(ps);
            ps.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;
        }

        /// <summary>Vaga-lumes / almas pequenas: pontinhos que brilham e vagueiam.</summary>
        public static void Fireflies(Transform parent, Vector3 center, Vector3 size, Color color, float rate)
        {
            var ps = NewParticles(parent, "Vaga-lumes", center, size, additive: true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSpeed = 0.1f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = color;
            main.maxParticles = 160;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.4f;
            FadeInOut(ps);
        }

        private static ParticleSystem NewParticles(Transform parent, string name, Vector3 center, Vector3 size, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            main.loop = true;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial(additive);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static void FadeInOut(ParticleSystem ps)
        {
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = gradient;
        }

        private static Material ParticleMaterial(bool additive)
        {
            string path = $"{ArtFolder}/Materials/Particula{(additive ? "Brilho" : "Nevoa")}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f); // 2 = aditivo, 0 = alpha
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) material.EnableKeyword("_BLENDMODE_ADD");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
