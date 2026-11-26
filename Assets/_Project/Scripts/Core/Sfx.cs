using System.Collections.Generic;
using OCoveiro.AI;
using OCoveiro.Combat;
using OCoveiro.Player;
using UnityEngine;

namespace OCoveiro.Core
{
    /// <summary>
    /// Som do jogo: efeitos (3D, perto de quem fez) e música/ambiente (2D).
    /// Nasce sozinho ao abrir qualquer cena — não precisa colocar nada na cena.
    ///
    /// - Os sons ficam em Assets/_Project/Resources/Audio e são achados pelo nome:
    ///   Sfx.Play("hit_bone", posição) sorteia entre hit_bone_1, hit_bone_2...
    /// - Como cada PC já sabe o que aconteceu (estados e RPCs sincronizados), cada um toca
    ///   os próprios sons: nenhum áudio passa pela rede.
    /// - O "ouvido" fica no personagem local (não na câmera, que está a 18 m de altura).
    /// - Música: o tema da casa (caixinha de música) e, durante a luta, a música do chefe (troca suave).
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        private const int PoolSize = 24;
        private const string Folder = "Audio/";

        public static float EffectsVolume = 1f;
        public static float MusicVolume = 0.55f;

        private static Sfx instance;

        private readonly Dictionary<string, AudioClip[]> cache = new Dictionary<string, AudioClip[]>();
        private readonly AudioSource[] pool = new AudioSource[PoolSize];
        private int next;

        private AudioSource wind;
        private AudioSource musicA;
        private AudioSource musicB;
        private bool usingA = true;
        private string currentMusic;
        private Transform ear;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Som");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Sfx>();
        }

        // ================================================================ API

        /// <summary>Toca um efeito no mundo. delay = atraso em segundos (ex.: no momento do impacto).</summary>
        public static void Play(string name, Vector3 position, float volume = 1f, float delay = 0f, float pitch = 1f)
        {
            if (instance == null) return;
            instance.PlayAt(name, position, volume, delay, pitch, true);
        }

        /// <summary>Toca um efeito "na cabeça" do jogador (sinos, avisos, interface).</summary>
        public static void Play2D(string name, float volume = 1f, float delay = 0f)
        {
            if (instance == null) return;
            instance.PlayAt(name, Vector3.zero, volume, delay, 1f, false);
        }

        // ================================================================ interno

        private void Awake()
        {
            // Cada fonte fica num objeto filho, que vai até o ponto onde o som acontece.
            for (int i = 0; i < PoolSize; i++)
            {
                var holder = new GameObject("Fonte " + i);
                holder.transform.SetParent(transform, false);
                var source = holder.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 6f;
                source.maxDistance = 32f;
                source.dopplerLevel = 0f;
                pool[i] = source;
            }

            wind = Loop("amb_wind", 0.35f);
            musicA = Loop(null, 0f);
            musicB = Loop(null, 0f);

            ear = new GameObject("Ouvido").transform;
            ear.SetParent(transform, false);

            Health.AnyDamaged += OnAnyDamaged;
            GameEvents.OnAltarRest += OnAltarRest;
        }

        private void OnDestroy()
        {
            Health.AnyDamaged -= OnAnyDamaged;
            GameEvents.OnAltarRest -= OnAltarRest;
        }

        private AudioSource Loop(string clipName, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            if (clipName != null)
            {
                source.clip = First(clipName);
                if (source.clip != null) source.Play();
            }
            return source;
        }

        private void PlayAt(string name, Vector3 position, float volume, float delay, float pitch, bool spatial)
        {
            var clips = Clips(name);
            if (clips.Length == 0) return;

            var source = pool[next];
            next = (next + 1) % PoolSize;

            source.Stop();
            source.clip = clips[Random.Range(0, clips.Length)];
            source.volume = Mathf.Clamp01(volume * EffectsVolume);
            source.pitch = pitch * Random.Range(0.93f, 1.07f); // variação: o mesmo som não cansa
            source.spatialBlend = spatial ? 0.85f : 0f;
            source.transform.position = spatial ? position : ear.position;
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
        }

        private AudioClip[] Clips(string name)
        {
            if (cache.TryGetValue(name, out var clips)) return clips;
            var list = new List<AudioClip>();
            var single = Resources.Load<AudioClip>(Folder + name);
            if (single != null) list.Add(single);
            for (int i = 1; i <= 6; i++)
            {
                var variant = Resources.Load<AudioClip>($"{Folder}{name}_{i}");
                if (variant != null) list.Add(variant);
            }
            if (list.Count == 0) Debug.LogWarning($"[Som] '{name}' não encontrado em Resources/{Folder}");
            clips = list.ToArray();
            cache[name] = clips;
            return clips;
        }

        private AudioClip First(string name)
        {
            var clips = Clips(name);
            return clips.Length > 0 ? clips[0] : null;
        }

        private void LateUpdate()
        {
            UpdateEar();
            UpdateMusic();
        }

        /// <summary>O ouvido acompanha o personagem local, virado como a câmera.</summary>
        private void UpdateEar()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                var camListener = cam.GetComponent<AudioListener>();
                if (camListener != null) camListener.enabled = false;
            }
            if (ear.GetComponent<AudioListener>() == null) ear.gameObject.AddComponent<AudioListener>();

            Transform follow = null;
            foreach (var player in PlayerAppearance.All)
                if (player != null && player.IsOwner) follow = player.transform;

            if (follow != null) ear.position = follow.position + Vector3.up * 1.5f;
            else if (cam != null) ear.position = cam.transform.position;
            if (cam != null) ear.rotation = cam.transform.rotation;
        }

        private void UpdateMusic()
        {
            string wanted = BossBase.Engaged != null ? "music_boss" : "music_house";
            if (wanted != currentMusic)
            {
                currentMusic = wanted;
                usingA = !usingA;
                var incoming = usingA ? musicA : musicB;
                incoming.clip = First(wanted);
                incoming.volume = 0f;
                if (incoming.clip != null) incoming.Play();
            }

            var active = usingA ? musicA : musicB;
            var fading = usingA ? musicB : musicA;
            float step = Time.unscaledDeltaTime * 0.4f;
            active.volume = Mathf.MoveTowards(active.volume, MusicVolume, step);
            fading.volume = Mathf.MoveTowards(fading.volume, 0f, step);
            if (fading.volume <= 0f && fading.isPlaying) fading.Stop();
            wind.volume = BossBase.Engaged != null ? 0.15f : 0.35f;
        }

        // ================================================================ reações a eventos

        private static void OnAnyDamaged(Health target, float amount, bool heavy)
        {
            if (target == null) return;
            Vector3 position = target.transform.position + Vector3.up;
            if (target.Team == Team.Players) Play("player_hurt", position, 0.9f);
            else Play(heavy ? "hit_flesh" : "hit_bone", position, heavy ? 1f : 0.8f);
        }

        private static void OnAltarRest(int altarId) => Play2D("altar_rest", 0.8f);
    }
}
