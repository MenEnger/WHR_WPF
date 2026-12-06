using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using whr_wpf.Util;

namespace whr_wpf.Model
{
	/// <summary>
	/// 路線
	/// </summary>
	[Serializable()]
	public class Line : INotifyPropertyChanged
	{
		public const int MaxSpeedLinear = 990;
		public const int MaxSpeedRegularGauge = 360;
		public const int MaxSpeedNarrowGauge = 300;
		public const int MinSpeedOfLine = 40;

		/// <summary>
		/// 路線名
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// 敷設済みか
		/// </summary>
		public bool IsExist { get; set; }

		/// <summary>
		/// 設備を保持したまま運行を休止しているか。
		/// </summary>
		public bool IsSuspended { get; internal set; }

		/// <summary>
		/// 路線のタイプ
		/// </summary>
		public RailTypeEnum Type { get; set; }

		/// <summary>
		/// 軌間幅
		/// </summary>
		public RailGaugeEnum gauge;

		/// <summary>
		/// 電化路線か
		/// </summary>
		public bool? IsElectrified { get; set; }

		/// <summary>
		/// 最高速度 lbs
		/// </summary>
		public int bestSpeed;

		/// <summary>
		/// 最高速度改造回数
		/// </summary>
		public int bestSpeedUpKaisu;

		/// <summary>
		/// 路線数 las　1=単線　2=複線　4～=複々線～
		/// </summary>
		public int LaneNum
		{
			get => laneNum; set
			{
				laneNum = value;
				OnPropertyChanged();
			}
		}
		private int laneNum;

		/// <summary>
		/// 待避線
		/// </summary>
		public TaihisenEnum taihisen = TaihisenEnum.Every20km;

		/// <summary>
		/// 投入編成
		/// </summary>
		public IComposition useComposition;

		/// <summary>
		/// 投入編成数
		/// </summary>
		public int useCompositionNum;

		/// <summary>
		/// 一日あたり運行本数 lcr
		/// </summary>
		public int runningPerDay;

		/// <summary>
		/// ダイア
		/// </summary>
		public DiagramType diagram = DiagramType.LimittedExpressPrior;

		/// <summary>
		/// 定着率 lwe
		/// </summary>
		public int retentionRate = GameConstants.RetentionRateDefault;  //デフォ10000

		/// <summary>
		/// 先週の乗車数 lus
		/// </summary>
		public int passengersLastWeek;

		/// <summary>
		/// 総合収支
		/// </summary>
		public long totalBalance;

		/// <summary>
		/// 先週のその路線の収入状況
		/// </summary>
		public long incomeLastWeek;

		/// <summary>
		/// 先週のその路線の支出
		/// </summary>
		public long outlayLastWeek;

		/// <summary>
		/// 先週の貨物の本数 lkr
		/// </summary>
		public int kamotsuNumLastWeek;

		/// <summary>
		/// 輸送量限界を超えたか
		/// </summary>
		public bool isOverCapacity;

		/// <summary>
		/// 始点
		/// </summary>
		public Station Start { get; set; }

		/// <summary>
		/// 終点
		/// </summary>
		public Station End { get; set; }

		/// <summary>
		/// 路線の位置づけ
		/// </summary>
		public LineGrade grade;

		/// <summary>
		/// 路線属性タイプ
		/// </summary>
		public LinePropertyType propertyType;

		/// <summary>
		/// 路線が属している運行系統
		/// </summary>
		public List<KeitoDiagram> belongingKeitoDiagrams = new List<KeitoDiagram>();

		/// <summary>
		/// 距離 キロ
		/// </summary>
		public int Distance
		{
			get => distance;
			set => distance = ValidateDistance(value);
		}
		private int distance;

		public static int ValidateDistance(int value)
			=> value is >= 1 and <= 65535 ? value : throw new ArgumentException("距離は1~65535km");

		protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
		{
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
		}
		public event PropertyChangedEventHandler PropertyChanged;

		/// <summary>
		/// 合計本数 hoc
		/// </summary>
		/// <param name="isIncludeKamotu">貨物を含むか</param>
		/// <returns>合計本数</returns>
		public int TotalNumberTrips(bool isIncludeKamotu)
		{
			//ダイヤ
			int diaCount = TripsOfBelongingDiagrams;

			if (isIncludeKamotu)
			{
				return diaCount + kamotsuNumLastWeek + runningPerDay;
			}
			else
			{
				return diaCount + runningPerDay;
			}
		}

		/// <summary>
		/// この路線が属する系統の日毎運行本数
		/// </summary>
		public int TripsOfBelongingDiagrams => belongingKeitoDiagrams.Select(keitoDia => keitoDia.runningPerDay).Sum();

		/// <summary>
		/// 路線の現在の限界本数 hons
		/// </summary>
		/// <param name="genkaiKyoyo">追加する許容路線本数</param>
		/// <returns></returns>
		public int GenkaiHonsuuUnderCurrent(int genkaiKyoyo) => IsExist ? CalcGenkaiHonsuu(this.diagram, genkaiKyoyo) : 0;

		/// <summary>
		/// 指定ダイアグラムでの路線の限界本数
		/// </summary>
		/// <param name="diagram"></param>
		/// <param name="genkaiKyoyo"></param>
		/// <returns></returns>
		public int CalcGenkaiHonsuu(DiagramType diagram, int genkaiKyoyo)
			=> CalcGenkaiHonsuu(diagram, genkaiKyoyo, LaneNum, taihisen);

		private int CalcGenkaiHonsuu(DiagramType diagram, int genkaiKyoyo, int laneCount, TaihisenEnum passingLoops)
		{
			int honsu = 0;
			bool isOddLanes = laneCount % 2 == 1;
			int lanePairsNum = laneCount / 2;

			if (isOddLanes) honsu += 10;

			switch (diagram)
			{
				case DiagramType.None:
					honsu = 0;
					break;
				case DiagramType.Regular:
					honsu += lanePairsNum * 100 + (int)passingLoops * 10 + genkaiKyoyo * laneCount * 2;
					break;
				case DiagramType.LimittedExpressPrior:
					honsu += lanePairsNum * 80 + (int)passingLoops * 10 + genkaiKyoyo * laneCount - 10;
					break;
				case DiagramType.OverCrowded:
					honsu += lanePairsNum * 120 + (int)passingLoops * 15 + genkaiKyoyo * laneCount * 2;
					break;
				case DiagramType.Parallel:
					honsu += lanePairsNum * 310 + genkaiKyoyo * laneCount * 2;
					if (isOddLanes)
					{
						honsu += (int)passingLoops * 20;
					}
					break;
				default:
					throw new InvalidOperationException("ダイヤ算出式が存在しません");
			}
			if (Type == RailTypeEnum.LinearMotor)
			{
				honsu = honsu * 5 / 4;
			}
			return honsu;
		}

		/// <summary>
		/// 乗車率
		/// </summary>
		/// <returns></returns>
		public int Josharitsu => IsExist
			? ToOccupancyPercentage(CalcJosharitsuByCapacity(CalcServiceCapacity(useComposition, runningPerDay))) : 0;

