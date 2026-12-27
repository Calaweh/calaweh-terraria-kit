using System;
using System.Collections.Generic;
using System.Linq;
using ClassKit;
using ClassKit.Game;
using Terraria;
using Terraria.ModLoader;

namespace Infuser.Talents;

/// <summary>A talent that only the chair can give. Write a class that inherits from this in any mod, and it stands in the tree.</summary>
public abstract class SeatTalent : Talent
{
	/// <summary>All of these have to be chosen before. The tree draws it below the first one.</summary>
	public virtual IReadOnlyList<Talent> Requires => Array.Empty<Talent>();

	/// <summary>The chair needs at least this grade.</summary>
	public virtual int Grade => 1;

	/// <summary>32 x 32 pixels.</summary>
	public virtual string Picture => $"{Mod.Name}/Art/{Name}";

	public sealed override bool StartsUnlocked => false; // The injection unlocks it.

	protected static T Get<T>() where T : class => ModContent.GetInstance<T>();
}

public enum Answer { Ready, Chosen, NeedsGrade, NeedsTalent, NoPoints, Locked, InCombat }

/// <summary>The rules of the tree. Talents of other mods have no place in it and can be chosen freely.</summary>
public static class TalentRules
{
	public static IEnumerable<Talent> All => Perks.All.OfType<Talent>();

	public static int PointsLeft(Player player) => ClassKitConfig.Rules.TalentPoints - player.Build().Talents.Sum(talent => Math.Max(0, talent.Cost));

	public static Answer Ask(Player player, Talent talent, int grade)
	{
		BuildPlayer build = player.Build();
		if (build.Talents.Contains(talent))
			return Answer.Chosen;
		if (talent is SeatTalent seat)
		{
			if (seat.Grade > grade)
				return Answer.NeedsGrade;
			if (seat.Requires.Except(build.Talents).Any())
				return Answer.NeedsTalent;
		}
		else if (!build.IsUnlocked(talent))
			return Answer.Locked;
		if (talent.Cost > PointsLeft(player))
			return Answer.NoPoints;
		return build.InCombat ? Answer.InCombat : Answer.Ready;
	}

	public static void Give(Player player, Talent talent)
	{
		player.Build().Unlock(talent);
		player.Build().Choose(talent);
	}

	/// <summary>Also takes away everything that needs it.</summary>
	public static bool Remove(Player player, Talent talent)
	{
		if (player.Build().Remove(talent) != ChoiceResult.Done)
			return false;
		foreach (SeatTalent other in player.Build().Talents.OfType<SeatTalent>().Where(other => other.Requires.Contains(talent)).ToList())
			Remove(player, other);
		return true;
	}
}
