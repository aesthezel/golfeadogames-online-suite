using SpacetimeDB;

namespace GolfeadoGames.Online.Server.Core
{
    /// <summary>
    /// Esquema base del submódulo OnlineCore.
    /// Regla de privacidad por defecto: TODAS las tablas base llevan Public = false.
    /// Toda lectura cliente pasa exclusivamente por vistas [View] atómicas filtradas en servidor.
    /// </summary>
    public static partial class OnlineCoreModule
    {
        #region Tipos
        [SpacetimeDB.Type]
        public enum PresenceState
        {
            Offline,
            Online,
            InLobby,
            InGame
        }

        [SpacetimeDB.Type]
        public enum LobbyState
        {
            Waiting,
            Starting,
            InGame,
            Closed
        }

        [SpacetimeDB.Type]
        public enum LobbyRoleKind
        {
            Member,
            Host
        }

        [SpacetimeDB.Type]
        public enum LobbyTimerKind
        {
            StartCountdown,
            HostGraceTimeout,
            IdleRoomCleanup
        }

        [SpacetimeDB.Type]
        public enum SocialStatus
        {
            Pending,
            Accepted,
            Blocked
        }
        #endregion

        #region Tablas Identidad y Conexiones
        /// <summary>Perfil público básico del jugador.</summary>
        [SpacetimeDB.Table(Accessor = "UserProfile", Public = false)]
        public partial struct UserProfile
        {
            [SpacetimeDB.PrimaryKey]
            public Identity Identity;
            public string DisplayName;
            public ushort AvatarId;
            public Timestamp CreatedAt;
        }

        /// <summary>
        /// Seguimiento exacto de conexiones activas por ConnectionId.
        /// Impide expulsar a un jugador que reconectó rápido tras un microcorte de Wi-Fi.
        /// </summary>
        [SpacetimeDB.Table(Accessor = "ActiveConnection", Public = false)]
        public partial struct ActiveConnection
        {
            [SpacetimeDB.PrimaryKey]
            public ConnectionId ConnectionId;

            [SpacetimeDB.Index.BTree]
            public Identity Identity;

            public Timestamp ConnectedAt;
        }

        /// <summary>
        /// Presencia social sin campo last_heartbeat para evitar tormentas de eventos hacia amigos.
        /// </summary>
        [SpacetimeDB.Table(Accessor = "UserPresence", Public = false)]
        public partial struct UserPresence
        {
            [SpacetimeDB.PrimaryKey]
            public Identity Identity;
            public PresenceState Status;
            public ulong CurrentLobbyId;
            public Timestamp StatusUpdatedAt;
        }
        #endregion

        #region Tablas Lobbies y Transporte Privado
        /// <summary>Metadatos públicos de sala con filtro de compatibilidad por AppVersion.</summary>
        [SpacetimeDB.Table(Accessor = "LobbyRoom", Public = false)]
        public partial struct LobbyRoom
        {
            [SpacetimeDB.PrimaryKey]
            [SpacetimeDB.AutoInc]
            public ulong Id;

            [SpacetimeDB.Unique]
            public string RoomCode;

            [SpacetimeDB.Index.BTree]
            public Identity HostIdentity;

            public string Name;

            [SpacetimeDB.Index.BTree]
            public string Region;

            [SpacetimeDB.Index.BTree]
            public string AppVersion;

            public string GameModeId;
            public byte MaxPlayers;
            public byte CurrentPlayers;

            [SpacetimeDB.Index.BTree]
            public bool IsPrivate;

            public bool AllowLateJoin;
            public LobbyState State;
            public Timestamp CreatedAt;
        }

        /// <summary>
        /// Credencial privada de Relay separada de LobbyRoom por seguridad:
        /// ningún usuario externo a la sala puede leer el RelayJoinCode ni el FallbackEndpoint.
        /// </summary>
        [SpacetimeDB.Table(Accessor = "LobbyTransport", Public = false)]
        public partial struct LobbyTransport
        {
            [SpacetimeDB.PrimaryKey]
            public ulong RoomId;
            public byte TransportType;
            public string RelayJoinCode;
            public string FallbackEndpoint;
            public uint TransportEpoch;
        }

        /// <summary>Membresía activa y orden determinista de sucesión de Host por SlotIndex.</summary>
        [SpacetimeDB.Table(Accessor = "LobbyMember", Public = false)]
        public partial struct LobbyMember
        {
            [SpacetimeDB.PrimaryKey]
            public Identity Identity;

            [SpacetimeDB.Index.BTree]
            public ulong RoomId;

            public string DisplayName;
            public byte SlotIndex;
            public LobbyRoleKind Role;
            public bool IsReady;
            public Timestamp JoinedAt;
        }

        /// <summary>Lista autoritativa de baneos por sala para impedir reingresos con código en caché.</summary>
        [SpacetimeDB.Table(Accessor = "LobbyBan", Public = false)]
        public partial struct LobbyBan
        {
            [SpacetimeDB.PrimaryKey]
            [SpacetimeDB.AutoInc]
            public ulong Id;

            [SpacetimeDB.Index.BTree]
            public ulong RoomId;

            [SpacetimeDB.Index.BTree]
            public Identity BannedIdentity;
        }

        /// <summary>Temporizadores autoritativos en servidor (cuentas atrás, HostGraceTimeout y limpieza).</summary>
        [SpacetimeDB.Table(Accessor = "LobbyTimer", Scheduled = nameof(ProcessLobbyTimer), Public = false)]
        public partial struct LobbyTimer
        {
            [SpacetimeDB.PrimaryKey]
            [SpacetimeDB.AutoInc]
            public ulong ScheduledId;

            public ScheduleAt ScheduledAt;

            [SpacetimeDB.Index.BTree]
            public ulong RoomId;

            public LobbyTimerKind TimerKind;
        }
        #endregion

        #region Tablas Grafo Social Canónico
        /// <summary>
        /// Grafo social canónico: UserLow siempre es menor lexicográficamente que UserHigh,
        /// haciendo matemáticamente imposible duplicar filas (A,B) y (B,A).
        /// </summary>
        [SpacetimeDB.Table(Accessor = "SocialRelation", Public = false)]
        public partial struct SocialRelation
        {
            [SpacetimeDB.PrimaryKey]
            public string PairKey;

            [SpacetimeDB.Index.BTree]
            public Identity UserLow;

            [SpacetimeDB.Index.BTree]
            public Identity UserHigh;

            public Identity InitiatedBy;
            public SocialStatus Status;
            public Timestamp UpdatedAt;
        }
        #endregion
    }
}
