// Plantilla opcional de adaptador fuertemente tipado (~70 líneas) para conectar
// dev.purrnet.voice (PurrVoice.Runtime + PurrNet.Microphone) directamente con IPurrVoiceDriver
// sin reflexión. GGOS ya incluye PurrVoiceReflectionDriver por defecto, pero esta plantilla
// permite enlazar firmas exactas de tu versión instalada de PurrVoice (v1.0.0-beta.x).
//
// Instrucciones:
// 1. Instala dev.purrnet.voice en Packages/manifest.json (activa automáticamente ONLINE_USE_PURRVOICE).
// 2. Copia este archivo a Assets/_Project/Core/Online/GamePurrVoiceDriver.cs.
// 3. Añade "PurrVoice.Runtime" y "PurrNet.Microphone" a las referencias de tu asmdef del juego.
// 4. Descomenta el código, ajusta namespaces si tu versión beta de PurrVoice los cambia e inyéctalo
//    en Start() de tu bootstrap con: OnlineFacade.Instance.AttachPurrVoiceDriver(new GamePurrVoiceDriver());

/*
#if ONLINE_USE_PURRNET && ONLINE_USE_PURRVOICE && !UNITY_WEBGL
using System;
using System.Collections.Generic;
using GolfeadoGames.Online.PurrNet.Voice;
using PurrNet.Microphone;
using PurrVoice;
using UnityEngine;

namespace YourGame.Core.Online
{
    public sealed class GamePurrVoiceDriver : IPurrVoiceDriver
    {
        private readonly List<string> _deviceNames = new List<string>(8);

        public IReadOnlyList<string> GetAvailableMicrophones()
        {
            _deviceNames.Clear();
            IReadOnlyList<Device> devices = AudioDevices.devices;
            if (devices != null)
            {
                for (int i = 0; i < devices.Count; i++)
                {
                    _deviceNames.Add(devices[i].name);
                }
            }

            return _deviceNames;
        }

        public bool ChangeMicrophone(MonoBehaviour voicePlayerComponent, string deviceName)
        {
            if (!(voicePlayerComponent is PurrVoicePlayer voicePlayer) || string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            IReadOnlyList<Device> devices = AudioDevices.devices;
            if (devices == null)
            {
                return false;
            }

            for (int i = 0; i < devices.Count; i++)
            {
                if (string.Equals(devices[i].name, deviceName, StringComparison.OrdinalIgnoreCase))
                {
                    voicePlayer.ChangeMicrophone(devices[i]);
                    return true;
                }
            }

            return false;
        }

        public void SetPlayerMuted(MonoBehaviour voicePlayerComponent, bool muted)
        {
            if (voicePlayerComponent is PurrVoicePlayer voicePlayer)
            {
                voicePlayer.muted = muted;
            }
        }

        public float ReadVoiceLevel(MonoBehaviour voicePlayerComponent, Component lipSyncComponent, AudioSource fallbackAudioSource)
        {
            if (lipSyncComponent is PurrLipSync lipSync)
            {
                return Mathf.Clamp01(lipSync.result.volume);
            }

            return 0f;
        }

        public void ReleaseCapture(MonoBehaviour voicePlayerComponent)
        {
            if (voicePlayerComponent is PurrVoicePlayer voicePlayer)
            {
                voicePlayer.muted = true;
                voicePlayer.enabled = false;
            }
        }
    }
}
#endif
*/
