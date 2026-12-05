using System;
using System.Collections.Generic;
using System.Linq;

namespace whr_wpf.Model
{
    public partial class GameInfo
    {
        /// <summary>保存用の値から、開始済みの独立したゲームを組み立てる。</summary>
        public static GameInfo RestoreSaveSnapshot(GameSaveSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            var scenario = snapshot.Scenario ?? throw new ArgumentException("シナリオ設定がありません。", nameof(snapshot));
            var play = snapshot.Play ?? throw new ArgumentException("プレイ状態がありません。", nameof(snapshot));
            if (play.Month is < 1 or > 12 || play.Week is < 1 or > 4)
                throw new ArgumentException("保存された月または週が無効です。", nameof(snapshot));
            if (scenario.MapInfoPositions == null
                || (scenario.MapInfoPositions.Length != 0 && scenario.MapInfoPositions.Length != scenario.Maps))
                throw new ArgumentException("保存されたマップの表示位置が無効です。", nameof(snapshot));

            var game = new GameInfo
            {
                ScenerioVersion = scenario.ScenarioVersion,
                BasicYear = scenario.BasicYear,
                Season = scenario.Season,
                SteamYear = scenario.SteamYear,
                Kamotu = scenario.FreightTrend,
                FarePerKm = scenario.FarePerKm,
                Rpm = scenario.Rpm,
                LineMakeCost = scenario.LineMakeCost,
                TechCost = scenario.TechCost,
                UpperPopulation = scenario.UpperPopulation,
                MaxPopulation = scenario.MaxPopulation,
                Maps = scenario.Maps,
                InfoPosi = scenario.InfoPosition,
                MapInfoPositions = scenario.MapInfoPositions.ToArray(),
                HojoStartYear = scenario.SubsidyStart,
                HojoEndYear = scenario.SubsidyEnd,
                HojoAmount = scenario.SubsidyAmount,
                Difficulty = play.Difficulty,
                Year = play.Year,
                Month = play.Month,
                Week = play.Week,
                MYear = play.Deadline,
                Ap = play.PopulationBase,
                money = play.Money,
                income = play.Income,
                outlay = play.Outlay,
            };
            game.RestoreRandomState(play.Random);
            game.ApplySaveTechnology(snapshot.Technology);
            game.RestoreSaveGraph(snapshot);

            var savedMode = snapshot.Mode ?? throw new ArgumentException("選択したモードがありません。", nameof(snapshot));
            var mode = new Mode
            {
                Name = savedMode.Name,
                Message = savedMode.Message,
                Year = savedMode.StartYear,
                Money = savedMode.StartMoney,
                MYear = savedMode.OriginalDeadline,
                goalLineMake = savedMode.BuildGoal,
                goalTechDevelop = SaveEntries(savedMode.EngineGoals).ToDictionary(goal => goal.Power, goal => goal.Speed),
                goalLineBestSpeed = (savedMode.SpeedGoalTarget, savedMode.SpeedGoal),
                goalLineManage = savedMode.ProfitGoal,
                goalMoney = savedMode.MoneyGoal,
            };
            // 開始時の初期化は再実行せず、復元した状態を開始済みとして公開する。
            game.Modes.Add(mode);
            game._selectedMode = mode;
            game.HasStarted = true;
            return game;
        }

