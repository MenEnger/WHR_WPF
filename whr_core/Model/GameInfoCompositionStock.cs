using System;
using System.Collections.Generic;
using System.Linq;

namespace whr_wpf.Model
{
    public partial class GameInfo
    {
        /// <summary>余剰と投入中の編成を合わせて、追加購入できる数を返す。</summary>
        public int GetCompositionPurchaseLimit(IComposition composition)
        {
            ArgumentNullException.ThrowIfNull(composition);
            if (composition.HeldUnits < 0) return 0;
            return (int)Math.Max(0, int.MaxValue - GetCompositionOwnedUnits(composition));
        }

        /// <summary>編成の保有総数（余剰と、全区間・系統に投入中の数の合計）を返す。</summary>
        public long GetCompositionOwnedUnits(IComposition composition)
        {
            ArgumentNullException.ThrowIfNull(composition);
            return composition.HeldUnits + CountAllocatedCompositionUnits().GetValueOrDefault(composition);
        }

        internal void CheckCompositionPurchase(IComposition composition, int quantity)
        {
            if (quantity > 0 && quantity > GetCompositionPurchaseLimit(composition))
                throw new InvalidOperationException($"編成「{composition.Name}」の保有数が上限を超えます。");
        }

        private void ValidateCompositionStock(IEnumerable<IComposition> knownCompositions)
        {
            var allocated = CountAllocatedCompositionUnits();
            foreach (var composition in knownCompositions.Concat(allocated.Keys).Distinct<IComposition>(ReferenceEqualityComparer.Instance))
            {
                int held = composition.HeldUnits;
                if (held < 0 || held + allocated.GetValueOrDefault(composition) > int.MaxValue)
                    throw new InvalidOperationException($"編成「{composition.Name}」の保有数が有効範囲を超えています。");
            }
        }

        private Dictionary<IComposition, long> CountAllocatedCompositionUnits()
        {
            var allocated = new Dictionary<IComposition, long>(ReferenceEqualityComparer.Instance);
            foreach (var line in lines) Count(line.useComposition, line.useCompositionNum);
            // 系統は通過区間の数にかかわらず一度だけ数える。0本でも投入編成があれば数える。
            foreach (var diagram in diagrams) Count(diagram.useComposition, diagram.useCompositionNum);
            return allocated;

            void Count(IComposition composition, int units)
            {
                if (units < 0 || units > 0 && composition is null)
                    throw new InvalidOperationException("投入編成数が有効範囲を超えています。");
                if (composition is not null)
                    allocated[composition] = allocated.GetValueOrDefault(composition) + units;
            }
        }
    }
}
