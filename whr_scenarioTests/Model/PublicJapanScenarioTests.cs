using whr_wpf.Util;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class PublicJapanScenarioTests
    {
        private const string Postwar = "新幹線の時代";
        private const string Reform = "高速網と路線整理";
        private const string Meiji = "明治日本の鉄道開発";

        // 最重要幹線は青森～東京～大阪～下関～博多の背骨とする（#151）。
        private static readonly string[] Backbone =
            ["青森 盛岡 仙台 福島 宇都宮 東京", "東京 横浜 静岡 名古屋 京都 大阪 岡山 広島 下関 小倉 博多"];

        [TestMethod]
        public void NetworkKeepsStationsRoutesAndPlannedConnections()
        {
            var game = Load();
            Assert.AreEqual(41, game.stations.Count);
            Assert.AreEqual(56, game.lines.Count);
            AssertConnectedNetwork(game);
            CollectionAssert.AreEqual(new[] { Postwar, Reform, Meiji }, game.Modes.Select(mode => mode.Name).ToArray());
            Assert.AreEqual(8, game.longwayList.Count);
            Assert.AreEqual(4, game.diagrams.Count);
            foreach (var demand in game.longwayList) AssertRoute(demand.start, demand.end, demand.route);
            foreach (var diagram in game.diagrams) AssertRoute(diagram.start, diagram.end, diagram.route);

            AssertConnections(game, "高崎", "東京", "新潟", "長野");
            AssertConnections(game, "宮崎", "大分", "鹿児島");
            AssertConnections(game, "益田", "鳥取", "下関");
            AssertConnections(game, "新宮", "大阪", "名古屋");
            AssertConnections(game, "網走", "旭川", "釧路");
            Assert.AreEqual("山陰本線", Section(game, "益田", "下関").Name);
            Assert.AreEqual("釧網本線", Section(game, "釧路", "網走").Name);
            Assert.AreEqual("総武本線", Section(game, "千葉", "東京").Name);
            Assert.AreEqual("中央本線", Section(game, "甲府", "名古屋").Name);
            Assert.AreEqual(LinePropertyType.Alpine, Section(game, "甲府", "名古屋").propertyType);
            Assert.AreEqual("北陸新幹線", Section(game, "金沢", "長野").Name);
            Assert.AreEqual(LinePropertyType.Alpine, Section(game, "金沢", "長野").propertyType);
            Assert.IsTrue(game.lines.Any(line => line.Start.Name == "下関" && line.End.Name == "小倉"));
            Assert.IsFalse(game.lines.Any(line => (line.Start.Name, line.End.Name) is ("長野", "名古屋") or ("名古屋", "長野")));

            CollectionAssert.AreEquivalent(BackboneLines(game).ToArray(),
                game.lines.Where(line => line.grade == LineGrade.MostImportant).ToArray());
            CollectionAssert.AreEquivalent(new[]
            {
                "旭川-稚内", "帯広-釧路", "秋田-盛岡", "長野-新潟", "鳥取-広島", "鳥取-岡山", "高知-松山", "大分-熊本",
                "大分-宮崎", "宮崎-鹿児島", "旭川-網走", "鳥取-益田", "益田-下関", "大阪-新宮", "新宮-名古屋", "釧路-網走"
            }, game.lines.Where(line => line.grade == LineGrade.Local).Select(line => $"{line.Start.Name}-{line.End.Name}").ToArray());
        }

        [DataTestMethod]
        [DataRow(Postwar, 1955, 1985, 51, 150, null, 6000000L)]
        [DataRow(Reform, 1985, 2015, 51, 200, 20000000L, 10000000L)]
        public void PostwarModesStartFromBuiltNetworkWithSpeedGoals(string modeName, int year, int deadline,
            int operating, int speedGoal, long? moneyGoal, long startMoney)
        {
            var basePopulation = Load().stations.ToDictionary(station => station.Name, station => station.Population);
            var game = Start(modeName);
            Assert.AreEqual((year, 1, 1, 1955, deadline), (game.Year, game.Month, game.Week, game.BasicYear, game.MYear));
            Assert.AreEqual(startMoney, game.Money);
            // 戦後2モードは駅人口を2倍にして始める（people:2,1）。
            foreach (var station in game.stations)
                Assert.AreEqual(basePopulation[station.Name] * 2, station.Population, station.Name);
            Assert.AreEqual(operating, game.lines.Count(line => line.IsExist && line.runningPerDay > 0));
            Assert.AreEqual(operating, game.lines.Count(line => line.IsExist));
            Assert.AreEqual((LineGoalTargetEnum.MostImportant, speedGoal), game.SelectedMode.goalLineBestSpeed);
            Assert.AreEqual(moneyGoal, game.SelectedMode.goalMoney);
            Assert.IsNull(game.SelectedMode.goalLineMake);
            Assert.IsTrue(BackboneLines(game).All(line => line.IsExist && line.CalcHyokaSpeed() < speedGoal));
            foreach (var route in new[] { "函館 青森", "岡山 高松", "金沢 長野", "鳥取 広島", "高知 松山" })
                Assert.IsFalse(Section(game, route.Split(' ')[0], route.Split(' ')[1]).IsExist, route);

            // 未成区間を建設して既存の初期編成で運行できる。需要の少ない区間なので収入は開業済みの幹線で確かめる。
            var planned = Section(game, "金沢", "長野");
            long budget = game.Money;
            planned.Construct(90, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            Assert.IsTrue(game.Money < budget);
            var local = game.compositions.Single(composition => composition.Power == PowerEnum.Diesel);
            planned.ApplyServiceSetting(planned.PreviewServiceSetting(local, 2, game), game);
            game.NextWeek();
            Assert.AreEqual((year, 1, 2), (game.Year, game.Month, game.Week));
            Assert.AreEqual(2, planned.runningPerDay);
            Assert.IsTrue(Section(game, "東京", "横浜").incomeLastWeek > 0);
        }

        [TestMethod]
        public void PostwarSpeedGoalNeedsEveryBackboneSection()
        {
            var game = Start(Postwar);
            Assert.AreEqual(210, game.genkaiDenki);
            CollectionAssert.AreEqual(BackboneLines(game).OrderBy(game.lines.IndexOf).ToArray(), game.UnmetLineSpeedGoalLines().ToArray(), "開始時は全区間が未達");
            var fast = DevelopFastTrain(game, 210);
            var last = Section(game, "東京", "横浜");
            RebuildBackbone(game, fast, 200, except: last);
            CollectionAssert.AreEqual(new[] { last }, game.UnmetLineSpeedGoalLines().ToArray());

            Assert.IsFalse(game.NextWeek().OfType<GoalsAchievedEvent>().Any());
            Assert.AreEqual(1985, game.MYear);

            // 評価速度は区間の運行と直通系統の平均。遅い直通列車が残ると目標に届かない。
            RebuildBackbone(game, fast, 200);
            game.DevelopVehicle("試験在来電車", 120, PowerEnum.Electricity, CarGaugeEnum.Regular, SeatEnum.Rotatable, CarTiltEnum.None);
            var slow = game.CreateComposition("試験在来電車", [new KeyValuePair<Car, int>(game.vehicles.Single(car => car.Name == "試験在来電車"), 12)]);
            var through = game.diagrams.Single(diagram => diagram.Name == "太平洋連絡急行");
            through.ApplyServiceSetting(through.PreviewServiceSetting(slow, 2, game), game);
            Assert.IsTrue(Section(game, "東京", "横浜").CalcHyokaSpeed() < 150);
            Assert.AreEqual(LineSpeedGoalState.TooSlow, game.EvaluateLineSpeedGoal(Section(game, "東京", "横浜"))!.State);
            Assert.IsTrue(Section(game, "東京", "横浜").EvaluationSpeedComponents().Single(component => component.ThroughName == "太平洋連絡急行").Speed < 150, "遅い直通列車が内訳に出る");
            Assert.IsFalse(game.NextWeek().OfType<GoalsAchievedEvent>().Any());

            through.ApplyServiceSetting(through.PreviewServiceSetting(fast, 2, game), game);
            Assert.IsTrue(BackboneLines(game).All(line => line.CalcHyokaSpeed() >= 150));

            // 直通列車の通らない背骨の区間を運行しない週も未達になる。
            var northEnd = Section(game, "盛岡", "青森");
            northEnd.ApplyServiceSetting(northEnd.PreviewServiceSetting(fast, 0, game), game);
            Assert.AreEqual(0, northEnd.TotalNumberTrips(false));
            CollectionAssert.AreEqual(new[] { northEnd }, game.UnmetLineSpeedGoalLines().ToArray());
            Assert.AreEqual(LineSpeedGoalState.NoService, game.EvaluateLineSpeedGoal(northEnd)!.State);
            Assert.IsFalse(game.NextWeek().OfType<GoalsAchievedEvent>().Any());
            northEnd.ApplyServiceSetting(northEnd.PreviewServiceSetting(fast, 2, game), game);
            Assert.AreEqual(0, game.UnmetLineSpeedGoalLines().Count);
            var achieved = game.NextWeek().OfType<GoalsAchievedEvent>().Single();
            Assert.AreEqual((1985, 1955 + 420), (achieved.PreviousDeadline, achieved.FreeModeDeadline));
        }

        [TestMethod]
        public void ReformGoalNeedsSpeedAndRemainingMoney()
        {
            var game = Start(Reform);
            Assert.AreEqual((270, 400), (game.genkaiDenki, game.genkaiLinear));
            var fast = DevelopFastTrain(game, 270);
            RebuildBackbone(game, fast, 270);
            Assert.IsTrue(BackboneLines(game).All(line => line.CalcHyokaSpeed() >= 200));

            // 週次収支の後で判定するため、境界の差（100億円）を1週の収支より大きく取る。
            game.Money = game.SelectedMode.goalMoney!.Value - 100000;
            Assert.IsFalse(game.NextWeek().OfType<GoalsAchievedEvent>().Any());
            game.Money = game.SelectedMode.goalMoney!.Value + 100000;
            Assert.IsTrue(game.NextWeek().OfType<GoalsAchievedEvent>().Any());
        }

        [TestMethod]
        public void ReformCanCloseLocalLinesAndBuildLinear()
        {
            var game = Start(Reform);
            var local = Section(game, "旭川", "稚内");
            Assert.AreEqual(LineGrade.Local, local.grade);
            local.ReduceOrRemoveLane(game);
            Assert.IsTrue(local.IsSuspended);
            Assert.AreEqual(0, local.runningPerDay);

            game.Money += 100000000;
            game.DevelopVehicle("試験リニア", 400, PowerEnum.LinearMotor, CarGaugeEnum.Regular, SeatEnum.Rotatable, CarTiltEnum.None);
            var maglev = game.CreateComposition("試験リニア", [new KeyValuePair<Car, int>(game.vehicles.Single(car => car.Name == "試験リニア"), 8)]);
            var section = Section(game, "東京", "横浜");
            section.Construct(400, RailTypeEnum.LinearMotor, null, null, 2, TaihisenEnum.Every20km, game);
            section.ApplyServiceSetting(section.PreviewServiceSetting(maglev, 2, game), game);
            game.NextWeek();
            Assert.AreEqual(RailTypeEnum.LinearMotor, section.Type);
            Assert.IsTrue(section.incomeLastWeek > 0);
        }

        [TestMethod]
        public void MeijiStartsWithTokyoYokohamaAndCanExpandAndResume()
        {
            // 原作の1880年モードに倣い、1区間の開業・初期資金1000億円・人口×1で始める（#187）。
            var basePopulation = Load().stations.ToDictionary(station => station.Name, station => station.Population);
            var game = Start(Meiji);
            Assert.AreEqual((1872, 1872, 1912), (game.Year, game.BasicYear, game.MYear));
            Assert.AreEqual(1000000L, game.Money);
            foreach (var station in game.stations)
                Assert.AreEqual(basePopulation[station.Name], station.Population, station.Name);
            var opened = Section(game, "東京", "横浜");
            Assert.AreEqual(opened, game.lines.Single(line => line.IsExist));
            var train = game.compositions.Single();
            Assert.AreEqual(PowerEnum.Steam, train.Power);
            Assert.AreEqual((45, 1, RailGaugeEnum.Narrow, false, 4), (opened.bestSpeed, opened.LaneNum, opened.gauge, opened.IsElectrified, opened.runningPerDay));
            Assert.AreSame(train, opened.useComposition);
            Assert.AreEqual((4, 5L), (train.HeldUnits, game.GetCompositionOwnedUnits(train)));
            Assert.AreEqual(LineGoalTargetEnum.MostImportant, game.SelectedMode.goalLineMake);
            CollectionAssert.AreEquivalent(new Dictionary<PowerEnum, int> { [PowerEnum.Steam] = 100 }, game.SelectedMode.goalTechDevelop);
            Assert.IsNull(game.SelectedMode.goalMoney);

            // 練習（ADR 0099）は、この開始状態の総武本線と唯一の初期編成を使う。
            var branch = Section(game, "千葉", "東京");
            Assert.IsFalse(branch.IsExist);
            branch.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            branch.ApplyServiceSetting(branch.PreviewServiceSetting(train, 2, game), game);
            game.NextWeek();
            Assert.IsTrue(branch.incomeLastWeek > 0);
            Assert.IsTrue(opened.incomeLastWeek > 0);

            var restored = GameInfo.RestoreSaveSnapshot(game.CaptureSaveSnapshot());
            Assert.AreEqual((1872, 1872, 1, 2, 1912), (restored.BasicYear, restored.Year, restored.Month, restored.Week, restored.MYear));
            Assert.AreEqual(2, restored.lines.Single(line => line.Name == "総武本線").runningPerDay);
            Assert.AreEqual(4, Section(restored, "東京", "横浜").runningPerDay);
            Assert.AreEqual(LineGoalTargetEnum.MostImportant, restored.SelectedMode.goalLineMake);
            Assert.AreEqual(100, restored.SelectedMode.goalTechDevelop[PowerEnum.Steam]);
        }

        [TestMethod]
        public void MeijiPracticeHasNoGoals()
        {
            // Web版の練習（LocalGameFiles.StartJapanPracticeAsync）と同じく、明治モードの目標を解除して開始する。
            var game = Load();
            var mode = game.Modes.Single(mode => mode.Name == Meiji);
            mode.ClearGoals();
            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(mode);
            Assert.AreEqual((null, null, (LineGoalTargetEnum?)null, 0, null, 0),
                (game.SelectedMode.goalLineMake, game.SelectedMode.goalLineManage, game.SelectedMode.goalLineBestSpeed.Item1,
                    game.SelectedMode.goalLineBestSpeed.Item2, game.SelectedMode.goalMoney, game.SelectedMode.goalTechDevelop.Count));

            game.Money += 100000000;
            game.genkaiJoki = 100;
            foreach (var line in BackboneLines(game).Where(line => !line.IsExist))
                line.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            Assert.IsFalse(game.NextWeek().OfType<GoalsAchievedEvent>().Any());
        }

        [TestMethod]
        public void MeijiPracticePurchaseStepIgnoresUnitsReturnedFromTokyoYokohama()
        {
            // 練習の編成は開業済みの東京～横浜でも使われる。その区間を休止して戻った編成では購入段階を通らない（#187）。
            var game = Start(Meiji);
            var train = game.compositions.Single();
            var branch = Section(game, "千葉", "東京");
            var opened = Section(game, "東京", "横浜");
            var progress = new PracticeProgress(game, branch, train);
            branch.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            Assert.IsTrue(progress.ConfirmStep());

            int held = train.HeldUnits;
            Assert.IsTrue(opened.CanReduceOrRemoveLane());
            opened.ReduceOrRemoveLane(game);
            Assert.IsTrue(opened.IsSuspended);
            Assert.AreEqual(held + 1, train.HeldUnits);
            Assert.IsFalse(progress.ConfirmStep());

            train.Purchase(game, 1);
            Assert.IsTrue(progress.ConfirmStep());
            Assert.AreEqual(2, progress.Step);
        }

        [TestMethod]
        public void MeijiGoalNeedsWholeBackboneAndSteamSpeedAndUnmetTargetStillExpires()
        {
            var reached = Start(Meiji);
            var last = Section(reached, "小倉", "博多");
            reached.Money += 100000000;
            foreach (var line in BackboneLines(reached).Where(line => line != last && !line.IsExist))
                line.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, reached);
            // 蒸気100 km/hだけでは、全通していないため達成しない。
            reached.genkaiJoki = 100;
            Assert.IsFalse(reached.NextWeek().OfType<GoalsAchievedEvent>().Any());
            // 全通だけでは、蒸気が100 km/hに届いていないため達成しない。
            reached.genkaiJoki = 95;
            last.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, reached);
            Assert.IsFalse(reached.NextWeek().OfType<GoalsAchievedEvent>().Any());
            reached.genkaiJoki = 100;
            Assert.IsTrue(reached.NextWeek().OfType<GoalsAchievedEvent>().Any());
            Assert.AreEqual(1872 + 420, reached.MYear);
            Assert.AreEqual(1872, GameInfo.RestoreSaveSnapshot(reached.CaptureSaveSnapshot()).BasicYear);

            var expired = Start(Meiji);
            expired.Year = 1912;
            expired.Month = 12;
            expired.Week = 4;
            var error = Assert.ThrowsException<GameOverException>(() => expired.NextWeek());
            Assert.AreEqual(new GameOverFailure(GameOverReason.DeadlineExceeded, 1913, 1912), error.Failure);
        }

        [TestMethod]
        public void GaugeReconstructionSuspendsIncompatibleDirectAndThroughOperations()
        {
            var game = Start(Postwar);
            var line = Section(game, "小倉", "博多");
            var through = game.diagrams.Single(item => item.Name == "九州連絡");
            var diesel = game.compositions.Single(item => item.Name == "地方気動車");
            game.Money += 100000000;
            through.ApplyServiceSetting(through.PreviewServiceSetting(diesel, 2, game), game);
            var direct = line.useComposition;
            int directHeld = direct.HeldUnits + line.useCompositionNum;
            int throughHeld = diesel.HeldUnits + through.useCompositionNum;
            var unaffected = Section(game, "東京", "横浜");
            var unaffectedState = (unaffected.useComposition, unaffected.runningPerDay, unaffected.useCompositionNum);

            var impact = line.ConstructWithServiceSuspensions(210, RailTypeEnum.Iron, true, RailGaugeEnum.Regular, 2, TaihisenEnum.Every20km, game);

            Assert.IsTrue(impact.DirectSuspended);
            CollectionAssert.AreEqual(new[] { "九州連絡" }, impact.SuspendedThroughNames.ToArray());
            Assert.AreEqual((null, 0, 0), (line.useComposition, line.runningPerDay, line.useCompositionNum));
            Assert.AreEqual((null, 0, 0), (through.useComposition, through.runningPerDay, through.useCompositionNum));
            Assert.AreEqual(directHeld, direct.HeldUnits);
            Assert.AreEqual(throughHeld, diesel.HeldUnits);
            Assert.AreEqual(unaffectedState, (unaffected.useComposition, unaffected.runningPerDay, unaffected.useCompositionNum));
            Assert.AreEqual(0, line.CalcHyokaSpeed());
            line.CalcAndReflectIncome(game);
            Assert.AreEqual(0, line.incomeLastWeek);
            game.NextWeek();
            Assert.AreEqual(0, line.CalcHyokaSpeed());
        }

        [TestMethod]
        public void AutomaticPlanContinuesAfterBackboneSectionChangesGauge()
        {
            var game = Start(Postwar);
            var fast = DevelopFastTrain(game, 210);
            Assert.IsTrue(game.PreviewAutomaticServicePlan().Assignments.Length > 0);
            var line = Section(game, "東京", "横浜");
            line.Construct(210, RailTypeEnum.Iron, true, RailGaugeEnum.Regular, 2, TaihisenEnum.Every20km, game);
            long money = game.Money;

            var quote = game.PreviewAutomaticServicePlan();

            Assert.AreEqual(money, game.Money);
            Assert.AreEqual(0, line.runningPerDay);
            Assert.IsTrue(quote.SkippedThroughServices.Any(item => item.TargetName == "太平洋連絡急行"
                && item.Reason == ServiceSettingRejectionReason.NoCompatibleComposition));
            Assert.AreSame(fast, quote.Assignments.Single(item => item.Change.Line == line).Change.Composition);
            game.ApplyServicePlan(quote);
            Assert.AreSame(fast, line.useComposition);
        }

        [TestMethod]
        public void RestoreClearsOldIncompatibleAssignmentsAndReturnsThroughStockOnlyOnce()
        {
            var game = Start(Postwar);
            var line = Section(game, "小倉", "博多");
            var through = game.diagrams.Single(item => item.Name == "九州連絡");
            var diesel = game.compositions.Single(item => item.Name == "地方気動車");
            through.ApplyServiceSetting(through.PreviewServiceSetting(diesel, 2, game), game);
            var direct = line.useComposition;
            var changed = through.route.Take(2).Append(line).Distinct().ToArray();
            int directHeldAfterReturn = direct.HeldUnits + changed.Where(section => section.useComposition == direct)
                .Sum(section => section.useCompositionNum);
            int throughHeldAfterReturn = diesel.HeldUnits + through.useCompositionNum
                + changed.Where(section => section.useComposition == diesel).Sum(section => section.useCompositionNum);
            var saved = game.CaptureSaveSnapshot();
            // 旧版で軌間を変更し、直接運行と二つの改築区間を通る系統の狭軌編成が残った状態。
            foreach (var section in changed)
            {
                int index = game.lines.IndexOf(section);
                saved.Lines[index] = saved.Lines[index] with { Gauge = RailGaugeEnum.Regular };
            }

            var restored = GameInfo.RestoreSaveSnapshot(saved);
            var restoredLine = Section(restored, "小倉", "博多");
            var restoredThrough = restored.diagrams.Single(item => item.Name == through.Name);
            Assert.AreEqual((null, 0, 0), (restoredLine.useComposition, restoredLine.runningPerDay, restoredLine.useCompositionNum));
            Assert.AreEqual((null, 0, 0), (restoredThrough.useComposition, restoredThrough.runningPerDay, restoredThrough.useCompositionNum));
            Assert.AreEqual(directHeldAfterReturn, restored.compositions.Single(item => item.Name == line.useComposition.Name).HeldUnits);
            Assert.AreEqual(throughHeldAfterReturn, restored.compositions.Single(item => item.Name == diesel.Name).HeldUnits);
            Assert.AreEqual(game.Money, restored.Money);

            int lineIndex = game.lines.IndexOf(line);
            int throughIndex = game.diagrams.IndexOf(through);
            saved.Lines[lineIndex] = saved.Lines[lineIndex] with { AssignedUnits = int.MaxValue };
            saved.Diagrams[throughIndex] = saved.Diagrams[throughIndex] with { Composition = saved.Lines[lineIndex].Composition };
            Assert.ThrowsException<ArgumentException>(() => GameInfo.RestoreSaveSnapshot(saved));
        }

        private static GameInfo Load() =>
            ScenerioLoadUtil.LoadFile(Path.Combine(AppContext.BaseDirectory, "japan"),
                map => Assert.IsTrue(File.Exists(map)));

        private static GameInfo Start(string modeName)
        {
            var game = Load();
            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single(mode => mode.Name == modeName));
            return game;
        }

        private static Composition DevelopFastTrain(GameInfo game, int speed)
        {
            game.Money += 100000000;
            game.DevelopVehicle("試験高速電車", speed, PowerEnum.Electricity, CarGaugeEnum.Regular, SeatEnum.Rotatable, CarTiltEnum.None);
            return game.CreateComposition("試験高速電車", [new KeyValuePair<Car, int>(game.vehicles.Single(car => car.Name == "試験高速電車"), 12)]);
        }

        // 最重要幹線を標準軌・電化・複線で作り直し、高速電車を1日2本走らせる。
        private static void RebuildBackbone(GameInfo game, Composition fast, int speed, Line? except = null)
        {
            game.Money += 100000000;
            foreach (var line in BackboneLines(game).Where(line => line != except && (line.gauge != RailGaugeEnum.Regular || line.bestSpeed < speed)))
            {
                line.Construct(speed, RailTypeEnum.Iron, true, RailGaugeEnum.Regular, 2, TaihisenEnum.Every20km, game);
                line.ApplyServiceSetting(line.PreviewServiceSetting(fast, 2, game), game);
            }
        }

        private static IEnumerable<Line> BackboneLines(GameInfo game)
        {
            foreach (var stops in Backbone.Select(route => route.Split(' ')))
                for (int i = 1; i < stops.Length; i++)
                    yield return Section(game, stops[i - 1], stops[i]);
        }

        private static Line Section(GameInfo game, string a, string b) =>
            game.lines.Single(line => (line.Start.Name, line.End.Name) == (a, b) || (line.Start.Name, line.End.Name) == (b, a));

        private static void AssertConnections(GameInfo game, string stationName, params string[] expected)
        {
            var station = game.stations.Single(item => item.Name == stationName);
            var connections = game.lines.Where(line => line.Start == station || line.End == station);
            CollectionAssert.AreEquivalent(expected, connections.Select(line =>
                (line.Start == station ? line.End : line.Start).Name).ToArray());
        }

        private static void AssertConnectedNetwork(GameInfo game)
        {
            var first = game.stations.First();
            var reached = new HashSet<Station> { first };
            var pending = new Queue<Station>();
            pending.Enqueue(first);
            while (pending.TryDequeue(out var current))
            {
                foreach (var edge in game.lines.Where(line => line.Start == current || line.End == current))
                {
                    var neighbor = edge.Start == current ? edge.End : edge.Start;
                    if (reached.Add(neighbor)) pending.Enqueue(neighbor);
                }
            }
            CollectionAssert.AreEquivalent(game.stations.ToArray(), reached.ToArray());
        }

        private static void AssertRoute(Station start, Station end, IEnumerable<Line> route)
        {
            var current = start;
            foreach (var edge in route)
            {
                Assert.IsTrue(edge.Start == current || edge.End == current);
                current = edge.Start == current ? edge.End : edge.Start;
            }
            Assert.AreSame(end, current);
        }
    }
}
