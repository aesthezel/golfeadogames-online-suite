// Plantilla de adaptador ligero (~60 líneas) para conectar los bindings autogenerados
// de SpacetimeDB (Assets/_Project/Generated/SpacetimeBindings/) con ISpacetimeCoreDriver.
//
// Instrucciones:
// 1. Instala el SDK cliente de SpacetimeDB 2.x en Packages/manifest.json.
// 2. Ejecuta "GolfeadoGames/Online Suite/SpacetimeDB/Generar Bindings C#".
// 3. Copia este archivo a Assets/_Project/Core/Online/GameSpacetimeDriver.cs y descomenta
//    las llamadas hacia tu DbConnection autogenerada.

/*
#if ONLINE_USE_SPACETIMEDB
using System;
using System.Collections.Generic;
using GolfeadoGames.Online.Abstractions.Models;
using GolfeadoGames.Online.Spacetime;
// using SpacetimeDB;
// using SpacetimeDB.Types;

namespace YourGame.Core.Online
{
    public sealed class GameSpacetimeDriver : ISpacetimeCoreDriver
    {
        // private DbConnection _conn;

        public event Action<string> OnConnected;
        public event Action<string> OnDisconnected;
        public event Action OnPublicRoomsChanged;
        public event Action<RoomDescriptor?> OnMyRoomUpdated;
        public event Action<IReadOnlyList<LobbyMemberDTO>> OnMyLobbyMembersUpdated;
        public event Action<TransportHandoverTicket> OnTransportTicketUpdated;
        public event Action OnFriendsPresenceUpdated;

        public bool IsConnected => false; // _conn != null && _conn.IsActive;
        public string LocalIdentity => string.Empty;

        public void Connect(string serverUri, string databaseName, string authToken)
        {
            // _conn = DbConnection.Builder()
            //     .WithUri(serverUri)
            //     .WithDatabaseName(databaseName)
            //     .WithToken(authToken)
            //     .OnConnect((conn, identity, token) =>
            //     {
            //         conn.SubscriptionBuilder().Subscribe(new[]
            //         {
            //             "SELECT * FROM public_lobby_browser",
            //             "SELECT * FROM my_lobby_room",
            //             "SELECT * FROM my_lobby_members",
            //             "SELECT * FROM my_lobby_transport",
            //             "SELECT * FROM my_friends_presence"
            //         });
            //         OnConnected?.Invoke(identity.ToString());
            //     })
            //     .Build();
        }

        public void Tick() { /* _conn?.FrameTick(); */ }
        public void Disconnect() { /* _conn?.Disconnect(); */ }

        public IReadOnlyList<RoomDescriptor> GetOpenRoomsSnapshot() => Array.Empty<RoomDescriptor>();
        public RoomDescriptor? GetMyRoomSnapshot() => null;
        public IReadOnlyList<LobbyMemberDTO> GetMyLobbyMembersSnapshot() => Array.Empty<LobbyMemberDTO>();
        public IReadOnlyList<FriendPresenceDTO> GetFriendsPresenceSnapshot() => Array.Empty<FriendPresenceDTO>();

        public void CallCreateLobby(string displayName, string region, string appVersion, string gameModeId, byte maxPlayers, bool isPrivate, bool allowLateJoin) { }
        public void CallJoinLobbyByCode(string roomCode) { }
        public void CallLeaveLobby() { }
        public void CallSetReady(bool isReady) { }
        public void CallPublishTransport(ulong roomId, TransportHandoverTicket ticket) { }
        public void CallSendFriendRequest(string targetIdentity) { }
        public void CallAcceptFriendRequest(string requesterIdentity) { }
        public void CallBlockUser(string targetIdentity) { }
    }
}
#endif
*/
