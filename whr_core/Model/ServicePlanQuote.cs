using System.Collections.Immutable;
using System.Linq;

namespace whr_wpf.Model
{
    /// <summary>一括設定の対象ごとの旧配備と、確定後の配備。</summary>
    public sealed record ServicePlanAssignment(ServicePlanChange Change, string Name, IComposition PreviousComposition,
        int PreviousTrips, int PreviousUnits, int RequiredUnits);

    /// <summary>編成ごとの購入数と費用。</summary>
    public sealed record ServicePlanPurchase(IComposition Composition, int Quantity, long Cost);

    /// <summary>一括設定の見積もり。適用にはこの見積もり全体の承認が必要。</summary>
    public sealed class ServicePlanQuote
    {
        internal ServicePlanQuote(GameInfo game, ImmutableArray<ServicePlanAssignment> assignments,
            ImmutableArray<(ServicePlanChange Change, Line Line)> sections, ImmutableArray<(Line Line, DiagramType Diagram)> diagrams,
            ImmutableArray<ServicePlanStock> stock, long cost, bool includeRetainedFreight,
            ImmutableArray<ServiceSettingFailure> skippedThroughServices)
        {
            Game = game;
            Assignments = assignments;
            Sections = sections;
            Diagrams = diagrams;
            Stock = stock;
            Cost = cost;
            IncludeRetainedFreight = includeRetainedFreight;
            SkippedThroughServices = skippedThroughServices.IsDefault ? [] : skippedThroughServices;
            Purchases = stock.Where(item => item.PurchaseQuantity > 0)
                .Select(item => new ServicePlanPurchase(item.Composition, item.PurchaseQuantity, item.Cost)).ToImmutableArray();
        }

        public ImmutableArray<ServicePlanAssignment> Assignments { get; }
        public ImmutableArray<ServicePlanPurchase> Purchases { get; }
        /// <summary>経路全体に合う編成候補がなく、自動見積もりで変更対象から外した系統。</summary>
        public ImmutableArray<ServiceSettingFailure> SkippedThroughServices { get; }
        public long Cost { get; }

        internal GameInfo Game { get; }
        internal bool IncludeRetainedFreight { get; }
        internal ImmutableArray<(ServicePlanChange Change, Line Line)> Sections { get; }
        internal ImmutableArray<(Line Line, DiagramType Diagram)> Diagrams { get; }
        internal ImmutableArray<ServicePlanStock> Stock { get; }

        internal bool Matches(ServicePlanQuote current) => Cost == current.Cost
            && Assignments.SequenceEqual(current.Assignments) && Sections.SequenceEqual(current.Sections)
            && Diagrams.SequenceEqual(current.Diagrams) && Stock.SequenceEqual(current.Stock);
    }

    internal sealed record ServicePlanStock(IComposition Composition, int HeldBefore, int HeldAfter, int PurchaseQuantity, long Cost);
}
