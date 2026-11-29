#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using System.Collections.Generic;
using GolfeadoGames.Online.PurrNet.Voice.Filters;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Puente de transporte de voz sobre PurrNet Broadcasts (Channel.Unreliable) compartido entre
    /// UniVoice (Concentus Opus) y NativePurrNet (IMA-ADPCM).
    /// En el servidor (Host) ejecuta Server-Side Proximity Culling y reglas Vivo/Muerto/Radio sin decodificar audio;
    /// en los clientes descarta paquetes UDP viejos/duplicados y entrega los payloads al jugador correspondiente.
    /// </summary>
    public sealed class PurrNetVoiceTransportBridge : MonoBehaviour
    {
        #region Eventos
        /// <summary>Notifica al cliente que llegó un paquete de voz válido y en orden desde otro jugador.</summary>
        public event Action<PlayerID, VoiceAudioPacket> OnClientVoicePacketReceived;
        #endregion

        #region Estados
        private NetworkManager _networkManager;
        private VoiceServerRoutingFilter _routingFilter;
        private ushort _localSequence;
        private bool _isServerSubscribed;
        private bool _isClientSubscribed;
        private readonly Dictionary<PlayerID, ushort> _lastSequenceBySender = new Dictionary<PlayerID, ushort>(16);
        #endregion

        #region Propiedades
        /// <summary>Instancia activa más reciente del puente de transporte de voz.</summary>
        public static PurrNetVoiceTransportBridge Active { get; private set; }

        /// <summary>Indica si el cliente de PurrNet está activo y puede enviar paquetes sobre un transporte online.</summary>
        public bool CanTransmitOverNetwork =>
            _networkManager != null &&
            _networkManager.isClient &&
            !(_networkManager.transport is LocalTransport);
        #endregion

        #region Inicio
        private void Awake()
        {
            Active = this;
        }

        private void OnDestroy()
        {
            UnbindNetworkManager();
            if (Active == this)
            {
                Active = null;
            }
        }
        #endregion

        #region Logica
        /// <summary>
        /// Enlaza el puente con el NetworkManager activo y el filtro autoritativo del servidor.
        /// </summary>
        public void Bind(NetworkManager networkManager, VoiceServerRoutingFilter routingFilter)
        {
            _routingFilter = routingFilter;

            NetworkManager resolved = networkManager != null
                ? networkManager
                : (NetworkManager.main != null ? NetworkManager.main : FindAnyObjectByType<NetworkManager>());

            if (resolved == null)
            {
                return;
            }

            if (_networkManager == resolved)
            {
                EnsureSubscribedIfRunning();
                return;
            }

            UnbindNetworkManager();
            _networkManager = resolved;
            _networkManager.onNetworkStarted += HandleNetworkStarted;
            _networkManager.onNetworkShutdown += HandleNetworkShutdown;

            EnsureSubscribedIfRunning();
        }

        /// <summary>
        /// Envía un frame comprimido al servidor (Host) usando estrictamente Channel.Unreliable.
        /// </summary>
        public void SendLocalVoiceFrame(byte codecId, int sampleRate, byte[] payloadBuffer, int payloadLength)
        {
            if (!CanTransmitOverNetwork || payloadBuffer == null || payloadLength <= 0)
            {
                return;
            }

            byte[] packetPayload = new byte[payloadLength];
            Buffer.BlockCopy(payloadBuffer, 0, packetPayload, 0, payloadLength);

            VoiceAudioPacket packet = new VoiceAudioPacket
            {
                SenderId = default, // El servidor sobrescribe SenderId autoritativamente.
                Sequence = ++_localSequence,
                SampleRate = sampleRate,
                CodecId = codecId,
                Payload = packetPayload
            };

            _networkManager.SendToServer(packet, Channel.Unreliable);
        }

        /// <summary>Limpia las secuencias rastreadas cuando un emisor se desconecta o termina la sesión.</summary>
        public void ClearSenderSequence(PlayerID senderId)
        {
            _lastSequenceBySender.Remove(senderId);
        }

        /// <summary>Limpia todo el estado transitorio de secuencia al salir al menú.</summary>
        public void ResetSequences()
        {
            _lastSequenceBySender.Clear();
            _localSequence = 0;
        }

        private void EnsureSubscribedIfRunning()
        {
            if (_networkManager == null)
            {
                return;
            }

            if (_networkManager.isServer && !_isServerSubscribed)
            {
                _networkManager.Subscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: true);
                _isServerSubscribed = true;
            }

            if (_networkManager.isClient && !_isClientSubscribed)
            {
                _networkManager.Subscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: false);
                _isClientSubscribed = true;
            }
        }

        private void HandleNetworkStarted(NetworkManager manager, bool asServer)
        {
            if (asServer && !_isServerSubscribed)
            {
                manager.Subscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: true);
                _isServerSubscribed = true;
            }
            else if (!asServer && !_isClientSubscribed)
            {
                manager.Subscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: false);
                _isClientSubscribed = true;
            }
        }

        private void HandleNetworkShutdown(NetworkManager manager, bool asServer)
        {
            if (asServer && _isServerSubscribed)
            {
                manager.Unsubscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: true);
                _isServerSubscribed = false;
            }
            else if (!asServer && _isClientSubscribed)
            {
                manager.Unsubscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: false);
                _isClientSubscribed = false;
            }

            if (!asServer)
            {
                ResetSequences();
            }
        }

        private void UnbindNetworkManager()
        {
            if (_networkManager == null)
            {
                return;
            }

            _networkManager.onNetworkStarted -= HandleNetworkStarted;
            _networkManager.onNetworkShutdown -= HandleNetworkShutdown;

            if (_isServerSubscribed)
            {
                _networkManager.Unsubscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: true);
                _isServerSubscribed = false;
            }

            if (_isClientSubscribed)
            {
                _networkManager.Unsubscribe<VoiceAudioPacket>(HandleVoicePacketReceived, asServer: false);
                _isClientSubscribed = false;
            }

            _networkManager = null;
        }

        private void HandleVoicePacketReceived(PlayerID senderId, VoiceAudioPacket packet, bool asServer)
        {
            if (packet.Payload == null || packet.Payload.Length == 0)
            {
                return;
            }

            if (asServer)
            {
                RoutePacketOnServer(senderId, packet);
                return;
            }

            DeliverPacketOnClient(packet);
        }

        private void RoutePacketOnServer(PlayerID senderId, VoiceAudioPacket packet)
        {
            if (_networkManager == null || _networkManager.transport is LocalTransport)
            {
                return;
            }

            // Estampar autoritativamente el emisor real para evitar suplantación.
            packet.SenderId = senderId;
            string senderKey = senderId.ToString();

            IReadOnlyList<PlayerID> connectedPlayers = _networkManager.players;
            if (connectedPlayers == null || connectedPlayers.Count <= 1)
            {
                return;
            }

            for (int i = 0; i < connectedPlayers.Count; i++)
            {
                PlayerID targetId = connectedPlayers[i];
                // Regla anti-eco: jamás reenviar el audio al emisor original (incluyendo al Host).
                if (targetId == senderId)
                {
                    continue;
                }

                if (_routingFilter != null && !_routingFilter.CanRelayVoice(senderKey, targetId.ToString()))
                {
                    continue;
                }

                _networkManager.Send(targetId, packet, Channel.Unreliable);
            }
        }

        private void DeliverPacketOnClient(VoiceAudioPacket packet)
        {
            // Descartar paquetes UDP viejos o duplicados mediante aritmética modular de ushort.
            if (_lastSequenceBySender.TryGetValue(packet.SenderId, out ushort lastSeq))
            {
                short delta = (short)(packet.Sequence - lastSeq);
                if (delta <= 0)
                {
                    return;
                }
            }

            _lastSequenceBySender[packet.SenderId] = packet.Sequence;
            OnClientVoicePacketReceived?.Invoke(packet.SenderId, packet);
        }
        #endregion
    }
}
#endif
