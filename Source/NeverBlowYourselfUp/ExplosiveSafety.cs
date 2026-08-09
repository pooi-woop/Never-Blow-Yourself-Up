using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace NBYU.NeverBlowYourselfUp
{
	/// <summary>
	/// 爆炸安全判定的核心逻辑（所有 Harmony 补丁共用的「大脑」）。
	///
	/// 它回答三个问题：
	///   ① 这个 Verb（攻击动作）是不是本 Mod 要管制的「危险爆炸物」？ —— IsDangerousExplosiveVerb
	///   ② 这个投掷者当前该不该被本 Mod 约束？                      —— ShouldRestrain
	///   ③ 以瞄准点为中心的「爆炸核心区」里有没有自己人？            —— IsBlastZoneSafe
	///
	/// 三个补丁（选武器时 / 起手时 / 起爆前一瞬间）都只是调用这里的方法做判断。
	/// </summary>
	public static class ExplosiveSafety
	{
		// ------------------------------------------------------------------
		// ① 什么样的 Verb 需要管制
		// ------------------------------------------------------------------

		/// <summary>
		/// 判断一个 Verb 是否属于「会向人群乱扔的爆炸物」。
		///
		/// 判定标准（全部基于运行时读取的 Def 数据，因此对 Mod 武器同样有效）：
		///   - verb 有一个默认弹头（defaultProjectile）；
		///   - 弹头的爆炸半径 explosionRadius &gt; 0（真会炸）；
		///   - 弹头有伤害类型 damageDef（排除纯烟雾/信号弹这类无伤害爆炸）；
		///   - 伤害类型不是 EMP（如果设置里勾选了豁免 EMP）。
		///
		/// 原版符合的例子：破片手雷(Bomb/1.9格)、燃烧瓶(Flame/1.1格)、毒气手雷、
		/// 三连火箭、末日火箭等。EMP 手雷伤害类型是 EMP，默认被豁免。
		/// </summary>
		public static bool IsDangerousExplosiveVerb(Verb verb)
		{
			// verb 或其属性为空 → 不是（防御性判空，避免任何 NullReferenceException）
			if (verb?.verbProps == null)
			{
				return false;
			}

			// defaultProjectile：该动作发射/投掷出去的东西（ThingDef）。
			// 近战动作没有弹头 → 直接排除。
			ThingDef projectileDef = verb.verbProps.defaultProjectile;
			ProjectileProperties proj = projectileDef?.projectile;
			if (proj == null)
			{
				return false;
			}

			// 爆炸半径 <= 0 → 不会爆炸的普通子弹/箭矢，排除
			if (proj.explosionRadius <= 0f)
			{
				return false;
			}

			// 没有伤害类型的爆炸（纯效果，例如烟雾）→ 排除
			if (proj.damageDef == null)
			{
				return false;
			}

			// EMP 豁免：用户明确要求「除非使用的是 EMP 手雷」。
			// EMP 只麻痹机械体/护盾/炮台，不会把队友炸飞。
			if (NBYU_Mod.Settings.exemptEMP && proj.damageDef == DamageDefOf.EMP)
			{
				return false;
			}

			return true;
		}

		// ------------------------------------------------------------------
		// ② 这个投掷者该不该被约束（总开关 / 派系范围 / 手动指定豁免）
		// ------------------------------------------------------------------

		/// <summary>
		/// 这个小人当前是否应该被本 Mod「管起来」。
		/// 返回 false = 放行（按原版逻辑随便扔）；true = 需要进一步做爆炸区检查。
		/// </summary>
		public static bool ShouldRestrain(Pawn caster)
		{
			// 总开关关闭 → 谁都不管
			if (!NBYU_Mod.Settings.enabled)
			{
				return false;
			}

			// caster 为空（理论上不会发生在 Pawn 补丁里，防御性判空）
			if (caster == null)
			{
				return false;
			}

			// 设置「仅约束玩家派系」时，NPC 直接放行
			if (!NBYU_Mod.Settings.applyToAllFactions
				&& (caster.Faction == null || !caster.Faction.IsPlayer))
			{
				return false;
			}

			// 玩家【明确手动指定】的攻击 → 放行（用户需求：「除非用户明确指定」）。
			// 判断原理见 IsPlayerManuallyOrdered 的注释。
			if (IsPlayerManuallyOrdered(caster))
			{
				return false;
			}

			return true;
		}

		/// <summary>
		/// 判断这次出手是不是「玩家明确指定的攻击」。
		///
		/// 原理（来自对原版反编译源码的分析，Verse/Verb.cs 的 OrderForceTarget）：
		///   玩家征召小人后用武器瞄准某个目标点击，游戏会创建一个
		///   JobDefOf.AttackStatic（武器）或 JobDefOf.UseVerbOnThing（道具/非武器动作）任务，
		///   并把玩家点选的那个 verb 记到 job.verbToUse 里。
		///
		/// 而所有【自动】攻击走的是另一条路：
		///   - NPC / 未征召小人的战斗 AI（JobGiver_AIFightEnemy）发的是 Wait_Combat 任务；
		///   - 征召小人开着 Fire at Will 原地自动开火，也是 Wait_Combat 任务
		///     （JobDriver_Wait.CheckForAutoAttack 每 4 tick 自动找目标打）。
		///
		/// 所以「当前任务是 AttackStatic / UseVerbOnThing 系列」≈ 玩家刚刚亲手点的目标。
		///
		/// 注意：不能用「是否被征召（Drafted）」来区分！征召状态开 Fire at Will 的
		/// 小人会自动开火，那正是本 Mod 要拦截的「自动炸队友」场景。
		/// </summary>
		public static bool IsPlayerManuallyOrdered(Pawn caster)
		{
			// 必须确实是玩家控制的小人（排除某些 Mod 给 NPC 发同类任务的极端情况）
			if (caster == null || !caster.IsPlayerControlled)
			{
				return false;
			}

			Job curJob = caster.CurJob;
			if (curJob == null)
			{
				return false;
			}

			JobDef def = curJob.def;
			return def == JobDefOf.AttackStatic            // 手动瞄准武器攻击
				|| def == JobDefOf.UseVerbOnThing          // 手动使用道具/动作
				|| def == JobDefOf.UseVerbOnThingStatic    // 手动使用（原地不动版）
				|| def == JobDefOf.UseVerbOnThingStaticReserve; // 手动使用（原地+预定版）
		}

		// ------------------------------------------------------------------
		// ③ 爆炸核心区里有没有「自己人」
		// ------------------------------------------------------------------

		/// <summary>
		/// 检查「以 aimCell 为中心的爆炸核心区」是否安全。
		/// 返回 true = 安全（可以扔）；false = 危险区里有受保护的单位（必须停手）。
		///
		/// 危险区的计算（对应用户需求「保证爆炸范围最核心（伤害最高）的几格没有自己人」）：
		///
		///   核心区半径 = 弹头爆炸半径 × 设置里的比例（默认 80%）
		///     例：破片手雷半径 1.9 → 核心 1.52 格 → 覆盖中心格 + 周围 8 格
		///        （对角格距离 ≈1.41 &lt; 1.52），正好是满额伤害区；
		///        燃烧瓶半径 1.1 → 核心 0.88 格 → 只覆盖正中心格（伤害最高的那格）。
		///
		///   若开启「计入散射」：危险区半径 = 核心区半径 + 调整后的散射半径。
		///     原版手雷并不精确——落点会在瞄准点周围 forcedMissRadius 内随机偏移
		///     （破片手雷 1.9 格）。落点偏了，爆心就跟着偏，所以检查范围要外扩。
		///     这是最坏情况（worst-case）估算：宁可少扔，也不错炸。
		/// </summary>
		/// <param name="caster">投掷者（用它来判断谁是「自己人」）</param>
		/// <param name="verb">本次使用的爆炸物动作（用来读爆炸半径/散射半径）</param>
		/// <param name="aimCell">瞄准的格子（目标脚下或玩家/AI 点选的位置）</param>
		public static bool IsBlastZoneSafe(Pawn caster, Verb verb, IntVec3 aimCell)
		{
			Map map = caster.Map;
			if (map == null)
			{
				// 不在任何地图上（如远行队事件界面）→ 没有格子可查，放行
				return true;
			}

			ProjectileProperties proj = verb.verbProps.defaultProjectile.projectile;

			// —— 第 1 步：核心区半径（伤害最高的几格）——
			float coreRadius = proj.explosionRadius * NBYU_Mod.Settings.coreRadiusFactor;

			// —— 第 2 步：加上散射余量 ——
			float scatter = 0f;
			if (NBYU_Mod.Settings.accountForScatter && verb.verbProps.ForcedMissRadius > 0f)
			{
				// 原版工具方法：按「投掷者到瞄准点的距离」折算实际散射半径
				// （距离越近散射越小）。这里和原版 FriendlyFireConeTargetScoreOffset
				// 用的是同一个方法，保证口径一致。
				scatter = VerbUtility.CalculateAdjustedForcedMiss(
					verb.verbProps.ForcedMissRadius,
					aimCell - caster.Position);
			}

			float dangerRadius = coreRadius + scatter;

			// —— 第 3 步：扫描危险区里的每一格 ——
			// GenRadial.RadialCellsAround：以某格为中心、按圆形半径枚举格子（含中心格）。
			foreach (IntVec3 cell in GenRadial.RadialCellsAround(aimCell, dangerRadius, useCenter: true))
			{
				if (!cell.InBounds(map))
				{
					continue; // 地图边缘外的格子没有东西
				}

				// GetThingList：拿到这格里的所有东西（原版 AI 检查友军时用的同款 API）
				List<Thing> things = cell.GetThingList(map);
				for (int i = 0; i < things.Count; i++)
				{
					// 只关心「活着的小人」；尸体、物品、建筑不用管
					if (things[i] is Pawn pawn && !pawn.Dead && IsProtectedPawn(pawn, caster))
					{
						return false; // 找到自己人 → 不安全
					}
				}
			}

			return true; // 整个危险区都没有自己人
		}

		/// <summary>
		/// 这个 pawn 对投掷者来说是不是「自己人」（需要保护）。
		///
		/// 默认保护：
		///   - 投掷者自己（防止散射把自己炸飞 —— 这也是本 Mod 名字的由来）；
		///   - 同一派系的所有单位：殖民者、驯服动物、己方机械体、囚犯之外的同派系单位。
		///
		/// 可选保护（设置里开启 protectNonHostile）：
		///   - 与投掷者派系【非敌对】的其他派系单位（中立/友好，如路过的商队）。
		///   —— 注意：敌人（敌对派系）永远不在保护范围内，照常挨炸。
		/// </summary>
		private static bool IsProtectedPawn(Pawn pawn, Pawn caster)
		{
			// 自己
			if (pawn == caster)
			{
				return true;
			}

			// 同派系（双方都无派系时不适用——野生动物也没有派系，且不会扔手雷）
			if (caster.Faction != null && pawn.Faction == caster.Faction)
			{
				return true;
			}

			// 可选：非敌对派系（中立/盟友）。FactionUtility.HostileTo 是原版的派系敌对判断。
			if (NBYU_Mod.Settings.protectNonHostile
				&& caster.Faction != null
				&& pawn.Faction != null
				&& !FactionUtility.HostileTo(pawn.Faction, caster.Faction))
			{
				return true;
			}

			return false;
		}

		// ------------------------------------------------------------------
		// 玩家反馈：停火提示消息 + 调试日志
		// ------------------------------------------------------------------

		/// <summary>每个小人上一次弹「停火提示」的游戏 tick（用于节流，防止刷屏）。</summary>
		private static readonly Dictionary<int, int> lastHoldMessageTickByPawn =
			new Dictionary<int, int>();

		/// <summary>同一个小人两次提示之间的最小间隔（tick）。250 tick ≈ 4.2 秒。</summary>
		private const int HoldMessageCooldownTicks = 250;

		/// <summary>
		/// 当一次投掷被本 Mod 拦下时调用：
		///   - 若投掷者是玩家派系的，且设置允许 → 在屏幕上方弹一条提示（带节流）；
		///   - 若设置允许 → 往开发者日志写一条详细信息（测试用）。
		/// </summary>
		public static void NotifyHoldFire(Pawn caster, Verb blockedVerb)
		{
			if (caster == null)
			{
				return;
			}

			bool isPlayerPawn = caster.Faction != null && caster.Faction.IsPlayer;

			// —— 屏幕提示：只针对玩家派系的小人（你不需要知道敌人为什么没扔）——
			if (isPlayerPawn && NBYU_Mod.Settings.showHoldMessage)
			{
				int now = Find.TickManager.TicksGame;
				lastHoldMessageTickByPawn.TryGetValue(caster.thingIDNumber, out int lastTick);
				if (now - lastTick > HoldMessageCooldownTicks)
				{
					lastHoldMessageTickByPawn[caster.thingIDNumber] = now;

					// verb.verbProps.label 是动作名（如 "throw frag grenade"）
					string verbLabel = blockedVerb?.verbProps?.label ?? "grenade";
					Messages.Message(
						"NBYU_Msg_HeldFire".Translate(caster.LabelShort, verbLabel),
						new LookTargets(caster),
						MessageTypeDefOf.SilentInput,
						historical: false);
				}
			}

			// —— 调试日志：任何派系都记录（测试时用来确认 Mod 在工作）——
			if (NBYU_Mod.Settings.debugLog)
			{
				// 显式判空取值（不用 ?. 链，方便新人一眼看懂）
				string verbLabel = blockedVerb?.verbProps?.label ?? "?";
				string targetStr = "?";
				if (blockedVerb != null && blockedVerb.CurrentTarget.IsValid)
				{
					targetStr = blockedVerb.CurrentTarget.Cell.ToString();
				}
				string factionName = caster.Faction != null ? caster.Faction.Name : "无派系";

				Log.Message(
					$"[NBYU] 阻止了 {caster.LabelShort}（{factionName}）"
					+ $"在 {caster.Position} 向 {targetStr} 投掷 {verbLabel}：爆炸核心区有自己人。");
			}
		}
	}
}
