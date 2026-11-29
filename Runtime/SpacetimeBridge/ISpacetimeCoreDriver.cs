using System;
using System.Collections.Generic;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Spacetime
{
    /// <summary>
    /// Contrato del patrón Driver Inyectado.
    /// Desacopla el paquete UPM de los bindings autogenerados (DbConnection y SpacetimeDB.Types.*)
    /// que viven en el repositorio de cada juego.
    /// </summary>
    public interface ISpacetimeCoreDriver
    {
        /// <summary>Se dispara cuando el cliente establece conexión y recibe su identidad.</summary>
        event Action<string> OnConnected;

        /// <summary>Se dispara cuando la conexión con SpacetimeDB se cierra o falla.</summary>
        event Action<string> OnDisconnected;

        /// <summary>Se dispara cuando un reducer del servidor falla con un mensaje de error legible.</summary>
        event Action<string> OnReducerError;

        /// <summary>Se dispara cuando cambia el conjunto de salas públicas en caché local.</summary>
        event Action OnPublicRoomsChanged;

        /// <summary>Se dispara cuando cambia la sala actual del jugador local.</summary>
        event Action<RoomDescriptor?> OnMyRoomUpdated;

        /// <summary>Se dispara cuando cambia la lista de miembros de la sala actual.</summary>
        event Action<IReadOnlyList<LobbyMemberDTO>> OnMyLobbyMembersUpdated;

        /// <summary>Se dispara cuando llega o cambia la credencial privada de transporte (my_lobby_transport).</summary>
        event Action<TransportHandoverTicket> OnTransportTicketUpdated;

        /// <summary>Se dispara cuando cambia la presencia de amigos aceptados (my_friends_presence).</summary>
        event Action OnFriendsPresenceUpdated;

        /// <summary>Indica si la conexión subyacente está activa.</summary>
        bool IsConnected { get; }

        /// <summary>Identidad local autenticada en formato hexadecimal.</summary>
        string LocalIdentity { get; }

        /// <summary>Abre la conexión hacia el clúster de SpacetimeDB y suscribe las vistas atómicas base.</summary>
        void Connect(string serverUri, string databaseName, string authToken);

        /// <summary>
        /// Debe invocarse en Update() desde el hilo principal de Unity para ejecutar _conn.FrameTick().
        /// Garantiza que los callbacks de filas lleguen sin condiciones de carrera a la UI.
        /// </summary>
        void Tick();

        /// <summary>Cierra la conexión activa limpiamente.</summary>
        void Disconnect();

        /// <summary>Devuelve la instantánea de salas públicas en caché local.</summary>
        IReadOnlyList<RoomDescriptor> GetOpenRoomsSnapshot();

        /// <summary>Devuelve la sala actual del jugador local, si pertenece a alguna.</summary>
        RoomDescriptor? GetMyRoomSnapshot();

        /// <summary>Devuelve los miembros de la sala actual.</summary>
        IReadOnlyList<LobbyMemberDTO> GetMyLobbyMembersSnapshot();

        /// <summary>Devuelve el último ticket privado de transporte en caché local.</summary>
        TransportHandoverTicket? GetMyTransportTicketSnapshot();

        /// <summary>Devuelve la lista en caché de amigos aceptados y su presencia.</summary>
        IReadOnlyList<FriendPresenceDTO> GetFriendsPresenceSnapshot();

        /// <summary>Invoca el reducer para actualizar nombre visible y avatar.</summary>
        void CallSetProfile(string displayName, ushort avatarId);

        /// <summary>Invoca el reducer de creación de sala en OnlineCore.</summary>
        void CallCreateLobby(
            string displayName,
            string region,
            string appVersion,
            string gameModeId,
            byte maxPlayers,
            bool isPrivate,
            bool allowLateJoin);

        /// <summary>Invoca el reducer para unirse a una sala mediante código público y versión.</summary>
        void CallJoinLobbyByCode(string roomCode, string appVersion);

        /// <summary>Invoca el reducer para abandonar la sala actual.</summary>
        void CallLeaveLobby();

        /// <summary>Invoca el reducer para marcar el estado listo/no listo del miembro.</summary>
        void CallSetReady(bool isReady);

        /// <summary>Invoca el reducer para marcar el inicio de partida en la sala (solo Host).</summary>
        void CallStartMatch();

        /// <summary>Invoca el reducer para publicar o actualizar la credencial privada del Relay.</summary>
        void CallPublishTransport(ulong roomId, TransportHandoverTicket ticket);

        /// <summary>Invoca el reducer para enviar una solicitud de amistad.</summary>
        void CallSendFriendRequest(string targetIdentity);

        /// <summary>Invoca el reducer para aceptar una solicitud de amistad.</summary>
        void CallAcceptFriendRequest(string requesterIdentity);

        /// <summary>Invoca el reducer para bloquear a un usuario.</summary>
        void CallBlockUser(string targetIdentity);
    }
}
