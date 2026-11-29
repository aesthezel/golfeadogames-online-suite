using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using GolfeadoGames.Online.Abstractions.Models;
using GolfeadoGames.Online.Bootstrap;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using UpmPackageInfo = UnityEditor.PackageManager.PackageInfo;

#if ONLINE_USE_PURRNET
using GolfeadoGames.Online.PurrNet.Core;
#endif

namespace GolfeadoGames.Online.Editor
{
    /// <summary>
    /// Asistente de diagnóstico en 1 clic para validar el stack modular (defineConstraints,
    /// NetworkManager, spacetime-lock.json y creación de perfiles OnlineProfileSO base).
    /// </summary>
    public sealed class OnlineSetupWizard : EditorWindow
    {
        #region Configuracion
        private const string DefaultProfilesFolder = "Assets/_Project/ScriptableObjects/OnlineProfiles";
        private const string FallbackLockFileRelativePath = "Packages/com.golfeadogames.online-suite/spacetime-lock.json";
        #endregion

        #region Estados
        private string _detectedSpacetimeCliVersion = "(sin comprobar)";
        private string _lockedSpacetimeCliVersion = "(sin leer)";
        private string _profilesFolder = DefaultProfilesFolder;
        private string _databaseName;
        #endregion

        #region Inicio
        [MenuItem("GolfeadoGames/Online Suite/Setup Wizard")]
        public static void OpenWindow()
        {
            OnlineSetupWizard window = GetWindow<OnlineSetupWizard>("Online Setup Wizard");
            window.minSize = new Vector2(460f, 430f);
            window.RefreshDiagnostics();
        }
        #endregion

        #region Logica
        private void OnEnable()
        {
            if (string.IsNullOrWhiteSpace(_databaseName))
            {
                _databaseName = ResolveDefaultDatabaseName();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("GolfeadoGames Online Suite — Diagnóstico", EditorStyles.boldLabel);
            EditorGUILayout.Space(6f);

            DrawCompileSymbolsSection();
            EditorGUILayout.Space(8f);
            DrawSceneDiagnosticsSection();
            EditorGUILayout.Space(8f);
            DrawSpacetimeLockSection();
            EditorGUILayout.Space(12f);
            DrawQuickActionsSection();
        }

        private void DrawCompileSymbolsSection()
        {
            EditorGUILayout.LabelField("1. Capas Compiladas (versionDefines)", EditorStyles.boldLabel);

#if ONLINE_USE_PURRNET
            EditorGUILayout.HelpBox("ONLINE_USE_PURRNET: ACTIVO (Capas 02_TransportAdapters y 03_PurrNetModules compiladas).", MessageType.Info);
#else
            EditorGUILayout.HelpBox("ONLINE_USE_PURRNET: INACTIVO (Modo SpacetimeOnly — PurrNet excluido del build).", MessageType.Warning);
#endif

#if ONLINE_USE_SPACETIMEDB
            EditorGUILayout.HelpBox("ONLINE_USE_SPACETIMEDB: ACTIVO (Capa 04_SpacetimeBridge compilada).", MessageType.Info);
#else
            EditorGUILayout.HelpBox("ONLINE_USE_SPACETIMEDB: INACTIVO (Sin SDK cliente de SpacetimeDB instalado todavía; operando con NullProviders).", MessageType.None);
#endif

#if ONLINE_USE_PURRNET && ONLINE_USE_UNIVOICE && !UNITY_WEBGL
            EditorGUILayout.HelpBox("ONLINE_USE_UNIVOICE: ACTIVO (Chat de voz 3D/2D $0 con UniVoice + Concentus Opus MIT sobre PurrNet Unreliable).", MessageType.Info);
#elif ONLINE_USE_PURRNET && !UNITY_WEBGL
            EditorGUILayout.HelpBox("ONLINE_USE_UNIVOICE: INACTIVO (Voz $0 disponible mediante NativePurrNet IMA-ADPCM; instala com.adrenak.univoice para activar Opus Concentus).", MessageType.None);
#elif UNITY_WEBGL
            EditorGUILayout.HelpBox("VOZ PURRNET: EXCLUIDA EN WEBGL (Microphone + UDP no soportados en WebGL; operando con NullVoiceChatService).", MessageType.Warning);
#endif

#if ONLINE_USE_VIVOX
            EditorGUILayout.HelpBox("ONLINE_USE_VIVOX: ACTIVO (com.unity.services.vivox detectado; capa gratuita hasta 5,000 PCU).", MessageType.Info);
#endif

#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
            EditorGUILayout.HelpBox("ONLINE_USE_PURRVOICE: ACTIVO (Adaptador comercial dev.purrnet.voice disponible).", MessageType.Info);
#elif ONLINE_USE_PURRVOICE && UNITY_WEBGL
            EditorGUILayout.HelpBox("ONLINE_USE_PURRVOICE: EXCLUIDO EN WEBGL (operando con NullVoiceChatService).", MessageType.Warning);
#else
            EditorGUILayout.HelpBox("ONLINE_USE_PURRVOICE: INACTIVO (opcional de pago; no requerido cuando usas UniVoicePurrNet o NativePurrNet).", MessageType.None);
#endif
        }

        private void DrawSceneDiagnosticsSection()
        {
            EditorGUILayout.LabelField("2. Diagnóstico de Escena Activa", EditorStyles.boldLabel);

            OnlineFacade facade = FindAnyObjectByType<OnlineFacade>();
            if (facade == null)
            {
                EditorGUILayout.HelpBox("No hay ningún OnlineFacade en la escena abierta.", MessageType.Warning);
            }
            else if (facade.ActiveProfile == null)
            {
                EditorGUILayout.HelpBox("OnlineFacade encontrado, pero no tiene asignado ningún OnlineProfileSO.", MessageType.Error);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    $"OnlineFacade OK | Perfil: {facade.ActiveProfile.name} | Topología: {facade.ActiveProfile.TopologyMode} | Transporte: {facade.ActiveProfile.TransportMode}",
                    MessageType.Info);
            }

#if ONLINE_USE_PURRNET
            bool hasManager = PurrSessionController.HasNetworkManagerInScene(out bool hasPurrTransport);
            if (!hasManager)
            {
                EditorGUILayout.HelpBox("No se detectó un NetworkManager de PurrNet en escena (se creará automáticamente al inicializar si no existe).", MessageType.None);
            }
            else
            {
                EditorGUILayout.HelpBox($"NetworkManager detectado en escena | PurrTransport adjunto: {hasPurrTransport}", MessageType.Info);
            }
#endif
        }

