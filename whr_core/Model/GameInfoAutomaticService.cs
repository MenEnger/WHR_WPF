using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using whr_wpf.Util;

namespace whr_wpf.Model
{
    public partial class GameInfo
    {
        private const int AutomaticDirectUnitLimit = 500;
        private const int AutomaticThroughUnitLimit = 1024;

        /// <summary>自動ダイヤの変更と購入費を見積もる。適用には一括見積もりの承認が必要。</summary>
        public ServicePlanQuote PreviewAutomaticServicePlan()
        {
            var demand = lines.Where(line => line.IsExist).ToDictionary(line => line, EstimateAutomaticDemand);
            var services = diagrams.Where(through => through.route is { Count: > 0 } && through.route.All(demand.ContainsKey))
                .Select(through => new AutomaticService(null, through, through.route))
                .Concat(lines.Where(demand.ContainsKey).Select(line => new AutomaticService(line, null, [line]))).ToArray();
            var candidates = services.Where(target => target.Sections.Keys.Any(section => demand[section] > 0))
                .ToDictionary(target => target, target => compositions.Where(composition => IsAutomaticCandidate(target, composition)).ToArray());
            var skipped = candidates.Where(pair => pair.Key.Line is null && pair.Value.Length == 0)
                .Select(pair => pair.Key.Failure(ServiceSettingRejectionReason.NoCompatibleComposition)).ToImmutableArray();
            var targets = candidates.Where(pair => pair.Key.Line is not null || pair.Value.Length > 0)
                .Select(pair => pair.Key).ToArray();
            foreach (var retained in services.Except(targets).Where(item => item.PreviousTrips > 0 && item.PreviousComposition is not null))
            {
                retained.IsRetained = true;
                retained.Composition = retained.PreviousComposition;
                retained.Trips = retained.PreviousTrips;
            }
            var released = new Dictionary<IComposition, long>(ReferenceEqualityComparer.Instance);
            foreach (var target in targets)
            {
                if (target.PreviousComposition is { } previous)
                    released[previous] = released.GetValueOrDefault(previous) + target.PreviousUnits;
            }
            foreach (var target in targets)
                target.Composition = SelectAutomaticComposition(target, demand, released, candidates[target]);

            var trips = demand.Keys.ToDictionary(line => line,
                line => (long)line.runningPerDay + line.belongingKeitoDiagrams.Sum(through => (long)through.runningPerDay));
            var supply = demand.Keys.ToDictionary(line => line, line => checked(Capacity(line.useComposition, line.runningPerDay)
                + line.belongingKeitoDiagrams.Sum(through => Capacity(through.useComposition, through.runningPerDay))));
            var scheduledDirect = demand.Keys.Where(line => line.runningPerDay > 0).ToHashSet();
            var servicesBySection = services.SelectMany(target => target.Sections.Keys.Select(line => (line, target)))
                .ToLookup(entry => entry.line, entry => entry.target);
            foreach (var target in targets)
                AdjustProjection(target, target.PreviousComposition, target.PreviousTrips, -1);

            // 先に調整する系統が全枠を使わないよう、既存便の最低限の枠を確保する。
            foreach (var target in targets.Where(target => target.PreviousTrips > 0))
            {
                target.Trips = 1;
                AdjustProjection(target, target.Composition, target.Trips, 1);
                if (target.Line is not null) scheduledDirect.Add(target.Line);
            }

            for (int pass = 0; pass < 3; pass++)
            {
                bool increase = pass != 1;
                foreach (var target in targets)
                {
                    AdjustProjection(target, target.Composition, target.Trips, -1);
                    if (target.Line is not null) scheduledDirect.Remove(target.Line);
                    // 最初の巡では仮の1本を外し、編成数からこの便の本数を計算する。
                    if (pass == 0) target.Trips = 0;
                    if (target.Trips > 0)
                        target.Units = CurrentUnits(target);
                    var shared = target.Sections.Keys.SelectMany(line => servicesBySection[line])
                        .Where(other => other != target && other.Trips > 0).Distinct().ToArray();
                    int limit = TripsForUnits(target, target.UnitLimit, GetTripLimit(target), shared);
                    TuneAutomaticService(target, limit, increase);
                    if (target.PreviousTrips > 0 && target.Trips == 0)
                        throw target.Reject(ServiceSettingRejectionReason.FrequencyExceeded);
                    AdjustProjection(target, target.Composition, target.Trips, 1);
                    if (target.Line is not null && target.Trips > 0) scheduledDirect.Add(target.Line);
                }
            }

            var quote = PreviewServicePlan(targets.Where(target => target.Trips > 0).Select(target => target.ToChange()),
                includeRetainedFreight: true, skippedThroughServices: skipped);
            foreach (var assignment in quote.Assignments)
            {
                int limit = assignment.Change.Line is null ? AutomaticThroughUnitLimit : AutomaticDirectUnitLimit;
                if (assignment.RequiredUnits > limit)
                    throw Reject(assignment.Change, ServiceSettingRejectionReason.FrequencyExceeded);
            }
            return quote;

            void AdjustProjection(AutomaticService target, IComposition composition, int count, int direction)
            {
                long seats = Capacity(composition, count);
                foreach (var (line, visits) in target.Sections)
                {
                    trips[line] += (long)direction * count * visits;
                    supply[line] = checked(supply[line] + direction * seats * visits);
                }
            }

            long OtherTrips(AutomaticService target, Line line) => trips[line]
                + (ReferenceEquals(target.Line, line) || scheduledDirect.Contains(line) ? line.kamotsuNumLastWeek : 0);

            int GetTripLimit(AutomaticService target) => (int)Math.Clamp(target.Sections.Min(section =>
                (section.Key.CalcGenkaiHonsuu(DiagramType.Parallel, genkaikyoyo) - OtherTrips(target, section.Key))
                / section.Value), 0, int.MaxValue);

            int Occupancy(AutomaticService target)
            {
                long seats = Capacity(target.Composition, target.Trips);
                int maximum = 0;
                foreach (var (line, visits) in target.Sections)
                {
                    if (demand[line] == 0) continue;
                    long total = checked(supply[line] + seats * visits);
                    if (total <= 0) return int.MaxValue;
                    maximum = Math.Max(maximum, (int)Math.Min(int.MaxValue, LogicUtil.CalcOccupancyNumerator(demand[line]) / total));
                }
                return maximum;
            }

            void TuneAutomaticService(AutomaticService target, int limit, bool increase)
            {
                if (increase)
                {
                    while ((Occupancy(target) >= 80 || (target.PreviousTrips > 0 && target.Trips == 0))
                        && target.Units < target.UnitLimit && target.Trips < limit)
                    {
                        target.Units++;
                        target.Trips = Math.Max(target.Trips, TripsForUnits(target, target.Units, limit, []));
                    }
                }
                else
                {
                    while (target.Units > 0 && Occupancy(target) <= 70)
                    {
                        int reducedTrips = TripsForUnits(target, target.Units - 1, Math.Min(limit, target.Trips), []);
                        if (target.PreviousTrips > 0 && reducedTrips == 0) break;
                        target.Units--;
                        target.Trips = reducedTrips;
                    }
                }
            }

            int CurrentUnits(AutomaticService target)
            {
                long minutes = TravelMinutes(target, line => TripsOnSection(target, line, target.Trips));
                if (minutes > 540L * target.UnitLimit / target.Trips)
                    throw target.Reject(ServiceSettingRejectionReason.FrequencyExceeded);
                return (int)((minutes * target.Trips + 539) / 540);
            }

            int TripsForUnits(AutomaticService target, int units, int limit, AutomaticService[] shared)
            {
                int minimum = 0;
                while (minimum < limit)
                {
                    int trial = minimum + (int)(((long)limit - minimum + 1) / 2);
                    long TripsOnLine(Line line) => TripsOnSection(target, line, trial);
                    long minutes = TravelMinutes(target, TripsOnLine);
                    // ダイヤが遅くなっても、共用する運行に必要な編成が上限内に収まる本数を探す。
                    if (minutes <= 540L * units / trial && shared.All(other => CanKeepAllocation(other, TripsOnLine)))
                        minimum = trial;
                    else limit = trial - 1;
                }
                return minimum;
            }

            bool CanKeepAllocation(AutomaticService service, Func<Line, long> projectedTrips)
            {
                if (service.IsRetained && service.Sections.Keys.All(line =>
                    FindServicePlanDiagram(line, projectedTrips(line)) == line.diagram))
                    return true;
                return TravelMinutes(service, projectedTrips) <= 540L * service.UnitLimit / service.Trips;
            }

            long TripsOnSection(AutomaticService target, Line line, int frequency)
                => OtherTrips(target, line) + (long)frequency * target.Sections.GetValueOrDefault(line);

            long TravelMinutes(AutomaticService target, Func<Line, long> projectedTrips)
            {
                long minutes = 0;
                foreach (var (line, visits) in target.Sections)
                {
                    var diagram = FindServicePlanDiagram(line, projectedTrips(line));
                    if (diagram == DiagramType.None) return long.MaxValue;
                    int speed = line.CalcAverageSpeed(target.Composition, diagram);
                    if (speed <= 0) return long.MaxValue;
                    minutes += (long)visits * Math.Max(1, line.Distance * 60 / speed);
                }
                return minutes;
            }
        }

