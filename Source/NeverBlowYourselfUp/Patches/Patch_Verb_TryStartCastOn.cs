using HarmonyLib;
using Verse;

namespace NBYU.NeverBlowYourselfUp
{
	/// <summary>
	/// 【第二层防护 · 起手投掷的时候】
	///
	/// 补丁目标：Verb.TryStartCastOn(LocalTargetInfo castTarg, LocalTargetInfo destTarg,
	///   bool surpriseAttack, bool canHitNonTargetPawns, bool preventFriendlyFire, bool nonInterruptingSelfCast)
	///
	/// 这是所有「真正开始做一个动作」的总入口（无 warmup 的动作会立刻执行，
	/// 有 warmup 的动作——比如手雷拉环 1.5 秒——会先进入瞄准站姿）。
	///
	/// 为什么有了第一层还要这一层？
	///   第一层（TryGetAttackVerb）管的是「标准 AI 流程」，但游戏里的动作还可能来自
	///   其他途径：某些任务直接指定 verb、其他 Mod 的 AI、特殊事件等。
	///   这一层守在「出手」这个最后的关口上，无论动作从哪里来都要再过一遍安检。
	///
	/// 注意补丁签名末尾的 6 个 typeof：TryStartCastOn 有两个重载
	/// （一个 5 参数、一个 6 参数），必须写清楚参数类型，Harmony 才知道打哪个。
	/// 5 参数那个只是转调 6 参数版本，所以只打 6 参数的即可全覆盖。
	/// </summary>
	[HarmonyPatch(typeof(Verb), nameof(Verb.TryStartCastOn),
		typeof(LocalTargetInfo), typeof(LocalTargetInfo),
		typeof(bool), typeof(bool), typeof(bool), typeof(bool))]
	public static class Patch_Verb_TryStartCastOn
	{
		/// <summary>
		/// Prefix：在原方法执行【之前】运行。
		/// 返回 false 会跳过原方法；__result 用来冒充原方法的返回值
		/// （false = "没扔出去"，与原版无法命中目标时的返回值一致，调用方能正常处理）。
		/// </summary>
		[HarmonyPrefix]
		public static bool Prefix(Verb __instance, LocalTargetInfo castTarg, ref bool __result)
		{
			// ① 不是危险爆炸物 → 放行（绝大多数动作走这里直接通过，开销极小）
			if (!ExplosiveSafety.IsDangerousExplosiveVerb(__instance))
			{
				return true;
			}

			// ② 没有小人作为施放者 → 放行。
			//    CasterPawn 为 null 的情况：迫击炮、自动炮塔等"建筑施放者"。
			//    它们不在本 Mod 的管理范围（见 README「不做什么」）。
			Pawn caster = __instance.CasterPawn;
			if (caster == null)
			{
				return true;
			}

			// ③ 目标无效 → 放行（原方法自己也会处理这种情况）
			if (!castTarg.IsValid)
			{
				return true;
			}

			// ④ 不该被约束（含「玩家手动指定」豁免）→ 放行
			if (!ExplosiveSafety.ShouldRestrain(caster))
			{
				return true;
			}

			// ⑤ 爆炸核心区没有自己人 → 放行
			if (ExplosiveSafety.IsBlastZoneSafe(caster, __instance, castTarg.Cell))
			{
				return true;
			}

			// ⑥ 危险 → 拦截：
			//    返回 false 跳过原版方法（不会进入瞄准站姿，不会拉环）；
			//    __result = false 告诉调用方"这次出手没成功"。
			//    之后会发生什么（都是原版既有行为，不会卡死）：
			//      - AI 小人：当前战斗任务到期后，AI 会重新评估 —— 那时第一层补丁
			//        会让它改用近战（或等队友散开后再扔）。
			//      - 征召自动开火的小人：原地待命（不动手），每 4 tick 重新评估一次。
			ExplosiveSafety.NotifyHoldFire(caster, __instance);
			__result = false;
			return false;
		}
	}
}
