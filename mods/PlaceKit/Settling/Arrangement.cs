using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria.Utilities;

namespace PlaceKit.Settling;

/// <summary>A way to put the pieces of a settlement together, such as along a street, up a slope or in the galleries of a cave. Everything must stay in reach of everybody.</summary>
public abstract class Arrangement : PlaceContent
{
	/// <summary>How well it fits here. The chance to be chosen grows with it, and 0 is never.</summary>
	/// <param name="site">The piece of the world that is free for it.</param>
	public abstract float Suits(Settlement town, Rectangle site);

	/// <summary>Calls <see cref="Settlement.Build"/> for as many pieces as there is room for, and connects them.</summary>
	public abstract void Build(Settlement town, Rectangle site, List<Piece> pieces);

	/// <returns>Null when none fits.</returns>
	public static Arrangement For(Settlement town, Rectangle site)
	{
		var choices = new WeightedRandom<Arrangement>(town.Random);
		foreach (Arrangement one in All<Arrangement>().Cast<Arrangement>())
		{
			if (one.Suits(town, site) is > 0 and var fits)
				choices.Add(one, fits);
		}
		if (choices.elements.Count == 0)
			return null;
		Arrangement chosen = choices.Get();
		town.How = chosen.Name;
		return chosen;
	}
}
