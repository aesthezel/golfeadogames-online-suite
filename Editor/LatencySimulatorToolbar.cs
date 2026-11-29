using UnityEditor;
using UnityEngine;

#if ONLINE_USE_PURRNET
using GolfeadoGames.Online.PurrNet.Core;
#endif

namespace GolfeadoGames.Online.Editor
{
    /// <summary>
    /// Herramienta QA en el Editor para aplicar simulación de red hostil (latencia + pérdida de paquetes)
    /// en 1 clic sobre PurrTransport y erradicar el desarrollo exclusivo a 0 ms en localhost.
    /// </summary>
    public sealed class LatencySimulatorToolbar : EditorWindow
    {
        #region Configuracion
        private bool _enableLatency = true;
        private int _minLatencyMs = 40;
        private int _maxLatencyMs = 80;
        private bool _enablePacketLoss = true;
        private int _packetLossPercent = 5;
        #endregion

        #region Inicio
        [MenuItem("GolfeadoGames/Online Suite/QA - Simulador de Latencia")]
        public static void OpenWindow()
        {
            LatencySimulatorToolbar window = GetWindow<LatencySimulatorToolbar>("QA Latency Simulator");
            window.minSize = new Vector2(360f, 240f);
        }
        #endregion

        #region Logica
        private void OnGUI()
        {
            EditorGUILayout.LabelField("Simulación de Red Degradada (QA Hostil)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Regla QA: validar siempre mecánicas de agarre físico y fases de ronda bajo 40–80 ms por sentido (80–160 ms RTT) y 5% de pérdida.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            _enableLatency = EditorGUILayout.Toggle("Simular Latencia", _enableLatency);
            using (new EditorGUI.DisabledScope(!_enableLatency))
            {
                _minLatencyMs = EditorGUILayout.IntSlider("Latencia Mínima (ms/sentido)", _minLatencyMs, 0, 250);
                _maxLatencyMs = EditorGUILayout.IntSlider("Latencia Máxima (ms/sentido)", _maxLatencyMs, _minLatencyMs, 350);
            }

            _enablePacketLoss = EditorGUILayout.Toggle("Simular Pérdida de Paquetes", _enablePacketLoss);
            using (new EditorGUI.DisabledScope(!_enablePacketLoss))
            {
                _packetLossPercent = EditorGUILayout.IntSlider("Pérdida de Paquetes (%)", _packetLossPercent, 1, 30);
            }

            EditorGUILayout.Space(8f);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Preset: 0 ms (Off)"))
                {
                    _enableLatency = false;
                    _enablePacketLoss = false;
                    ApplyCurrentSettings();
                }

                if (GUILayout.Button("Preset: QA Hostil (40-80ms / 5%)"))
                {
                    _enableLatency = true;
                    _minLatencyMs = 40;
                    _maxLatencyMs = 80;
                    _enablePacketLoss = true;
                    _packetLossPercent = 5;
                    ApplyCurrentSettings();
                }
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Aplicar al PurrTransport de la Escena", GUILayout.Height(28f)))
            {
                ApplyCurrentSettings();
            }
        }

        private void ApplyCurrentSettings()
        {
#if ONLINE_USE_PURRNET
            bool applied = PurrSessionController.ApplyNetworkSimulation(
                _enableLatency,
                _minLatencyMs,
                _maxLatencyMs,
                _enablePacketLoss,
                _packetLossPercent);

            if (applied)
            {
                Debug.Log($"[LatencySimulatorToolbar] Simulación aplicada: Latencia={_enableLatency} ({_minLatencyMs}-{_maxLatencyMs} ms), Loss={_enablePacketLoss} ({_packetLossPercent}%).");
            }
            else
            {
                Debug.LogWarning("[LatencySimulatorToolbar] No se encontró un PurrTransport activo en la escena abierta.");
            }
#else
            Debug.LogWarning("[LatencySimulatorToolbar] PurrNet no está instalado en este proyecto (ONLINE_USE_PURRNET inactivo).");
#endif
        }
        #endregion
    }
}
