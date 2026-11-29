using System;
using GolfeadoGames.Online.Abstractions.Contracts;
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;
using UnityEngine;

namespace GolfeadoGames.Online.Transports
{
    /// <summary>
    /// Fábrica de proveedores de transporte para desacoplar 05_Bootstrap de PurrNet.Runtime.
    /// Permite que proyectos SpacetimeOnly compilen sin errores al excluir PurrNet.
    /// </summary>
    public static class TransportProviderFactory
    {
        #region Logica
        /// <summary>
        /// Resuelve y construye el ISessionTransportProvider acorde al modo seleccionado en OnlineProfileSO.
        /// </summary>
        public static ISessionTransportProvider CreateProvider(
            OnlineTransportMode mode,
            GameObject hostObject,
            string purrMasterServerOverride = null,
            int connectionTimeoutMs = 15000)
        {
            if (hostObject == null)
            {
                throw new ArgumentNullException(nameof(hostObject));
            }

            NetworkManager networkManager = hostObject.GetComponent<NetworkManager>();
            if (networkManager == null)
            {
                networkManager = UnityEngine.Object.FindAnyObjectByType<NetworkManager>();
            }

            if (networkManager == null)
            {
                networkManager = hostObject.AddComponent<NetworkManager>();
            }

            // Guardrail defensivo: PurrNet exige NetworkRules no nulo en Awake/StartServer.
            // Si una escena de prueba olvidó asignarlo en el Inspector, creamos un fallback en memoria con advertencia explícita.
            if (networkManager.networkRules == null)
            {
                NetworkRules fallbackRules = ScriptableObject.CreateInstance<NetworkRules>();
                fallbackRules.name = "RuntimeFallback_NetworkRules";
                networkManager.SetNetworkRules(fallbackRules);
                Debug.LogWarning(
                    "[TransportProviderFactory] NetworkManager no tenía NetworkRules asignado en la escena. " +
                    "Se creó un NetworkRules por defecto en memoria; asigna un NetworkRules asset al NetworkManager en tu escena de Bootstrap.");
            }

            switch (mode)
            {
                case OnlineTransportMode.Local:
                    return new LocalTransportProvider(networkManager);

                case OnlineTransportMode.PurrRelay:
                    return new PurrRelayProvider(networkManager, null, purrMasterServerOverride, connectionTimeoutMs);

#if ONLINE_USE_UNITY_MPS
                case OnlineTransportMode.UnityMPS:
                    return new UnityMPSRelayProvider();
#endif

#if ONLINE_USE_STEAM
                case OnlineTransportMode.Steam:
                    return new SteamRelayProvider();
#endif

#if ONLINE_USE_EOS
                case OnlineTransportMode.EOS:
                    return new EOSRelayProvider();
#endif

                case OnlineTransportMode.Composite:
                    return new CompositeRelayCoordinator(Array.Empty<ISessionTransportProvider>());

                default:
                    Debug.LogWarning($"[TransportProviderFactory] Transporte '{mode}' no compilado o no instalado; usando PurrRelay como respaldo.");
                    return new PurrRelayProvider(networkManager, null, purrMasterServerOverride, connectionTimeoutMs);
            }
        }
        #endregion
    }
}
