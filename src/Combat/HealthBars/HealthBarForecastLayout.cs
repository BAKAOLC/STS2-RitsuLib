using MegaCrit.Sts2.Core.Combat;

namespace STS2RitsuLib.Combat.HealthBars
{
    internal static class HealthBarForecastLayout
    {
        internal static Snapshot Capture(
            HealthBarForecastSegment[] segments,
            CombatSide? currentSide,
            CombatSide ownerSide,
            int currentHp,
            int maxHp,
            int graftHp,
            int poisonDamage,
            int doomAmount)
        {
            // A successful render with no bands must still suppress new forecasts while locked.
            var left = segments.Length == 0
                ? []
                : (HealthBarForecastSegment[])
                [
                    .. segments.Where(s => s.Direction == HealthBarForecastGrowthDirection.FromLeft)
                        .OrderBy(s => s.Order),
                ];
            var overcap = segments.Length == 0
                ? []
                : (HealthBarForecastSegment[])
                [
                    .. segments.Where(s => s.Direction is HealthBarForecastGrowthDirection.OutwardFromCurrentHp
                        or HealthBarForecastGrowthDirection.InwardFromMaxHp),
                ];
            var hasRight = segments.Any(s =>
                s is { Direction: HealthBarForecastGrowthDirection.FromRight, Amount: > 0 });
            var timed = hasRight && segments.Any(s =>
                s is { Direction: HealthBarForecastGrowthDirection.FromRight, Timing: not null });
            // The vanilla poison strip uses real HP. Untimed custom segments begin at its inner edge plus the graft.
            Slice? vanillaPoison = !timed && poisonDamage > 0
                ? new(null, currentHp, Math.Max(0, currentHp - poisonDamage))
                : null;
            var origin = WithGraft(vanillaPoison?.EndHp ?? currentHp, graftHp);
            Slice[] slices = hasRight
                ?
                [
                    .. Arrange(segments, currentSide, ownerSide, timed ? currentHp : origin, origin,
                        timed ? poisonDamage : 0),
                ]
                : [];
            return new(currentHp, maxHp, graftHp, vanillaPoison, slices, timed, doomAmount, left, overcap);
        }

        internal static int WithGraft(int hp, int graftHp)
        {
            return (int)Math.Min(int.MaxValue, (long)hp + graftHp);
        }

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
                .Where(s => s is { Direction: HealthBarForecastGrowthDirection.FromRight, Amount: > 0 })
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

            yield break;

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

        internal sealed record Snapshot(
            int CurrentHp,
            int MaxHp,
            int GraftHp,
            Slice? VanillaPoison,
            Slice[] Slices,
            bool Timed,
            int DoomAmount,
            HealthBarForecastSegment[] LeftSegments,
            HealthBarForecastSegment[] OvercapSegments);

        // A null source uses the game's poison foreground and its lethal text colors.
        internal readonly record struct Slice(HealthBarForecastSegment? Source, int StartHp, int EndHp)
        {
            internal Slice? Clip(int currentHp)
            {
                return EndHp < currentHp ? this with { StartHp = Math.Min(StartHp, currentHp) } : null;
            }
        }
    }
}
