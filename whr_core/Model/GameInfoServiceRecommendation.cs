using System;
using System.Collections.Generic;
using System.Linq;
using whr_wpf.Util;

namespace whr_wpf.Model
{
    public partial class GameInfo
    {
        /// <summary>需要を満たす最少本数。増便の必要がない場合はnull。</summary>
        public int? RecommendServiceFrequency(Line line, IComposition composition, IEnumerable<ServicePlanChange> drafts)
            => RecommendServiceFrequency(new ServicePlanChange(line, composition, 1), drafts);

        /// <summary>系統の全区間で需要を満たす最少の偶数本数。増便の必要がない場合はnull。</summary>
        public int? RecommendServiceFrequency(KeitoDiagram through, IComposition composition, IEnumerable<ServicePlanChange> drafts)
            => RecommendServiceFrequency(new ServicePlanChange(through, composition, 2), drafts);

        private int? RecommendServiceFrequency(ServicePlanChange target, IEnumerable<ServicePlanChange> drafts)
        {
            ArgumentNullException.ThrowIfNull(drafts);
            var others = drafts.Where(draft => target.Line is not null
                ? !ReferenceEquals(target.Line, draft.Line)
                : !ReferenceEquals(target.Through, draft.Through)).ToArray();
            var direct = others.Where(draft => draft.Line is not null).ToDictionary(draft => draft.Line);
            var through = others.Where(draft => draft.Through is not null).ToDictionary(draft => draft.Through);
            long seatsPerTrip = Capacity(target.Composition, 1);
            if (seatsPerTrip <= 0) throw Reject(target, ServiceSettingRejectionReason.Unavailable);

            long requiredTrips = 0;
            foreach (var section in target.Sections)
            {
                int demand = section.passengersLastWeek;
                if (demand <= 0) continue;
                // 整数表示で80%以下になる最小容量。
                long numerator = LogicUtil.CalcOccupancyNumerator(demand);
                long shortfall = numerator / 81 + 1 - OtherCapacity(section);
                if (shortfall > 0)
                    requiredTrips = Math.Max(requiredTrips, (shortfall - 1) / seatsPerTrip + 1);
            }
            if (requiredTrips == 0) return null;

            if (target.Through is not null && requiredTrips % 2 != 0) requiredTrips++;
            if (requiredTrips > int.MaxValue) throw Reject(target, ServiceSettingRejectionReason.FrequencyExceeded);
            var result = target.Line is not null
                ? new ServicePlanChange(target.Line, target.Composition, (int)requiredTrips)
                : new ServicePlanChange(target.Through, target.Composition, (int)requiredTrips);
            PreviewServicePlan(others.Append(result));
            return result.RunningPerDay;

            long OtherCapacity(Line section)
            {
                long capacity = 0;
                if (!ReferenceEquals(section, target.Line))
                    capacity += direct.TryGetValue(section, out var lineDraft)
                        ? Capacity(lineDraft.Composition, lineDraft.RunningPerDay)
                        : Capacity(section.useComposition, section.runningPerDay);

                return checked(capacity + section.belongingKeitoDiagrams.Where(item => !ReferenceEquals(item, target.Through))
                    .Sum(item => through.TryGetValue(item, out var draft)
                        ? Capacity(draft.Composition, draft.RunningPerDay) : Capacity(item.useComposition, item.runningPerDay)));
            }
        }

        private static long Capacity(IComposition composition, int frequency) => composition is null ? 0
            : checked((long)composition.PassengerCapacity * frequency * LogicUtil.GetCapacityFactor(composition));
    }
}
