using RimWorld;
using UnityEngine;
using Verse;

namespace NBYU.NeverBlowYourselfUp
{
	/// <summary>
	/// Mod 入口类：游戏加载 Mod 时实例化（每个 ModContentPack 一个实例）。
	///
	/// 职责只有两件事：
	///   1. 在构造函数里拿到设置数据的单例（GetSettings），供全局访问；
	///   2. 绘制「选项 → Mod 设置」里的设置界面。
	///
	/// Harmony 补丁的初始化不在这里做，而在 HarmonyInit（[StaticConstructorOnStartup]）里，
	/// 这样即使玩家从没打开过设置界面，补丁也一定能生效。
	/// </summary>
	public class NBYU_Mod : Mod
	{
		/// <summary>全局唯一的设置实例。任何地方都可以通过 NBYU_Mod.Settings 读取。</summary>
		public static NBYU_Settings Settings { get; private set; }

		public NBYU_Mod(ModContentPack content) : base(content)
		{
			// GetSettings 会自动处理：第一次使用时创建默认值、之后从存档读回玩家改过的值
			Settings = GetSettings<NBYU_Settings>();
		}

		/// <summary>Mod 设置列表里显示的分类名（游戏内左侧列表）。</summary>
		public override string SettingsCategory()
		{
			return "Never Blow Yourself Up";
		}

		/// <summary>
		/// 绘制设置窗口内容。所有文字都走翻译 key（Languages/*/Keyed/NBYU_Keys.xml），
		/// 中文玩家看中文，英文玩家看英文。
		/// </summary>
		public override void DoSettingsWindowContents(Rect inRect)
		{
			Listing_Standard listing = new Listing_Standard();
			listing.Begin(inRect);

			// CheckboxLabeled(标签, ref 字段, 鼠标悬停提示)
			listing.CheckboxLabeled(
				"NBYU_Setting_Enabled".Translate(),
				ref Settings.enabled,
				"NBYU_Setting_Enabled_Tip".Translate());

			listing.CheckboxLabeled(
				"NBYU_Setting_ExemptEMP".Translate(),
				ref Settings.exemptEMP,
				"NBYU_Setting_ExemptEMP_Tip".Translate());

			listing.CheckboxLabeled(
				"NBYU_Setting_ApplyToAllFactions".Translate(),
				ref Settings.applyToAllFactions,
				"NBYU_Setting_ApplyToAllFactions_Tip".Translate());

			listing.CheckboxLabeled(
				"NBYU_Setting_ProtectNonHostile".Translate(),
				ref Settings.protectNonHostile,
				"NBYU_Setting_ProtectNonHostile_Tip".Translate());

			// 滑动条：核心区比例 40% ~ 120%，按 5% 步进取整，避免一堆小数位
			listing.Label(
				"NBYU_Setting_CoreRadiusFactor".Translate(
					Mathf.RoundToInt(Settings.coreRadiusFactor * 100f)),
				tooltip: "NBYU_Setting_CoreRadiusFactor_Tip".Translate());
			float slider = listing.Slider(Settings.coreRadiusFactor, 0.4f, 1.2f);
			Settings.coreRadiusFactor = Mathf.Round(slider * 20f) / 20f;

			listing.CheckboxLabeled(
				"NBYU_Setting_AccountForScatter".Translate(),
				ref Settings.accountForScatter,
				"NBYU_Setting_AccountForScatter_Tip".Translate());

			listing.CheckboxLabeled(
				"NBYU_Setting_ShowHoldMessage".Translate(),
				ref Settings.showHoldMessage,
				"NBYU_Setting_ShowHoldMessage_Tip".Translate());

			listing.CheckboxLabeled(
				"NBYU_Setting_DebugLog".Translate(),
				ref Settings.debugLog,
				"NBYU_Setting_DebugLog_Tip".Translate());

			listing.End();
		}
	}
}