		/// <summary>
		/// 日間最大乗車数
		/// </summary>
		public int PassengerCapacityPerDay => LogicUtil.CalcMaximumCapacity(useComposition, runningPerDay);

		/// <summary>
		/// 建設コスト計算
		/// </summary>
		/// <param name="bestSpeed"></param>
		/// <param name="laneSu"></param>
		/// <param name="railType"></param>
		/// <param name="railGauge"></param>
		/// <param name="isElectrified"></param>
		/// <param name="taihisen"></param>
		/// <param name="gameInfo"></param>
		/// <returns></returns>
		public long CalcConstructCost(
			int bestSpeed, int laneSu,
			RailTypeEnum railType, RailGaugeEnum? railGauge, bool? isElectrified,
			TaihisenEnum taihisen,
			GameInfo gameInfo)
		{
			if (laneSu == 0) { return 0; }
			return LogicUtil.CalcLineConstructionCost(bestSpeed, laneSu, this.Distance, railType, railGauge, isElectrified, taihisen, this.propertyType, gameInfo);
		}

		/// <summary>
		/// 路線に関する資金の消費
		/// </summary>
		/// <param name="gameInfo"></param>
		/// <param name="cost"></param>
		private void SpendMoney(GameInfo gameInfo, long cost)
		{
			gameInfo.SpendMoney(cost);
			totalBalance -= cost;
		}

		/// <summary>
		/// 投入していた編成の解放
		/// </summary>
		private void ReleaseComposition()
		{
			if (useComposition == null)
			{
				return;
			}
			useComposition.Release(useCompositionNum);
			useComposition = null;
			useCompositionNum = 0;
			runningPerDay = 0;
		}

		/// <summary>
		/// 直接運行と通過系統の返却数を、設備や資金を変更する前に検査する。
		/// </summary>
		private KeitoDiagram[] PrepareDiagramReset()
		{
			var through = belongingKeitoDiagrams.Distinct().ToArray();
			CheckTrackServiceReturns(useComposition is not null, through);
			return through;
		}

		/// <summary>
		/// 与えられたパラメータで路線建造可能か
		/// </summary>
		/// <param name="bestSpeed"></param>
		/// <param name="railType"></param>
		/// <param name="isElectrified"></param>
		/// <param name="railGauge"></param>
		/// <param name="laneSu"></param>
		/// <returns></returns>
		public bool CanConstruct(int bestSpeed, RailTypeEnum railType, bool? isElectrified, RailGaugeEnum? railGauge, int laneSu)
		{
			if (laneSu < 1) { return false; }

			if (railType == RailTypeEnum.LinearMotor)
			{
				return MinSpeedOfLine <= bestSpeed && bestSpeed <= MaxSpeedLinear;
			}
			else if (railType == RailTypeEnum.Iron)
			{
				if (!isElectrified.HasValue) { return false; }

				if (railGauge == RailGaugeEnum.Narrow && MinSpeedOfLine <= bestSpeed && bestSpeed <= MaxSpeedNarrowGauge) { return true; }
				else if (railGauge == RailGaugeEnum.Regular && MinSpeedOfLine <= bestSpeed && bestSpeed <= MaxSpeedRegularGauge) { return true; }
				return false;
			}

			return false;
		}

		/// <summary>
		/// 路線建造
		/// </summary>
		/// <param name="bestSpeed"></param>
		/// <param name="railType"></param>
		/// <param name="isElectrified"></param>
		/// <param name="railGauge"></param>
		/// <param name="laneSu"></param>
		/// <param name="taihisenEnum"></param>
		public void Construct(int bestSpeed, RailTypeEnum railType, bool? isElectrified, RailGaugeEnum? railGauge, int laneSu, TaihisenEnum taihisenEnum, GameInfo gameInfo)
			=> ConstructWithServiceSuspensions(bestSpeed, railType, isElectrified, railGauge, laneSu, taihisenEnum, gameInfo);

		/// <summary>工事を行い、設備との不一致で運休した運行を返す。</summary>
		public LineConstructionServiceImpact ConstructWithServiceSuspensions(int bestSpeed, RailTypeEnum railType, bool? isElectrified,
			RailGaugeEnum? railGauge, int laneSu, TaihisenEnum taihisenEnum, GameInfo gameInfo)
		{
			if (!CanConstruct(bestSpeed, railType, isElectrified, railGauge, laneSu))
			{
				throw new LineConstructionRejectedException(new(Name, bestSpeed, railType, isElectrified, railGauge, laneSu));
			}

			var nextGauge = railGauge ?? RailGaugeEnum.Narrow;
			long cost = CalcConstructCost(bestSpeed, laneSu, railType, railGauge, isElectrified, taihisenEnum, gameInfo);
			var (direct, through) = FindIncompatibleTrackServices(railType, nextGauge, isElectrified);
			CheckTrackServiceReturns(direct, through);
			var impact = new LineConstructionServiceImpact(direct, through.Select(service => service.Name).ToImmutableArray());
			gameInfo.SpendMoney(cost);
			SuspendTrackServices(direct, through);

			if (IsSuspended)
				retentionRate = Math.Max(retentionRate, GameConstants.RetentionRateDefault);
			this.IsExist = true;
			this.IsSuspended = false;
			this.bestSpeed = bestSpeed;
			this.bestSpeedUpKaisu = 0;
			this.Type = railType;
			this.IsElectrified = isElectrified;
			this.gauge = nextGauge;
			this.taihisen = taihisenEnum;
			this.totalBalance -= cost;
			this.LaneNum = laneSu;

			OnPropertyChanged("");
			return impact;
		}

		internal void SuspendIncompatibleSavedTrackServices()
		{
			var (direct, through) = FindIncompatibleTrackServices(Type, gauge, IsElectrified);
			CheckTrackServiceReturns(direct, through);
			SuspendTrackServices(direct, through);
		}

		private (bool Direct, KeitoDiagram[] Through) FindIncompatibleTrackServices(RailTypeEnum type, RailGaugeEnum railGauge, bool? electrified)
		{
			bool IsIncompatible(IComposition composition) =>
				composition is not null && TrackCompatibilityFailure(composition, type, railGauge, electrified) is not null;
			return (IsIncompatible(useComposition), belongingKeitoDiagrams.Distinct()
				.Where(service => IsIncompatible(service.useComposition)).ToArray());
		}

		private void CheckTrackServiceReturns(bool direct, KeitoDiagram[] through)
		{
			var returns = through.Where(service => service.useComposition is not null)
				.Select(service => (service.useComposition, service.useCompositionNum));
			if (direct) returns = returns.Prepend((useComposition, useCompositionNum));
			var totals = new Dictionary<IComposition, long>(ReferenceEqualityComparer.Instance);
			foreach (var (composition, units) in returns)
			{
				if (units < 0) throw new InvalidOperationException("投入編成数が有効範囲を超えています。");
				totals[composition] = totals.GetValueOrDefault(composition) + units;
			}
			foreach (var (composition, units) in totals)
				ServiceStockAvailability.AfterReturn(composition, units);
		}

