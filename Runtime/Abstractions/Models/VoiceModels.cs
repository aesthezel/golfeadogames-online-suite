using System;

namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Configuración declarativa inmutable del sistema de chat de voz modular multi-proveedor.
    /// Define el proveedor seleccionado y parámetros por defecto de VAD, proximidad 3D y culling autoritativo en el Host.
    /// </summary>
    [Serializable]
    public readonly struct VoiceSettingsDTO
    {
        public bool Enabled { get; }
        public VoiceProviderMode ProviderMode { get; }
        public VoiceTransmitMode DefaultTransmitMode { get; }
        public float DefaultVadThreshold { get; }
        public float VadHoldTimeSeconds { get; }
        public bool Use3DProximityByDefault { get; }
        public float MinHearingDistance { get; }
        public float MaxHearingDistance { get; }
        public float ServerCullRadius { get; }
        public bool DeadCanHearAlive { get; }

        /// <summary>
        /// Crea una instancia inmutable con los parámetros base de configuración de voz.
        /// </summary>
        public VoiceSettingsDTO(
            bool enabled,
            VoiceTransmitMode defaultTransmitMode = VoiceTransmitMode.VoiceActivity,
            float defaultVadThreshold = 0.04f,
            float vadHoldTimeSeconds = 0.30f,
            bool use3DProximityByDefault = true,
            float minHearingDistance = 2.5f,
            float maxHearingDistance = 30f,
            float serverCullRadius = 36f,
            bool deadCanHearAlive = true,
            VoiceProviderMode providerMode = VoiceProviderMode.UniVoicePurrNet)
        {
            Enabled = enabled && providerMode != VoiceProviderMode.Disabled;
            ProviderMode = enabled ? providerMode : VoiceProviderMode.Disabled;
            DefaultTransmitMode = defaultTransmitMode;
            DefaultVadThreshold = defaultVadThreshold < 0f ? 0f : (defaultVadThreshold > 1f ? 1f : defaultVadThreshold);
            VadHoldTimeSeconds = vadHoldTimeSeconds < 0f ? 0f : vadHoldTimeSeconds;
            Use3DProximityByDefault = use3DProximityByDefault;
            MinHearingDistance = minHearingDistance < 0.1f ? 0.1f : minHearingDistance;
            MaxHearingDistance = maxHearingDistance < MinHearingDistance ? MinHearingDistance : maxHearingDistance;
            // Mantener margen de histéresis del servidor al menos igual a MaxHearingDistance para evitar cortes bruscos.
            ServerCullRadius = serverCullRadius < MaxHearingDistance ? MaxHearingDistance : serverCullRadius;
            DeadCanHearAlive = deadCanHearAlive;
        }
    }

    /// <summary>
    /// Instantánea liviana y agnóstica del motor con el estado espacial y de gameplay de un participante,
    /// utilizada por el filtro autoritativo del servidor (Host) para decidir el reenvío de paquetes de voz.
    /// </summary>
    [Serializable]
    public readonly struct VoiceServerParticipantState
    {
        public string PlayerKey { get; }
        public float PositionX { get; }
        public float PositionY { get; }
        public float PositionZ { get; }
        public bool IsAlive { get; }
        public bool IsRadioActive { get; }
        public byte RadioFrequency { get; }
        public bool IsServerMuted { get; }
        public VoiceChannelMode ChannelMode { get; }

        /// <summary>
        /// Crea una instantánea inmutable de participante para evaluación de enrutamiento en el Host.
        /// </summary>
        public VoiceServerParticipantState(
            string playerKey,
            float positionX,
            float positionY,
            float positionZ,
            bool isAlive = true,
            bool isRadioActive = false,
            byte radioFrequency = 0,
            bool isServerMuted = false,
            VoiceChannelMode channelMode = VoiceChannelMode.Proximity3D)
        {
            PlayerKey = playerKey ?? string.Empty;
            PositionX = positionX;
            PositionY = positionY;
            PositionZ = positionZ;
            IsAlive = isAlive;
            IsRadioActive = isRadioActive;
            RadioFrequency = radioFrequency;
            IsServerMuted = isServerMuted;
            ChannelMode = channelMode;
        }

        /// <summary>
        /// Calcula la distancia al cuadrado hasta otro participante sin invocar raíz cuadrada.
        /// </summary>
        public float SqrDistanceTo(in VoiceServerParticipantState other)
        {
            float dx = PositionX - other.PositionX;
            float dy = PositionY - other.PositionY;
            float dz = PositionZ - other.PositionZ;
            return (dx * dx) + (dy * dy) + (dz * dz);
        }
    }
}
