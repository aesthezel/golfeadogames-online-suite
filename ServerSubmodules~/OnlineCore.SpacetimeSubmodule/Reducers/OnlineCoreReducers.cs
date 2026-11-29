using SpacetimeDB;

namespace GolfeadoGames.Online.Server.Core
{
    /// <summary>
    /// Reducers completos del submódulo OnlineCore (Ciclo de vida, Perfiles, Salas por Invitación,
    /// Handover de Relay y Migración de Host por HostGraceTimeout).
    /// Nota SpacetimeDB 2.16: los submódulos con [Namespace] delegan Lifecycle Hooks vía ctx.As.OnlineCore.
    /// </summary>
    public static partial class OnlineCoreModule
    {
        private const long HostGraceTimeoutMicros = 20_000_000L; // 20 segundos de gracia para reconexión de Host

        #region Lifecycle Helpers
        /// <summary>
        /// Registra la conexión entrante en ActiveConnection, asegura UserProfile por defecto,
        /// actualiza presencia y cancela cualquier HostGraceTimeout pendiente si el Host reconectó.
        /// </summary>
        public static void HandleClientConnected(ReducerContext ctx)
        {
            if (ctx.ConnectionId is not { } connId)
            {
                return;
            }

            ctx.Db.ActiveConnection.Insert(new ActiveConnection
            {
                ConnectionId = connId,
                Identity = ctx.Sender,
                ConnectedAt = ctx.Timestamp
            });

            if (ctx.Db.UserProfile.Identity.Find(ctx.Sender) is null)
            {
                string idHex = ctx.Sender.ToString();
                string shortTag = idHex.Length >= 6 ? idHex[..6].ToUpperInvariant() : "USER";
                ctx.Db.UserProfile.Insert(new UserProfile
                {
                    Identity = ctx.Sender,
                    DisplayName = $"Player_{shortTag}",
                    AvatarId = 0,
                    CreatedAt = ctx.Timestamp
                });
            }

            ulong currentLobbyId = 0;
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is { } member)
            {
                currentLobbyId = member.RoomId;

                // Si era Host y había un HostGraceTimeout programado, cancelarlo para mantener la sala intacta.
                if (member.Role == LobbyRoleKind.Host)
                {
                    CancelTimersOfKind(ctx, member.RoomId, LobbyTimerKind.HostGraceTimeout);
                }
            }

            PresenceState nextStatus = currentLobbyId > 0 ? PresenceState.InLobby : PresenceState.Online;
            UpsertPresence(ctx, ctx.Sender, nextStatus, currentLobbyId);
        }