        private void DrawSpacetimeLockSection()
        {
            EditorGUILayout.LabelField("3. Sincronización SpacetimeDB (spacetime-lock.json)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Versión fijada en lockfile:", _lockedSpacetimeCliVersion);
            EditorGUILayout.LabelField("CLI detectado en sistema:", _detectedSpacetimeCliVersion);

            if (GUILayout.Button("Comprobar CLI vs spacetime-lock.json"))
            {
                RefreshDiagnostics();
            }
        }

        private void DrawQuickActionsSection()
        {
            EditorGUILayout.LabelField("4. Acciones de Bootstrap Base", EditorStyles.boldLabel);

            _profilesFolder = EditorGUILayout.TextField("Carpeta de Perfiles", _profilesFolder);
            _databaseName = EditorGUILayout.TextField("Base de Datos SpacetimeDB", _databaseName);

            if (GUILayout.Button("Generar los 4 Perfiles OnlineProfileSO Base", GUILayout.Height(30f)))
            {
                GenerateDefaultProfiles(_profilesFolder, _databaseName);
            }
        }

        private void RefreshDiagnostics()
        {
            _lockedSpacetimeCliVersion = ReadLockedCliVersion();
            _detectedSpacetimeCliVersion = QueryLocalSpacetimeCliVersion();
            if (string.IsNullOrWhiteSpace(_databaseName))
            {
                _databaseName = ResolveDefaultDatabaseName();
            }

            Repaint();
        }

        /// <summary>
        /// Crea los 4 perfiles recomendados por la arquitectura usando la carpeta y base de datos por defecto.
        /// </summary>
        public static void GenerateDefaultProfiles()
        {
            GenerateDefaultProfiles(DefaultProfilesFolder, ResolveDefaultDatabaseName());
        }

