namespace whr_wpf.Model
{
	/// <summary>
	/// 評価速度（hyoka）の計算に入る運行1件の平均速度。判定時点の値を持つ。
	/// </summary>
	/// <param name="ThroughName">直通系統の名前。区間の直接便なら null。</param>
	/// <param name="Speed">この区間での平均速度（km/h）。</param>
	public sealed record EvaluationSpeedComponent(string ThroughName, int Speed);
}
