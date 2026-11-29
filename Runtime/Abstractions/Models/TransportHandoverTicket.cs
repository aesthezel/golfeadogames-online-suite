using System;

namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Credencial privada de transporte entregada únicamente a miembros aceptados en la sala.
    /// El incremento de TransportEpoch coordina la migración de Host sin disolver el grupo.
    /// </summary>
    [Serializable]
    public readonly struct TransportHandoverTicket
    {
        public ulong RoomId { get; }
        public OnlineTransportMode TransportMode { get; }
        public string RelayJoinCode { get; }
        public string FallbackEndpoint { get; }
        public uint TransportEpoch { get; }

        /// <summary>
        /// Crea un ticket de conexión al plano de datos en tiempo real.
        /// </summary>
        public TransportHandoverTicket(
            ulong roomId,
            OnlineTransportMode transportMode,
            string relayJoinCode,
            string fallbackEndpoint,
            uint transportEpoch)
        {
            RoomId = roomId;
            TransportMode = transportMode;
            RelayJoinCode = relayJoinCode ?? string.Empty;
            FallbackEndpoint = fallbackEndpoint ?? string.Empty;
            TransportEpoch = transportEpoch;
        }
    }
}
