using System;
using System.Collections.Generic;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Abstractions.Contracts
{
    /// <summary>
    /// Puerto del sistema de Chat de Voz 3D/2D (PurrVoice opt-in o NullVoiceChatService).
    /// Permite a los menús, ajustes y HUD controlar micrófonos, Push-to-Talk, VAD, canales y mute
    /// individual sin acoplarse a librerías externas ni realizar comprobaciones de null.
    /// </summary>
    public interface IVoiceChatService
    {
        /// <summary>Se dispara cuando cambia o se refresca la lista de micrófonos disponibles del SO.</summary>
        event Action<IReadOnlyList<string>> OnMicrophonesChanged;

        /// <summary>Se dispara cuando el usuario cambia el modo de transmisión (VAD / PTT / Muted).</summary>
        event Action<VoiceTransmitMode> OnTransmitModeChanged;

        /// <summary>Se dispara cuando cambia el estado de mute local del jugador.</summary>
        event Action<bool> OnLocalMuteChanged;

        /// <summary>Indica si el subsistema de voz está operativo en la sesión y plataforma actual.</summary>
        bool IsAvailable { get; }

        /// <summary>Modo de transmisión local activo (VoiceActivity, PushToTalk o Muted).</summary>
        VoiceTransmitMode TransmitMode { get; set; }

        /// <summary>Silencia localmente la captura/envío del micrófono del jugador.</summary>
        bool IsLocalMuted { get; set; }

        /// <summary>Indica si la tecla de Push-to-Talk se encuentra presionada actualmente.</summary>
        bool IsPushToTalkHeld { get; set; }

        /// <summary>Umbral RMS del Noise Gate / VAD en rango [0.0, 1.0].</summary>
        float VoiceActivityThreshold { get; set; }

        /// <summary>Tiempo de retención en segundos (recomendado 0.25s-0.35s) antes de cerrar el Noise Gate.</summary>
        float VadHoldTimeSeconds { get; set; }

        /// <summary>Canal de enrutamiento activo para la sesión (Proximity3D, Global2D, Radio, DeadOnly).</summary>
        VoiceChannelMode ActiveChannelMode { get; set; }

        /// <summary>Nombre del dispositivo de micrófono actualmente seleccionado.</summary>
        string CurrentMicrophone { get; }

        /// <summary>Devuelve los dispositivos de entrada de micrófono conocidos en caché.</summary>
        IReadOnlyList<string> GetAvailableMicrophones();

        /// <summary>Consulta nuevamente los micrófonos del SO para soportar cambios/desconexiones USB en caliente.</summary>
        IReadOnlyList<string> RefreshMicrophones();

        /// <summary>Selecciona un micrófono activo por nombre sin reiniciar la partida.</summary>
        bool SelectMicrophone(string deviceName);

        /// <summary>Silencia o reactiva localmente la reproducción de voz de un jugador remoto.</summary>
        void SetPlayerMuted(string playerKey, bool muted);

        /// <summary>Indica si el jugador indicado está silenciado localmente por el usuario.</summary>
        bool IsPlayerMuted(string playerKey);

        /// <summary>Ajusta la ganancia individual de un jugador remoto en rango [0.0, 2.0].</summary>
        void SetPlayerVolume(string playerKey, float normalizedVolume);

        /// <summary>Obtiene la ganancia individual configurada para el jugador indicado (por defecto 1.0).</summary>
        float GetPlayerVolume(string playerKey);

        /// <summary>Devuelve el nivel de amplitud normalizado [0.0, 1.0] de un jugador para UI / Lip Sync / IA.</summary>
        float GetPlayerVoiceLevel(string playerKey);

        /// <summary>Aplica o retira un mute global autoritativo desde el Host sobre un jugador (moderación).</summary>
        void SetPlayerServerMuted(string playerKey, bool muted);

        /// <summary>Indica si un jugador está silenciado globalmente por moderación del servidor.</summary>
        bool IsPlayerServerMuted(string playerKey);

        /// <summary>Libera explícitamente la captura del micrófono local al abandonar la partida o pasar a Offline.</summary>
        void ReleaseLocalCapture();
    }
}
