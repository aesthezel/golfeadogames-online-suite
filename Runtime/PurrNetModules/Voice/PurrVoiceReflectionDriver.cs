#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GolfeadoGames.Online.PurrNet.Voice
{
    /// <summary>
    /// Driver automático por defecto para PurrVoice (dev.purrnet.voice).
    /// Enlaza mediante reflexión cacheada (sin asignaciones por frame) con AudioDevices.devices,
    /// PurrVoicePlayer.muted, PurrVoicePlayer.ChangeMicrophone y PurrLipSync.result.volume,
    /// manteniendo degradación segura si no hay micrófono conectado o cambian firmas en versiones beta.
    /// </summary>
    public sealed class PurrVoiceReflectionDriver : IPurrVoiceDriver
    {
        #region Configuracion
        private const int OutputSampleWindow = 128;
        #endregion

        #region Estados
        private readonly float[] _rmsSampleBuffer = new float[OutputSampleWindow];
        private readonly List<string> _cachedDeviceNames = new List<string>(8);
        private readonly Dictionary<Type, VoicePlayerBindings> _playerBindingsCache = new Dictionary<Type, VoicePlayerBindings>(2);
        private readonly Dictionary<Type, LipSyncBindings> _lipSyncBindingsCache = new Dictionary<Type, LipSyncBindings>(2);

        private bool _audioDevicesLookupDone;
        private PropertyInfo _audioDevicesProperty;
        private FieldInfo _audioDevicesField;
        #endregion

        #region Logica
        /// <inheritdoc />
        public IReadOnlyList<string> GetAvailableMicrophones()
        {
            _cachedDeviceNames.Clear();

            // 1. Intentar consultar AudioDevices.devices de PurrNet.Microphone (API oficial de PurrVoice).
            try
            {
                IEnumerable devices = GetPurrAudioDevicesRaw();
                if (devices != null)
                {
                    foreach (object device in devices)
                    {
                        string name = ExtractDeviceName(device);
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            _cachedDeviceNames.Add(name);
                        }
                    }

                    if (_cachedDeviceNames.Count > 0)
                    {
                        return _cachedDeviceNames;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PurrVoiceReflectionDriver] Error consultando AudioDevices.devices: {ex.Message}");
            }

            // 2. Fallback seguro a UnityEngine.Microphone.devices (sin fallar si hay 0 micrófonos).
            try
            {
                string[] unityDevices = Microphone.devices;
                if (unityDevices != null)
                {
                    for (int i = 0; i < unityDevices.Length; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(unityDevices[i]))
                        {
                            _cachedDeviceNames.Add(unityDevices[i]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PurrVoiceReflectionDriver] No se pudieron enumerar micrófonos del SO: {ex.Message}");
            }

            return _cachedDeviceNames;
        }

        /// <inheritdoc />
        public bool ChangeMicrophone(MonoBehaviour voicePlayerComponent, string deviceName)
        {
            if (voicePlayerComponent == null || string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            VoicePlayerBindings bindings = GetPlayerBindings(voicePlayerComponent.GetType());
            if (bindings.ChangeMicrophoneMethod == null)
            {
                return false;
            }

            try
            {
                ParameterInfo[] parameters = bindings.ChangeMicrophoneMethod.GetParameters();
                if (parameters.Length != 1)
                {
                    return false;
                }

                // Caso A: Firma acepta directamente string.
                if (parameters[0].ParameterType == typeof(string))
                {
                    bindings.ChangeMicrophoneMethod.Invoke(voicePlayerComponent, new object[] { deviceName });
                    return true;
                }

                // Caso B: Firma oficial ChangeMicrophone(Device) desde AudioDevices.devices.
                IEnumerable devices = GetPurrAudioDevicesRaw();
                if (devices != null)
                {
                    foreach (object device in devices)
                    {
                        if (string.Equals(ExtractDeviceName(device), deviceName, StringComparison.OrdinalIgnoreCase))
                        {
                            bindings.ChangeMicrophoneMethod.Invoke(voicePlayerComponent, new[] { device });
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PurrVoiceReflectionDriver] No se pudo cambiar el micrófono a '{deviceName}': {ex.Message}");
            }

            return false;
        }

        /// <inheritdoc />
        public void SetPlayerMuted(MonoBehaviour voicePlayerComponent, bool muted)
        {
            if (voicePlayerComponent == null)
            {
                return;
            }

            VoicePlayerBindings bindings = GetPlayerBindings(voicePlayerComponent.GetType());
            try
            {
                if (bindings.MutedProperty != null && bindings.MutedProperty.CanWrite)
                {
                    bindings.MutedProperty.SetValue(voicePlayerComponent, muted);
                    return;
                }

                if (bindings.MutedField != null)
                {
                    bindings.MutedField.SetValue(voicePlayerComponent, muted);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PurrVoiceReflectionDriver] No se pudo actualizar muted={muted}: {ex.Message}");
            }
        }

        /// <inheritdoc />
        public float ReadVoiceLevel(MonoBehaviour voicePlayerComponent, Component lipSyncComponent, AudioSource fallbackAudioSource)
        {
            // 1. Prioridad: PurrLipSync.result.volume (API oficial de PurrVoice Lip Sync).
            if (lipSyncComponent != null)
            {
                float lipSyncLevel = TryReadLipSyncVolume(lipSyncComponent);
                if (lipSyncLevel >= 0f)
                {
                    return Mathf.Clamp01(lipSyncLevel);
                }
            }

            // 2. Fallback: nivel directo desde el componente PurrVoicePlayer si expone volumen/amplitud.
            if (voicePlayerComponent != null)
            {
                VoicePlayerBindings bindings = GetPlayerBindings(voicePlayerComponent.GetType());
                if (bindings.VolumeProperty != null)
                {
                    try
                    {
                        object val = bindings.VolumeProperty.GetValue(voicePlayerComponent);
                        if (val is float f)
                        {
                            return Mathf.Clamp01(f);
                        }
                    }
                    catch
                    {
                        // Ignorar silenciosamente y continuar al fallback RMS del AudioSource.
                    }
                }
            }

            // 3. Fallback universal sin asignaciones: cálculo RMS directo sobre AudioSource activo.
            if (fallbackAudioSource != null && fallbackAudioSource.isPlaying)
            {
                fallbackAudioSource.GetOutputData(_rmsSampleBuffer, 0);
                double sumSquares = 0d;
                for (int i = 0; i < _rmsSampleBuffer.Length; i++)
                {
                    float sample = _rmsSampleBuffer[i];
                    sumSquares += sample * sample;
                }

                float rms = Mathf.Sqrt((float)(sumSquares / _rmsSampleBuffer.Length));
                return Mathf.Clamp01(rms * 4f);
            }

            return 0f;
        }

        /// <inheritdoc />
        public void ReleaseCapture(MonoBehaviour voicePlayerComponent)
        {
            if (voicePlayerComponent != null)
            {
                SetPlayerMuted(voicePlayerComponent, true);
                voicePlayerComponent.enabled = false;
            }

            // Garantizar que ningún micrófono de Unity quede capturando al volver a Menú / Singleplayer.
            try
            {
                string[] devices = Microphone.devices;
                if (devices != null)
                {
                    for (int i = 0; i < devices.Length; i++)
                    {
                        if (Microphone.IsRecording(devices[i]))
                        {
                            Microphone.End(devices[i]);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PurrVoiceReflectionDriver] Advertencia al liberar micrófono del SO: {ex.Message}");
            }
        }

        private IEnumerable GetPurrAudioDevicesRaw()
        {
            if (!_audioDevicesLookupDone)
            {
                _audioDevicesLookupDone = true;
                Type audioDevicesType = FindTypeAcrossAssemblies("AudioDevices");
                if (audioDevicesType != null)
                {
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
                    _audioDevicesProperty = audioDevicesType.GetProperty("devices", flags) ?? audioDevicesType.GetProperty("Devices", flags);
                    _audioDevicesField = audioDevicesType.GetField("devices", flags) ?? audioDevicesType.GetField("Devices", flags);
                }
            }

            if (_audioDevicesProperty != null)
            {
                return _audioDevicesProperty.GetValue(null) as IEnumerable;
            }

            if (_audioDevicesField != null)
            {
                return _audioDevicesField.GetValue(null) as IEnumerable;
            }

            return null;
        }

        private static string ExtractDeviceName(object device)
        {
            if (device == null)
            {
                return string.Empty;
            }

            if (device is string str)
            {
                return str;
            }

            Type deviceType = device.GetType();
            PropertyInfo nameProp = deviceType.GetProperty("name", BindingFlags.Public | BindingFlags.Instance)
                                    ?? deviceType.GetProperty("Name", BindingFlags.Public | BindingFlags.Instance);
            if (nameProp != null && nameProp.GetValue(device) is string propValue)
            {
                return propValue;
            }

            FieldInfo nameField = deviceType.GetField("name", BindingFlags.Public | BindingFlags.Instance)
                                  ?? deviceType.GetField("Name", BindingFlags.Public | BindingFlags.Instance);
            if (nameField != null && nameField.GetValue(device) is string fieldValue)
            {
                return fieldValue;
            }

            return device.ToString();
        }

        private float TryReadLipSyncVolume(Component lipSyncComponent)
        {
            LipSyncBindings bindings = GetLipSyncBindings(lipSyncComponent.GetType());
            if (bindings.ResultProperty == null && bindings.ResultField == null)
            {
                return -1f;
            }

            try
            {
                object resultObj = bindings.ResultProperty != null
                    ? bindings.ResultProperty.GetValue(lipSyncComponent)
                    : bindings.ResultField.GetValue(lipSyncComponent);

                if (resultObj == null)
                {
                    return -1f;
                }

                if (bindings.VolumeField != null && bindings.VolumeField.GetValue(resultObj) is float fieldVol)
                {
                    return fieldVol;
                }

                if (bindings.VolumeProperty != null && bindings.VolumeProperty.GetValue(resultObj) is float propVol)
                {
                    return propVol;
                }
            }
            catch
            {
                return -1f;
            }

            return -1f;
        }

        private VoicePlayerBindings GetPlayerBindings(Type playerType)
        {
            if (_playerBindingsCache.TryGetValue(playerType, out VoicePlayerBindings cached))
            {
                return cached;
            }

            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            VoicePlayerBindings bindings = new VoicePlayerBindings
            {
                MutedProperty = playerType.GetProperty("muted", flags) ?? playerType.GetProperty("Muted", flags),
                MutedField = playerType.GetField("muted", flags) ?? playerType.GetField("Muted", flags),
                ChangeMicrophoneMethod = playerType.GetMethod("ChangeMicrophone", flags),
                VolumeProperty = playerType.GetProperty("volume", flags)
                                 ?? playerType.GetProperty("currentVolume", flags)
                                 ?? playerType.GetProperty("amplitude", flags)
            };

            _playerBindingsCache[playerType] = bindings;
            return bindings;
        }

        private LipSyncBindings GetLipSyncBindings(Type lipSyncType)
        {
            if (_lipSyncBindingsCache.TryGetValue(lipSyncType, out LipSyncBindings cached))
            {
                return cached;
            }

            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            PropertyInfo resultProp = lipSyncType.GetProperty("result", flags) ?? lipSyncType.GetProperty("Result", flags);
            FieldInfo resultField = lipSyncType.GetField("result", flags) ?? lipSyncType.GetField("Result", flags);
            Type resultType = resultProp != null ? resultProp.PropertyType : resultField?.FieldType;

            LipSyncBindings bindings = new LipSyncBindings
            {
                ResultProperty = resultProp,
                ResultField = resultField,
                VolumeField = resultType?.GetField("volume", flags) ?? resultType?.GetField("rawVolume", flags),
                VolumeProperty = resultType?.GetProperty("volume", flags) ?? resultType?.GetProperty("rawVolume", flags)
            };

            _lipSyncBindingsCache[lipSyncType] = bindings;
            return bindings;
        }

        private static Type FindTypeAcrossAssemblies(string simpleName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                string asmName = assemblies[i].GetName().Name;
                if (asmName == null ||
                    (!asmName.StartsWith("Purr", StringComparison.OrdinalIgnoreCase) &&
                     !asmName.Contains("Voice")))
                {
                    continue;
                }

                Type[] types;
                try
                {
                    types = assemblies[i].GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }

                if (types == null)
                {
                    continue;
                }

                for (int j = 0; j < types.Length; j++)
                {
                    if (types[j] != null && string.Equals(types[j].Name, simpleName, StringComparison.Ordinal))
                    {
                        return types[j];
                    }
                }
            }

            return null;
        }

        private sealed class VoicePlayerBindings
        {
            public PropertyInfo MutedProperty;
            public FieldInfo MutedField;
            public MethodInfo ChangeMicrophoneMethod;
            public PropertyInfo VolumeProperty;
        }

        private sealed class LipSyncBindings
        {
            public PropertyInfo ResultProperty;
            public FieldInfo ResultField;
            public FieldInfo VolumeField;
            public PropertyInfo VolumeProperty;
        }
        #endregion
    }
}
#endif
