using System.Text.Json;
using whr_wpf.Util;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class GameSaveSnapshotTests
    {
        [TestMethod]
        public void RestoredGameKeepsSharedReferencesAndMatchesSeveralMoreWeeks()
        {
            var game = StartedScenario();
            var main = game.lines.Single();
            var diagram = game.diagrams.Single();
            var car = game.vehicles.Single();
            var stock = game.compositions.OfType<Composition>().Single();
            var suspended = Line(game);
            suspended.LaneNum = 1;
            suspended.ReduceOrRemoveLane(game);
            game.lastSeenLine = suspended;
            game.lastSeenKeito = diagram;
            game.SetSteamInvestment(InvestmentAmountEnum.MN2000);
            YearEnd(game);
            game.NextWeek();
            Assert.AreEqual(2300, game.MYear);
            Assert.IsNotNull(game.modss);
            Assert.AreEqual(200L, game.PaidTechnologyInvestment.steam);

            var saved = game.CaptureSaveSnapshot();
            string json = JsonSerializer.Serialize(saved);
            var restored = GameInfo.RestoreSaveSnapshot(JsonSerializer.Deserialize<GameSaveSnapshot>(json)!);
            var restoredLine = restored.lines[0];
            var restoredDiagram = restored.diagrams.Single();
            var restoredStock = restored.compositions.OfType<Composition>().Single();
            Assert.IsTrue(restored.HasStarted);
            Assert.AreSame(restored.Modes.Single(), restored.SelectedMode);
            Assert.AreSame(restored.warModeList.Single(), restored.modss);
            Assert.AreSame(restored.stations[0], restoredLine.Start);
            Assert.AreSame(restoredLine, restoredDiagram.route.Single());
            Assert.AreSame(restoredDiagram, restoredLine.belongingKeitoDiagrams.Single());
            Assert.AreSame(restoredLine, restored.longwayList.Single().route.Single());
            Assert.AreSame(restoredStock, restoredLine.useComposition);
            Assert.AreSame(restoredStock, restoredDiagram.useComposition);
            Assert.AreSame(restored.vehicles.Single(), restoredStock.Vehicles.Keys.Single());
            Assert.IsTrue(restored.lines[1].IsSuspended);
            Assert.AreSame(restored.lines[1], restored.lastSeenLine);
            Assert.AreSame(restoredDiagram, restored.lastSeenKeito);
            Assert.AreNotSame(main, restoredLine);
            Assert.AreNotSame(car, restored.vehicles.Single());
            Assert.AreNotSame(stock, restoredStock);
            Assert.AreEqual(json, JsonSerializer.Serialize(restored.CaptureSaveSnapshot()));

            for (int week = 0; week < 5; week++)
            {
                CollectionAssert.AreEqual(game.NextWeek(), restored.NextWeek());
                Assert.AreEqual(JsonSerializer.Serialize(game.CaptureSaveSnapshot()),
                    JsonSerializer.Serialize(restored.CaptureSaveSnapshot()));
            }

            var another = GameInfo.RestoreSaveSnapshot(saved);
            restored.SelectedMode.goalTechDevelop[PowerEnum.Steam] = 99;
            restoredStock.Vehicles.Clear();
            restoredDiagram.route.Clear();
            Assert.AreEqual(0, another.SelectedMode.goalTechDevelop.Count);
            Assert.AreEqual(1, another.compositions.OfType<Composition>().Single().Vehicles.Count);
            Assert.AreEqual(1, another.diagrams.Single().route.Count);
            Assert.AreEqual(json, JsonSerializer.Serialize(saved));
        }

        [TestMethod]
        public void BacklinksPreserveRouteMultiplicityAndRejectBrokenReferences()
        {
            var game = StartedScenario();
            var line = game.lines.Single();
            var diagram = game.diagrams.Single();
            var loop = new Line { Name = "試験用の自己ループ", Start = line.Start, End = line.Start, Distance = 1 };
            game.lines.Add(loop);
            line.Start.BelongingLines.AddRange([loop, loop]);
            diagram.route.Add(line);
            line.belongingKeitoDiagrams.Add(diagram);
            var laterDiagram = new KeitoDiagram { Name = "後の系統", start = line.Start, end = line.End, route = [line] };
            game.diagrams.Add(laterDiagram);
            line.belongingKeitoDiagrams.Add(laterDiagram);
            game.SelectedMode.goalTechDevelop.Add(PowerEnum.Diesel, 100);
            game.SelectedMode.goalTechDevelop.Add(PowerEnum.Steam, 150);
            var snapshot = game.CaptureSaveSnapshot();
            var restored = GameInfo.RestoreSaveSnapshot(snapshot);
            var restoredLine = restored.lines[0];
            var restoredLoop = restored.lines[1];
            var restoredDiagram = restored.diagrams[0];
            CollectionAssert.AreEqual(new[] { restoredLine, restoredLoop, restoredLoop }, restoredLine.Start.BelongingLines);
            CollectionAssert.AreEqual(new[] { restoredLine, restoredLine }, restoredDiagram.route);
            CollectionAssert.AreEqual(new[] { restoredDiagram, restoredDiagram, restored.diagrams[1] }, restoredLine.belongingKeitoDiagrams);
            CollectionAssert.AreEqual(game.SelectedMode.goalTechDevelop.ToArray(), restored.SelectedMode.goalTechDevelop.ToArray());

            var invalid = snapshot with { Diagrams = [snapshot.Diagrams[0] with { Route = [99] }] };
            Assert.ThrowsException<ArgumentException>(() => GameInfo.RestoreSaveSnapshot(invalid));
            line.belongingKeitoDiagrams.RemoveAt(0);
            Assert.ThrowsException<InvalidOperationException>(() => game.CaptureSaveSnapshot());
        }

        [TestMethod]
        public void RejectsUnstartedGamesAndUnsupportedCompositionImplementations()
        {
            Assert.ThrowsException<InvalidOperationException>(() => new GameInfo().CaptureSaveSnapshot());
            var game = StartedScenario();
            game.compositions.Add(new CustomComposition());
            Assert.ThrowsException<NotSupportedException>(() => game.CaptureSaveSnapshot());
        }

        private static GameInfo StartedScenario()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("money:5000", "money:10000000\nmmoney:1");
            files.ReplaceProperty("#mode:検証", "warmode:1881,1882,120\n#mode:検証");
            var game = ScenerioLoadUtil.LoadFile(files.DirectoryPath);
            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single());
            game.RestoreRandomState(new GameRandomState(1, 12, 90, 90, 90, 90));
            var line = game.lines.Single();
            line.Construct(60, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            game.DevelopVehicle("同名編成用", 40, PowerEnum.Steam, CarGaugeEnum.Narrow, SeatEnum.Semi, CarTiltEnum.None);
            var car = game.vehicles.Single();
            var stock = game.CreateComposition("同名編成", new Dictionary<Car, int> { [car] = 1 });
            stock.Purchase(game, 10);
            Stock(game).Name = stock.Name;
            line.SettingComposition(stock, 3, DiagramType.Regular, game);
            game.diagrams.Single().SettingComposition(stock, 2, game);
            return game;
        }

        private sealed class CustomComposition : Composition { }
    }
}
