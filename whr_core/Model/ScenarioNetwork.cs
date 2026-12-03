using System;
using System.Collections.Immutable;
using System.Linq;

namespace whr_wpf.Model
{
    public readonly record struct ScenarioStation(string Name, int MapNumber, StationSize Size, int X, int Y,
        int Population, int FreightScale);

    public readonly record struct ScenarioLine(string Name, int StartStation, int EndStation, LineGrade Grade,
        int Distance, LinePropertyType PropertyType);

    public readonly record struct ScenarioConnection(int StartStation, int EndStation, ImmutableArray<int> LineIndices,
        bool CarriesFreight);

    public readonly record struct ScenarioThroughService(string Name, int StartStation, int EndStation,
        ImmutableArray<int> LineIndices);

    /// <summary>駅と線区の索引は0基点。行順と経路内の線区の出現順を保持する。</summary>
    public sealed record ScenarioNetwork(ImmutableArray<ScenarioStation> Stations, ImmutableArray<ScenarioLine> Lines,
        ImmutableArray<ScenarioConnection> Connections, ImmutableArray<ScenarioThroughService> ThroughServices);

    public partial class GameInfo
    {
        private bool scenarioNetworkInitialized;

        /// <summary>解析済みの路線網を、このゲームで使う独立したオブジェクトへ展開する。</summary>
        public void InitializeScenarioNetwork(ScenarioNetwork network)
        {
            ArgumentNullException.ThrowIfNull(network);
            if (scenarioNetworkInitialized || SelectedMode != null)
                throw new InvalidOperationException("シナリオの路線網は初期化時にのみ取り込めます。");

            var newStations = network.Stations.Select(item => new Station
            {
                Name = item.Name, MapNumber = item.MapNumber, Size = item.Size, X = item.X, Y = item.Y,
                Population = item.Population, KamotsuKibo = item.FreightScale,
            }).ToList();
            var newLines = network.Lines.Select(item => new Line
            {
                Name = item.Name, Start = newStations[item.StartStation], End = newStations[item.EndStation],
                grade = item.Grade, Distance = item.Distance, propertyType = item.PropertyType,
            }).ToList();
            foreach (var line in newLines)
            {
                line.Start.BelongingLines.Add(line);
                line.End.BelongingLines.Add(line);
            }

            var newConnections = network.Connections.Select(item => new Longway
            {
                start = newStations[item.StartStation], end = newStations[item.EndStation],
                route = item.LineIndices.Select(index => newLines[index]).ToList(),
                isKamotuOperated = item.CarriesFreight,
            }).ToList();
            var newThroughServices = network.ThroughServices.Select(item => new KeitoDiagram
            {
                Name = item.Name, start = newStations[item.StartStation], end = newStations[item.EndStation],
                route = item.LineIndices.Select(index => newLines[index]).ToList(),
            }).ToList();
            foreach (var through in newThroughServices)
                foreach (var line in through.route)
                    line.belongingKeitoDiagrams.Add(through);

            stations = newStations;
            lines = newLines;
            longwayList = newConnections;
            diagrams = newThroughServices;
            scenarioNetworkInitialized = true;
        }
    }
}
