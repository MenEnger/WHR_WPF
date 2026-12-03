using System;
using System.Collections.Immutable;
using System.Linq;

namespace whr_wpf.Model
{
    public readonly record struct ScenarioWarPeriod(int StartYear, int EndYear, int CargoIndex);

    /// <summary>解析済みのシナリオ共通設定。駅・経路・ゲームモードは別に扱う。</summary>
    public sealed record ScenarioSettings
    {
        public int Version { get; init; }
        public int BasicYear { get; init; }
        public SeasonEnum Season { get; init; }
        public int SteamYear { get; init; }
        public KamotsuEnum Cargo { get; init; }
        public int FarePerKm { get; init; }
        public int Rpm { get; init; }
        public int LineMakeCost { get; init; }
        public int TechCost { get; init; }
        public int SubsidyStartYear { get; init; }
        public int SubsidyEndYear { get; init; }
        public int SubsidyAmount { get; init; }
        public int MapCount { get; init; } = 1;
        public string MainMapPath { get; init; }
        public InfoPosiEnum InfoPosition { get; init; }
        public ImmutableArray<InfoPosiEnum> MapInfoPositions { get; init; } = [];
        public ImmutableArray<ScenarioWarPeriod> WarPeriods { get; init; } = [];
    }

    public partial class GameInfo
    {
        private bool scenarioSettingsInitialized;

        /// <summary>ゲーム開始前に解析済みの共通設定を一度だけ取り込む。</summary>
        public void InitializeScenarioSettings(ScenarioSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (scenarioSettingsInitialized || SelectedMode != null)
                throw new InvalidOperationException("シナリオの設定は初期化時にのみ取り込めます。");

            var positions = settings.MapInfoPositions.ToArray();
            var wars = settings.WarPeriods.Select(item => new WarMode
            {
                StartYear = item.StartYear, EndYear = item.EndYear, kamotsuIndex = item.CargoIndex,
            }).ToList();
            ScenerioVersion = settings.Version;
            BasicYear = settings.BasicYear;
            Season = settings.Season;
            SteamYear = settings.SteamYear;
            Kamotu = settings.Cargo;
            FarePerKm = settings.FarePerKm;
            Rpm = settings.Rpm;
            LineMakeCost = settings.LineMakeCost;
            TechCost = settings.TechCost;
            HojoStartYear = settings.SubsidyStartYear;
            HojoEndYear = settings.SubsidyEndYear;
            HojoAmount = settings.SubsidyAmount;
            Maps = settings.MapCount;
            MapImagePath = settings.MainMapPath;
            InfoPosi = settings.InfoPosition;
            MapInfoPositions = positions;
            warModeList = wars;
            scenarioSettingsInitialized = true;
        }
    }
}