        /// <summary>
        /// Elimina solo el ConnectionId desconectado. Si el usuario llega a 0 conexiones activas:
        /// marca Offline, retira clientes de la sala o programa HostGraceTimeout (20 s) si es Host.
        /// </summary>
        public static void HandleClientDisconnected(ReducerContext ctx)
        {
            if (ctx.ConnectionId is not { } connId)
            {
                return;
            }

            ctx.Db.ActiveConnection.ConnectionId.Delete(connId);

            if (HasAnyActiveConnection(ctx, ctx.Sender))
            {
                return;
            }

            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is { } member)
            {
                if (member.Role == LobbyRoleKind.Host)
                {
                    UpsertPresence(ctx, ctx.Sender, PresenceState.Offline, member.RoomId);

                    Timestamp fireAt = ctx.Timestamp + new TimeDuration(HostGraceTimeoutMicros);
                    ctx.Db.LobbyTimer.Insert(new LobbyTimer
                    {
                        ScheduledAt = new ScheduleAt.Time(fireAt),
                        RoomId = member.RoomId,
                        TimerKind = LobbyTimerKind.HostGraceTimeout
                    });
                }
                else
                {
                    RemovePlayerFromLobbyInternal(ctx, ctx.Sender);
                    UpsertPresence(ctx, ctx.Sender, PresenceState.Offline, 0);
                }
            }
            else
            {
                UpsertPresence(ctx, ctx.Sender, PresenceState.Offline, 0);
            }
        }
        #endregion

        #region Reducers de Perfil
        /// <summary>Actualiza el nombre y avatar del jugador autenticado y sincroniza su copia en LobbyMember.</summary>
        [SpacetimeDB.Reducer]
        public static void SetProfile(ReducerContext ctx, string displayName, ushort avatarId)
        {
            string sanitized = string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName.Trim();
            if (sanitized.Length > 24)
            {
                sanitized = sanitized[..24];
            }

            if (ctx.Db.UserProfile.Identity.Find(ctx.Sender) is { } existing)
            {
                ctx.Db.UserProfile.Identity.Update(existing with
                {
                    DisplayName = sanitized,
                    AvatarId = avatarId
                });
            }
            else
            {
                ctx.Db.UserProfile.Insert(new UserProfile
                {
                    Identity = ctx.Sender,
                    DisplayName = sanitized,
                    AvatarId = avatarId,
                    CreatedAt = ctx.Timestamp
                });
            }

            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is { } member)
            {
                ctx.Db.LobbyMember.Identity.Update(member with { DisplayName = sanitized });
            }
        }
        #endregion

        #region Reducers de Salas e Invitaciones
        /// <summary>
        /// Crea una sala nueva generando un RoomCode único de 6 caracteres y asigna al creador como Host (Slot 0).
        /// </summary>
        [SpacetimeDB.Reducer]
        public static void CreateLobby(
            ReducerContext ctx,
            string roomName,
            string region,
            string appVersion,
            string gameModeId,
            byte maxPlayers,
            bool isPrivate,
            bool allowLateJoin)
        {
            // Garantiza que el jugador no permanezca en una sala anterior fantasma.
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is not null)
            {
                RemovePlayerFromLobbyInternal(ctx, ctx.Sender);
            }

            string cleanName = string.IsNullOrWhiteSpace(roomName) ? "Coop Room" : roomName.Trim();
            if (cleanName.Length > 32)
            {
                cleanName = cleanName[..32];
            }

            byte clampedMax = Math.Clamp(maxPlayers, (byte)1, (byte)16);
            string roomCode = RoomCodeGenerator.GenerateUniqueCode(ctx, 6);

            LobbyRoom insertedRoom = ctx.Db.LobbyRoom.Insert(new LobbyRoom
            {
                Id = 0,
                RoomCode = roomCode,
                HostIdentity = ctx.Sender,
                Name = cleanName,
                Region = string.IsNullOrWhiteSpace(region) ? "local" : region.Trim(),
                AppVersion = string.IsNullOrWhiteSpace(appVersion) ? "0.1.0" : appVersion.Trim(),
                GameModeId = string.IsNullOrWhiteSpace(gameModeId) ? "friend_slop_coop" : gameModeId.Trim(),
                MaxPlayers = clampedMax,
                CurrentPlayers = 1,
                IsPrivate = isPrivate,
                AllowLateJoin = allowLateJoin,
                State = LobbyState.Waiting,
                CreatedAt = ctx.Timestamp
            });

            string displayName = GetDisplayNameOrDefault(ctx, ctx.Sender);

            ctx.Db.LobbyMember.Insert(new LobbyMember
            {
                Identity = ctx.Sender,
                RoomId = insertedRoom.Id,
                DisplayName = displayName,
                SlotIndex = 0,
                Role = LobbyRoleKind.Host,
                IsReady = true,
                JoinedAt = ctx.Timestamp
            });

            UpsertPresence(ctx, ctx.Sender, PresenceState.InLobby, insertedRoom.Id);
        }

        /// <summary>
        /// Une al llamante a una sala mediante código de invitación validando versión, estado, cupo y baneos.
        /// </summary>
        [SpacetimeDB.Reducer]
        public static void JoinLobbyByCode(ReducerContext ctx, string roomCode, string appVersion)
        {
            string normalizedCode = RoomCodeGenerator.NormalizeCode(roomCode);
            if (string.IsNullOrEmpty(normalizedCode))
            {
                throw new Exception("El código de invitación está vacío.");
            }

            if (ctx.Db.LobbyRoom.RoomCode.Find(normalizedCode) is not { } room)
            {
                throw new Exception("Código inválido: no existe ninguna sala con ese código.");
            }

            if (!string.IsNullOrWhiteSpace(appVersion) &&
                !string.Equals(room.AppVersion, appVersion.Trim(), StringComparison.Ordinal))
            {
                throw new Exception($"Versión incompatible (Sala: {room.AppVersion}, Cliente: {appVersion}).");
            }

            if (IsBannedFromRoom(ctx, room.Id, ctx.Sender))
            {
                throw new Exception("No tienes permiso para entrar a esta sala.");
            }

            // Si ya es miembro de esta misma sala, operación idempotente.
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is { } existingMember)
            {
                if (existingMember.RoomId == room.Id)
                {
                    return;
                }

                RemovePlayerFromLobbyInternal(ctx, ctx.Sender);
                // Releer sala tras salir de la anterior por seguridad.
                if (ctx.Db.LobbyRoom.Id.Find(room.Id) is not { } refreshedRoom)
                {
                    throw new Exception("La sala ya no está disponible.");
                }

                room = refreshedRoom;
            }

            if (room.State == LobbyState.Closed)
            {
                throw new Exception("La sala está cerrada.");
            }

            if (room.State != LobbyState.Waiting && !room.AllowLateJoin)
            {
                throw new Exception("La partida ya comenzó y no admite entrada tardía.");
            }

            if (room.CurrentPlayers >= room.MaxPlayers)
            {
                throw new Exception("La sala está llena.");
            }

            byte slotIndex = FindLowestFreeSlot(ctx, room.Id, room.MaxPlayers);
            string displayName = GetDisplayNameOrDefault(ctx, ctx.Sender);

            ctx.Db.LobbyMember.Insert(new LobbyMember
            {
                Identity = ctx.Sender,
                RoomId = room.Id,
                DisplayName = displayName,
                SlotIndex = slotIndex,
                Role = LobbyRoleKind.Member,
                IsReady = false,
                JoinedAt = ctx.Timestamp
            });

            ctx.Db.LobbyRoom.Id.Update(room with
            {
                CurrentPlayers = (byte)(room.CurrentPlayers + 1)
            });

            UpsertPresence(ctx, ctx.Sender, PresenceState.InLobby, room.Id);
        }

        /// <summary>
        /// Publica o actualiza la credencial privada de Relay de la sala (solo autorizado para el Host actual).
        /// </summary>
        [SpacetimeDB.Reducer]
        public static void PublishTransportTicket(
            ReducerContext ctx,
            ulong roomId,
            byte transportType,
            string relayJoinCode,
            string fallbackEndpoint)
        {
            if (ctx.Db.LobbyRoom.Id.Find(roomId) is not { } room)
            {
                throw new Exception("La sala especificada no existe.");
            }

            if (room.HostIdentity != ctx.Sender)
            {
                throw new Exception("Solo el Host actual puede publicar credenciales de transporte.");
            }

            string cleanCode = relayJoinCode?.Trim() ?? string.Empty;
            string cleanFallback = fallbackEndpoint?.Trim() ?? string.Empty;

            if (ctx.Db.LobbyTransport.RoomId.Find(roomId) is { } existing)
            {
                ctx.Db.LobbyTransport.RoomId.Update(existing with
                {
                    TransportType = transportType,
                    RelayJoinCode = cleanCode,
                    FallbackEndpoint = cleanFallback,
                    TransportEpoch = existing.TransportEpoch + 1
                });
            }
            else
            {
                ctx.Db.LobbyTransport.Insert(new LobbyTransport
                {
                    RoomId = roomId,
                    TransportType = transportType,
                    RelayJoinCode = cleanCode,
                    FallbackEndpoint = cleanFallback,
                    TransportEpoch = 1
                });
            }
        }

        /// <summary>Actualiza el indicador de listo del miembro en el Lobby.</summary>
        [SpacetimeDB.Reducer]
        public static void SetReady(ReducerContext ctx, bool isReady)
        {
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is not { } member)
            {
                throw new Exception("No perteneces a ninguna sala.");
            }

            ctx.Db.LobbyMember.Identity.Update(member with { IsReady = isReady });
        }

        /// <summary>Marca la sala como InGame (exclusivo del Host actual).</summary>
        [SpacetimeDB.Reducer]
        public static void StartMatch(ReducerContext ctx)
        {
            if (ctx.Db.LobbyMember.Identity.Find(ctx.Sender) is not { } member)
            {
                throw new Exception("No perteneces a ninguna sala.");
            }

            if (ctx.Db.LobbyRoom.Id.Find(member.RoomId) is not { } room)
            {
                throw new Exception("La sala no existe.");
            }

            if (room.HostIdentity != ctx.Sender)
            {
                throw new Exception("Solo el Host puede iniciar la partida.");
            }

            if (room.State != LobbyState.InGame)
            {
                ctx.Db.LobbyRoom.Id.Update(room with { State = LobbyState.InGame });
            }

            foreach (var roomMember in ctx.Db.LobbyMember.RoomId.Filter(room.Id))
            {
                UpsertPresence(ctx, roomMember.Identity, PresenceState.InGame, room.Id);
            }
        }

        /// <summary>Abandona voluntariamente la sala actual con limpieza o promoción de nuevo Host.</summary>
        [SpacetimeDB.Reducer]
        public static void LeaveLobby(ReducerContext ctx)
        {
            RemovePlayerFromLobbyInternal(ctx, ctx.Sender);
            PresenceState nextState = HasAnyActiveConnection(ctx, ctx.Sender)
                ? PresenceState.Online
                : PresenceState.Offline;
            UpsertPresence(ctx, ctx.Sender, nextState, 0);
        }
        #endregion

        #region Reducers Programados (HostGraceTimeout / Cleanup)
        /// <summary>
        /// Reducer programado por LobbyTimer para ejecutar migración de Host tras 20 s de gracia o limpieza.
        /// </summary>
        [SpacetimeDB.Reducer]
        public static void ProcessLobbyTimer(ReducerContext ctx, LobbyTimer timer)
        {
            if (ctx.Db.LobbyRoom.Id.Find(timer.RoomId) is not { } room)
            {
                return;
            }

            if (timer.TimerKind == LobbyTimerKind.HostGraceTimeout)
            {
                if (HasAnyActiveConnection(ctx, room.HostIdentity))
                {
                    // El Host reconectó antes de vencer los 20 s: mantener sala intacta.
                    return;
                }

                RemovePlayerFromLobbyInternal(ctx, room.HostIdentity);
            }
            else if (timer.TimerKind == LobbyTimerKind.IdleRoomCleanup && room.CurrentPlayers == 0)
            {
                ctx.Db.LobbyTransport.RoomId.Delete(room.Id);
                ctx.Db.LobbyRoom.Id.Delete(room.Id);
            }
        }
        #endregion

        #region Helpers Internos
        private static void RemovePlayerFromLobbyInternal(ReducerContext ctx, Identity playerId)
        {
            if (ctx.Db.LobbyMember.Identity.Find(playerId) is not { } leavingMember)
            {
                return;
            }

            ulong roomId = leavingMember.RoomId;
            ctx.Db.LobbyMember.Identity.Delete(playerId);

            if (ctx.Db.LobbyRoom.Id.Find(roomId) is not { } room)
            {
                return;
            }

            List<LobbyMember> remaining = ctx.Db.LobbyMember.RoomId.Filter(roomId).ToList();
            if (remaining.Count == 0)
            {
                CancelTimersOfKind(ctx, roomId, LobbyTimerKind.HostGraceTimeout);
                ctx.Db.LobbyTransport.RoomId.Delete(roomId);
                ctx.Db.LobbyRoom.Id.Delete(roomId);
                return;
            }

            if (room.HostIdentity == playerId)
            {
                LobbyMember nextHost = remaining[0];
                for (int i = 1; i < remaining.Count; i++)
                {
                    if (remaining[i].SlotIndex < nextHost.SlotIndex)
                    {
                        nextHost = remaining[i];
                    }
                }

                ctx.Db.LobbyMember.Identity.Update(nextHost with
                {
                    Role = LobbyRoleKind.Host,
                    IsReady = true
                });

                ctx.Db.LobbyRoom.Id.Update(room with
                {
                    HostIdentity = nextHost.Identity,
                    CurrentPlayers = (byte)remaining.Count,
                    State = LobbyState.Waiting
                });

                // Invalida el ticket de transporte anterior para que el nuevo Host publique el suyo.
                if (ctx.Db.LobbyTransport.RoomId.Find(roomId) is { } existingTransport)
                {
                    ctx.Db.LobbyTransport.RoomId.Update(existingTransport with
                    {
                        RelayJoinCode = string.Empty,
                        FallbackEndpoint = string.Empty,
                        TransportEpoch = existingTransport.TransportEpoch + 1
                    });
                }
            }
            else
            {
                ctx.Db.LobbyRoom.Id.Update(room with
                {
                    CurrentPlayers = (byte)remaining.Count
                });
            }
        }

        private static bool HasAnyActiveConnection(ReducerContext ctx, Identity identity)
        {
            foreach (var _ in ctx.Db.ActiveConnection.Identity.Filter(identity))
            {
                return true;
            }

            return false;
        }

        private static bool IsBannedFromRoom(ReducerContext ctx, ulong roomId, Identity identity)
        {
            foreach (var ban in ctx.Db.LobbyBan.RoomId.Filter(roomId))
            {
                if (ban.BannedIdentity == identity)
                {
                    return true;
                }
            }

            return false;
        }

        private static byte FindLowestFreeSlot(ReducerContext ctx, ulong roomId, byte maxPlayers)
        {
            HashSet<byte> usedSlots = new();
            foreach (var member in ctx.Db.LobbyMember.RoomId.Filter(roomId))
            {
                usedSlots.Add(member.SlotIndex);
            }

            for (byte slot = 0; slot < maxPlayers; slot++)
            {
                if (!usedSlots.Contains(slot))
                {
                    return slot;
                }
            }

            return maxPlayers;
        }

        private static string GetDisplayNameOrDefault(ReducerContext ctx, Identity identity)
        {
            if (ctx.Db.UserProfile.Identity.Find(identity) is { } profile &&
                !string.IsNullOrWhiteSpace(profile.DisplayName))
            {
                return profile.DisplayName;
            }

            string idHex = identity.ToString();
            string shortTag = idHex.Length >= 6 ? idHex[..6].ToUpperInvariant() : "USER";
            return $"Player_{shortTag}";
        }

        private static void UpsertPresence(ReducerContext ctx, Identity identity, PresenceState status, ulong lobbyId)
        {
            if (ctx.Db.UserPresence.Identity.Find(identity) is { } existing)
            {
                ctx.Db.UserPresence.Identity.Update(existing with
                {
                    Status = status,
                    CurrentLobbyId = lobbyId,
                    StatusUpdatedAt = ctx.Timestamp
                });
            }
            else
            {
                ctx.Db.UserPresence.Insert(new UserPresence
                {
                    Identity = identity,
                    Status = status,
                    CurrentLobbyId = lobbyId,
                    StatusUpdatedAt = ctx.Timestamp
                });
            }
        }

        private static void CancelTimersOfKind(ReducerContext ctx, ulong roomId, LobbyTimerKind kind)
        {
            List<ulong> idsToDelete = new();
            foreach (var timer in ctx.Db.LobbyTimer.RoomId.Filter(roomId))
            {
                if (timer.TimerKind == kind)
                {
                    idsToDelete.Add(timer.ScheduledId);
                }
            }

            for (int i = 0; i < idsToDelete.Count; i++)
            {
                ctx.Db.LobbyTimer.ScheduledId.Delete(idsToDelete[i]);
            }
        }
        #endregion
    }
}
