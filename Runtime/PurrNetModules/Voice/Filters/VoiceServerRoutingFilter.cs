#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using System.Collections.Generic;
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;

namespace GolfeadoGames.Online.PurrNet.Voice.Filters
{
    /// <summary>
    /// Filtro 2 (Server-side / Host autoritativo): realiza Proximity Culling con margen de histéresis
    /// (comparando distancia al cuadrado sin raíz cuadrada) y aplica reglas autoritativas de canales
    /// (Lobby 2D, Proximidad 3D, Vivo/Muerto anti-ghosting, Radio/Walkie-Talkie y Mute global del Host).
    /// </summary>
    [DontPack]
    public sealed class VoiceServerRoutingFilter
    {
        #region Configuracion
        private float _cullRadius;
        private float _cullRadiusSqr;
        private bool _deadCanHearAlive;
        #endregion

        #region Estados
        private readonly Dictionary<string, VoiceServerParticipantState> _participants =
            new Dictionary<string, VoiceServerParticipantState>(16, StringComparer.Ordinal);
        private readonly HashSet<string> _serverMutedPlayers = new HashSet<string>(StringComparer.Ordinal);
        #endregion

        #region Propiedades
        /// <summary>Radio de culling del servidor en metros (recomendado ~1.2x de MaxHearingDistance).</summary>
        public float CullRadius
        {
            get => _cullRadius;
            set
            {
                _cullRadius = value < 0.1f ? 0.1f : value;
                _cullRadiusSqr = _cullRadius * _cullRadius;
            }
        }

        /// <summary>Si es true, los jugadores muertos pueden escuchar a jugadores vivos (pero nunca al revés).</summary>
        public bool DeadCanHearAlive
        {
            get => _deadCanHearAlive;
            set => _deadCanHearAlive = value;
        }
        #endregion

        #region Inicio
        /// <summary>
        /// Inicializa el filtro autoritativo del servidor con el radio de culling y regla de espectadores.
        /// </summary>
        public VoiceServerRoutingFilter(float cullRadius = 36f, bool deadCanHearAlive = true)
        {
            CullRadius = cullRadius;
            _deadCanHearAlive = deadCanHearAlive;
        }
        #endregion

        #region Logica
        /// <summary>
        /// Registra o actualiza la instantánea espacial y de estado de un participante en el Host.
        /// </summary>
        public void UpsertParticipant(in VoiceServerParticipantState state)
        {
            if (string.IsNullOrWhiteSpace(state.PlayerKey))
            {
                return;
            }

            _participants[state.PlayerKey] = state;
        }

        /// <summary>
        /// Elimina un participante al desconectarse del servidor.
        /// </summary>
        public void RemoveParticipant(string playerKey)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            _participants.Remove(playerKey);
        }

        /// <summary>
        /// Aplica o retira un mute global autoritativo desde el Host sobre un jugador (moderación).
        /// </summary>
        public void SetServerMuted(string playerKey, bool muted)
        {
            if (string.IsNullOrWhiteSpace(playerKey))
            {
                return;
            }

            if (muted)
            {
                _serverMutedPlayers.Add(playerKey);
            }
            else
            {
                _serverMutedPlayers.Remove(playerKey);
            }
        }

        /// <summary>
        /// Indica si el jugador tiene aplicado un mute global en el servidor.
        /// </summary>
        public bool IsServerMuted(string playerKey)
        {
            return !string.IsNullOrWhiteSpace(playerKey) && _serverMutedPlayers.Contains(playerKey);
        }

        /// <summary>
        /// Evalúa si el Host debe reenviar un paquete Opus desde senderKey hacia receiverKey.
        /// </summary>
        public bool CanRelayVoice(string senderKey, string receiverKey)
        {
            if (string.IsNullOrWhiteSpace(senderKey) || string.IsNullOrWhiteSpace(receiverKey))
            {
                return false;
            }

            // Nunca reenviar la voz de un jugador a sí mismo por red (regla anti-eco).
            if (string.Equals(senderKey, receiverKey, StringComparison.Ordinal))
            {
                return false;
            }

            if (_serverMutedPlayers.Contains(senderKey))
            {
                return false;
            }

            if (!_participants.TryGetValue(senderKey, out VoiceServerParticipantState sender) ||
                !_participants.TryGetValue(receiverKey, out VoiceServerParticipantState receiver))
            {
                // Si aún no hay metadatos espaciales registrados, permitir por defecto en fase de transición.
                return true;
            }

            return CanRelayVoice(in sender, in receiver);
        }

        /// <summary>
        /// Evalúa de forma pura y sin asignaciones si el Host debe reenviar audio entre dos participantes.
        /// </summary>
        public bool CanRelayVoice(in VoiceServerParticipantState sender, in VoiceServerParticipantState receiver)
        {
            if (string.Equals(sender.PlayerKey, receiver.PlayerKey, StringComparison.Ordinal))
            {
                return false;
            }

            if (sender.IsServerMuted || _serverMutedPlayers.Contains(sender.PlayerKey))
            {
                return false;
            }

            // Regla autoritativa anti-ghosting: un jugador muerto o en canal DeadOnly NUNCA puede ser oído por un vivo.
            bool senderIsDead = !sender.IsAlive || sender.ChannelMode == VoiceChannelMode.DeadOnly;
            bool receiverIsDead = !receiver.IsAlive || receiver.ChannelMode == VoiceChannelMode.DeadOnly;

            if (senderIsDead && !receiverIsDead)
            {
                return false;
            }

            if (!senderIsDead && receiverIsDead && !_deadCanHearAlive)
            {
                return false;
            }

            // Canal Global2D (ej. Lobby): omitir chequeo de distancia.
            if (sender.ChannelMode == VoiceChannelMode.Global2D || receiver.ChannelMode == VoiceChannelMode.Global2D)
            {
                return true;
            }

            // Radio / Walkie-Talkie: omite el chequeo de distancia si ambos tienen radio activa en la misma frecuencia.
            if (sender.IsRadioActive && receiver.IsRadioActive && sender.RadioFrequency == receiver.RadioFrequency)
            {
                return true;
            }

            if (sender.ChannelMode == VoiceChannelMode.Radio && receiver.ChannelMode == VoiceChannelMode.Radio &&
                sender.RadioFrequency == receiver.RadioFrequency)
            {
                return true;
            }

            // Chat entre muertos: no requiere proximidad física si ambos están eliminados.
            if (senderIsDead && receiverIsDead)
            {
                return true;
            }

            // Culling por proximidad 3D usando distancia al cuadrado (ahorra CPU y ancho de banda de subida O(N^2)).
            return sender.SqrDistanceTo(in receiver) <= _cullRadiusSqr;
        }

        /// <summary>
        /// Limpia todos los participantes y mutes al cerrar una sesión.
        /// </summary>
        public void Clear()
        {
            _participants.Clear();
            _serverMutedPlayers.Clear();
        }
        #endregion
    }
}
#endif
