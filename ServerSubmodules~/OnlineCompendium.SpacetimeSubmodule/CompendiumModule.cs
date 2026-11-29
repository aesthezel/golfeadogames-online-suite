using SpacetimeDB;

namespace GolfeadoGames.Online.Server.Compendium
{
    /// <summary>
    /// Submódulo opt-in de bestiario, catálogo de ítems y descubrimientos cooperativos (Friend Slop).
    /// Mantiene la tabla base privada y expone solo vistas acotadas para proteger RAM y ancho de banda.
    /// </summary>
    public static partial class OnlineCompendiumModule
    {
        /// <summary>Registro privado de descubrimiento por jugador, categoría y entidad.</summary>
        [SpacetimeDB.Table(Accessor = "CompendiumEntry", Public = false)]
        public partial struct CompendiumEntry
        {
            [SpacetimeDB.PrimaryKey]
            public string EntryKey;

            [SpacetimeDB.Index.BTree]
            public Identity OwnerIdentity;

            [SpacetimeDB.Index.BTree]
            public string CategoryId;

            public string EntityId;
            public byte ProgressLevel;
            public double BestMetricValue;
            public uint DiscoveryCount;
            public Timestamp FirstSeenAt;
        }

        /// <summary>Expone únicamente el compendio personal del jugador conectado.</summary>
        [SpacetimeDB.View(Accessor = "MyCompendium", Public = true)]
        public static List<CompendiumEntry> MyCompendium(ViewContext ctx)
        {
            return ctx.Db.CompendiumEntry.OwnerIdentity.Filter(ctx.Sender).ToList();
        }

        /// <summary>
        /// Helper reutilizable para registrar un descubrimiento una vez que el módulo raíz validó
        /// que el jugador pertenece a una sala en estado InGame (anti-trampas realista).
        /// </summary>
        public static void RecordDiscoveryInternal(
            ReducerContext ctx,
            string categoryId,
            string entityId,
            byte progressLevel,
            double metricValue)
        {
            string entryKey = $"{ctx.Sender}:{categoryId}:{entityId}";

            if (ctx.Db.CompendiumEntry.EntryKey.Find(entryKey) is { } existing)
            {
                ctx.Db.CompendiumEntry.EntryKey.Update(existing with
                {
                    ProgressLevel = Math.Max(existing.ProgressLevel, progressLevel),
                    BestMetricValue = Math.Max(existing.BestMetricValue, metricValue),
                    DiscoveryCount = existing.DiscoveryCount + 1
                });
            }
            else
            {
                ctx.Db.CompendiumEntry.Insert(new CompendiumEntry
                {
                    EntryKey = entryKey,
                    OwnerIdentity = ctx.Sender,
                    CategoryId = categoryId,
                    EntityId = entityId,
                    ProgressLevel = progressLevel,
                    BestMetricValue = metricValue,
                    DiscoveryCount = 1,
                    FirstSeenAt = ctx.Timestamp
                });
            }
        }
    }
}
