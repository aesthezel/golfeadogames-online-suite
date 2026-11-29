using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GolfeadoGames.Online.Abstractions.Models;

namespace GolfeadoGames.Online.Abstractions.Contracts
{
    /// <summary>
    /// Puerto opt-in para bestiarios, catálogos de ítems y logros cooperativos compartidos en sala.
    /// </summary>
    public interface ICompendiumService
    {
        /// <summary>Se dispara cuando se actualiza el compendio propio o el compartido de la sala activa.</summary>
        event Action OnCompendiumUpdated;

        /// <summary>Obtiene el compendio personal en caché del jugador local.</summary>
        IReadOnlyList<CompendiumEntryDTO> GetMyCompendium();

        /// <summary>Obtiene las entradas compartidas únicamente con los miembros de la sala activa.</summary>
        IReadOnlyList<CompendiumEntryDTO> GetCurrentLobbySharedCompendium();

        /// <summary>Registra un descubrimiento validado en servidor durante una partida activa.</summary>
        Task RecordDiscoveryAsync(
            string categoryId,
            string entityId,
            byte progressLevel,
            double metricValue,
            CancellationToken cancellationToken = default);
    }
}
