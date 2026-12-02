using System;

namespace whr_wpf.Model
{
    /// <summary>既定乱数の次回抽選状態と、その時点での景気の4位相。</summary>
    public readonly record struct GameRandomState(int Version, ulong GeneratorState,
        double FortyMonthPhase, double TenYearPhase, double TwentyYearPhase, double SixtyYearPhase);

    public partial class GameInfo
    {
        private const int RandomStateVersion = 1;
        private ulong generatorState;

        /// <summary>後から同じ乱数列と景気を復元するための値を取得する。</summary>
        public GameRandomState CaptureRandomState()
        {
            EnsureRestorableRandom();
            return new GameRandomState(RandomStateVersion, generatorState,
                economyTrends[0], economyTrends[1], economyTrends[2], economyTrends[3]);
        }

        /// <summary>既定乱数の位置と景気を追加抽選なしで復元する。</summary>
        public void RestoreRandomState(GameRandomState state)
        {
            EnsureRestorableRandom();
            if (state.Version != RandomStateVersion
                || !double.IsFinite(state.FortyMonthPhase) || !double.IsFinite(state.TenYearPhase)
                || !double.IsFinite(state.TwentyYearPhase) || !double.IsFinite(state.SixtyYearPhase))
                throw new ArgumentException("未対応の乱数状態バージョン、または無効な景気位相です。", nameof(state));

            generatorState = state.GeneratorState;
            economyTrends[0] = state.FortyMonthPhase;
            economyTrends[1] = state.TenYearPhase;
            economyTrends[2] = state.TwentyYearPhase;
            economyTrends[3] = state.SixtyYearPhase;
        }

        private void EnsureRestorableRandom()
        {
            if (random != null)
                throw new NotSupportedException("外部から指定した乱数源の状態は保存・復元できません。");
        }

        private int NextRandom(int min, int max)
        {
            if (random != null) return random.Next(min, max);

            ulong range = (ulong)((long)max - min);
            // 2^64を範囲幅で割った余りを除き、各出力に同数の乱数値を対応させる。
            ulong threshold = unchecked(0UL - range) % range;
            ulong sample;
            do { sample = NextSplitMix64(); } while (sample < threshold);
            return (int)(min + (long)(sample % range));
        }

        private ulong NextSplitMix64()
        {
            // SplitMix64 の定数と演算順は乱数状態バージョン1の一部。
            unchecked
            {
                generatorState += 0x9E3779B97F4A7C15UL;
                ulong mixed = (generatorState ^ (generatorState >> 30)) * 0xBF58476D1CE4E5B9UL;
                mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL;
                return mixed ^ (mixed >> 31);
            }
        }
    }
}