		private void SuspendTrackServices(bool direct, KeitoDiagram[] through)
		{
			if (direct) ReleaseComposition();
			foreach (var service in through) service.DiagramReset();
		}

		/// <summary>
		/// スピードアップ可能か
		/// </summary>
		/// <returns></returns>
		public bool CanSpeedUp()
		{
			if (!IsExist) { return false; }
			if (bestSpeedUpKaisu == 5) { return false; }
			if (bestSpeed >= MaxSpeedLinear) { return false; }
			if (Type == RailTypeEnum.Iron)
			{
				if (bestSpeed >= MaxSpeedRegularGauge) { return false; }
				if (gauge == RailGaugeEnum.Narrow && bestSpeed >= MaxSpeedNarrowGauge) { return false; }
			}
			return true;
		}

		/// <summary>
		/// スピードアップ増分の取得
		/// </summary>
		/// <returns>スピードアップ増分</returns>
		private int GetSpeedUpIncrement()
		{
			return bestSpeed < 200 ? 10 : 20;
		}

		/// <summary>
		/// スピードアップ後の路線最高速度
		/// </summary>
		/// <returns></returns>
		public int GetSpeedUppedBestSpeed()
		{
			return bestSpeed + GetSpeedUpIncrement();
		}

		/// <summary>
		/// スピードアップ費用の取得
		/// </summary>
		/// <param name="gameInfo">ゲーム情報</param>
		/// <returns>スピードアップ費用</returns>
		public long CalcSpeedUpCost(GameInfo gameInfo)
			=> CalcSpeedUpCost(gameInfo, GetSpeedUppedBestSpeed());

		private long CalcSpeedUpCost(GameInfo gameInfo, int targetSpeed)
			=> LogicUtil.CalcLineConstructionCost(targetSpeed / 5 - 40, LaneNum, Distance, Type, gauge,
				IsElectrified, taihisen, propertyType, gameInfo);

