using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace whr_wpf.Model
{
    public partial class GameInfo
    {
        private bool scenarioModesInitialized;

        /// <summary>
        /// 解析済みのモードをゲーム専用に複製して一度だけ登録する。
        /// ゲーム開始時は、登録した Modes の要素を選ぶ。
        /// </summary>
        public void InitializeScenarioModes(ImmutableArray<Mode> modes)
        {
            if (modes.IsDefault)
                throw new ArgumentException("シナリオのモードを指定してください。", nameof(modes));
            if (scenarioModesInitialized || SelectedMode != null)
                throw new InvalidOperationException("シナリオのモードは初期化時にのみ取り込めます。");

            var registered = modes.Select(mode => mode?.CopyForScenario()
                ?? throw new ArgumentException("空のモードは登録できません。", nameof(modes))).ToList();
            Modes = registered;
            scenarioModesInitialized = true;
        }
    }

    public partial class Mode
    {
        /// <summary>
        /// すべての目標を解除する。目標達成後のフリーモードと、目標のない練習で使う。
        /// </summary>
        public void ClearGoals()
        {
            goalLineMake = null;
            goalTechDevelop = new Dictionary<PowerEnum, int>();
            goalLineBestSpeed = (null, 0);
            goalLineManage = null;
            goalMoney = null;
        }

        internal Mode CopyForScenario()
        {
            if (goalTechDevelop is null || DefautltCompositions is null || LineSettings is null || KeitoDefaultSettings is null)
                throw new ArgumentException("モードの初期設定の一覧がありません。");

            var copy = (Mode)MemberwiseClone();
            copy.goalTechDevelop = new(goalTechDevelop, goalTechDevelop.Comparer);
            var compositions = new Dictionary<DefautltComposition, DefautltComposition>(ReferenceEqualityComparer.Instance);
            copy.DefautltCompositions = new(DefautltCompositions.Count);
            foreach (var original in DefautltCompositions)
            {
                if (original is null || compositions.ContainsKey(original))
                    throw new ArgumentException("空または重複した初期編成があります。");
                var cloned = original.CopyForScenario();
                compositions.Add(original, cloned);
                copy.DefautltCompositions.Add(cloned);
            }
            copy.LineSettings = LineSettings.Select(line => line?.CopyForScenario(RegisteredComposition(line.useComposition))
                ?? throw new ArgumentException("空の路線初期設定があります。")).ToList();
            copy.KeitoDefaultSettings = KeitoDefaultSettings.Select(through =>
                through?.CopyForScenario(RegisteredComposition(through.useComposition))
                ?? throw new ArgumentException("空の系統初期設定があります。")).ToList();
            return copy;

            DefautltComposition RegisteredComposition(DefautltComposition original) => original is null ? null
                : compositions.TryGetValue(original, out var cloned) ? cloned
                : throw new ArgumentException("路線または系統の初期設定に未登録の編成があります。");
        }
    }
}
