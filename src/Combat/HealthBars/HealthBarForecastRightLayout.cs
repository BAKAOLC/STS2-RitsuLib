using MegaCrit.Sts2.Core.Combat;

namespace STS2RitsuLib.Combat.HealthBars
{
    internal static class HealthBarForecastRightLayout
    {
        internal static IEnumerable<Slice> Arrange(
            IEnumerable<HealthBarForecastSegment> segments,
            CombatSide? currentSide,
            CombatSide ownerSide,
            int remainingHp,
            int visualHp,
            int poisonDamage)
        {
            var ownerTurnStart = ownerSide == currentSide ? 5 : 2;
            var entries = segments
                .Where(s => s.Direction == HealthBarForecastGrowthDirection.FromRight && s.Amount > 0)
                .Select(s => (HealthBarForecastSegment?)s);
            if (poisonDamage > 0)
                entries = entries.Prepend(null);

            // OrderBy is stable: equal keys retain the registry's source and enumeration order.
            foreach (var source in entries.OrderBy(SortKey))
            {
                if (remainingHp <= 0)
                    yield break;

                var damage = Math.Min(remainingHp, source?.Amount ?? poisonDamage);
                remainingHp -= damage;
                // A lethal slice fills the bar, including any purely visual HP extension.
                var endHp = remainingHp == 0 ? 0 : visualHp - damage;
                yield return new(source, visualHp, endHp);
                visualHp = endHp;
            }

            (int Phase, int Group, int Order) SortKey(HealthBarForecastSegment? source)
            {
                if (source is not { } segment)
                    return (ownerTurnStart, 1, 0);

                if (currentSide == null || segment.Timing is not { } timing ||
                    PhaseOrder(timing, currentSide.Value) is not { } phase)
                    return (ownerTurnStart, 2, segment.Order);

                return (phase, segment.Order < 0 ? 0 : 3, segment.Order);
            }
        }

        private static int? PhaseOrder(HealthBarForecastTiming timing, CombatSide currentSide)
        {
            var active = timing.Side == currentSide;
            return timing.Phase switch
            {
                HealthBarForecastPhase.Action => active ? 0 : 3,
                HealthBarForecastPhase.TurnEnd => active ? 1 : 4,
                HealthBarForecastPhase.TurnStart => active ? 5 : 2,
                _ => null,
            };
        }

        // A null source uses the game's poison foreground and its lethal text colors.
        internal readonly record struct Slice(HealthBarForecastSegment? Source, int StartHp, int EndHp);
    }
}
