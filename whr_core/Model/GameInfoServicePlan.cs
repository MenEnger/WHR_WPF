using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace whr_wpf.Model
{
    public partial class GameInfo
    {
        private static readonly DiagramType[] ServicePlanDiagramOrder =
        [
            DiagramType.LimittedExpressPrior, DiagramType.Regular, DiagramType.OverCrowded, DiagramType.Parallel
        ];

        /// <summary>変更を全件合わせて見積もる。資金、編成、運行には触れない。</summary>
        public ServicePlanQuote PreviewServicePlan(IEnumerable<ServicePlanChange> changes)
            => PreviewServicePlan(changes, includeRetainedFreight: false);

        private ServicePlanQuote PreviewServicePlan(IEnumerable<ServicePlanChange> changes, bool includeRetainedFreight,
            ImmutableArray<ServiceSettingFailure> skippedThroughServices = default)
        {
            ArgumentNullException.ThrowIfNull(changes);
            var direct = new Dictionary<Line, ServicePlanChange>();
            var through = new Dictionary<KeitoDiagram, ServicePlanChange>();
            foreach (var change in changes)
            {
                ArgumentNullException.ThrowIfNull(change);
                bool added = change.Line is not null
                    ? lines.Contains(change.Line) && direct.TryAdd(change.Line, change)
                    : diagrams.Contains(change.Through) && through.TryAdd(change.Through, change);
                if (!added) throw new ArgumentException("未登録または重複した運行があります。", nameof(changes));
                if (change.Composition is not null && !compositions.Any(item => ReferenceEquals(item, change.Composition)))
                    throw new ArgumentException("未登録の編成は設定できません。", nameof(changes));
                if (!change.Sections.Any() || change.Sections.Any(section => !lines.Contains(section) || !section.IsExist))
                    throw Reject(change, ServiceSettingRejectionReason.Unavailable);
                if (change.Composition is not null)
                {
                    foreach (var section in change.Sections)
                        section.ValidateCompositionAcceptable(change.Composition, this);
                }
            }

            var ordered = diagrams.Where(through.ContainsKey).Select(item => through[item])
                .Concat(lines.Where(direct.ContainsKey).Select(item => direct[item])).ToArray();
            var projectedDiagrams = ChooseServicePlanDiagrams(ordered, direct, through, includeRetainedFreight);
            CheckUneditedAllocations(projectedDiagrams, direct.ContainsKey, through.ContainsKey);

            var assignments = ordered.Select(change =>
            {
                var (old, trips, units) = ReadServiceAssignment(change);
                int required = change.Composition is null ? 0
                    : CalculateServicePlanUnits(change, projectedDiagrams);
                if (required < 0 || units < 0)
                    throw new InvalidOperationException("投入編成数が有効範囲を超えています。");
                return new ServicePlanAssignment(change, change.Name, old, trips, units, required);
            }).ToImmutableArray();

            var stock = EstimateServicePlanStock(assignments);
            return new(this, assignments,
                ordered.SelectMany(change => change.Sections.Select(section => (change, section))).ToImmutableArray(),
                lines.Where(projectedDiagrams.ContainsKey).Select(line => (line, projectedDiagrams[line])).ToImmutableArray(),
                stock, stock.Sum(item => item.Cost), includeRetainedFreight, skippedThroughServices);
        }

        /// <summary>承認済みの一括見積もりを照合し、支払・在庫・運行を反映する。</summary>
        public void ApplyServicePlan(ServicePlanQuote quote)
        {
            ArgumentNullException.ThrowIfNull(quote);
            if (!ReferenceEquals(this, quote.Game))
                throw new ArgumentException("別のゲームの見積もりは適用できません。", nameof(quote));
            var current = PreviewServicePlan(quote.Assignments.Select(item => item.Change), quote.IncludeRetainedFreight);
            if (!quote.Matches(current))
                throw new InvalidOperationException("一括設定の条件が変わりました。見積もりをやり直してください。");

            if (current.Cost > 0) SpendMoney(current.Cost);
            foreach (var stock in current.Stock)
            {
                // 購入して直ちに投入する編成も含めた差分を反映する。
                int difference = stock.HeldAfter - stock.HeldBefore;
                if (difference < 0) stock.Composition.Use(-difference);
                if (difference > 0) stock.Composition.Release(difference);
            }

            foreach (var assignment in current.Assignments)
            {
                var change = assignment.Change;
                if (change.Line is { } line)
                {
                    line.useComposition = change.Composition;
                    line.runningPerDay = change.RunningPerDay;
                    line.useCompositionNum = assignment.RequiredUnits;
                }
                else
                {
                    change.Through.useComposition = change.Composition;
                    change.Through.runningPerDay = change.RunningPerDay;
                    change.Through.useCompositionNum = assignment.RequiredUnits;
                }
            }
            foreach (var (line, diagram) in current.Diagrams)
                line.diagram = diagram;
        }

        private Dictionary<Line, DiagramType> ChooseServicePlanDiagrams(ServicePlanChange[] ordered,
            Dictionary<Line, ServicePlanChange> direct, Dictionary<KeitoDiagram, ServicePlanChange> through,
            bool includeRetainedFreight)
        {
            var affected = new Dictionary<Line, ServicePlanChange>();
            foreach (var change in ordered.Where(change => change.RunningPerDay > 0))
                foreach (var line in change.Sections)
                    affected.TryAdd(line, change);

            var result = new Dictionary<Line, DiagramType>();
            foreach (var (line, change) in affected)
            {
                long trips = direct.TryGetValue(line, out var plannedDirect)
                    ? plannedDirect.RunningPerDay : line.runningPerDay;
                if (plannedDirect is not null ? plannedDirect.RunningPerDay > 0 : includeRetainedFreight && line.runningPerDay > 0)
                    trips += line.kamotsuNumLastWeek;
                trips += line.belongingKeitoDiagrams.Sum(item =>
                    (long)(through.TryGetValue(item, out var planned) ? planned.RunningPerDay : item.runningPerDay));

                var candidate = FindServicePlanDiagram(line, trips);
                if (candidate == DiagramType.None) throw Reject(change, ServiceSettingRejectionReason.FrequencyExceeded);
                result.Add(line, candidate);
            }
            return result;
        }

        private DiagramType FindServicePlanDiagram(Line line, long trips)
        {
            int start = line.diagram == DiagramType.None ? 0 : Array.IndexOf(ServicePlanDiagramOrder, line.diagram);
            if (start < 0) throw new InvalidOperationException("現在のダイヤを判定できません。");
            for (int index = start; index < ServicePlanDiagramOrder.Length; index++)
            {
                var candidate = ServicePlanDiagramOrder[index];
                if (line.CalcGenkaiHonsuu(candidate, genkaikyoyo) >= trips) return candidate;
            }
            return DiagramType.None;
        }

        internal void CheckUneditedAllocations(IReadOnlyDictionary<Line, DiagramType> projected,
            Func<Line, bool> editsDirect, Func<KeitoDiagram, bool> editsThrough)
        {
            var changed = projected.Where(item => item.Value != item.Key.diagram).Select(item => item.Key).ToHashSet();
            foreach (var line in changed)
            {
                if (line.useComposition is not null && line.runningPerDay > 0 && !editsDirect(line))
                {
                    var retained = new ServicePlanChange(line, line.useComposition, line.runningPerDay);
                    CheckRetainedStock(retained, line.useCompositionNum);
                }
            }
            foreach (var keito in diagrams)
            {
                if (keito.useComposition is not null && keito.runningPerDay > 0 && !editsThrough(keito)
                    && keito.route.Any(changed.Contains))
                {
                    var retained = new ServicePlanChange(keito, keito.useComposition, keito.runningPerDay);
                    CheckRetainedStock(retained, keito.useCompositionNum);
                }
            }

            void CheckRetainedStock(ServicePlanChange retained, int allocated)
            {
                int required = CalculateServicePlanUnits(retained, projected);
                if (required > allocated)
                    throw new ServiceSettingRejectedException(new(retained.Target, ServiceSettingRejectionReason.StockUnavailable,
                        retained.Name, retained.RunningPerDay)
                    {
                        RequiredUnits = required, AvailableUnits = allocated, CalculatedMissingUnits = required - allocated
                    });
            }
        }

        private static (IComposition Composition, int Trips, int Units) ReadServiceAssignment(ServicePlanChange change)
            => change.Line is { } line ? (line.useComposition, line.runningPerDay, line.useCompositionNum)
                : (change.Through.useComposition, change.Through.runningPerDay, change.Through.useCompositionNum);

        private static int CalculateServicePlanUnits(ServicePlanChange change, IReadOnlyDictionary<Line, DiagramType> projected)
        {
            long minutes = 0;
            foreach (var section in change.Sections)
            {
                var diagram = projected.TryGetValue(section, out var candidate) ? candidate : section.diagram;
                int speed = section.CalcAverageSpeed(change.Composition, diagram);
                if (speed <= 0 || section.Distance < 0)
                    throw Reject(change, ServiceSettingRejectionReason.Unavailable);
                minutes = checked(minutes + Math.Max(1L, (long)section.Distance * 60 / speed));
            }

            // 手動設定と同じ1編成540分を使い、編成数を順に試さず切り上げる。
            if (minutes > 540L * int.MaxValue / change.RunningPerDay)
                throw new InvalidOperationException("投入編成数が有効範囲を超えています。");
            return (int)((minutes * change.RunningPerDay + 539) / 540);
        }

        private ImmutableArray<ServicePlanStock> EstimateServicePlanStock(ImmutableArray<ServicePlanAssignment> assignments)
        {
            var deltas = new Dictionary<IComposition, long>(ReferenceEqualityComparer.Instance);
            foreach (var assignment in assignments)
            {
                if (assignment.PreviousComposition is { } returned)
                    deltas[returned] = deltas.GetValueOrDefault(returned) + assignment.PreviousUnits;
                if (assignment.Change.Composition is { } used)
                    deltas[used] = deltas.GetValueOrDefault(used) - assignment.RequiredUnits;
            }

            return deltas.Select(item =>
            {
                var composition = item.Key;
                int before = composition.HeldUnits;
                long after = before + item.Value;
                if (before < 0 || after > int.MaxValue || after < -int.MaxValue)
                    throw new InvalidOperationException("余剰または購入編成数が有効範囲を超えています。");
                int purchaseQuantity = (int)Math.Max(0, -after);
                CheckCompositionPurchase(composition, purchaseQuantity);
                long cost = purchaseQuantity == 0 ? 0 : (long)composition.Price * purchaseQuantity;
                if (cost < 0) throw new InvalidOperationException("購入額が有効範囲を超えています。");
                return new ServicePlanStock(composition, before, (int)Math.Max(0, after), purchaseQuantity, cost);
            }).ToImmutableArray();
        }

        private static ServiceSettingRejectedException Reject(ServicePlanChange change, ServiceSettingRejectionReason reason)
            => new(new(change.Target, reason, change.Name, change.RunningPerDay));
    }
}
