using SpacetimeDB;

namespace GolfeadoGames.Online.Server.Core
{
    /// <summary>
    /// Las 6 vistas públicas atómicas de OnlineCore.
    /// Cada vista devuelve un tipo homogéneo y aplica reglas estrictas de visibilidad en servidor.
    /// </summary>
    public static partial class OnlineCoreModule
    {
        /// <summary>
        /// Buscador público de salas: solo salas no privadas con plazas libres y en espera o con LateJoin.
        /// </summary>
        [SpacetimeDB.View(Accessor = "PublicLobbyBrowser", Public = true)]
        public static List<LobbyRoom> PublicLobbyBrowser(AnonymousViewContext ctx)
        {
            List<LobbyRoom> results = new();
            foreach (var room in ctx.Db.LobbyRoom.IsPrivate.Filter(false))
            {
                if (room.CurrentPlayers < room.MaxPlayers &&
                    (room.State == LobbyState.Waiting || room.AllowLateJoin))
                {
                    results.Add(room);
                }
            }

            return results;
        }

        /// <summary>Devuelve únicamente la sala a la que pertenece el llamante.</summary>
        [SpacetimeDB.View(Accessor = "MyLobbyRoom", Public = true)]
        public static LobbyRoom? MyLobbyRoom(ViewContext ctx)
        {
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is not { } member)
            {
                return null;
            }

            return ctx.Db.LobbyRoom.Id.Find(member.RoomId);
        }

        /// <summary>Devuelve los miembros de la sala activa del llamante.</summary>
        [SpacetimeDB.View(Accessor = "MyLobbyMembers", Public = true)]
        public static List<LobbyMember> MyLobbyMembers(ViewContext ctx)
        {
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is not { } member)
            {
                return new List<LobbyMember>();
            }

            return ctx.Db.LobbyMember.RoomId.Filter(member.RoomId).ToList();
        }

        /// <summary>
        /// Expone la credencial privada del Relay ÚNICAMENTE a miembros aceptados de la sala.
        /// </summary>
        [SpacetimeDB.View(Accessor = "MyLobbyTransport", Public = true)]
        public static LobbyTransport? MyLobbyTransport(ViewContext ctx)
        {
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is not { } member)
            {
                return null;
            }

            return ctx.Db.LobbyTransport.RoomId.Find(member.RoomId);
        }

        /// <summary>Devuelve las relaciones sociales donde participa el llamante.</summary>
        [SpacetimeDB.View(Accessor = "MySocialRelations", Public = true)]
        public static List<SocialRelation> MySocialRelations(ViewContext ctx)
        {
            List<SocialRelation> relations = new();
            relations.AddRange(ctx.Db.SocialRelation.UserLow.Filter(ctx.Sender));
            relations.AddRange(ctx.Db.SocialRelation.UserHigh.Filter(ctx.Sender));
            return relations;
        }

        /// <summary>Expone presencia únicamente de relaciones en estado Accepted.</summary>
        [SpacetimeDB.View(Accessor = "MyFriendsPresence", Public = true)]
        public static List<UserPresence> MyFriendsPresence(ViewContext ctx)
        {
            List<UserPresence> friends = new();

            foreach (var rel in ctx.Db.SocialRelation.UserLow.Filter(ctx.Sender))
            {
                if (rel.Status == SocialStatus.Accepted &&
                    ctx.Db.UserPresence.Identity.Find(rel.UserHigh) is { } presence)
                {
                    friends.Add(presence);
                }
            }

            foreach (var rel in ctx.Db.SocialRelation.UserHigh.Filter(ctx.Sender))
            {
                if (rel.Status == SocialStatus.Accepted &&
                    ctx.Db.UserPresence.Identity.Find(rel.UserLow) is { } presence)
                {
                    friends.Add(presence);
                }
            }

            return friends;
        }
    }
}
