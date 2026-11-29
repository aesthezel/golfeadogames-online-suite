namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Selecciona la topología de red activa según la Regla de Exclusión.
    /// </summary>
    public enum OnlineTopologyMode
    {
        /// <summary>SpacetimeDB (metajuego/salas) + PurrNet + Relay Agnóstico.</summary>
        HybridFull = 0,

        /// <summary>Solo PurrNet + Relay sin backend SpacetimeDB (Game Jams o pruebas rápidas).</summary>
        P2PLightweight = 1,

        /// <summary>Solo SpacetimeDB sin PurrNet (cartas, turnos, deducción social).</summary>
        SpacetimeOnly = 2,

        /// <summary>PurrNet en memoria sobre LocalTransport sin sockets (Single Player / Tests).</summary>
        OfflineLocal = 3
    }

    /// <summary>
    /// Proveedor de transporte / Relay utilizado en el plano de datos en tiempo real.
    /// </summary>
    public enum OnlineTransportMode
    {
        Local = 0,
        PurrRelay = 1,
        UnityMPS = 2,
        Steam = 3,
        EOS = 4,
        Composite = 5
    }

    /// <summary>
    /// Estado del ciclo de vida de una sala en el directorio.
    /// </summary>
    public enum RoomState
    {
        Waiting = 0,
        Starting = 1,
        InGame = 2,
        Closed = 3
    }

    /// <summary>
    /// Rol de un miembro dentro de una sala cooperativa.
    /// </summary>
    public enum LobbyRole
    {
        Member = 0,
        Host = 1
    }

    /// <summary>
    /// Estado de presencia social del jugador.
    /// </summary>
    public enum PresenceStatus
    {
        Offline = 0,
        Online = 1,
        InLobby = 2,
        InGame = 3
    }

    /// <summary>
    /// Fase de conexión global reportada por el bus de eventos online.
    /// </summary>
    public enum OnlineConnectionPhase
    {
        Disconnected = 0,
        Connecting = 1,
        Connected = 2,
        MigratingHost = 3,
        Disconnecting = 4
    }

    /// <summary>
    /// Modo de transmisión del micrófono local en el sistema de chat de voz.
    /// </summary>
    public enum VoiceTransmitMode
    {
        /// <summary>Micrófono abierto controlado por umbral RMS (Noise Gate / VAD) con tiempo de retención.</summary>
        VoiceActivity = 0,

        /// <summary>Solo transmite mientras se mantiene pulsada la tecla de Push-to-Talk.</summary>
        PushToTalk = 1,

        /// <summary>Micrófono silenciado por completo; garantiza 0 bytes/s de tráfico saliente.</summary>
        Muted = 2
    }

    /// <summary>
    /// Canal lógico de enrutamiento de voz aplicado por el filtro autoritativo del servidor (Host).
    /// </summary>
    public enum VoiceChannelMode : byte
    {
        /// <summary>Chat de proximidad 3D espacial con culling por distancia en el Host.</summary>
        Proximity3D = 0,

        /// <summary>Audio 2D plano global (ideal para salas de Lobby previas a la partida).</summary>
        Global2D = 1,

        /// <summary>Canal de radio / walkie-talkie que omite el chequeo de distancia entre receptores sintonizados.</summary>
        Radio = 2,

        /// <summary>Canal exclusivo de jugadores eliminados; el servidor bloquea el reenvío hacia jugadores vivos.</summary>
        DeadOnly = 3
    }

    /// <summary>
    /// Proveedor concreto de chat de voz seleccionado desde OnlineProfileSO (arquitectura hexagonal multi-proveedor).
    /// </summary>
    public enum VoiceProviderMode
    {
        /// <summary>Sin chat de voz (Singleplayer / OfflineLocal o juegos sin micrófono; inyecta NullVoiceChatService).</summary>
        Disabled = 0,

        /// <summary>Transporte nativo en C# puro sobre PurrNet Unreliable con códec IMA-ADPCM 4-bit ($0, cero paquetes externos).</summary>
        NativePurrNet = 1,

        /// <summary>Open-Source MIT: UniVoice + Concentus (Opus 24 kbps) sobre PurrNet Unreliable ($0 perpetuo; cae a NativePurrNet si falta el paquete).</summary>
        UniVoicePurrNet = 2,

        /// <summary>Unity Gaming Services Vivox 16.x (capa gratuita hasta 5,000 PCU, AEC/AGC y 0 bytes en Unity Relay).</summary>
        UnityVivox = 3,

        /// <summary>Paquete comercial PurrVoice (dev.purrnet.voice, requiere membresía de pago).</summary>
        PurrVoice = 4
    }
}
