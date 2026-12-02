using System;
using System.Linq;

namespace whr_wpf.Model
{
    public enum CompositionDeletionStatus
    {
        Allowed, NotRegistered, DuplicateRegistration, InUse, InvalidSale, QuoteChanged,
    }

    /// <summary>削除時に売却する余剰編成数と代金（10万円単位）。</summary>
    public readonly record struct CompositionSaleQuote(int Quantity, long Proceeds);

    public partial class GameInfo
    {
        public CompositionDeletionStatus CheckCompositionDeletion(IComposition composition, out CompositionSaleQuote quote)
            => PrepareCompositionDeletion(composition, out quote, out _);

        public CompositionDeletionStatus SellAndDeleteComposition(IComposition composition, CompositionSaleQuote confirmedQuote)
        {
            var status = PrepareCompositionDeletion(composition, out var quote, out int index);
            if (status != CompositionDeletionStatus.Allowed) return status;
            if (quote != confirmedQuote) return CompositionDeletionStatus.QuoteChanged;

            // 所持金の通知を最後に行い、購読側には売却と削除が両方反映された状態を渡す。
            if (quote.Quantity > 0) composition.Use(quote.Quantity);
            compositions.RemoveAt(index);
            if (quote.Proceeds > 0) Money += quote.Proceeds;
            return CompositionDeletionStatus.Allowed;
        }

        private CompositionDeletionStatus PrepareCompositionDeletion(IComposition composition, out CompositionSaleQuote quote, out int index)
        {
            quote = default;
            index = composition == null ? -1 : compositions.FindIndex(item => ReferenceEquals(item, composition));
            if (index < 0) return CompositionDeletionStatus.NotRegistered;
            if (index != compositions.FindLastIndex(item => ReferenceEquals(item, composition)))
                return CompositionDeletionStatus.DuplicateRegistration;
            if (lines.Any(line => ReferenceEquals(line.useComposition, composition)
                || line.belongingKeitoDiagrams.Any(diagram => ReferenceEquals(diagram.useComposition, composition)))
                || diagrams.Any(diagram => ReferenceEquals(diagram.useComposition, composition)))
                return CompositionDeletionStatus.InUse;

            int quantity = composition.HeldUnits;
            if (quantity < 0) return CompositionDeletionStatus.InvalidSale;
            if (quantity == 0) return CompositionDeletionStatus.Allowed;

            try
            {
                // 編成価格の集計前に、個々の車価と両数の積が桁あふれする入力を拒否する。
                if (composition is Composition custom && custom.Vehicles.Any(vehicle =>
                    (long)vehicle.Key.money * vehicle.Value is < 0 or > int.MaxValue))
                    return CompositionDeletionStatus.InvalidSale;
                if (composition.Price < 0) return CompositionDeletionStatus.InvalidSale;

                long proceeds = composition.CalcSalePrice(quantity);
                if (proceeds < 0 || Money > long.MaxValue - proceeds) return CompositionDeletionStatus.InvalidSale;
                quote = new CompositionSaleQuote(quantity, proceeds);
                return CompositionDeletionStatus.Allowed;
            }
            catch (OverflowException)
            {
                return CompositionDeletionStatus.InvalidSale;
            }
        }
    }
}
