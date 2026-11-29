using SpacetimeDB;

namespace GolfeadoGames.Online.Server.Core
{
    /// <summary>
    /// Generador determinista de códigos de invitación de 6 caracteres.
    /// Usa exclusivamente ctx.Rng (nunca System.Random) para preservar el determinismo de SpacetimeDB.
    /// </summary>
    internal static class RoomCodeGenerator
    {
        // Alfabeto sin caracteres ambiguos (sin 0, O, 1, I, L)
        private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        /// <summary>
        /// Genera un código de sala único verificado contra el índice Unique de LobbyRoom.RoomCode.
        /// </summary>
        public static string GenerateUniqueCode(ReducerContext ctx, int length = 6)
        {
            Span<char> buffer = stackalloc char[length];

            for (int attempt = 0; attempt < 16; attempt++)
            {
                for (int i = 0; i < length; i++)
                {
                    int index = ctx.Rng.Next(0, Alphabet.Length);
                    buffer[i] = Alphabet[index];
                }

                string candidate = new string(buffer);
                if (ctx.Db.LobbyRoom.RoomCode.Find(candidate) is null)
                {
                    return candidate;
                }
            }

            throw new Exception("No se pudo generar un código de sala único tras 16 intentos.");
        }

        /// <summary>
        /// Normaliza un código introducido por el usuario (recorta espacios y convierte a mayúsculas).
        /// </summary>
        public static string NormalizeCode(string rawCode)
        {
            return string.IsNullOrWhiteSpace(rawCode)
                ? string.Empty
                : rawCode.Trim().ToUpperInvariant();
        }
    }
}
