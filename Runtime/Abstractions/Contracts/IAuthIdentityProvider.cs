using System.Threading;
using System.Threading.Tasks;

namespace GolfeadoGames.Online.Abstractions.Contracts
{
    /// <summary>
    /// Puerto de autenticación que abstrae el token OIDC, sesión anónima o ticket de tienda (Steam/EOS/UGS).
    /// </summary>
    public interface IAuthIdentityProvider
    {
        /// <summary>Identidad local actualmente autenticada, si existe.</summary>
        string LocalIdentity { get; }

        /// <summary>Nombre visible del jugador local.</summary>
        string DisplayName { get; }

        /// <summary>Obtiene o renueva el token de autenticación requerido por el backend.</summary>
        Task<string> GetAuthTokenAsync(CancellationToken cancellationToken = default);
    }
}
