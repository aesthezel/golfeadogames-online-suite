using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GolfeadoGames.Online.Editor
{
    /// <summary>
    /// Menú integrado en Unity para generar bindings C# de SpacetimeDB hacia Assets/_Project/Generated/SpacetimeBindings/
    /// y publicar el servidor local del proyecto en 1 clic.
    /// </summary>
    public static class SpacetimeCodegenMenu
    {
        #region Configuracion
        private const string ServerProjectRelativePath = "Server";
        private const string BindingsOutputRelativePath = "Assets/_Project/Generated/SpacetimeBindings";
        #endregion

        #region Logica
        [MenuItem("GolfeadoGames/Online Suite/SpacetimeDB/Generar Bindings C#")]
        public static void GenerateCSharpBindings()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            string serverDir = Path.Combine(projectRoot, ServerProjectRelativePath);
            string outputDir = Path.Combine(projectRoot, BindingsOutputRelativePath);

            if (!Directory.Exists(serverDir))
            {
                Debug.LogError($"[SpacetimeCodegenMenu] No se encontró la carpeta de servidor en '{serverDir}'.");
                return;
            }

            Directory.CreateDirectory(outputDir);

            string args = $"generate --lang csharp --out-dir \"{outputDir}\" --module-path \"{serverDir}\"";
            RunSpacetimeCommand(args, projectRoot, "Generación de Bindings C#");
            AssetDatabase.Refresh();
        }

        [MenuItem("GolfeadoGames/Online Suite/SpacetimeDB/Compilar Módulo Servidor (.NET 10)")]
        public static void BuildServerModule()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            string serverDir = Path.Combine(projectRoot, ServerProjectRelativePath);

            if (!Directory.Exists(serverDir))
            {
                Debug.LogError($"[SpacetimeCodegenMenu] No se encontró la carpeta de servidor en '{serverDir}'.");
                return;
            }

            RunSpacetimeCommand($"build --module-path \"{serverDir}\"", projectRoot, "Compilación Módulo SpacetimeDB");
        }

        [MenuItem("GolfeadoGames/Online Suite/SpacetimeDB/Publicar en Servidor Local")]
        public static void PublishLocalServerModule()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            string serverDir = Path.Combine(projectRoot, ServerProjectRelativePath);

            if (!Directory.Exists(serverDir))
            {
                Debug.LogError($"[SpacetimeCodegenMenu] No se encontró la carpeta de servidor en '{serverDir}'.");
                return;
            }

            string databaseName = OnlineSetupWizard.ResolveDefaultDatabaseName();
            string args = $"publish {databaseName} --server local --module-path \"{serverDir}\" --yes";
            RunSpacetimeCommand(args, projectRoot, $"Publicación local '{databaseName}'");
        }

        internal static string TryReadDatabaseFromLocalConfig()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            string localConfigPath = Path.Combine(projectRoot, ServerProjectRelativePath, "spacetime.local.json");
            if (!File.Exists(localConfigPath))
            {
                return string.Empty;
            }

            try
            {
                SpacetimeLocalConfig config = JsonUtility.FromJson<SpacetimeLocalConfig>(File.ReadAllText(localConfigPath));
                return string.IsNullOrWhiteSpace(config.database) ? string.Empty : config.database.Trim();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static void RunSpacetimeCommand(string arguments, string workingDirectory, string operationLabel)
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = "spacetime",
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using Process process = Process.Start(startInfo);
                if (process == null)
                {
                    Debug.LogError($"[SpacetimeCodegenMenu] No se pudo iniciar 'spacetime {arguments}'.");
                    return;
                }

                string stdout = process.StandardOutput.ReadToEnd();
                string stderr = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode == 0)
                {
                    Debug.Log($"[SpacetimeCodegenMenu] {operationLabel} completada con éxito.\n{stdout}");
                }
                else
                {
                    Debug.LogError($"[SpacetimeCodegenMenu] {operationLabel} falló (ExitCode {process.ExitCode}).\n{stderr}\n{stdout}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SpacetimeCodegenMenu] Error al ejecutar CLI spacetime: {ex.Message}");
            }
        }

        [Serializable]
        private struct SpacetimeLocalConfig
        {
            public string database;
            public string server;
        }
        #endregion
    }
}
