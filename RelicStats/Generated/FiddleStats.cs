using System.Collections.Generic;
using StatTheRelics.RelicStats;

namespace StatTheRelics.RelicStats.Generated {
    internal sealed class FiddleStats : BaseRelicStats {
        public override string TypeName => "MegaCrit.Sts2.Core.Models.Relics.Fiddle";
        public override IReadOnlyList<string> DefaultCounters => new [] { "Extra Draws", "Draws Prevented" };
    }
}
