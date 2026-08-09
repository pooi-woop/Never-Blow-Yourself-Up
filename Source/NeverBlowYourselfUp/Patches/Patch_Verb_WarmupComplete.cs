using HarmonyLib;
using Verse;

namespace NBYU.NeverBlowYourselfUp
{
	/// <summary>
	/// 【第三层防护 · 起爆前的最后一瞬间】
	///
	/// 补丁目标：Verb.WarmupComplete() 及其在子类中的重写版本。
	///
	/// 为什么需要它？手雷有 1.5 秒的「拉环瞄准」时间（warmup）。
	/// 前两层防护检查的都是【开始瞄准那一刻】的情况；可瞄准期间战场是活的——
	/// 队友可能在这 1.5 秒里冲进了爆炸核心区。没有这一层，手雷照样出手。
	///
	/// 原版流程（已通过反编译源码确认）：
	///   瞄准时间到 → Stance_Warmup.Expire() → verb.WarmupComplete()
	///   → 设置 Bursting 状态 → TryCastNextBurstShot() 扔出手雷。
	///
	/// 我们的 Prefix 在 WarmupComplete 执行前再复核一遍：
	///   危险 → 返回 false 跳过原方法 —— 不进入 Bursting 状态，手雷就不会出手。
	///   而 Expire() 的其余部分照常执行（站姿正常结束），不会留下任何残留状态。
	///   此时手雷【尚未消耗】（消耗发生在更靠后的发射环节），也不会进入冷却。
	///   效果：小人拉环拉到一半，看到队友冲进爆炸区，把雷收了回去。
	///
	/// 为什么一个补丁类打了三个目标方法？
	///   WarmupComplete 是虚方法，手雷用的 Verb_LaunchProjectile【重写】了它
	///   （先 base.WarmupComplete() 再记一条战斗日志），枪械用的 Verb_Shoot 也重写了。
	///   Harmony 打在基类上的补丁，只能拦截「子类里显式写 base.WarmupComplete()」的那次调用，
	///   拦不到「不重写的子类」以外的直接调用——为了让拦截干净彻底
	///   （连那条战斗日志/射击经验都不会误记），这里把基类和两个子类一起打。
	///   Harmony 允许一个补丁类带多个 [HarmonyPatch] 特性：三个目标共用同一个 Prefix。
	/// </summary>
	[HarmonyPatch(typeof(Verb), nameof(Verb.WarmupComplete))]                          // 基类（自定义爆炸动作的兜底）
	[HarmonyPatch(typeof(Verb_LaunchProjectile), nameof(Verb.WarmupComplete))]         // 手雷/燃烧瓶/发射器用它
	[HarmonyPatch(typeof(Verb_Shoot), nameof(Verb.WarmupComplete))]                    // 枪械（个别 Mod 枪用爆炸弹头）
	public static class Patch_Verb_WarmupComplete
	{
		/// <summary>
		/// Prefix：返回 false = 跳过原版 WarmupComplete（即放弃这次投掷）。
		/// </summary>
		[HarmonyPrefix]
		public static bool Prefix(Verb __instance)
		{
			// ① 不是危险爆炸物 → 放行（普通枪械等在这里直接通过，行为零变化）
			if (!ExplosiveSafety.IsDangerousExplosiveVerb(__instance))
			{
				return true;
			}

			// ② 施放者不是小人（炮塔等）→ 放行
			Pawn caster = __instance.CasterPawn;
			if (caster == null)
			{
				return true;
			}

			// ③ 不该被约束（含「玩家手动指定」豁免）→ 放行
			if (!ExplosiveSafety.ShouldRestrain(caster))
			{
				return true;
			}

			// ④ 读当前瞄准的目标点（TryStartCastOn 成功时已把它存进了 verb）
			LocalTargetInfo target = __instance.CurrentTarget;
			if (!target.IsValid)
			{
				return true;
			}

			// ⑤ 复核爆炸核心区：此时（= 即将出手时）仍然没有自己人 → 放行
			if (ExplosiveSafety.IsBlastZoneSafe(caster, __instance, target.Cell))
			{
				return true;
			}

			// ⑥ 有队友在瞄准期间走进了危险区 → 放弃这一发。
			//    之后小人的任务照常运转：会重新评估攻击（第一层补丁这时会把它导向近战），
			//    或者等队友散开后再扔——总之不会带着队友一起炸。
			ExplosiveSafety.NotifyHoldFire(caster, __instance);
			return false;
		}
	}
}
