using Verse;

namespace NBYU.NeverBlowYourselfUp
{
	/// <summary>
	/// Mod 设置数据（对应游戏内「选项 → Mod 设置」里的面板）。
	///
	/// 继承自 Verse.ModSettings：游戏会自动把字段值存档到
	/// 配置文件夹（ModSettings 目录），玩家改过的设置重启后仍然保留。
	///
	/// 每个字段的含义都写在游戏内的设置界面上（见 NBYU_Mod.DoSettingsWindowContents），
	/// 这里的注释只补充实现层面的注意点。
	/// </summary>
	public class NBYU_Settings : ModSettings
	{
		/// <summary>总开关。false 时所有补丁直接放行，等价于卸载（但不用移出 Mod 列表）。</summary>
		public bool enabled = true;

		/// <summary>
		/// 是否豁免 EMP 类武器。
		/// 用户的需求里明确提到「除非使用的是 EMP 手雷」——因为 EMP 只伤机械体和护盾，
		/// 炸到队友也不会掉血。默认开启（豁免）。
		/// </summary>
		public bool exemptEMP = true;

		/// <summary>
		/// 是否对所有派系生效。
		/// true（默认）：袭击者/商队等 NPC 也不许误伤自己的队友（规则一视同仁）。
		/// false：只约束玩家派系的小人，NPC 维持原版行为（可以看敌人误炸自己人）。
		/// </summary>
		public bool applyToAllFactions = true;

		/// <summary>
		/// 是否把「非敌对派系」的单位也纳入保护（如中立商人、访客、盟友）。
		/// 默认 false：只保护同一派系的单位（自己、殖民者、驯服动物、己方机械体）。
		/// </summary>
		public bool protectNonHostile = false;

		/// <summary>
		/// 「爆炸核心区」占爆炸半径的比例（0.4 ~ 1.2）。
		/// 用户要求「保证爆炸范围最核心（伤害最高）的几格没有自己人」，
		/// 核心区就按 半径 × 这个比例 来算。默认 0.8：
		/// 以原版破片手雷（半径 1.9 格）为例，核心区 ≈ 1.5 格，
		/// 刚好覆盖中心格 + 周围 8 格（对角格距离 ≈1.41），也就是全额伤害区。
		/// </summary>
		public float coreRadiusFactor = 0.8f;

		/// <summary>
		/// 是否把「手雷落点散射」算进危险区。
		/// 原版手雷不是精确落在瞄准点的：会在瞄准点周围 forcedMissRadius
		/// （破片手雷为 1.9 格）范围内随机偏移。开启后危险区 = 核心区 + 散射半径，
		/// 宁可少扔一颗，也不错炸队友。默认开启。
		/// </summary>
		public bool accountForScatter = true;

		/// <summary>玩家派系的小人被迫停火时，是否在屏幕上方弹提示消息（已做节流，不会刷屏）。</summary>
		public bool showHoldMessage = true;

		/// <summary>是否把每次「阻止投掷」的详情写进开发者日志（测试/排查问题时用）。</summary>
		public bool debugLog = false;

		/// <summary>
		/// 读写存档。游戏保存/读取设置时调用。
		/// 注意：第三个参数是「默认值」，必须和上面字段的初始值保持一致！
		/// </summary>
		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Values.Look(ref enabled, "enabled", true);
			Scribe_Values.Look(ref exemptEMP, "exemptEMP", true);
			Scribe_Values.Look(ref applyToAllFactions, "applyToAllFactions", true);
			Scribe_Values.Look(ref protectNonHostile, "protectNonHostile", false);
			Scribe_Values.Look(ref coreRadiusFactor, "coreRadiusFactor", 0.8f);
			Scribe_Values.Look(ref accountForScatter, "accountForScatter", true);
			Scribe_Values.Look(ref showHoldMessage, "showHoldMessage", true);
			Scribe_Values.Look(ref debugLog, "debugLog", false);
		}
	}
}