		/// <summary>
		/// 路線スピードアップ
		/// </summary>
		/// <param name="gameInfo">ゲーム情報</param>
		public void SpeedUp(GameInfo gameInfo)
		{
			if (!CanSpeedUp())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.SpeedUpUnavailable, Name, IsExist)
				{
					BestSpeed = bestSpeed,
					ImprovementCount = bestSpeedUpKaisu,
					Type = Type,
					Gauge = gauge,
				});
			}

			//お金チェックと消費
			long cost = CalcSpeedUpCost(gameInfo);
			gameInfo.SpendMoney(cost);
			ApplyPaidSpeedUpgrade(GetSpeedUppedBestSpeed(), cost);
		}

		internal LineSpeedUpgrade PreviewKeitoSpeedUpgrade(GameInfo gameInfo)
		{
			if (!CanSpeedUp() || bestSpeedUpKaisu >= 5) return null;
			int limit = Type != RailTypeEnum.Iron ? MaxSpeedLinear
				: gauge == RailGaugeEnum.Narrow ? MaxSpeedNarrowGauge : MaxSpeedRegularGauge;
			int target = Math.Min(limit, GetSpeedUppedBestSpeed());
			return new LineSpeedUpgrade(this, bestSpeed, target, bestSpeedUpKaisu, CalcSpeedUpCost(gameInfo, target));
		}

		internal void ApplyPaidSpeedUpgrade(int targetSpeed, long cost)
		{
			totalBalance -= cost;
			bestSpeedUpKaisu++;
			bestSpeed = targetSpeed;
		}

		/// <summary>
		/// 非電化可能か
		/// </summary>
		/// <returns></returns>
		public bool CanUnElectrify()
		{
			if (!IsExist) { return false; }
			if (IsElectrified == true && Type == RailTypeEnum.Iron)
			{
				return true;
			}
			return false;
		}

		/// <summary>
		/// 非電化工事
		/// </summary>
		/// <param name="gameInfo"></param>
		public void UnElectrify(GameInfo gameInfo)
		{
			if (!CanUnElectrify())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.UnElectrifyUnavailable, Name, IsExist)
				{
					Type = Type,
					IsElectrified = IsElectrified,
				});
			}
			var through = PrepareDiagramReset();
			IsElectrified = false;
			SuspendTrackServices(true, through);
		}

		/// <summary>
		/// 電化可能か
		/// </summary>
		/// <returns></returns>
		public bool CanElectrify()
		{
			if (!IsExist) { return false; }
			if (IsElectrified == false && Type == RailTypeEnum.Iron)
			{
				return true;
			}
			return false;
		}

		/// <summary>
		/// 電化コスト計算
		/// </summary>
		/// <param name="gameInfo"></param>
		/// <returns></returns>
		public long CalcElectrifyCost(GameInfo gameInfo)
		{
			return CalcConstructCost(bestSpeed,
									LaneNum,
									Type,
									gauge,
									IsElectrified,
									taihisen,
									gameInfo) * 2 / 3;
		}

		/// <summary>
		/// 電化
		/// </summary>
		/// <param name="gameInfo"></param>
		public void Electrify(GameInfo gameInfo)
		{
			if (!CanElectrify())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.ElectrifyUnavailable, Name, IsExist)
				{
					Type = Type,
					IsElectrified = IsElectrified,
				});
			}

			long cost = CalcElectrifyCost(gameInfo);
			var through = PrepareDiagramReset();
			SpendMoney(gameInfo, cost);

			IsElectrified = true;
			SuspendTrackServices(true, through);
		}

		/// <summary>
		/// 狭軌に変更可能か
		/// </summary>
		/// <returns></returns>
		public bool CanNarrowGauge()
		{
			if (!IsExist) { return false; }
			if (Type == RailTypeEnum.Iron && gauge == RailGaugeEnum.Regular)
			{
				return true;
			}
			return false;
		}

		/// <summary>
		/// 軌道縮小コスト計算
		/// </summary>
		/// <param name="gameInfo"></param>
		/// <returns></returns>
		public long CalcNarrowGaugeCost(GameInfo gameInfo)
		{
			return CalcConstructCost(bestSpeed,
									LaneNum,
									Type,
									gauge,
									IsElectrified,
									taihisen,
									gameInfo) / 10;
		}

		/// <summary>
		/// 軌道縮小
		/// </summary>
		/// <param name="gameInfo"></param>
		public void NarrowGauge(GameInfo gameInfo)
		{
			if (!CanNarrowGauge())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.NarrowGaugeUnavailable, Name, IsExist)
				{
					Type = Type,
					Gauge = gauge,
				});
			}

			long cost = CalcNarrowGaugeCost(gameInfo);
			var through = PrepareDiagramReset();
			SpendMoney(gameInfo, cost);

			gauge = RailGaugeEnum.Narrow;
			SuspendTrackServices(true, through);
		}

		/// <summary>
		/// 標準軌に変更可能か
		/// </summary>
		/// <returns></returns>
		public bool CanExpanseGauge()
		{
			if (!IsExist) { return false; }
			if (Type == RailTypeEnum.Iron && gauge == RailGaugeEnum.Narrow)
			{
				return true;
			}
			return false;
		}

		/// <summary>
		/// 標準軌に変更するコストを計算
		/// </summary>
		/// <param name="gameInfo"></param>
		/// <returns></returns>
		public long CalcExpanseGaugeCost(GameInfo gameInfo)
		{
			return CalcConstructCost(bestSpeed,
									LaneNum,
									Type,
									gauge,
									IsElectrified,
									taihisen,
									gameInfo) / 3;
		}

		/// <summary>
		/// 標準軌に変更
		/// </summary>
		/// <param name="gameInfo"></param>
		public void ExpanseGauge(GameInfo gameInfo)
		{
			if (!CanExpanseGauge())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.ExpanseGaugeUnavailable, Name, IsExist)
				{
					Type = Type,
					Gauge = gauge,
				});
			}

			long cost = CalcExpanseGaugeCost(gameInfo);
			var through = PrepareDiagramReset();
			SpendMoney(gameInfo, cost);

			gauge = RailGaugeEnum.Regular;
			SuspendTrackServices(true, through);
		}

		/// <summary>
		/// 路線増設可能か
		/// </summary>
		/// <returns></returns>
		public bool CanAddLane()
		{
			if (!IsExist) { return false; }
			return true;
		}

		/// <summary>
		/// 路線増設コスト計算
		/// </summary>
		/// <param name="gameInfo"></param>
		/// <returns></returns>
		public long CalcAddLaneCost(GameInfo gameInfo)
		{

			return CalcConstructCost(bestSpeed,
									AddedLaneNum(),
									Type,
									gauge,
									IsElectrified,
									TaihisenEnum.None,
									gameInfo);
		}

		/// <summary>
		/// 増設レーン数
		/// </summary>
		/// <returns></returns>
		private int AddedLaneNum()
		{
			if (LaneNum == 1) { return 1; }
			else if (LaneNum > 1) { return 2; }

			throw new InvalidOperationException("レーン数が異常です");
		}

		public int GetLaneCountAfterAddition() => LaneNum + AddedLaneNum();

		/// <summary>減線後の線数。単線を休止するときは設備を保持する。</summary>
		public int GetLaneCountAfterReduction() => LaneNum switch
		{
			<= 1 => LaneNum,
			2 => 1,
			_ => LaneNum - 2
		};

		/// <summary>
		/// 路線増設
		/// </summary>
		/// <param name="gameInfo"></param>
		public void AddLane(GameInfo gameInfo)
		{
			if (!CanAddLane())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.AddLaneUnavailable, Name, IsExist));
			}

			long cost = CalcAddLaneCost(gameInfo);
			SpendMoney(gameInfo, cost);

			LaneNum = GetLaneCountAfterAddition();
			taihisen = TaihisenEnum.None;
			if (LaneNum >= 4)
			{
				diagram = DiagramType.Parallel;
			}
			else
			{
				diagram = DiagramType.LimittedExpressPrior;
			}
		}

		/// <summary>
		/// 路線削減・休止が可能か
		/// </summary>
		/// <returns></returns>
		public bool CanReduceOrRemoveLane()
		{
			return IsExist;
		}

		/// <summary>
		/// 削減か休止か
		/// </summary>
		/// <returns>true:削減  false:休止</returns>
		public bool IsReduceOrRemoveLane()
		{
			return LaneNum > 1;
		}

		/// <summary>
		/// 路線削減・休止
		/// </summary>
		/// <param name="gameInfo"></param>
		public void ReduceOrRemoveLane(GameInfo gameInfo)
		{
			if (!CanReduceOrRemoveLane())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.ReduceUnavailable, Name, IsExist));
			}

			var through = PrepareDiagramReset();
			SuspendTrackServices(true, through);
			if (IsReduceOrRemoveLane())
			{
				//削減
				LaneNum = GetLaneCountAfterReduction();
			}
			else
			{
				// 単線は設備を残して休止する。再建には従来の建設費を適用する。
				IsExist = false;
				IsSuspended = true;
			}
		}

		/// <summary>
		/// 待避線を変更できるか
		/// </summary>
		/// <returns></returns>
		public bool CanTaihiChange()
		{
			if (!IsExist) { return false; }
			return LaneNum < 4;
		}

		/// <summary>
		/// 待避線変更コスト計算
		/// </summary>
		/// <param name="taihisen">変更後の待避線間隔</param>
		/// <param name="gameInfo">ゲーム情報</param>
		/// <returns></returns>
		public long CalcTaihisenChangeCost(TaihisenEnum taihisen, GameInfo gameInfo)
		{
			var cost = CalcConstructCost(bestSpeed,
									LaneNum,
									Type,
									gauge,
									IsElectrified,
									taihisen,
									gameInfo) * 11 / 10
									-
									CalcConstructCost(bestSpeed,
									LaneNum,
									Type,
									gauge,
									IsElectrified,
									this.taihisen,
									gameInfo);
			return cost < 0 ? 0 : cost;
		}

		/// <summary>
		/// 待避線間隔を変更
		/// </summary>
		public void ChangeTaihi(TaihisenEnum taihisen, GameInfo gameInfo)
		{
			if (!CanTaihiChange())
			{
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.TaihiUnavailable, Name, IsExist)
				{
					LaneCount = LaneNum,
				});
			}

			var cost = CalcTaihisenChangeCost(taihisen, gameInfo);
			SpendMoney(gameInfo, cost);

			this.taihisen = taihisen;
		}

		public LineCapacityUpgrade PreviewCapacityUpgrade(GameInfo gameInfo)
			=> IsExist ? PreviewCapacityUpgrade(gameInfo, TripsOfBelongingDiagrams + kamotsuNumLastWeek) : null;

		internal LineCapacityUpgrade PreviewCapacityUpgrade(GameInfo gameInfo, int occupiedTrips)
		{
			if (!IsExist || LaneNum < 1) return null;

			int before = Math.Max(0, RemainingEquipmentSlots(gameInfo.genkaikyoyo, LaneNum, taihisen, occupiedTrips));
			const TaihisenEnum closerLoops = TaihisenEnum.Every5km;
			if (taihisen < TaihisenEnum.Every20km && CanTaihiChange())
			{
				int after = Math.Max(0, RemainingEquipmentSlots(gameInfo.genkaikyoyo, LaneNum, closerLoops, occupiedTrips));
				if (after > before)
					return new(LineCapacityUpgradeKind.PassingLoops, LaneNum, closerLoops,
						CalcTaihisenChangeCost(closerLoops, gameInfo), before, after);
			}

			int added = LaneNum + AddedLaneNum();
			int afterAdding = Math.Max(0, RemainingEquipmentSlots(gameInfo.genkaikyoyo, added, TaihisenEnum.None, occupiedTrips));
			return afterAdding > before
				? new(LineCapacityUpgradeKind.AdditionalTracks, added, TaihisenEnum.None, CalcAddLaneCost(gameInfo), before, afterAdding)
				: null;
		}

		public int GetDirectServiceLimit(GameInfo gameInfo)
			=> IsExist ? Math.Max(0, RemainingEquipmentSlots(gameInfo.genkaikyoyo, TripsOfBelongingDiagrams + kamotsuNumLastWeek)) : 0;

		internal int RemainingEquipmentSlots(int capacityBonus, int occupiedTrips)
			=> RemainingEquipmentSlots(capacityBonus, LaneNum, taihisen, occupiedTrips);

		private int RemainingEquipmentSlots(int capacityBonus, int lanes, TaihisenEnum loops, int occupiedTrips)
		{
			int Limit(DiagramType kind) => CalcGenkaiHonsuu(kind, capacityBonus, lanes, loops);
			int maximum = Math.Max(Math.Max(Limit(DiagramType.Regular), Limit(DiagramType.LimittedExpressPrior)),
				Math.Max(Limit(DiagramType.OverCrowded), Limit(DiagramType.Parallel)));
			return maximum - occupiedTrips;
		}

		public void IncreaseCapacity(GameInfo gameInfo, LineCapacityUpgrade expected)
		{
			if (expected == null || expected != PreviewCapacityUpgrade(gameInfo))
				throw new LineEquipmentRejectedException(new(LineEquipmentRejectionReason.CapacityUpgradeUnavailable, Name, IsExist));

			ApplyCapacityUpgrade(gameInfo, expected);
		}

		internal void ApplyCapacityUpgrade(GameInfo gameInfo, LineCapacityUpgrade expected)
		{
			if (expected.Kind == LineCapacityUpgradeKind.PassingLoops) ChangeTaihi(expected.PassingLoops, gameInfo);
			else AddLane(gameInfo);
		}

		/// <summary>
		/// 路線が編成を設定可能な状態か
		/// </summary>
		/// <returns></returns>
		public bool CanCompositionSetting() => IsExist;

		/// <summary>
		/// 路線が編成を受け入れ可能か検証
		/// </summary>
		public void ValidateCompositionAcceptable(IComposition composition, GameInfo gameInfo)
		{
			ArgumentNullException.ThrowIfNull(composition);
			if (TrackCompatibilityFailure(composition, Type, gauge, IsElectrified) is { } failure)
				throw new CompositionNotAppliedException(failure);

			if (Type == RailTypeEnum.Iron && composition.Power == PowerEnum.Steam && !gameInfo.IsSteamAvailable())
				throw new CompositionNotAppliedException(new(CompositionCompatibilityReason.SteamExpired, Name)
				{
					Year = gameInfo.Year,
					SteamEndYear = gameInfo.SteamYear,
				});
		}

		private CompositionCompatibilityFailure TrackCompatibilityFailure(IComposition composition, RailTypeEnum type,
			RailGaugeEnum railGauge, bool? electrified)
		{
			if (type is not (RailTypeEnum.Iron or RailTypeEnum.LinearMotor))
				throw new InvalidOperationException("未定義の軌道タイプです。検査を追加してください");
			var compositionType = composition.Type;
			if (type == RailTypeEnum.LinearMotor)
				return compositionType == RailTypeEnum.LinearMotor ? null
					: new(CompositionCompatibilityReason.RequiresLinearVehicle, Name)
					{
						LineType = type,
						CompositionType = compositionType,
					};
			if (compositionType == RailTypeEnum.LinearMotor)
				return new(CompositionCompatibilityReason.RequiresLinearTrack, Name)
				{
					LineType = type,
					CompositionType = compositionType,
				};
			if (composition.Gauge == CarGaugeEnum.Narrow && railGauge == RailGaugeEnum.Regular
				|| composition.Gauge == CarGaugeEnum.Regular && railGauge == RailGaugeEnum.Narrow)
				return new(CompositionCompatibilityReason.GaugeMismatch, Name)
				{
					LineGauge = railGauge,
					CompositionGauge = railGauge == RailGaugeEnum.Regular ? CarGaugeEnum.Narrow : CarGaugeEnum.Regular,
				};
			if (composition.IsElectrified && !(bool)electrified)
				return new(CompositionCompatibilityReason.RequiresElectrification, Name)
				{
					LineElectrified = false,
					CompositionElectrified = true,
				};
			return null;
		}

		/// <summary>
		/// 不足している編成数を計算
		/// </summary>
		/// <param name="newComposition"></param>
		/// <param name="runningPerDay"></param>
		/// <param name="newDiagramType"></param>
		/// <returns></returns>
		public int CalcMissingCompositions(IComposition newComposition, int runningPerDay, DiagramType newDiagramType)
		{
			int required = CalcUseCompositionNum(newComposition, runningPerDay, newDiagramType);
			return ServiceStockAvailability.For(required, newComposition, useComposition, useCompositionNum).Missing;
		}

		/// <summary>
		/// 路線に編成を設定
		/// </summary>
		/// <param name="newComposition">設定する編成</param>
		/// <param name="runningPerDay">日間運行本数</param>
		/// <param name="gameInfo">ゲーム情報</param>
		public void SettingComposition(IComposition newComposition, int runningPerDay, DiagramType newDiagramType, GameInfo gameInfo)
		{
			var (required, stock) = CalculateServiceSetting(newComposition, runningPerDay, newDiagramType, gameInfo);
			if (stock.Missing > 0)
			{
				throw new ServiceSettingRejectedException(new(ServiceSettingTarget.Direct,
					ServiceSettingRejectionReason.StockUnavailable, Name, runningPerDay)
				{
					RequiredUnits = required,
					AvailableUnits = stock.Available,
					CalculatedMissingUnits = stock.Missing,
				});
			}
			ValidateServiceStockReturn(newComposition);
			ApplyServiceSetting(newComposition, runningPerDay, newDiagramType, required);
		}

		public ServiceSettingQuote PreviewServiceSetting(IComposition composition, int runningPerDay, GameInfo gameInfo)
		{
			ArgumentNullException.ThrowIfNull(gameInfo);
			return CreateServiceSettingQuote(composition, runningPerDay, gameInfo, out _);
		}

		public void ApplyServiceSetting(ServiceSettingQuote quote, GameInfo gameInfo)
		{
			ArgumentNullException.ThrowIfNull(quote);
			quote.ValidateTarget(this, gameInfo);
			var current = CreateServiceSettingQuote(quote.Composition, quote.RunningPerDay, gameInfo, out var diagram);
			quote.ValidateTerms(current);
			if (current.MissingUnits > 0)
				current.Composition.Purchase(gameInfo, current.MissingUnits);
			ApplyServiceSetting(current.Composition, current.RunningPerDay, diagram, current.RequiredUnits);
		}

		private ServiceSettingQuote CreateServiceSettingQuote(IComposition composition, int runningPerDay,
			GameInfo gameInfo, out DiagramType suitableDiagram)
		{
			suitableDiagram = JudgeSuitableDiagram(runningPerDay, gameInfo.genkaikyoyo);
			var (required, stock) = CalculateServiceSetting(composition, runningPerDay, suitableDiagram, gameInfo, requireSuitableDiagram: true);
			ValidateServiceStockReturn(composition);
			gameInfo.CheckCompositionPurchase(composition, stock.Missing);
			return new(this, gameInfo, composition, runningPerDay, required, stock.Missing, suitableDiagram);
		}

		private (int Required, ServiceStockAvailability Stock) CalculateServiceSetting(IComposition newComposition,
			int runningPerDay, DiagramType newDiagramType, GameInfo gameInfo, bool requireSuitableDiagram = false)
		{
			if (runningPerDay < 0) { throw new ArgumentOutOfRangeException(nameof(runningPerDay), "運行本数は0以上で指定してください"); }
			if (gameInfo is null)
			{
				throw new ArgumentNullException(nameof(gameInfo));
			}

			if (newComposition is null)
			{
				throw new ArgumentNullException(nameof(newComposition));
			}

			//先に編成が設定できるかチェック　そうしないと編成確保時に不整合が起きる
			if (!CanCompositionSetting())
			{
				throw new ServiceSettingRejectedException(new(ServiceSettingTarget.Direct,
					ServiceSettingRejectionReason.Unavailable, Name, runningPerDay));
			}
			if (requireSuitableDiagram && newDiagramType == DiagramType.None)
				throw new ServiceSettingRejectedException(new(ServiceSettingTarget.Direct,
					ServiceSettingRejectionReason.FrequencyExceeded, Name, runningPerDay));
			ValidateCompositionAcceptable(newComposition, gameInfo);

			int required = CalcUseCompositionNum(newComposition, runningPerDay, newDiagramType);
			if (newDiagramType != diagram)
				gameInfo.CheckUneditedAllocations(new Dictionary<Line, DiagramType> { [this] = newDiagramType },
					line => ReferenceEquals(line, this), _ => false);
			return (required, ServiceStockAvailability.For(required, newComposition, useComposition, useCompositionNum));
		}

		private void ValidateServiceStockReturn(IComposition newComposition)
		{
			if (useComposition != null && !ReferenceEquals(useComposition, newComposition))
				ServiceStockAvailability.AfterReturn(useComposition, useCompositionNum);
		}

		private void ApplyServiceSetting(IComposition newComposition, int runningPerDay, DiagramType newDiagramType, int required)
		{
			int newUseCompositionNum = newDiagramType == DiagramType.None ? 0 : required;
			//既存の編成を解放→新を確保して設定
			ReleaseComposition();
			newComposition.Use(newUseCompositionNum);
			this.runningPerDay = runningPerDay;
			useCompositionNum = newUseCompositionNum;
			useComposition = newComposition;
			diagram = newDiagramType;
		}

		/// <summary>
		/// 所要時間
		/// </summary>
		/// <param name="composition">計算に用いる編成</param>
		/// <param name="diagramType">ダイアグラム型</param>
		/// <returns>何分掛かるか</returns>
		public int CalcRequiredMinutes(IComposition composition, DiagramType diagramType)
		{
			int ave = CalcAverageSpeed(composition, diagramType);
			if (ave == 0) { return int.MaxValue; }
			int minutes = Distance * 60 / ave;
			return minutes != 0 ? minutes : 1;
		}


		/// <summary>
		/// 所要時間(既存ダイヤグラムで計算)
		/// </summary>
		/// <param name="composition">編成</param>
		/// <returns>何分掛かるか</returns>
		public int CalcRequiredMinutes(IComposition composition) => CalcRequiredMinutes(composition, diagram);

		/// <summary>
		/// 所要時間(既存編成、既存ダイヤグラムで計算)
		/// </summary>
		/// <returns>何分掛かるか</returns>
		public int CalcRequiredMinutes() => CalcRequiredMinutes(useComposition, diagram);

		/// <summary>
		/// 平均速度
		/// </summary>
		/// <param name="composition">計算に用いる編成</param>
		/// <param name="diagramType">ダイアグラム型</param>
		/// <returns>平均速度 km/h</returns>
		public int CalcAverageSpeed(IComposition composition, DiagramType diagramType)
		{
			int bestSpeed = CalcBestSpeed(composition);
			if (LaneNum >= 4) { return bestSpeed * 9 / 10; }
			return diagramType switch
			{
				DiagramType.Regular => bestSpeed * 3 / 4,
				DiagramType.LimittedExpressPrior => bestSpeed * 9 / 10,
				DiagramType.OverCrowded => bestSpeed * 2 / 3,
				DiagramType.Parallel => bestSpeed / 2,
				DiagramType.None => throw new ArgumentException("ダイヤなしでは平均速度を算出できません"),
				_ => throw new InvalidOperationException("平均速度を取得できないケースです"),
			};
		}

		/// <summary>
		/// 最大速度
		/// </summary>
		/// <param name="composition">編成</param>
		/// <returns>最大速度</returns>
		public int CalcBestSpeed(IComposition composition)
		{
			if (composition is null)
			{
				return 0;
			}
			//路線のほうが速いなら編成側が上限になる
			if (bestSpeed >= composition.BestSpeed) { return composition.BestSpeed; }

			//編成＞路線のとき、編成を振り子で高速化した範囲を超えない限りで編成側が速い
			switch (composition.Tilt)
			{
				case CarTiltEnum.Pendulum:
				case CarTiltEnum.SimpleMecha:
					return Math.Min(bestSpeed * 6 / 5, composition.BestSpeed);
				case CarTiltEnum.HighMecha:
					return Math.Min(bestSpeed * 4 / 3, composition.BestSpeed);
				case CarTiltEnum.None:
					return bestSpeed;
				default:
					throw new InvalidOperationException("最大速度を取得できないケースです");
			}
		}

		/// <summary>
		/// 投入編成数を算出
		/// </summary>
		/// <param name="composition"></param>
		/// <param name="runningPerDay"></param>
		/// <param name="diagramType">見積もりに使うダイアグラム型</param>
		/// <returns></returns>
		public int CalcUseCompositionNum(IComposition composition, int runningPerDay, DiagramType diagramType)
		{
			return (int)MathF.Ceiling((float)runningPerDay * CalcRequiredMinutes(composition, diagramType) / 540);
		}

		/// <summary>
		/// 路線の運行本数を変更したときの乗車率を予測
		/// </summary>
		/// <returns></returns>
		public int PredicateJosharitsu(IComposition composition, int runningPerDay)
		{
			if (!IsExist) { return 0; }
			return ToOccupancyPercentage(CalcJosharitsuByCapacity(CalcServiceCapacity(composition, runningPerDay)));
		}

		internal int PredictThroughOccupancy(KeitoDiagram through, IComposition composition, int frequency) => IsExist
			? ToOccupancyPercentage(CalcJosharitsuByCapacity(CalcServiceCapacity(useComposition, runningPerDay, through, composition, frequency))) : 0;

		private long CalcServiceCapacity(IComposition composition, int frequency, KeitoDiagram predictionTarget = null,
			IComposition predictionComposition = null, int predictionFrequency = 0) => checked(
			LogicUtil.CalcMaximumCapacityLong(composition, frequency) + belongingKeitoDiagrams.Sum(keito =>
				ReferenceEquals(keito, predictionTarget)
					? LogicUtil.CalcMaximumCapacityLong(predictionComposition, predictionFrequency)
					: LogicUtil.CalcMaximumCapacityLong(keito.useComposition, keito.runningPerDay)));

		private static int ToOccupancyPercentage(long occupancy) => (int)Math.Clamp(occupancy, int.MinValue, int.MaxValue);

		/// <summary>
		/// 系統ダイアグラムと路線ダイアのキャパシティから乗車率を計算
		/// </summary>
		/// <param name="capacity">乗車可能数</param>
		/// <returns></returns>
		private long CalcJosharitsuByCapacity(long capacity)
			=> capacity == 0 ? 0 : LogicUtil.CalcOccupancyNumerator(passengersLastWeek) / capacity;

		/// <summary>
		/// 適したダイアグラムを判定
		/// </summary>
		/// <param name="runningPerDay"></param>
		/// <param name="genkaiKyoyo"></param>
		/// <returns></returns>
		public DiagramType JudgeSuitableDiagram(int runningPerDay, int genkaiKyoyo)
		{
			//特急→普通→過密→並行とキャパの少ない順に見ていって、運行できるようになったらそのダイヤに決定

			DiagramType diagram = DiagramType.LimittedExpressPrior;
			if (CalcExcessCapacity(diagram, runningPerDay, true, genkaiKyoyo) >= 0) { return diagram; }

			diagram = DiagramType.Regular;
			if (CalcExcessCapacity(diagram, runningPerDay, true, genkaiKyoyo) >= 0) { return diagram; }

			diagram = DiagramType.OverCrowded;
			if (CalcExcessCapacity(diagram, runningPerDay, true, genkaiKyoyo) >= 0) { return diagram; }

			diagram = DiagramType.Parallel;
			if (CalcExcessCapacity(diagram, runningPerDay, true, genkaiKyoyo) >= 0) { return diagram; }

			//適切なダイヤなし
			return DiagramType.None;
		}

		/// <summary>
		/// 指定されたダイアで路線の余剰本数計算
		/// </summary>
		/// <param name="diagram">ダイアグラムタイプ</param>
		/// <param name="runningPerDay">日毎運行本数</param>
		/// <param name="isIncludeKamotsu">貨物を含めるか</param>
		/// <param name="genkaiKyoyo">追加する許容路線本数</param>
		/// <returns></returns>
		private int CalcExcessCapacity(DiagramType diagram, int runningPerDay, bool isIncludeKamotsu, int genkaiKyoyo)
		{
			int genkai = CalcGenkaiHonsuu(diagram, genkaiKyoyo);

			int total = runningPerDay + TripsOfBelongingDiagrams + (isIncludeKamotsu ? kamotsuNumLastWeek : 0);

			return genkai - total;
		}

		/// <summary>
		/// 現在の余剰本数 hno
		/// </summary>
		/// <param name="IsIncludeKamotsu"></param>
		/// <param name="genkaiKyoyo"></param>
		/// <returns></returns>
		public int CalcExcessCapacity(bool IsIncludeKamotsu, int genkaiKyoyo) =>
			CalcExcessCapacity(diagram, runningPerDay, IsIncludeKamotsu, genkaiKyoyo);

		/// <summary>
		/// 指定された系統を除く路線の余剰本数計算(路線ダイアグラム指定)
		/// </summary>
		/// <param name="keito">系統ダイヤの合計走行本数から除く系統ダイヤ</param>
		/// <param name="isIncludeKamotsu">貨物を含めるか</param>
		/// <param name="genkaiKyoyo">追加する許容路線本数</param>
		/// <returns></returns>
		public int CalcExcessCapacityWithoutSpecifiedKeito(KeitoDiagram keito, bool isIncludeKamotsu, int genkaiKyoyo)
			=> CalcExcessCapacityWithoutSpecifiedKeito(keito, isIncludeKamotsu, genkaiKyoyo, diagram);

		internal int CalcExcessCapacityWithoutSpecifiedKeito(KeitoDiagram keito, bool isIncludeKamotsu, int genkaiKyoyo,
			DiagramType candidateDiagram)
		{
			int genkai = CalcGenkaiHonsuu(candidateDiagram, genkaiKyoyo);

			int total = runningPerDay + (TripsOfBelongingDiagrams - keito.runningPerDay) + (isIncludeKamotsu ? kamotsuNumLastWeek : 0);

			return genkai - total;
		}

		/// <summary>
		/// 路線の平均所要時間を算出 sta
		/// </summary>
		/// <returns></returns>
		public int CalcAverageRequireMinutes()
		{
			int hyokaSpeed = CalcHyokaSpeed();
			if (hyokaSpeed == 0) { return 0; }
			hyokaSpeed = Distance * 60 / hyokaSpeed;
			return hyokaSpeed == 0 ? 1 : hyokaSpeed;
		}

		/// <summary>
		/// 評価速度を算出 ssp
		/// </summary>
		/// <returns></returns>
		public int CalcHyokaSpeed()
		{
			// 投入編成のある路線運行・系統運行の平均。本数による重み付けはしない。
			var components = EvaluationSpeedComponents();
			return components.Count == 0 ? 0 : (int)(components.Sum(component => (long)component.Speed) / components.Count);
		}

		/// <summary>
		/// 評価速度（hyoka）の計算に入る運行ごとの平均速度。直接便、区間を通る直通系統の順に並べる。
		/// 未営業かダイヤ設定なしなら空。
		/// </summary>
		public IReadOnlyList<EvaluationSpeedComponent> EvaluationSpeedComponents()
		{
			var components = new List<EvaluationSpeedComponent>();
			if (!IsExist || diagram == DiagramType.None) { return components; }
			if (useCompositionNum > 0 && useComposition != null)
			{
				components.Add(new EvaluationSpeedComponent(null, CalcAverageSpeed(useComposition, diagram)));
			}
			foreach (var keito in belongingKeitoDiagrams.Where(keito => keito.useCompositionNum > 0 && keito.useComposition != null))
			{
				components.Add(new EvaluationSpeedComponent(keito.Name, CalcAverageSpeed(keito.useComposition, diagram)));
			}
			return components;
		}

		/// <summary>
		/// 路線で最も乗り心地の悪い座席を取得 sca
		/// </summary>
		/// <returns></returns>
		public SeatEnum? WorstComfortLevelSeat()
		{
			List<IComposition> useCompositionList = new List<IComposition>();

			if (useComposition != null)
			{
				useCompositionList.Add(useComposition);
			}
			List<IComposition> keitoComps =
				belongingKeitoDiagrams.Where(keito => keito.useComposition != null).Select(keito => keito.useComposition).ToList();
			useCompositionList.AddRange(keitoComps);

			return useCompositionList.OrderBy(composition => composition.BestComfortSeat?.ToComfortLevel() ?? int.MaxValue).FirstOrDefault()?.BestComfortSeat;
		}

		/// <summary>
		/// 各路線乗客数計算
		/// </summary>
		/// <param name="isPopulationConsidered">沿線人口考慮するか</param>
		/// <returns></returns>
		public int CalcPassengersNumOnlyLine(bool isPopulationConsidered, GameInfo gameInfo)
		{
			if (IsExist == false || TotalNumberTrips(false) == 0) { return 0; }

			// often 運行頻度スコア 3
			int passengers = (TotalNumberTrips(false) * (gameInfo.Year - (gameInfo.BasicYear - 180)))
					+ (100 * (gameInfo.BasicYear + 120 - gameInfo.Year));
			if (passengers > 30000) { passengers = 30000; }
			else if (passengers < 0) { passengers = 0; }

			// speed 速達スコア 5
			int requireMinutes = Distance * 60 / CalcHyokaSpeed();
			if (requireMinutes < 10) { passengers += 30000; }
			if ((requireMinutes >= 10) && (requireMinutes < 310)) { passengers += 30000 - ((requireMinutes - 10) * 100); }
			if (requireMinutes < 60) { passengers += 21000 - ((requireMinutes - 10) * 300); }
			if (passengers < 0) { passengers = 0; }

			// Car 車両快適性スコア 1.5
			passengers += WorstComfortLevelSeat()?.ToPassengerNumBonus() ?? 0;
			passengers += useComposition?.Power == PowerEnum.Electricity || useComposition?.Power == PowerEnum.LinearMotor ? 5000 : 0; //電車とリニアはボーナス

			if (!isPopulationConsidered)
			{
				return passengers;
			}

			passengers = passengers / 100 * retentionRate / 10000 * LinePopulation / 2500 * gameInfo.Rpm / 100;

			switch (propertyType)
			{
				case LinePropertyType.Surburb:
					passengers *= 5;
					break;
				case LinePropertyType.Outskirts:
					passengers *= 8;
					break;
				case LinePropertyType.Underground:
					passengers *= 10;
					break;
			}
			return passengers * gameInfo.CalcEconomicIndex() / 100;
		}

		/// <summary>
		/// 路線人口
		/// </summary>
		/// <returns></returns>
		public int LinePopulation => Start.Population * End.Population / 10;

		/// <summary>
		/// 定着率調整
		/// </summary>
		/// <returns></returns>
		public void AdjustRetentionRate()
		{
			if (passengersLastWeek == 0) { return; }

			long occupancy = IsExist ? CalcJosharitsuByCapacity(CalcServiceCapacity(useComposition, runningPerDay)) : 0;
			retentionRate++;
			if (occupancy <= 80) { retentionRate++; }
			//乗車率が高いほど定着率を下げる
			if (occupancy > 120) { retentionRate--; }
			if (occupancy > 140) { retentionRate--; }
			if (occupancy > 160) { retentionRate--; }
			if (occupancy > 180) { retentionRate--; }
			if (occupancy >= 200)
			{
				//乗車率200%超えなら200%に乗客を修正
				passengersLastWeek = (int)((long)passengersLastWeek * 200 / occupancy);
				retentionRate--;
			}
			retentionRate = Math.Min(30000, retentionRate);
		}

		/// <summary>
		/// 収入を計算して反映
		/// </summary>
		public void CalcAndReflectIncome(GameInfo gameInfo)
		{
			if (IsExist == false || TotalNumberTrips(false) == 0)
			{
				incomeLastWeek = 0;
				return;
			}

			if (passengersLastWeek < 0) { passengersLastWeek = 0; }
			if (passengersLastWeek == 0)
			{
				incomeLastWeek = 0;
				return;
			}

			long capacity = CalcServiceCapacity(useComposition, runningPerDay);
			if (CalcJosharitsuByCapacity(capacity) > 200)
			{
				passengersLastWeek = (int)Math.Min(int.MaxValue, capacity * 2);
			}

			incomeLastWeek = passengersLastWeek / 20 * CalcFare(gameInfo) / 100;

		}

		/// <summary>
		/// 旅客運賃を計算 uhs
		/// </summary>
		/// <returns></returns>
		private int CalcFare(GameInfo gameInfo)
		{
			if (propertyType == LinePropertyType.Outskirts || propertyType == LinePropertyType.Underground)
			{
				if (gameInfo.Year < (gameInfo.BasicYear + 120)) { return Distance * gameInfo.FarePerKm * 200 / (gameInfo.Year - gameInfo.BasicYear + 80) + 10; }
				else { return Distance * gameInfo.FarePerKm + 10; }
			}

			//リニア料金
			if (CalcHyokaSpeed() > ((gameInfo.Year - gameInfo.BasicYear) * 2 + 260)) { return (Distance * gameInfo.FarePerKm + 50) * 3 / 2; }

			//新幹線料金
			if (CalcHyokaSpeed() > ((gameInfo.Year - gameInfo.BasicYear) + 120)) { return (Distance * gameInfo.FarePerKm + 50) * 6 / 5; }

			//特急料金
			if (CalcHyokaSpeed() > ((gameInfo.Year - gameInfo.BasicYear) * 2 + 40)) { return (Distance * gameInfo.FarePerKm + 50) * 11 / 10; }

			return Distance * gameInfo.FarePerKm + 50;
		}

		/// <summary>
		/// 貨物運賃を計算
		/// </summary>
		/// <param name="kamotsuTanka"></param>
		/// <returns></returns>
		public int CalcKamotsuFare(int kamotsuTanka) => kamotsuTanka * 7 * kamotsuNumLastWeek * Distance / 1500;

		/// <summary>
		/// 支出計算
		/// </summary>
		/// <param name="gameInfo"></param>
		/// <returns></returns>
		public int CalcOutcome(GameInfo gameInfo)
		{
			if (IsExist == false) { return 0; }
			int result = 0;
			if (useCompositionNum > 5)
			{
				int opCost = useComposition.CalcOperatingCost(gameInfo.Year, gameInfo.BasicYear);
				result = opCost * useCompositionNum;
			}
			result += (int)CalcConstructCost(bestSpeed, LaneNum, Type, gauge, IsElectrified, taihisen, gameInfo) / 1000;
			result += gameInfo.isDevelopedAutoGate ? passengersLastWeek / 10000 : passengersLastWeek / 1000;

			foreach (var keito in belongingKeitoDiagrams)
			{
				if (keito.useCompositionNum == 0) { continue; }

				int routeAllDistance = keito.route.Sum(line => line.Distance);
				int keitoOpCost = keito.useComposition.CalcOperatingCost(gameInfo.Year, gameInfo.BasicYear);
				result += keitoOpCost * keito.useCompositionNum * Distance / routeAllDistance;
			}

			if (TotalNumberTrips(false) == 0) { result /= 2; }
			return result;
		}
	}
}
