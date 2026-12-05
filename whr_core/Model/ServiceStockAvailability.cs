using System;

namespace whr_wpf.Model
{
    internal readonly record struct ServiceStockAvailability(int Available, int Missing)
    {
        internal static ServiceStockAvailability For(int required, IComposition requested, IComposition assigned, int assignedUnits)
        {
            if (required < 0) throw new InvalidOperationException("必要な編成数が有効範囲を超えています。");
            int returnedUnits = ReferenceEquals(requested, assigned) ? assignedUnits : 0;
            int available = AfterReturn(requested, returnedUnits);
            return new(available, Math.Max(0, required - available));
        }

        internal static int AfterReturn(IComposition composition, long returnedUnits)
        {
            long available = (long)composition.HeldUnits + returnedUnits;
            if (available is < 0 or > int.MaxValue)
                throw new InvalidOperationException("返却後の余剰編成数が有効範囲を超えています。");
            return (int)available;
        }

        internal static void CheckPurchaseCapacity(IComposition composition, int quantity)
        {
            int available = composition.HeldUnits;
            if (available < 0 || (long)available + quantity > int.MaxValue)
                throw new InvalidOperationException("購入後の余剰編成数が有効範囲を超えています。");
        }
    }
}
