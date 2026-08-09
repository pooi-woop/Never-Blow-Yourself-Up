using HarmonyLib;
using Verse;

namespace NBYU.NeverBlowYourselfUp
{
	/// <summary>
	/// 【第一层防护 · 选武器的时候】
	///
	/// 补丁目标：Pawn.TryGetAttackVerb(Thing target, bool allowManualCastWeapons, bool allowTurrets)
	///
	/// 这个原版方法是「小人决定用什么动作攻击目标」的总入口：
	///   - 原版逻辑：主手武器（比如手雷）可用 → 返回主手武器的动作；否则退回近战（拳头）。
	///   - 它会被这些调用方使用（都已通过反编译源码确认）：
	///       · JobGiver_AIFightEnemy.TryGiveJob   —— NPC/未征召小人的战斗 AI
	///       · Pawn.TryStartAttack                 —— 每次真正出手前还会再选一次
	///       · JobDriver_Wait.CheckForAutoAttack   —— 征召+Fire at Will 的自动开火
	///
	/// 我们的 Postfix（在原方法返回之后运行）：
	///   如果选中的动作是「危险爆炸物」，并且目标位置的爆炸核心区里有自己人，
	///   就把返回值换成近战动作 —— 效果和原版「没有远程武器可用」一模一样：
	///   小人会收起手雷，抡拳头上去肉搏（而不是扔雷炸飞队友）。
	///
	/// 玩家手动指定的攻击不受此补丁影响（ExplosiveSafety.ShouldRestrain 内部已豁免）。
	/// </summary>
	[HarmonyPatch(typeof(Pawn), nameof(Pawn.TryGetAttackVerb))]
	public static class Patch_Pawn_TryGetAttackVerb
	{
		/// <summary>
		/// Postfix：在原方法算出结果之后执行。
		/// __instance = 发起攻击的小人；target = 攻击目标；__result = 原方法选出的动作（可改）。
		/// </summary>
		[HarmonyPostfix]
		public static void Postfix(Pawn __instance, Thing target, ref Verb __result)
		{
			// ① 没选出动作（本来就没得用）或没有目标（无法定位爆炸点）→ 不管
			if (__result == null || target == null)
			{
				return;
			}

			// ② 选中的不是危险爆炸物（普通枪械/近战/EMP 等）→ 不管
			if (!ExplosiveSafety.IsDangerousExplosiveVerb(__result))
			{
				return;
			}

			// ③ 不该被约束（总开关关闭 / 仅约束玩家派系而它是 NPC / 玩家手动指定的攻击）→ 放行
			if (!ExplosiveSafety.ShouldRestrain(__instance))
			{
				return;
			}

			// ④ 爆炸核心区没有自己人 → 放行，照扔
			if (ExplosiveSafety.IsBlastZoneSafe(__instance, __result, target.Position))
			{
				return;
			}

			// ⑤ 危险！把「扔手雷」换成「近战」。
			//    meleeVerbs.TryGetMeleeVerb 是原版方法：返回这个小人的近战动作（拳头/牙咬等）。
			//    可能返回 null（极少数不能近战的小人）——那也没事：
			//    返回 null 时 AI 会放弃这次攻击（JobGiver 收不到动作就不会发攻击任务），
			//    小人原地待命，总比把队友炸飞强。
			//    先把被拦下的手雷动作存起来，提示消息里要用它的名字。
			Verb blockedVerb = __result;
			__result = __instance.meleeVerbs?.TryGetMeleeVerb(target);

			// 给玩家一条提示（仅玩家派系、设置开启时；内部有节流，不会刷屏）
			ExplosiveSafety.NotifyHoldFire(__instance, blockedVerb);
		}
	}
}
