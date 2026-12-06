namespace whr_wpf.Model
{
	/// <summary>評価速度の目標に対する区間の状態。</summary>
	public enum LineSpeedGoalState
	{
		/// <summary>目標判定の条件を満たす。</summary>
		Met,
		/// <summary>未敷設または休止で営業していない。</summary>
		NotOperating,
		/// <summary>営業中だが旅客列車が走っていない。</summary>
		NoService,
		/// <summary>旅客列車はあるが評価速度が目標に届かない（ダイヤ設定なしで0の場合を含む）。</summary>
		TooSlow,
	}

	/// <summary>評価速度の目標に対する区間の状態と判定時点の値。</summary>
	/// <param name="GoalSpeed">目標の評価速度（km/h）。</param>
	/// <param name="EvaluationSpeed">現在の評価速度（km/h）。</param>
	/// <param name="State">目標に対する状態。</param>
	public sealed record LineSpeedGoalStatus(int GoalSpeed, int EvaluationSpeed, LineSpeedGoalState State);
}