        private int EstimateAutomaticDemand(Line line)
        {
            if (line.passengersLastWeek > 0) return line.passengersLastWeek;
            // 前週実績がない開通線の需要を見積もり専用に計算する。割り算の切り捨て順を保つ。
            BigInteger population = (BigInteger)line.Start.Population * line.End.Population / 10;
            BigInteger estimate = (BigInteger)line.retentionRate * 1000 / 10000 * population / 500
                * Math.Max(0, (long)Year - BasicYear + 40) / 400 * Rpm / 100;
            int multiplier = line.propertyType switch
            {
                LinePropertyType.Surburb => 2,
                LinePropertyType.Outskirts => 3,
                LinePropertyType.Underground => 4,
                _ => 1,
            };
            return (int)BigInteger.Clamp(estimate * multiplier, 0, int.MaxValue);
        }

        private bool IsAutomaticCandidate(AutomaticService target, IComposition composition)
        {
            if (composition.BestSpeed < 2 || Capacity(composition, 1) <= 0
                || composition.Power == PowerEnum.Steam && !IsSteamAvailable()) return false;
            try
            {
                foreach (var line in target.Sections.Keys) line.ValidateCompositionAcceptable(composition, this);
                return true;
            }
            catch (CompositionNotAppliedException) { return false; }
        }

