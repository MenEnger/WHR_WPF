namespace whr_wpf.Model
{
    // 配列内の参照は、それぞれの配列での位置を使用する。
    public sealed record GameSaveSnapshot(
        SaveScenario Scenario, SavePlay Play, SaveTechnology Technology, SaveMode Mode,
        SaveWarPeriod[] WarPeriods, SaveStation[] Stations, SaveCar[] Vehicles,
        SaveComposition[] Compositions, SaveLine[] Lines, SaveDiagram[] Diagrams, SaveLongway[] Longways);

    public sealed record SaveScenario(
        int ScenarioVersion, int BasicYear, SeasonEnum Season, int SteamYear, KamotsuEnum FreightTrend,
        int FarePerKm, int Rpm, int LineMakeCost, int TechCost, int UpperPopulation, int MaxPopulation,
        int Maps, InfoPosiEnum InfoPosition, int SubsidyStart, int SubsidyEnd, int SubsidyAmount)
    {
        public InfoPosiEnum[] MapInfoPositions { get; init; } = [];
    }

    public sealed record SavePlay(
        DifficultyLevelEnum? Difficulty, int Year, int Month, int Week, int Deadline, int PopulationBase,
        long Money, int Income, int Outlay, int? WarPeriod, int? LastSeenLine, int? LastSeenDiagram,
        GameRandomState Random);

    public sealed record SaveTechnology(
        int Steam, int Electric, int Diesel, int Linear, int Capacity,
        SpecialTechnology[] Developed, SaveWeeklyInvestment Weekly, SaveInvestmentTotal Progress, SaveInvestmentTotal Paid);

    public sealed record SaveWeeklyInvestment(
        InvestmentAmountEnum Steam, InvestmentAmountEnum Electric, InvestmentAmountEnum Diesel,
        InvestmentAmountLinearEnum Linear, InvestmentAmountEnum NewPlan);

    public sealed record SaveInvestmentTotal(long Steam, long Electric, long Diesel, long Linear, long NewPlan);

    public sealed record SaveMode(
        string Name, string Message, int StartYear, long StartMoney, int OriginalDeadline,
        LineGoalTargetEnum? BuildGoal, SaveEngineGoal[] EngineGoals,
        LineGoalTargetEnum? SpeedGoalTarget, int SpeedGoal, LineGoalTargetEnum? ProfitGoal, long? MoneyGoal);

    public sealed record SaveEngineGoal(PowerEnum Power, int Speed);
    public sealed record SaveWarPeriod(int StartYear, int EndYear, int FreightIndex);
    public sealed record SaveStation(string Name, StationSize Size, int X, int Y, int Population, int Freight)
    {
        public int MapNumber { get; init; }
    }
    public sealed record SaveCar(
        string Name, int Speed, RailTypeEnum Type, CarGaugeEnum Gauge, PowerEnum Power,
        SeatEnum Seat, CarTiltEnum Tilt, int Price);

    public sealed record SaveComposition(
        string Name, int Speed, RailTypeEnum Type, CarGaugeEnum? Gauge, PowerEnum Power, CarTiltEnum Tilt,
        int HeldUnits, SaveInitialComposition Initial, SaveVehicleQuantity[] Vehicles);

    public sealed record SaveInitialComposition(int CarCount, int Price, SeatEnum Seat);
    public sealed record SaveVehicleQuantity(int Vehicle, int Quantity);

    public sealed record SaveLine(
        string Name, int Start, int End, int Distance, LineGrade Grade, LinePropertyType PropertyType,
        bool IsExist, bool IsSuspended, RailTypeEnum Type, RailGaugeEnum Gauge, bool? IsElectrified,
        int BestSpeed, int SpeedUpgradeCount, int LaneCount, TaihisenEnum PassingLoop,
        int? Composition, int AssignedUnits, int DailyTrips, DiagramType Diagram,
        int RetentionRate, int LastWeekPassengers, int LastWeekFreight, bool IsOverCapacity,
        long LastWeekIncome, long LastWeekOutlay, long TotalBalance);

    public sealed record SaveDiagram(
        string Name, int Start, int End, int[] Route, int? Composition, int AssignedUnits, int DailyTrips);

    public sealed record SaveLongway(int Start, int End, int[] Route, bool CarriesFreight);
}
