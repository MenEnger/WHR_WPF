using System;
using System.Collections.Generic;

namespace whr_wpf.Model
{
    /// <summary>一括設定で利用者が変更する運行。変更しない対象は入力に含めない。</summary>
    public sealed record ServicePlanChange
    {
        public ServicePlanChange(Line line, IComposition composition, int runningPerDay)
            : this(line ?? throw new ArgumentNullException(nameof(line)), null,
                composition ?? throw new ArgumentNullException(nameof(composition)), runningPerDay)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(runningPerDay);
        }

        public ServicePlanChange(KeitoDiagram through, IComposition composition, int runningPerDay)
            : this(null, through ?? throw new ArgumentNullException(nameof(through)),
                composition ?? throw new ArgumentNullException(nameof(composition)), runningPerDay)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(runningPerDay);
        }

        private ServicePlanChange(Line line, KeitoDiagram through, IComposition composition, int runningPerDay)
        {
            Line = line;
            Through = through;
            Composition = composition;
            RunningPerDay = runningPerDay;
        }

        public static ServicePlanChange Suspend(Line line)
            => new(line ?? throw new ArgumentNullException(nameof(line)), null, null, 0);

        public static ServicePlanChange Suspend(KeitoDiagram through)
            => new(null, through ?? throw new ArgumentNullException(nameof(through)), null, 0);

        public Line Line { get; }
        public KeitoDiagram Through { get; }
        public IComposition Composition { get; }
        public int RunningPerDay { get; }

        internal IEnumerable<Line> Sections => Line is not null ? new[] { Line } : Through.route;
        internal string Name => Line is not null ? Line.Name : Through.Name;
        internal ServiceSettingTarget Target => Line is not null ? ServiceSettingTarget.Direct : ServiceSettingTarget.Through;
    }
}
