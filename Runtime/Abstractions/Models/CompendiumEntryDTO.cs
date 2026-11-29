using System;

namespace GolfeadoGames.Online.Abstractions.Models
{
    /// <summary>
    /// Registro agnóstico de una entrada de bestiario, ítem o logro cooperativo compartido.
    /// </summary>
    [Serializable]
    public readonly struct CompendiumEntryDTO
    {
        public string OwnerIdentity { get; }
        public string CategoryId { get; }
        public string EntityId { get; }
        public byte ProgressLevel { get; }
        public double BestMetricValue { get; }
        public uint DiscoveryCount { get; }

        /// <summary>
        /// Crea una proyección inmutable de una entrada del compendio.
        /// </summary>
        public CompendiumEntryDTO(
            string ownerIdentity,
            string categoryId,
            string entityId,
            byte progressLevel,
            double bestMetricValue,
            uint discoveryCount)
        {
            OwnerIdentity = ownerIdentity ?? string.Empty;
            CategoryId = categoryId ?? string.Empty;
            EntityId = entityId ?? string.Empty;
            ProgressLevel = progressLevel;
            BestMetricValue = bestMetricValue;
            DiscoveryCount = discoveryCount;
        }
    }
}
