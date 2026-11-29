using System;
using UnityEngine;

namespace GolfeadoGames.Online.Spacetime
{
    /// <summary>
    /// Orquesta el ciclo de vida del ISpacetimeCoreDriver en Unity.
    /// Regla crítica de runtime: invoca _driver.Tick() en Update() (hilo principal)
    /// para despachar callbacks de SpacetimeDB (_conn.FrameTick()) de forma segura hacia la UI.
    /// </summary>
    public sealed class SpacetimeSessionRunner : MonoBehaviour
    {
        #region Estados
        private ISpacetimeCoreDriver _driver;
        private bool _isRunning;
        #endregion

        #region Propiedades
        /// <summary>Driver inyectado por el juego concreto.</summary>
        public ISpacetimeCoreDriver Driver => _driver;

        /// <summary>Indica si el driver está conectado actualmente al servidor.</summary>
        public bool IsConnected => _driver != null && _driver.IsConnected;
        #endregion

        #region Inicio
        private void Update()
        {
            if (_isRunning && _driver != null)
            {
                _driver.Tick();
            }
        }

        private void OnDestroy()
        {
            Disconnect();
        }
        #endregion

        #region Logica
        /// <summary>
        /// Inyecta la implementación concreta del juego que envuelve los bindings generados.
        /// </summary>
        public void InjectDriver(ISpacetimeCoreDriver driver)
        {
            _driver = driver ?? throw new ArgumentNullException(nameof(driver));
        }

        /// <summary>
        /// Inicia la conexión contra SpacetimeDB usando el URI, nombre de base de datos y token OIDC.
        /// </summary>
        public void Connect(string serverUri, string databaseName, string authToken = "")
        {
            if (_driver == null)
            {
                Debug.LogError("[SpacetimeSessionRunner] No hay ningún ISpacetimeCoreDriver inyectado antes de llamar a Connect.");
                return;
            }

            // Debug.Log($"[SpacetimeSessionRunner] Conectando a {serverUri}/{databaseName}");
            _driver.Connect(serverUri, databaseName, authToken ?? string.Empty);
            _isRunning = true;
        }

        /// <summary>
        /// Cierra ordenadamente la conexión activa y detiene el bombeo de FrameTick().
        /// </summary>
        public void Disconnect()
        {
            if (!_isRunning || _driver == null)
            {
                return;
            }

            // Debug.Log("[SpacetimeSessionRunner] Desconectando de SpacetimeDB");
            _isRunning = false;
            _driver.Disconnect();
        }
        #endregion
    }
}
