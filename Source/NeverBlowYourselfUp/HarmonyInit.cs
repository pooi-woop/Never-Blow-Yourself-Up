using System.Reflection;
using HarmonyLib;
using Verse;

namespace NBYU.NeverBlowYourselfUp
{
	/// <summary>
	/// Harmony 补丁的初始化入口。
	///
	/// [StaticConstructorOnStartup] 是 RimWorld 提供的特性：
	/// 带这个特性的静态类，其静态构造函数会在「游戏 Def 加载完成、主菜单出现之前」
	/// 自动执行一次 —— 这是 RimWorld Mod 打补丁的标准时机。
	/// </summary>
	[StaticConstructorOnStartup]
	public static class HarmonyInit
	{
		static HarmonyInit()
		{
			// Harmony ID 必须全局唯一，约定俗成用 packageId（About.xml 里那个）。
			// ⚠️ 正规化时如果改了 packageId，这里要同步改。
			Harmony harmony = new Harmony("test.neverblowyourselfup");

			// PatchAll 会自动扫描本 DLL 里所有带 [HarmonyPatch] 特性的类并全部打上补丁，
			// 包括：
			//   Patch_Pawn_TryGetAttackVerb   —— 第一层：AI 选武器时就把危险手雷换成近战
			//   Patch_Verb_TryStartCastOn     —— 第二层：起手投掷前做最终拦截
			//   Patch_Verb_WarmupComplete     —— 第三层：瞄准期间队友走入危险区时放弃起爆
			harmony.PatchAll(Assembly.GetExecutingAssembly());

			Log.Message("[Never Blow Yourself Up] 补丁已加载（手雷自动开火安全检查已启用）。");
		}
	}
}
