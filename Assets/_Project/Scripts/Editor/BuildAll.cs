using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace OCoveiro.EditorTools
{
    /// <summary>
    /// Menu "O Coveiro / 14. Gerar builds (Mac, Windows e Linux)".
    /// Gera as três versões na pasta Builds/ (fora do Git) e empacota cada uma num arquivo pronto
    /// para mandar ao colega. O .tar.gz guarda a permissão de execução (no zip ela se perde).
    /// </summary>
    public static class BuildAll
    {
        private const string Product = "OCoveiro";

        [MenuItem("O Coveiro/14. Gerar builds (Mac, Windows e Linux)", priority = 60)]
        public static void BuildEverything()
        {
            if (!EditorUtility.DisplayDialog("O Coveiro",
                    "Gerar as builds de Mac, Windows e Linux em Builds/? Leva alguns minutos (a Unity troca de plataforma).",
                    "Gerar", "Cancelar"))
                return;

            var original = EditorUserBuildSettings.activeBuildTarget;
            var originalGroup = BuildPipeline.GetBuildTargetGroup(original);
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds"));
            Directory.CreateDirectory(root);

            var results = new[]
            {
                Build(BuildTarget.StandaloneOSX, Path.Combine(root, "Mac", Product + ".app"), root, "Mac"),
                Build(BuildTarget.StandaloneWindows64, Path.Combine(root, "Windows", Product + ".exe"), root, "Windows"),
                Build(BuildTarget.StandaloneLinux64, Path.Combine(root, "Linux", Product + ".x86_64"), root, "Linux"),
            };

            EditorUserBuildSettings.SwitchActiveBuildTarget(originalGroup, original);
            string summary = string.Join("\n", results);
            Debug.Log("[Build] " + summary);
            EditorUtility.DisplayDialog("O Coveiro", summary, "OK");
            EditorUtility.RevealInFinder(root);
        }

        private static string Build(BuildTarget target, string path, string root, string label)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
                return $"{label}: módulo da plataforma não instalado (Unity Hub → Add modules).";

            string folder = Path.GetDirectoryName(path);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                return $"{label}: FALHOU ({report.summary.totalErrors} erro(s), veja o Console).";

            string archive = Package(folder, root, label);
            double megabytes = report.summary.totalSize / (1024.0 * 1024.0);
            return $"{label}: ok ({megabytes:0} MB) → {archive}";
        }

        /// <summary>Compacta a pasta da build. No Mac/Linux usa tar (mantém permissões); no Windows, zip.</summary>
        private static string Package(string folder, string root, string label)
        {
            string name = $"{Product}-{label}-{DateTime.Now:yyyyMMdd}";
            try
            {
                if (Application.platform == RuntimePlatform.WindowsEditor)
                {
                    string zip = Path.Combine(root, name + ".zip");
                    if (File.Exists(zip)) File.Delete(zip);
                    System.IO.Compression.ZipFile.CreateFromDirectory(folder, zip);
                    return Path.GetFileName(zip);
                }

                string tar = Path.Combine(root, name + ".tar.gz");
                if (File.Exists(tar)) File.Delete(tar);
                var process = Process.Start(new ProcessStartInfo
                {
                    FileName = "/usr/bin/tar",
                    Arguments = $"-czf \"{tar}\" -C \"{root}\" \"{Path.GetFileName(folder)}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                process?.WaitForExit();
                return Path.GetFileName(tar);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Build] Não consegui compactar {label}: {e.Message}");
                return "(pasta sem compactar)";
            }
        }
    }
}