        /// <summary>
        /// Crea los 4 perfiles recomendados por la arquitectura en la carpeta especificada.
        /// </summary>
        public static void GenerateDefaultProfiles(string profilesFolder, string databaseName)
        {
            string targetFolder = string.IsNullOrWhiteSpace(profilesFolder)
                ? DefaultProfilesFolder
                : profilesFolder.Trim().TrimEnd('/');
            string targetDatabase = string.IsNullOrWhiteSpace(databaseName)
                ? ResolveDefaultDatabaseName()
                : databaseName.Trim();

            EnsureFolderPath(targetFolder);

            CreateProfileIfMissing(
                targetFolder,
                "Profile_Singleplayer",
                OnlineTopologyMode.OfflineLocal,
                OnlineTransportMode.Local,
                "http://127.0.0.1:3000",
                targetDatabase);

            CreateProfileIfMissing(
                targetFolder,
                "Profile_Dev_PurrRelay",
                OnlineTopologyMode.P2PLightweight,
                OnlineTransportMode.PurrRelay,
                "http://127.0.0.1:3000",
                targetDatabase);

            CreateProfileIfMissing(
                targetFolder,
                "Profile_Hybrid_LocalSpacetime",
                OnlineTopologyMode.HybridFull,
                OnlineTransportMode.PurrRelay,
                "http://127.0.0.1:3000",
                targetDatabase);

            CreateProfileIfMissing(
                targetFolder,
                "Profile_Hybrid_UnityMPS",
                OnlineTopologyMode.HybridFull,
                OnlineTransportMode.UnityMPS,
                "http://127.0.0.1:3000",
                targetDatabase);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[OnlineSetupWizard] Perfiles base verificados/generados en '{targetFolder}' (BD: '{targetDatabase}').");
        }

        private static void CreateProfileIfMissing(
            string targetFolder,
            string assetName,
            OnlineTopologyMode topologyMode,
            OnlineTransportMode transportMode,
            string serverUri,
            string databaseName)
        {
            string assetPath = $"{targetFolder}/{assetName}.asset";
            if (AssetDatabase.LoadAssetAtPath<OnlineProfileSO>(assetPath) != null)
            {
                return;
            }

            OnlineProfileSO profile = CreateInstance<OnlineProfileSO>();
            profile.ApplyPreset(topologyMode, transportMode, serverUri, databaseName, "friend_slop_coop", 4);
            AssetDatabase.CreateAsset(profile, assetPath);
        }

        private static void EnsureFolderPath(string folderPath)
        {
            string[] segments = folderPath.Split('/');
            string current = segments[0];

            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }

                current = next;
            }
        }

        internal static string ResolveDefaultDatabaseName()
        {
            OnlineFacade facade = FindAnyObjectByType<OnlineFacade>();
            if (facade != null && facade.ActiveProfile != null && !string.IsNullOrWhiteSpace(facade.ActiveProfile.SpacetimeDatabaseName))
            {
                return facade.ActiveProfile.SpacetimeDatabaseName.Trim();
            }

            string fromLocalConfig = SpacetimeCodegenMenu.TryReadDatabaseFromLocalConfig();
            if (!string.IsNullOrWhiteSpace(fromLocalConfig))
            {
                return fromLocalConfig;
            }

            string sanitizedProduct = SanitizeKebabCase(Application.productName);
            return string.IsNullOrWhiteSpace(sanitizedProduct) ? "golfeadogames-coop-game" : sanitizedProduct;
        }

        private static string SanitizeKebabCase(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(raw.Length);
            bool lastWasDash = false;
            foreach (char ch in raw.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(ch);
                    lastWasDash = false;
                }
                else if (!lastWasDash && sb.Length > 0)
                {
                    sb.Append('-');
                    lastWasDash = true;
                }
            }

            return sb.ToString().Trim('-');
        }

        private static string ReadLockedCliVersion()
        {
            string fullPath = ResolveLockFilePath();
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
            {
                return "No se encontró spacetime-lock.json";
            }

            try
            {
                SpacetimeLockData data = JsonUtility.FromJson<SpacetimeLockData>(File.ReadAllText(fullPath));
                return string.IsNullOrWhiteSpace(data.cliVersion) ? "(vacío)" : data.cliVersion;
            }
            catch (Exception ex)
            {
                return $"Error al leer JSON: {ex.Message}";
            }
        }

        private static string ResolveLockFilePath()
        {
            UpmPackageInfo packageInfo = UpmPackageInfo.FindForAssembly(typeof(OnlineSetupWizard).Assembly);
            if (packageInfo != null && !string.IsNullOrWhiteSpace(packageInfo.resolvedPath))
            {
                string candidate = Path.Combine(packageInfo.resolvedPath, "spacetime-lock.json");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return Path.GetFullPath(FallbackLockFileRelativePath);
        }

        private static string QueryLocalSpacetimeCliVersion()
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo
                {
                    FileName = "spacetime",
                    Arguments = "--version",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using Process process = Process.Start(info);
                if (process == null)
                {
                    return "No se pudo iniciar proceso spacetime";
                }

                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(3000);
                return string.IsNullOrWhiteSpace(output) ? "(sin salida)" : output.Trim();
            }
            catch (Exception)
            {
                return "CLI spacetime no detectado en PATH";
            }
        }

        [Serializable]
        private struct SpacetimeLockData
        {
            public string cliVersion;
            public string runtimeNuGetVersion;
        }
        #endregion
    }
}
