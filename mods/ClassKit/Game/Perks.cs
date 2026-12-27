using System.Collections.Generic;
using ClassKit.Core;
using Terraria.ModLoader;

namespace ClassKit.Game;

/// <summary>Everything that all loaded mods offer.</summary>
public static class Perks
{
	private static readonly List<Perk> all = new();
	private static readonly List<CharacterClass> classes = new();
	private static readonly List<Bond> bonds = new();

	public static IReadOnlyList<Perk> All => all;
	public static IReadOnlyList<CharacterClass> Classes => classes;
	public static IReadOnlyList<Bond> Bonds => bonds;

	internal static BondTable Table { get; private set; }

	/// <summary>Null when the mod is not loaded.</summary>
	public static T Find<T>(string fullName) where T : Perk => ModContent.TryFind(fullName, out Perk perk) ? perk as T : null;

	/// <summary>Null when the number is wrong, which another computer could send.</summary>
	internal static T Get<T>(int type) where T : Perk => type >= 0 && type < all.Count ? all[type] as T : null;

	internal static int Add(Perk perk)
	{
		if (perk is CharacterClass characterClass)
		{
			characterClass.Number = classes.Count;
			classes.Add(characterClass);
		}
		else if (perk is Bond bond)
		{
			bond.Number = bonds.Count;
			bonds.Add(bond);
		}
		all.Add(perk);
		return all.Count - 1;
	}

	/// <summary>The same while the game runs.</summary>
	/// <param name="former">Null, or another version of the same class.</param>
	internal static int Join(Perk perk, Perk former)
	{
		int type = former?.Type ?? Add(perk);
		if (former != null)
		{
			all[type] = perk;
			if (perk is CharacterClass characterClass)
				classes[characterClass.Number = ((CharacterClass)former).Number] = characterClass;
			else if (perk is Bond bond)
				bonds[bond.Number = ((Bond)former).Number] = bond;
		}
		ConnectClasses();
		return type;
	}

	internal static void ConnectClasses()
		=> Table = new BondTable(classes.Count, bonds.Count, (bond, giver, receiver) => bonds[bond].Connects(classes[giver], classes[receiver]));

	internal static void Clear()
	{
		all.Clear();
		classes.Clear();
		bonds.Clear();
		Table = null;
	}
}