        private void RestoreSaveGraph(GameSaveSnapshot snapshot)
        {
            var restoredWars = SaveEntries(snapshot.WarPeriods).Select(war => new WarMode
            {
                StartYear = war.StartYear, EndYear = war.EndYear, kamotsuIndex = war.FreightIndex,
            }).ToArray();
            warModeList = restoredWars.ToList();
            modss = OptionalSaveReference(restoredWars, snapshot.Play.WarPeriod);

            var restoredStations = SaveEntries(snapshot.Stations).Select(station =>
            {
                if (station.MapNumber < 0 || station.MapNumber > Math.Max(1, Maps))
                    throw new ArgumentException("保存された駅のマップ番号が無効です。", nameof(snapshot));
                return new Station
                {
                    Name = station.Name, Size = station.Size, X = station.X, Y = station.Y,
                    Population = station.Population, KamotsuKibo = station.Freight, MapNumber = station.MapNumber,
                };
            }).ToArray();
            stations.AddRange(restoredStations);
            var restoredVehicles = SaveEntries(snapshot.Vehicles).Select(car => new Car
            {
                Name = car.Name, bestSpeed = car.Speed, type = car.Type, gauge = car.Gauge,
                power = car.Power, seat = car.Seat, carTilt = car.Tilt, money = car.Price,
            }).ToArray();
            vehicles.AddRange(restoredVehicles);
            var restoredCompositions = SaveEntries(snapshot.Compositions)
                .Select(composition => RestoreSaveComposition(composition, restoredVehicles)).ToArray();
            compositions.AddRange(restoredCompositions);

            var restoredLines = SaveEntries(snapshot.Lines).Select(line => new Line
            {
                Name = line.Name,
                Start = SaveReference(restoredStations, line.Start),
                End = SaveReference(restoredStations, line.End),
                Distance = line.Distance,
                grade = line.Grade,
                propertyType = line.PropertyType,
                IsExist = line.IsExist,
                IsSuspended = line.IsSuspended,
                Type = line.Type,
                gauge = line.Gauge,
                IsElectrified = line.IsElectrified,
                bestSpeed = line.BestSpeed,
                bestSpeedUpKaisu = line.SpeedUpgradeCount,
                LaneNum = line.LaneCount,
                taihisen = line.PassingLoop,
                useComposition = OptionalSaveReference(restoredCompositions, line.Composition),
                useCompositionNum = line.AssignedUnits,
                runningPerDay = line.DailyTrips,
                diagram = line.Diagram,
                retentionRate = line.RetentionRate,
                passengersLastWeek = line.LastWeekPassengers,
                kamotsuNumLastWeek = line.LastWeekFreight,
                isOverCapacity = line.IsOverCapacity,
                incomeLastWeek = line.LastWeekIncome,
                outlayLastWeek = line.LastWeekOutlay,
                totalBalance = line.TotalBalance,
            }).ToArray();
            lines.AddRange(restoredLines);
            foreach (var line in restoredLines)
            {
                ValidateSavedService(line.Name, line.useComposition, line.useCompositionNum, line.runningPerDay,
                    line.IsExist && !line.IsSuspended);
                line.Start.BelongingLines.Add(line);
                line.End.BelongingLines.Add(line);
            }

            var restoredDiagrams = SaveEntries(snapshot.Diagrams).Select(diagram => new KeitoDiagram
            {
                Name = diagram.Name,
                start = SaveReference(restoredStations, diagram.Start),
                end = SaveReference(restoredStations, diagram.End),
                route = SaveRoute(restoredLines, diagram.Route),
                useComposition = OptionalSaveReference(restoredCompositions, diagram.Composition),
                useCompositionNum = diagram.AssignedUnits,
                runningPerDay = diagram.DailyTrips,
            }).ToArray();
            diagrams.AddRange(restoredDiagrams);
            foreach (var diagram in restoredDiagrams)
            {
                ValidateSavedService(diagram.Name, diagram.useComposition, diagram.useCompositionNum, diagram.runningPerDay,
                    diagram.route.Count > 0 && diagram.route.All(line => line.IsExist && !line.IsSuspended));
                foreach (var line in diagram.route) line.belongingKeitoDiagrams.Add(diagram);
            }

            // 復元時に設備不適合の編成を返却する前に、全割当てを含む保有上限を検査する。
            try { ValidateCompositionStock(restoredCompositions); }
            catch (InvalidOperationException error) { throw new ArgumentException(error.Message, nameof(snapshot), error); }

            // 旧版で改築後に残った不適合な割当ては、全経路を復元してから編成を返却する。
            try
            {
                foreach (var line in restoredLines.Where(line => line.IsExist))
                    line.SuspendIncompatibleSavedTrackServices();
            }
            catch (InvalidOperationException error)
            {
                throw new ArgumentException("保存された編成の割当てを復元できません。", nameof(snapshot), error);
            }

            longwayList = SaveEntries(snapshot.Longways).Select(longway => new Longway
            {
                start = SaveReference(restoredStations, longway.Start),
                end = SaveReference(restoredStations, longway.End),
                route = SaveRoute(restoredLines, longway.Route),
                isKamotuOperated = longway.CarriesFreight,
            }).ToList();
            lastSeenLine = OptionalSaveReference(restoredLines, snapshot.Play.LastSeenLine);
            lastSeenKeito = OptionalSaveReference(restoredDiagrams, snapshot.Play.LastSeenDiagram);
        }

        private static void ValidateSavedService(string name, IComposition composition, int units, int trips, bool canRun)
        {
            if (units < 0 || trips < 0 || (units > 0 || trips > 0) && (!canRun || composition is null))
                throw new ArgumentException($"保存された運行「{name}」の編成数または本数が無効です。");
        }

