using System;
using System.Collections.Immutable;
using System.Linq;

namespace whr_wpf.Model
{
    /// <summary>運行切り替えで確認する編成数と購入額。</summary>
    public sealed class ServiceSettingQuote
    {
        private readonly object target;
        private readonly GameInfo gameInfo;
        private readonly DiagramType diagram;
        private readonly ImmutableArray<(Line Line, DiagramType Diagram)> sections;

        internal ServiceSettingQuote(object target, GameInfo gameInfo, IComposition composition, int runningPerDay,
            int requiredUnits, int missingUnits, DiagramType diagram = DiagramType.None,
            ImmutableArray<(Line, DiagramType)> sections = default)
        {
            this.target = target;
            this.gameInfo = gameInfo;
            this.diagram = diagram;
            this.sections = sections;
            Composition = composition;
            RunningPerDay = runningPerDay;
            RequiredUnits = requiredUnits;
            MissingUnits = missingUnits;
            Cost = missingUnits == 0 ? 0 : (long)composition.Price * missingUnits;
            if (Cost < 0) throw new InvalidOperationException("購入額が有効範囲を超えています。");
        }

        public IComposition Composition { get; }
        public int RunningPerDay { get; }
        public int RequiredUnits { get; }
        public int MissingUnits { get; }
        public long Cost { get; }

        internal void ValidateTarget(object expectedTarget, GameInfo expectedGame)
        {
            if (!ReferenceEquals(target, expectedTarget) || !ReferenceEquals(gameInfo, expectedGame))
                throw new InvalidOperationException("運行変更の対象が変わりました。見積もりをやり直してください。");
        }

        internal void ValidateTerms(ServiceSettingQuote current)
        {
            if (RequiredUnits != current.RequiredUnits || MissingUnits != current.MissingUnits
                || Cost != current.Cost || diagram != current.diagram
                || (!sections.IsDefault && !sections.SequenceEqual(current.sections)))
                throw new InvalidOperationException("運行変更の条件が変わりました。見積もりをやり直してください。");
        }
    }
}
