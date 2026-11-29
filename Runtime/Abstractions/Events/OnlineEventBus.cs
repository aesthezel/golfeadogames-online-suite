using System;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Abstractions.Events
{
    /// <summary>
    /// Bus de eventos desacoplado de red para que UI, audio y gameplay reaccionen a transiciones
    /// sin depender del ciclo de vida interno de los adaptadores.
    /// </summary>
    public sealed class OnlineEventBus
    {
        #region Eventos
        /// <summary>Se dispara cuando cambia la fase global de conexión online.</summary>
        public event Action<OnlineConnectionPhase> OnConnectionPhaseChanged;

        /// <summary>Se dispara al iniciar una sesión en tiempo real como Host o Cliente.</summary>
        public event Action<SessionStartResult> OnSessionStarted;

        /// <summary>Se dispara al finalizar o perder la sesión activa.</summary>
        public event Action<string> OnSessionEnded;

        /// <summary>Se dispara cuando cambia el ticket de transporte (ej. migración de Host por incremento de época).</summary>
        public event Action<TransportHandoverTicket> OnTransportHandoverRequested;

        /// <summary>Se dispara cuando un jugador es expulsado o baneado de la sala activa.</summary>
        public event Action<string, string> OnPlayerKickedOrBanned;

        /// <summary>Se dispara cuando cambia la disponibilidad efectiva del subsistema de chat de voz.</summary>
        public event Action<bool> OnVoiceAvailabilityChanged;

        /// <summary>Se dispara al reportar actividad de voz relevante de un jugador (útil para HUD o IA que escucha).</summary>
        public event Action<string, float> OnPlayerVoiceActivityUpdated;
        #endregion

        #region Logica
        /// <summary>Notifica un cambio de fase global de conexión.</summary>
        public void PublishConnectionPhase(OnlineConnectionPhase phase)
        {
            OnConnectionPhaseChanged?.Invoke(phase);
        }

        /// <summary>Notifica el resultado del arranque o unión a una sesión en tiempo real.</summary>
        public void PublishSessionStarted(SessionStartResult result)
        {
            OnSessionStarted?.Invoke(result);
        }

        /// <summary>Notifica el cierre o desconexión de la sesión con un motivo descriptivo.</summary>
        public void PublishSessionEnded(string reason)
        {
            OnSessionEnded?.Invoke(reason ?? string.Empty);
        }

        /// <summary>Notifica una nueva credencial de transporte emitida por el plano de control.</summary>
        public void PublishTransportHandover(TransportHandoverTicket ticket)
        {
            OnTransportHandoverRequested?.Invoke(ticket);
        }

        /// <summary>Notifica la expulsión o baneo de una identidad en la sala actual.</summary>
        public void PublishPlayerKickedOrBanned(string identity, string reason)
        {
            OnPlayerKickedOrBanned?.Invoke(identity ?? string.Empty, reason ?? string.Empty);
        }

        /// <summary>Notifica si el sistema de chat de voz pasó a estar disponible o inactivo.</summary>
        public void PublishVoiceAvailability(bool isAvailable)
        {
            OnVoiceAvailabilityChanged?.Invoke(isAvailable);
        }

        /// <summary>Notifica la amplitud/energía de voz de un jugador para indicadores visuales o detección de IA.</summary>
        public void PublishPlayerVoiceActivity(string playerKey, float normalizedLevel)
        {
            OnPlayerVoiceActivityUpdated?.Invoke(playerKey ?? string.Empty, normalizedLevel);
        }

        /// <summary>Limpia todas las suscripciones activas (útil en tests y reinicio de sesión).</summary>
        public void ClearAll()
        {
            OnConnectionPhaseChanged = null;
            OnSessionStarted = null;
            OnSessionEnded = null;
            OnTransportHandoverRequested = null;
            OnPlayerKickedOrBanned = null;
            OnVoiceAvailabilityChanged = null;
            OnPlayerVoiceActivityUpdated = null;
        }
        #endregion
    }
}
