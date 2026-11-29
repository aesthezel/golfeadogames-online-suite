using System;
using PurrNet;

namespace GolfeadoGames.Online.PurrNet.Modules
{
    /// <summary>
    /// Fases base del flujo cooperativo de una partida.
    /// </summary>
    public enum PartyPhase : byte
    {
        Lobby = 0,
        Countdown = 1,
        InProgress = 2,
        Extraction = 3,
        Summary = 4
    }

    /// <summary>
    /// Estrato B (NetworkModule reutilizable): gestiona fases de ronda y cuenta atrás sincronizada.
    /// Los Late-Joiners recuperan fase y reloj automáticamente al entrar a la escena.
    /// Guardrail PurrNet: declarar siempre como campo directo inmutable en el NetworkBehaviour anfitrión.
    /// </summary>
    [Serializable]
    public sealed class PartyFlowModule : NetworkModule
    {
        #region Estados
        /// <summary>Fase actual de la partida controlada exclusivamente por el servidor.</summary>
        public readonly SyncVar<PartyPhase> CurrentPhase = new SyncVar<PartyPhase>(PartyPhase.Lobby);

        /// <summary>Temporizador sincronizado para cuentas atrás y tiempos límite de ronda.</summary>
        public readonly SyncTimer PhaseTimer = new SyncTimer(ownerAuth: false);

        /// <summary>Número de ronda o día cooperativo actual.</summary>
        public readonly SyncVar<int> RoundIndex = new SyncVar<int>(1);
        #endregion

        #region Logica
        /// <summary>
        /// Cambia de fase de forma autoritativa desde el servidor y opcionalmente inicia un temporizador.
        /// </summary>
        public void SetPhaseServer(PartyPhase nextPhase, float timerDurationSeconds = 0f)
        {
            if (!isServer)
            {
                return;
            }

            // Debug.Log($"[PartyFlowModule] Cambiando fase a {nextPhase} | Timer: {timerDurationSeconds}s");
            CurrentPhase.value = nextPhase;

            if (timerDurationSeconds > 0f)
            {
                PhaseTimer.StartTimer(timerDurationSeconds);
            }
            else if (PhaseTimer.isRunning)
            {
                PhaseTimer.StopTimer();
            }
        }

        /// <summary>
        /// Avanza el contador de ronda desde el servidor autoritativo.
        /// </summary>
        public void AdvanceRoundServer()
        {
            if (!isServer)
            {
                return;
            }

            RoundIndex.value += 1;
        }
        #endregion
    }
}