        private IComposition SelectAutomaticComposition(AutomaticService target, Dictionary<Line, int> demand,
            Dictionary<IComposition, long> released, IComposition[] candidates)
        {
            int nominalCapacity = Math.Max(1, target.Sections.Keys.Min(line => line.CalcGenkaiHonsuu(
                line.LaneNum < 4 ? DiagramType.LimittedExpressPrior : DiagramType.Parallel, genkaikyoyo)));
            long desiredCapacity = (long)target.Sections.Keys.Max(line => demand[line]) / 7 * 50 / nominalCapacity;
            int trackSpeed = target.Sections.Keys.Min(line => line.bestSpeed);
            IComposition selected = null;
            int bestPenalty = int.MaxValue;
            foreach (var composition in candidates)
            {
                long available = composition.HeldUnits + released.GetValueOrDefault(composition);
                int penalty = AutomaticCompositionPenalty(composition, available, trackSpeed, desiredCapacity);
                if (penalty <= bestPenalty)
                {
                    bestPenalty = penalty;
                    selected = composition;
                }
            }
            return selected ?? throw target.Reject(ServiceSettingRejectionReason.NoCompatibleComposition);
        }

        private static int AutomaticCompositionPenalty(IComposition composition, long available, int trackSpeed, long desiredCapacity)
        {
            long adjusted = composition.Tilt switch
            {
                CarTiltEnum.Pendulum or CarTiltEnum.SimpleMecha => (long)trackSpeed * 6 / 5,
                CarTiltEnum.HighMecha => (long)trackSpeed * 4 / 3,
                _ => trackSpeed,
            };
            long speedDifference = composition.BestSpeed - adjusted;
            long capacity = Capacity(composition, 1);
            int penalty = available <= 5 ? 2 : 0;
            if (speedDifference > 30) penalty += 4;
            if (speedDifference < -30) penalty += 32;
            if (capacity > desiredCapacity * 3) penalty += 8;
            if (capacity < desiredCapacity) penalty += 256;
            if (composition.Type == RailTypeEnum.Iron && composition.Gauge is null) penalty += 16;
            if (composition.Power == PowerEnum.Steam) penalty += 32;
            if (composition.Power is PowerEnum.Steam or PowerEnum.Diesel) penalty += 128;
            return penalty;
        }

        private sealed class AutomaticService(Line line, KeitoDiagram through, IEnumerable<Line> route)
        {
            internal Line Line { get; } = line;
            internal Dictionary<Line, int> Sections { get; } = route.GroupBy(section => section)
                .ToDictionary(group => group.Key, group => group.Count());
            internal IComposition PreviousComposition => Line is null ? through.useComposition : Line.useComposition;
            internal int PreviousUnits => Line is null ? through.useCompositionNum : Line.useCompositionNum;
            internal int PreviousTrips => Line is null ? through.runningPerDay : Line.runningPerDay;
            internal int UnitLimit => IsRetained ? PreviousUnits
                : Line is null ? AutomaticThroughUnitLimit : AutomaticDirectUnitLimit;
            internal bool IsRetained { get; set; }
            internal IComposition Composition { get; set; }
            internal int Units { get; set; }
            internal int Trips { get; set; }

            internal ServicePlanChange ToChange() => Line is null ? new(through, Composition, Trips) : new(Line, Composition, Trips);

            internal ServiceSettingFailure Failure(ServiceSettingRejectionReason reason) =>
                new(Line is null ? ServiceSettingTarget.Through : ServiceSettingTarget.Direct, reason,
                    Line is null ? through.Name : Line.Name, Trips);

            internal ServiceSettingRejectedException Reject(ServiceSettingRejectionReason reason) => new(Failure(reason));
        }
    }
}
