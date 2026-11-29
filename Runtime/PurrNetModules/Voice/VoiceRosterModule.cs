#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;
using PurrNet.Packing;

namespace GolfeadoGames.Online.PurrNet.Voice
{
    /// <summary>
    /// Estado de red sincronizado por jugador para el filtro autoritativo de voz del servidor
    /// (canales Vivo/Muerto, Radio/Walkie-Talkie y Mute global de moderación).
    /// Implementa IPackedSimple serializando ChannelMode como byte primitivo para mantener
    /// GolfeadoGames.Online.Abstractions desacoplado del CodeGen de PurrNet.
    /// </summary>
    [Serializable]
    public struct VoicePlayerNetState : IPackedSimple, IEquatable<VoicePlayerNetState>
    {
        public bool IsAlive;
        public bool IsRadioActive;
        public byte RadioFrequency;
        public bool IsServerMuted;
        public byte ChannelModeRaw;

        /// <summary>Canal de voz tipado sobre su representación primitiva serializable por PurrNet.</summary>
        public VoiceChannelMode ChannelMode
        {
            get => (VoiceChannelMode)ChannelModeRaw;
            set => ChannelModeRaw = (byte)value;
        }

        /// <summary>Estado inicial por defecto para un jugador vivo en chat de proximidad 3D.</summary>
        public static VoicePlayerNetState Default => new VoicePlayerNetState
        {
            IsAlive = true,
            IsRadioActive = false,
            RadioFrequency = 0,
            IsServerMuted = false,
            ChannelModeRaw = (byte)VoiceChannelMode.Proximity3D
        };

        /// <inheritdoc />
        public void Serialize(BitPacker packer)
        {
            Packer<bool>.Serialize(packer, ref IsAlive);
            Packer<bool>.Serialize(packer, ref IsRadioActive);
            Packer<byte>.Serialize(packer, ref RadioFrequency);
            Packer<bool>.Serialize(packer, ref IsServerMuted);
            Packer<byte>.Serialize(packer, ref ChannelModeRaw);
        }

        /// <inheritdoc />
        public bool Equals(VoicePlayerNetState other)
        {
            return IsAlive == other.IsAlive &&
                   IsRadioActive == other.IsRadioActive &&
                   RadioFrequency == other.RadioFrequency &&
                   IsServerMuted == other.IsServerMuted &&
                   ChannelModeRaw == other.ChannelModeRaw;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is VoicePlayerNetState other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return HashCode.Combine(IsAlive, IsRadioActive, RadioFrequency, IsServerMuted, ChannelModeRaw);
        }
    }

    /// <summary>
    /// Estrato B (NetworkModule reutilizable): sincroniza el estado autoritativo de canales de voz
    /// por PlayerID (Vivo/Muerto, Radio y Mute del Host), garantizando consistencia con Late-Joiners.
    /// Guardrail PurrNet: declarar siempre como campo directo inmutable en el NetworkBehaviour anfitrión.
    /// </summary>
    [Serializable]
    public sealed class VoiceRosterModule : NetworkModule
    {
        #region Estados
        /// <summary>Mapa sincronizado de estado de voz por PlayerID gestionado exclusivamente por el servidor.</summary>
        public readonly SyncDictionary<PlayerID, VoicePlayerNetState> PlayerVoiceStates =
            new SyncDictionary<PlayerID, VoicePlayerNetState>();
        #endregion

        #region Logica
        /// <summary>
        /// Registra o actualiza el estado completo de voz de un jugador en el servidor autoritativo.
        /// </summary>
        public void SetPlayerStateServer(PlayerID playerId, VoicePlayerNetState state)
        {
            if (!isServer)
            {
                return;
            }

            // Debug.Log($"[VoiceRosterModule] Actualizando estado voz PlayerID={playerId} | Alive={state.IsAlive} | Channel={state.ChannelMode}");
            PlayerVoiceStates[playerId] = state;
        }

        /// <summary>
        /// Actualiza el estado de vida del jugador (al morir pasa a DeadOnly para bloquear audio hacia vivos).
        /// </summary>
        public void SetPlayerAliveServer(PlayerID playerId, bool isAlive)
        {
            if (!isServer)
            {
                return;
            }

            VoicePlayerNetState state = GetStateOrDefault(playerId);
            state.IsAlive = isAlive;
            state.ChannelMode = isAlive ? VoiceChannelMode.Proximity3D : VoiceChannelMode.DeadOnly;
            PlayerVoiceStates[playerId] = state;
        }

        /// <summary>
        /// Activa o desactiva la radio / walkie-talkie del jugador en una frecuencia específica.
        /// </summary>
        public void SetPlayerRadioServer(PlayerID playerId, bool isRadioActive, byte frequency = 0)
        {
            if (!isServer)
            {
                return;
            }

            VoicePlayerNetState state = GetStateOrDefault(playerId);
            state.IsRadioActive = isRadioActive;
            state.RadioFrequency = frequency;
            PlayerVoiceStates[playerId] = state;
        }

        /// <summary>
        /// Aplica o retira un mute global de moderación desde el Host sobre el jugador indicado.
        /// </summary>
        public void SetPlayerServerMuted(PlayerID playerId, bool isMuted)
        {
            if (!isServer)
            {
                return;
            }

            VoicePlayerNetState state = GetStateOrDefault(playerId);
            state.IsServerMuted = isMuted;
            PlayerVoiceStates[playerId] = state;
        }

        /// <summary>
        /// Elimina el registro de un jugador al abandonar la sesión.
        /// </summary>
        public void UnregisterPlayerServer(PlayerID playerId)
        {
            if (!isServer)
            {
                return;
            }

            PlayerVoiceStates.Remove(playerId);
        }

        /// <summary>
        /// Devuelve el estado sincronizado del jugador o el valor por defecto si aún no está registrado.
        /// </summary>
        public VoicePlayerNetState GetStateOrDefault(PlayerID playerId)
        {
            return PlayerVoiceStates.TryGetValue(playerId, out VoicePlayerNetState state)
                ? state
                : VoicePlayerNetState.Default;
        }
        #endregion
    }
}
#endif