        private static List<Line> SaveRoute(Line[] lines, int[] route)
        {
            ArgumentNullException.ThrowIfNull(route);
            return route.Select(id => SaveReference(lines, id)).ToList();
        }

        private static T[] SaveEntries<T>(T[] entries) where T : class
        {
            ArgumentNullException.ThrowIfNull(entries);
            if (entries.Any(entry => entry == null)) throw new ArgumentException("保存データに空の項目があります。");
            return entries;
        }

        private static T SaveReference<T>(T[] items, int index)
        {
            if ((uint)index >= (uint)items.Length)
                throw new ArgumentException("保存データの参照番号が範囲外です。");
            return items[index];
        }

        private static T OptionalSaveReference<T>(T[] items, int? index) where T : class
            => index.HasValue ? SaveReference(items, index.Value) : null;

        private static IComposition RestoreSaveComposition(SaveComposition saved, Car[] cars)
        {
            IComposition composition;
            if (saved.Initial != null && saved.Vehicles == null)
            {
                composition = new DefautltComposition
                {
                    CarCount = saved.Initial.CarCount, Price = saved.Initial.Price, seat = saved.Initial.Seat,
                };
            }
            else if (saved.Initial == null && saved.Vehicles != null)
            {
                composition = new Composition
                {
                    Vehicles = SaveEntries(saved.Vehicles).ToDictionary(item => SaveReference(cars, item.Vehicle), item => item.Quantity),
                };
            }
            else
            {
                throw new ArgumentException("保存された編成の種類が無効です。");
            }

            composition.Name = saved.Name;
            composition.BestSpeed = saved.Speed;
            composition.Type = saved.Type;
            composition.Gauge = saved.Gauge;
            composition.Power = saved.Power;
            composition.Tilt = saved.Tilt;
            composition.Release(saved.HeldUnits);
            return composition;
        }

        private void ApplySaveTechnology(SaveTechnology saved)
        {
            ArgumentNullException.ThrowIfNull(saved);
            ArgumentNullException.ThrowIfNull(saved.Developed);
            ArgumentNullException.ThrowIfNull(saved.Weekly);
            if (saved.Developed.Any(technology => !Enum.IsDefined(technology)))
                throw new ArgumentException("保存された技術の種類が無効です。");
            var developed = saved.Developed.ToHashSet();
            genkaiJoki = saved.Steam;
            genkaiDenki = saved.Electric;
            genkaiKidosha = saved.Diesel;
            genkaiLinear = saved.Linear;
            genkaikyoyo = saved.Capacity;
            isDevelopedBlockingSignal = developed.Contains(SpecialTechnology.BlockingSignal);
            isDevelopedConvertibleCross = developed.Contains(SpecialTechnology.ConvertibleCross);
            isDevelopedAutoGate = developed.Contains(SpecialTechnology.AutoGate);
            isDevelopedCarTiltPendulum = developed.Contains(SpecialTechnology.CarTiltPendulum);
            isDevelopedRichCross = developed.Contains(SpecialTechnology.RichCross);
            isDevelopedRetructableLong = developed.Contains(SpecialTechnology.RetructableLong);
            isDevelopedDualSeat = developed.Contains(SpecialTechnology.DualSeat);
            isDevelopedMachineTilt = developed.Contains(SpecialTechnology.MachineTilt);
            isDevelopedFreeGauge = developed.Contains(SpecialTechnology.FreeGauge);
            isDevelopedDynamicSignal = developed.Contains(SpecialTechnology.DynamicSignal);
            weeklyInvestment = new InvestmentAmount
            {
                steam = saved.Weekly.Steam, electricMotor = saved.Weekly.Electric, diesel = saved.Weekly.Diesel,
                linearMotor = saved.Weekly.Linear, newPlan = saved.Weekly.NewPlan,
            };
            AccumulatedInvest = RestoreInvestmentAmounts(saved.Progress);
            paidTechnologyInvestment = RestoreInvestmentAmounts(saved.Paid);
        }

        private static InvestmentAmountAccumulated RestoreInvestmentAmounts(SaveInvestmentTotal saved)
        {
            ArgumentNullException.ThrowIfNull(saved);
            return new InvestmentAmountAccumulated
            {
                steam = saved.Steam, electricMotor = saved.Electric, diesel = saved.Diesel, linearMotor = saved.Linear, newPlan = saved.NewPlan,
            };
        }
    }
}
