using System;

namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Resultado agnóstico devuelto por cualquier proveedor de transporte al iniciar o unirse a una sesión.
    /// </summary>
    [Serializable]
    public readonly struct SessionStartResult
    {
        public bool Success { get; }
        public string JoinCode { get; }
        public string ErrorMessage { get; }

        /// <summary>
        /// Construye el resultado de una operación de sesión en tiempo real.
        /// </summary>
        public SessionStartResult(bool success, string joinCode, string errorMessage = "")
        {
            Success = success;
            JoinCode = joinCode ?? string.Empty;
            ErrorMessage = errorMessage ?? string.Empty;
        }

        /// <summary>
        /// Crea un resultado exitoso con el código de unión generado o utilizado.
        /// </summary>
        public static SessionStartResult Ok(string joinCode) => new SessionStartResult(true, joinCode, string.Empty);

        /// <summary>
        /// Crea un resultado fallido con el motivo del error.
        /// </summary>
        public static SessionStartResult Fail(string errorMessage) => new SessionStartResult(false, string.Empty, errorMessage);
    }
}
