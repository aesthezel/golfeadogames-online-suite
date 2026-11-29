#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
using System.Collections.Generic;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice
{
    /// <summary>
    /// Contrato del patrón Driver Inyectado para aislar GGOS de las firmas concretas de PurrVoice
    /// (paquete en ciclo v1.0.0-beta.x) y evitar acoplar el ensamblado a versiones específicas de PurrVoice.Runtime.
    /// </summary>
    public interface IPurrVoiceDriver
    {
        /// <summary>
        /// Devuelve los nombres de los dispositivos de micrófono detectados en el sistema operativo.
        /// Nunca debe lanzar excepciones si no existe ningún micrófono conectado.
        /// </summary>
        IReadOnlyList<string> GetAvailableMicrophones();

        /// <summary>
        /// Cambia en caliente el micrófono activo del componente PurrVoicePlayer local.
        /// </summary>
        bool ChangeMicrophone(MonoBehaviour voicePlayerComponent, string deviceName);

        /// <summary>
        /// Aplica el estado de mute (local para emisor o silencio de reproducción para remoto) sobre PurrVoicePlayer.
        /// </summary>
        void SetPlayerMuted(MonoBehaviour voicePlayerComponent, bool muted);

        /// <summary>
        /// Lee la amplitud/nivel de voz normalizado [0.0, 1.0] desde PurrLipSync, PurrVoicePlayer o el AudioSource.
        /// </summary>
        float ReadVoiceLevel(MonoBehaviour voicePlayerComponent, Component lipSyncComponent, AudioSource fallbackAudioSource);

        /// <summary>
        /// Detiene y libera de forma segura la captura local de micrófono (al volver al menú o pasar a Singleplayer).
        /// </summary>
        void ReleaseCapture(MonoBehaviour voicePlayerComponent);
    }
}
#endif
