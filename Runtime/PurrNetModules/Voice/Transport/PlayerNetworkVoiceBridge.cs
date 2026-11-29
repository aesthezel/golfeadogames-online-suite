#if ONLINE_USE_PURRNET && !UNITY_WEBGL
using System;
using System.Runtime.CompilerServices;
using GolfeadoGames.Online.Abstractions.Models;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice.Transport
{
    /// <summary>
    /// Estrato C (NetworkBehaviour en el prefab del jugador): captura el micrófono local en frames de 20 ms,
    /// aplica VoiceSenderGateFilter (0 bytes/s en silencio), comprime con UniVoice Opus (Concentus) o IMA-ADPCM,
    /// transmite sobre PurrNet Channel.Unreliable, alimenta el Proximity Culling en el Host y reproduce voces
    /// remotas en el AudioSource 3D del hijo VoiceEmitter mediante VoiceAudioStreamPlayer.
    /// </summary>
    public sealed class PlayerNetworkVoiceBridge : NetworkBehaviour
    {
        #region Referencias
        [Header("Referencias")]
        [Tooltip("AudioSource 3D del hijo VoiceEmitter (altura de cabeza y ~= 1.65m). Se busca automáticamente si se deja vacío.")]
        [SerializeField] private AudioSource _voiceAudioSource;

        [Tooltip("Transform indicador opcional (hijo VoiceIndicator) escalado suavemente según la amplitud de voz.")]
        [SerializeField] private Transform _indicatorTransform;
        #endregion

        #region Configuracion
        [Header("Configuración 3D / Visual")]
        [Tooltip("Activa atenuación espacial 3D en gameplay o audio plano 2D en Lobby.")]
        [SerializeField] private bool _use3DProximity = true;

        [Tooltip("Distancia mínima (m) donde la voz 3D suena al 100%.")]
        [Min(0.1f)]
        [SerializeField] private float _minHearingDistance = 2.5f;

        [Tooltip("Distancia máxima (m) de atenuación hasta silencio total.")]
        [Min(1f)]
        [SerializeField] private float _maxHearingDistance = 30f;

        [Tooltip("Velocidad de suavizado de amplitud para el indicador visual / Lip Sync.")]
        [Min(1f)]
        [SerializeField] private float _indicatorSmoothSpeed = 18f;

        [Tooltip("Aumento máximo de escala del indicador visual al hablar.")]
        [Range(0f, 1.5f)]
        [SerializeField] private float _indicatorMaxScaleBoost = 0.4f;

        [Tooltip("Publica variaciones relevantes de amplitud en OnlineEventBus (útil para IA que escucha jugadores).")]
        [SerializeField] private bool _publishActivityToEventBus = false;
        #endregion

        #region Estados
        [Header("Estados (NO TOCAR - AUTO)")]
        [Tooltip("Clave única del jugador (PlayerID de PurrNet) usada en el filtro de servidor y mezcla local.")]
        [SerializeField] private string _playerKey = string.Empty;

        [Tooltip("Indica si esta sesión corre en Singleplayer sobre LocalTransport (voz de red desactivada).")]
        [SerializeField] private bool _isSingleplayer;

        [Tooltip("Indica si el jugador está vivo para la regla anti-ghosting Dead -> Alive del servidor.")]
        [SerializeField] private bool _isAlive = true;

        [Tooltip("Indica si el jugador tiene activa la radio / walkie-talkie.")]
        [SerializeField] private bool _isRadioActive;

        [Tooltip("Frecuencia de radio activa.")]
        [SerializeField] private byte _radioFrequency;

        [Tooltip("Amplitud suavizada actual [0.0, 1.0].")]
        [SerializeField] private float _smoothedAmplitude;

        [DontPack] private PurrNetVoiceService _voiceService;
        [DontPack] private PurrNetVoiceTransportBridge _transportBridge;
        [DontPack] private VoiceAudioStreamPlayer _streamPlayer;
        [DontPack] private IVoiceAudioCodec _remoteOpusDecoder;
        [DontPack] private IVoiceAudioCodec _remoteAdpcmDecoder;

        private AudioClip _micClip;
        private string _activeMicDevice = string.Empty;
        private int _lastMicSamplePos;
        private float[] _captureFrameBuffer;
        private float[] _decodeFrameBuffer;
        private byte[] _encodeOutputBuffer;
        private float _lastReportedBusLevel;
        private Vector3 _indicatorBaseScale = Vector3.one;
        private bool _hasIndicatorBaseScale;
        #endregion

        #region Propiedades
        /// <summary>Clave de jugador (PlayerID) asociada a este bridge.</summary>
        public string PlayerKey => _playerKey;

        /// <summary>Amplitud suavizada actual [0.0, 1.0].</summary>
        public float SmoothedAmplitude => _smoothedAmplitude;
        #endregion

        #region Inicio
        private void Awake()
        {
            ResolveOptionalChildren();
            if (_indicatorTransform != null)
            {
                _indicatorBaseScale = _indicatorTransform.localScale;
                _hasIndicatorBaseScale = true;
            }
        }

        /// <inheritdoc />
        protected override void OnSpawned(bool asServer)
        {
            base.OnSpawned(asServer);

            ResolveOptionalChildren();
            _isSingleplayer = networkManager != null && networkManager.transport is LocalTransport;
            _voiceService = PurrNetVoiceService.Active;
            _transportBridge = _voiceService != null ? _voiceService.TransportBridge : PurrNetVoiceTransportBridge.Active;

            if (string.IsNullOrEmpty(_playerKey))
            {
                _playerKey = ResolvePlayerKey();
            }

            if (asServer)
            {
                if (!_isSingleplayer && _voiceService != null)
                {
                    PushServerParticipantSnapshot();
                }

                return;
            }

            // En Singleplayer sobre LocalTransport no abrimos micrófono ni AudioSource de red.
            if (_isSingleplayer || _voiceService == null || !_voiceService.IsAvailable)
            {
                StopLocalMicrophone();
                if (_streamPlayer != null)
                {
                    _streamPlayer.StopStream();
                }

                return;
            }

            _transportBridge?.Bind(networkManager, _voiceService.ServerFilter);
            SubscribeServiceEvents();

            _minHearingDistance = _voiceService.Settings.MinHearingDistance;
            _maxHearingDistance = _voiceService.Settings.MaxHearingDistance;
            _use3DProximity = _voiceService.ActiveChannelMode != VoiceChannelMode.Global2D;

            if (isOwner)
            {
                // Regla anti-eco: el dueño nunca reproduce su propio AudioSource de red.
                if (_voiceAudioSource != null)
                {
                    _voiceAudioSource.mute = true;
                }

                StartLocalMicrophone(_voiceService.CurrentMicrophone);
            }
            else
            {
                SetupRemotePlayback();
            }
        }

        /// <inheritdoc />
        protected override void OnDespawned(bool asServer)
        {
            if (asServer)
            {
                _voiceService?.ServerFilter.RemoveParticipant(_playerKey);
            }
            else
            {
                CleanupClientResources();
            }

            base.OnDespawned(asServer);
        }

        protected override void OnDestroy()
        {
            CleanupClientResources();
            base.OnDestroy();
        }
        #endregion

        #region Logica
        /// <summary>Actualiza en tiempo de ejecución el estado Vivo/Muerto del jugador para el servidor.</summary>
        public void SetAliveState(bool isAlive)
        {
            _isAlive = isAlive;
            if (isServer && !_isSingleplayer)
            {
                PushServerParticipantSnapshot();
            }
        }

        /// <summary>Activa o desactiva la radio / walkie-talkie en una frecuencia específica.</summary>
        public void SetRadioState(bool isRadioActive, byte frequency = 0)
        {
            _isRadioActive = isRadioActive;
            _radioFrequency = frequency;
            if (isServer && !_isSingleplayer)
            {
                PushServerParticipantSnapshot();
            }
        }

        /// <summary>Alterna entre Proximidad 3D (gameplay) y Global 2D (lobby).</summary>
        public void SetSpatialMode(bool use3DProximity)
        {
            _use3DProximity = use3DProximity;
            ConfigureAudioSpatialMode();
        }

        private void Update()
        {
            if (!isSpawned || _isSingleplayer)
            {
                return;
            }

            if (isServer && _voiceService != null)
            {
                PushServerParticipantSnapshot();
            }

            if (_voiceService == null || !_voiceService.IsAvailable)
            {
                return;
            }

            if (isOwner)
            {
                ProcessLocalMicrophoneFrames();
            }
            else
            {
                UpdateRemoteVisuals();
            }
        }

        private void ProcessLocalMicrophoneFrames()
        {
            IVoiceAudioCodec codec = _voiceService.Codec;
            if (codec == null)
            {
                return;
            }

            if (_micClip == null || string.IsNullOrEmpty(_activeMicDevice))
            {
                UpdateVisualIndicator(0f);
                return;
            }

            int micPos;
            try
            {
                micPos = Microphone.GetPosition(_activeMicDevice);
            }
            catch
            {
                return;
            }

            if (micPos < 0 || micPos == _lastMicSamplePos)
            {
                return;
            }

            int clipSamples = _micClip.samples;
            int available = micPos - _lastMicSamplePos;
            if (available < 0)
            {
                available += clipSamples;
            }

            int frameSamples = codec.FrameSamples;
            EnsureCaptureBuffers(frameSamples);

            float frameDuration = (float)frameSamples / codec.SampleRate;
            float latestRms = 0f;

            // Procesar hasta 4 frames por Update (80 ms) para evitar picos si hubo un hitch de render.
            int processedFrames = 0;
            while (available >= frameSamples && processedFrames < 4)
            {
                ReadWrappedSamples(_micClip, _lastMicSamplePos, _captureFrameBuffer, frameSamples);
                _lastMicSamplePos = (_lastMicSamplePos + frameSamples) % clipSamples;
                available -= frameSamples;
                processedFrames++;

                float rms = ComputeRms(_captureFrameBuffer, frameSamples);
                latestRms = rms;

                // Filtro 1 (Sender-side): si no supera VAD/hold-time o PTT no está pulsado -> 0 bytes/s.
                bool shouldTransmit = _voiceService.SenderFilter.EvaluateGate(rms, frameDuration);
                if (!shouldTransmit || _transportBridge == null || !_transportBridge.CanTransmitOverNetwork)
                {
                    continue;
                }

                int encodedBytes = codec.Encode(_captureFrameBuffer, frameSamples, _encodeOutputBuffer);
                if (encodedBytes > 0)
                {
                    _transportBridge.SendLocalVoiceFrame(codec.CodecId, codec.SampleRate, _encodeOutputBuffer, encodedBytes);
                }
            }

            UpdateVisualIndicator(_voiceService.SenderFilter.IsGateOpen ? latestRms : 0f);
        }

        private void SetupRemotePlayback()
        {
            if (_voiceAudioSource == null)
            {
                return;
            }

            ConfigureAudioSpatialMode();
            _voiceAudioSource.mute = false;

            _streamPlayer = _voiceAudioSource.GetComponent<VoiceAudioStreamPlayer>();
            if (_streamPlayer == null)
            {
                _streamPlayer = _voiceAudioSource.gameObject.AddComponent<VoiceAudioStreamPlayer>();
            }

            int sampleRate = _voiceService.Codec != null ? _voiceService.Codec.SampleRate : ImaAdpcmVoiceCodec.DefaultSampleRate;
            _streamPlayer.InitializeStream(sampleRate);
            RefreshRemoteMix();

            if (_transportBridge != null)
            {
                _transportBridge.OnClientVoicePacketReceived -= HandleRemoteVoicePacketReceived;
                _transportBridge.OnClientVoicePacketReceived += HandleRemoteVoicePacketReceived;
            }
        }

        private void HandleRemoteVoicePacketReceived(PlayerID senderId, VoiceAudioPacket packet)
        {
            if (isOwner || !owner.HasValue || owner.Value != senderId || _streamPlayer == null)
            {
                return;
            }

            if (packet.Payload == null || packet.Payload.Length == 0)
            {
                return;
            }

            IVoiceAudioCodec decoder = GetOrCreateRemoteDecoder(packet.CodecId);
            if (decoder == null)
            {
                return;
            }

            if (_decodeFrameBuffer == null || _decodeFrameBuffer.Length < decoder.FrameSamples * 2)
            {
                _decodeFrameBuffer = new float[decoder.FrameSamples * 2];
            }

            int decodedSamples = decoder.Decode(packet.Payload, packet.Payload.Length, _decodeFrameBuffer);
            if (decodedSamples > 0)
            {
                _streamPlayer.PushDecodedSamples(_decodeFrameBuffer, decodedSamples);
            }
        }

        private IVoiceAudioCodec GetOrCreateRemoteDecoder(byte codecId)
        {
            if (codecId == VoiceAudioPacket.CodecOpusConcentus)
            {
                if (_remoteOpusDecoder == null)
                {
                    UniVoiceOpusCodec.TryCreate(out _remoteOpusDecoder);
                }

                return _remoteOpusDecoder;
            }

            if (_remoteAdpcmDecoder == null)
            {
                _remoteAdpcmDecoder = new ImaAdpcmVoiceCodec();
            }

            return _remoteAdpcmDecoder;
        }

        private void UpdateRemoteVisuals()
        {
            float level = _streamPlayer != null ? _streamPlayer.CurrentRms : 0f;
            UpdateVisualIndicator(level);
        }

        private void UpdateVisualIndicator(float rawAmplitude)
        {
            float clamped = Mathf.Clamp01(rawAmplitude * 3.5f);
            _smoothedAmplitude = Mathf.Lerp(_smoothedAmplitude, clamped, _indicatorSmoothSpeed * Time.deltaTime);

            bool shouldNotifyBus = _publishActivityToEventBus && Mathf.Abs(_smoothedAmplitude - _lastReportedBusLevel) >= 0.03f;
            if (shouldNotifyBus)
            {
                _lastReportedBusLevel = _smoothedAmplitude;
            }

            _voiceService?.ReportPlayerVoiceLevel(_playerKey, _smoothedAmplitude, shouldNotifyBus);

            if (_indicatorTransform != null && _hasIndicatorBaseScale)
            {
                float scaleFactor = 1f + (_smoothedAmplitude * _indicatorMaxScaleBoost);
                _indicatorTransform.localScale = _indicatorBaseScale * scaleFactor;
            }
        }

        private void StartLocalMicrophone(string requestedDevice)
        {
            StopLocalMicrophone();

            string device = requestedDevice;
            if (string.IsNullOrWhiteSpace(device))
            {
                string[] devices = Microphone.devices;
                if (devices == null || devices.Length == 0)
                {
                    return;
                }

                device = devices[0];
            }

            int sampleRate = _voiceService != null && _voiceService.Codec != null
                ? _voiceService.Codec.SampleRate
                : ImaAdpcmVoiceCodec.DefaultSampleRate;

            try
            {
                _micClip = Microphone.Start(device, true, 1, sampleRate);
                _activeMicDevice = device;
                _lastMicSamplePos = 0;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerNetworkVoiceBridge] No se pudo iniciar la captura de micrófono '{device}': {ex.Message}");
                _micClip = null;
                _activeMicDevice = string.Empty;
            }
        }

        private void StopLocalMicrophone()
        {
            if (!string.IsNullOrEmpty(_activeMicDevice))
            {
                try
                {
                    if (Microphone.IsRecording(_activeMicDevice))
                    {
                        Microphone.End(_activeMicDevice);
                    }
                }
                catch
                {
                    // Tolerancia ante desconexiones USB en caliente.
                }

                _activeMicDevice = string.Empty;
            }

            _micClip = null;
            _lastMicSamplePos = 0;
        }

        private void ConfigureAudioSpatialMode()
        {
            if (_voiceAudioSource == null)
            {
                return;
            }

            _voiceAudioSource.playOnAwake = false;
            _voiceAudioSource.spatialBlend = _use3DProximity ? 1f : 0f;
            _voiceAudioSource.dopplerLevel = 0f;
            _voiceAudioSource.minDistance = _minHearingDistance;
            _voiceAudioSource.maxDistance = _maxHearingDistance;
        }

        private void RefreshRemoteMix()
        {
            if (isOwner || _voiceService == null || _streamPlayer == null)
            {
                return;
            }

            _streamPlayer.IsMuted = _voiceService.ReceiverFilter.IsPlayerMuted(_playerKey);
            _streamPlayer.Gain = _voiceService.ReceiverFilter.GetPlayerVolume(_playerKey);
        }

        private void PushServerParticipantSnapshot()
        {
            if (_voiceService == null || string.IsNullOrEmpty(_playerKey))
            {
                return;
            }

            Vector3 pos = transform.position;
            VoiceChannelMode channel = _isAlive
                ? (_isRadioActive ? VoiceChannelMode.Radio : _voiceService.ActiveChannelMode)
                : VoiceChannelMode.DeadOnly;

            VoiceServerParticipantState state = new VoiceServerParticipantState(
                playerKey: _playerKey,
                positionX: pos.x,
                positionY: pos.y,
                positionZ: pos.z,
                isAlive: _isAlive,
                isRadioActive: _isRadioActive,
                radioFrequency: _radioFrequency,
                isServerMuted: _voiceService.IsPlayerServerMuted(_playerKey),
                channelMode: channel);

            _voiceService.ServerFilter.UpsertParticipant(in state);
        }

        private void SubscribeServiceEvents()
        {
            if (_voiceService == null)
            {
                return;
            }

            _voiceService.OnChannelModeChanged -= HandleChannelModeChanged;
            _voiceService.OnSelectedMicrophoneChanged -= HandleSelectedMicrophoneChanged;
            _voiceService.OnReleaseLocalCaptureRequested -= HandleReleaseLocalCaptureRequested;
            _voiceService.OnRemoteMixUpdated -= HandleRemoteMixUpdated;

            _voiceService.OnChannelModeChanged += HandleChannelModeChanged;
            _voiceService.OnSelectedMicrophoneChanged += HandleSelectedMicrophoneChanged;
            _voiceService.OnReleaseLocalCaptureRequested += HandleReleaseLocalCaptureRequested;
            _voiceService.OnRemoteMixUpdated += HandleRemoteMixUpdated;
        }

        private void UnsubscribeServiceEvents()
        {
            if (_voiceService != null)
            {
                _voiceService.OnChannelModeChanged -= HandleChannelModeChanged;
                _voiceService.OnSelectedMicrophoneChanged -= HandleSelectedMicrophoneChanged;
                _voiceService.OnReleaseLocalCaptureRequested -= HandleReleaseLocalCaptureRequested;
                _voiceService.OnRemoteMixUpdated -= HandleRemoteMixUpdated;
            }

            if (_transportBridge != null)
            {
                _transportBridge.OnClientVoicePacketReceived -= HandleRemoteVoicePacketReceived;
            }
        }

        private void CleanupClientResources()
        {
            UnsubscribeServiceEvents();
            StopLocalMicrophone();

            if (_streamPlayer != null)
            {
                _streamPlayer.StopStream();
            }

            _remoteOpusDecoder?.Dispose();
            _remoteOpusDecoder = null;
            _remoteAdpcmDecoder?.Dispose();
            _remoteAdpcmDecoder = null;

            if (owner.HasValue)
            {
                _transportBridge?.ClearSenderSequence(owner.Value);
            }

            _voiceService?.ClearPlayerVoiceLevel(_playerKey);
        }

        private void HandleChannelModeChanged(VoiceChannelMode mode)
        {
            SetSpatialMode(mode != VoiceChannelMode.Global2D);
        }

        private void HandleSelectedMicrophoneChanged(string deviceName)
        {
            if (isOwner && !_isSingleplayer)
            {
                StartLocalMicrophone(deviceName);
            }
        }

        private void HandleReleaseLocalCaptureRequested()
        {
            StopLocalMicrophone();
            if (_streamPlayer != null)
            {
                _streamPlayer.StopStream();
            }
        }

        private void HandleRemoteMixUpdated(string updatedPlayerKey)
        {
            if (!isOwner && string.Equals(updatedPlayerKey, _playerKey, StringComparison.Ordinal))
            {
                RefreshRemoteMix();
            }
        }

        private void ResolveOptionalChildren()
        {
            if (_voiceAudioSource == null)
            {
                Transform emitter = transform.Find("VoiceEmitter");
                if (emitter != null)
                {
                    _voiceAudioSource = emitter.GetComponent<AudioSource>();
                }
            }

            if (_indicatorTransform == null)
            {
                Transform indicator = transform.Find("VoiceIndicator");
                if (indicator != null)
                {
                    _indicatorTransform = indicator;
                }
            }
        }

        private string ResolvePlayerKey()
        {
            if (owner.HasValue)
            {
                return owner.Value.ToString();
            }

            return $"player_{RuntimeHelpers.GetHashCode(this)}";
        }

        private void EnsureCaptureBuffers(int frameSamples)
        {
            if (_captureFrameBuffer == null || _captureFrameBuffer.Length != frameSamples)
            {
                _captureFrameBuffer = new float[frameSamples];
            }

            if (_encodeOutputBuffer == null || _encodeOutputBuffer.Length < 1024)
            {
                _encodeOutputBuffer = new byte[1024];
            }
        }

        private static void ReadWrappedSamples(AudioClip clip, int startSample, float[] destination, int count)
        {
            int clipSamples = clip.samples;
            if (startSample + count <= clipSamples)
            {
                clip.GetData(destination, startSample);
                return;
            }

            int firstPart = clipSamples - startSample;
            int secondPart = count - firstPart;

            float[] tail = new float[firstPart];
            float[] head = new float[secondPart];
            clip.GetData(tail, startSample);
            clip.GetData(head, 0);

            Array.Copy(tail, 0, destination, 0, firstPart);
            Array.Copy(head, 0, destination, firstPart, secondPart);
        }

        private static float ComputeRms(float[] samples, int count)
        {
            double sum = 0.0;
            for (int i = 0; i < count; i++)
            {
                float s = samples[i];
                sum += s * s;
            }

            return count > 0 ? (float)Math.Sqrt(sum / count) : 0f;
        }
        #endregion
    }
}
#endif
