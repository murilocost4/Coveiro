using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OCoveiro.Core
{
    /// <summary>
    /// O que fica salvo entre uma sessão e outra. Quem salva é o HOST (o mundo é dele);
    /// o convidado joga no progresso do host, como na maioria dos co-ops.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        /// <summary>Último altar em que descansaram (-1 = nenhum: começa no altar inicial).</summary>
        public int altarId = -1;
        public string altarName = string.Empty;
        /// <summary>Marcos do progresso: âncoras sepultadas, portas abertas, atalhos... (ex.: "ancora_viuva").</summary>
        public List<string> flags = new List<string>();
        public float playSeconds;
        public string savedAt = string.Empty;

        public bool HasFlag(string flag) => flags.Contains(flag);

        public void SetFlag(string flag)
        {
            if (!flags.Contains(flag)) flags.Add(flag);
        }
    }

    /// <summary>
    /// Save em JSON (JsonUtility) na pasta de dados do jogo:
    /// - Mac: ~/Library/Application Support/&lt;empresa&gt;/&lt;jogo&gt;/
    /// - Windows: %USERPROFILE%\AppData\LocalLow\&lt;empresa&gt;\&lt;jogo&gt;\
    /// - Linux: ~/.config/unity3d/&lt;empresa&gt;/&lt;jogo&gt;/
    /// Grava num arquivo temporário e depois troca, para um crash no meio não corromper o save.
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "vigilia.json";

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);
        public static bool HasSave => File.Exists(FilePath);

        public static SaveData Load()
        {
            try
            {
                if (!HasSave) return new SaveData();
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                return data ?? new SaveData();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Não foi possível ler o save ({e.Message}). Começando do zero.");
                return new SaveData();
            }
        }

        public static void Save(SaveData data)
        {
            try
            {
                data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temp, FilePath);
                Debug.Log($"[Save] Progresso salvo em {FilePath}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Falha ao salvar: {e.Message}");
            }
        }

        public static void Delete()
        {
            try
            {
                if (HasSave) File.Delete(FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Falha ao apagar: {e.Message}");
            }
        }

        /// <summary>Resumo para o menu: "Altar do Portão · 12 min · salvo em 2026-11-09 18:40".</summary>
        public static string Describe()
        {
            if (!HasSave) return string.Empty;
            var data = Load();
            int minutes = Mathf.FloorToInt(data.playSeconds / 60f);
            string altar = string.IsNullOrEmpty(data.altarName) ? "início" : data.altarName;
            return $"Última vigília: {altar} · {minutes} min de jogo · {data.savedAt}";
        }
    }
}
