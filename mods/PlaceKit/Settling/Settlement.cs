using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace PlaceKit.Settling;

/// <summary>A village or town that is being built. In the end it becomes a <see cref="Place"/>.</summary>
public sealed class Settlement
{
	private readonly HashSet<string> looks = new();

	public Settlement(string key, int seed) => (Key, Random) = (key, new UnifiedRandom(seed));

	public string Key { get; }
	public string Name { get; init; } = "";
	public HashSet<string> Tags { get; init; } = new();
	public Rank Rank { get; init; }

	/// <summary>Who moves in. When there are more beds, it starts again from the beginning.</summary>
	public IReadOnlyList<Job> Jobs { get; init; } = Array.Empty<Job>();

	public int People { get; init; } = 10;

	/// <summary>Always the same for the same seed.</summary>
	public UnifiedRandom Random { get; }

	public List<Spot> Spots { get; } = new();

	/// <summary>Everything that was built, with some room around it.</summary>
	public Rectangle Area { get; private set; }

	/// <summary>What stands where, from the first to the last. Two settlements with the same text look the same.</summary>
	public string Form { get; private set; } = "";

	/// <summary>Things for which there was no place.</summary>
	public int Missed { get; set; }

	/// <summary>The name of the <see cref="Arrangement"/> that puts it together.</summary>
	public string How { get; internal set; } = "";

	public bool Is(string tag) => Tags.Contains(tag);
	public int CountOf(string spot) => Spots.Count(one => one.Kind == spot);
	public void Add(string spot, int x, int y) => Spots.Add(new Spot(spot, new Point(x, y)));

	/// <summary>A plan for each purpose. As long as possible no two of them look the same.</summary>
	/// <returns>Without those for which no template fits.</returns>
	public List<Piece> Plan(IEnumerable<string> purposes)
	{
		var pieces = new List<Piece>();
		foreach (string purpose in purposes)
		{
			var choices = new WeightedRandom<Template>(Random);
			foreach (Template template in PlaceContent.All<Template>().Cast<Template>().Where(one => one.Purpose == purpose))
			{
				if (template.Suits(this) is > 0 and var fits)
					choices.Add(template, fits);
			}
			if (choices.elements.Count == 0)
			{
				Missed++;
				continue;
			}
			Template chosen = choices.Get();
			Piece piece = chosen.Plan(this);
			for (int tries = 0; tries < 12 && !looks.Add(chosen.Name + piece.Look); tries++)
				piece = chosen.Plan(this);
			pieces.Add(piece);
		}
		return pieces;
	}

	/// <summary>Builds one of the pieces. Called by an <see cref="Arrangement"/>.</summary>
	public void Build(Piece piece, Lot lot)
	{
		const int above = 24, below = 6;
		var used = new Rectangle(lot.Left, lot.Floor - above, lot.Width, above + below);
		Area = Area.IsEmpty ? used : Rectangle.Union(Area, used);
		Note(piece.Kind.Name + piece.Look);
		piece.Build(lot);
	}

	/// <summary>Adds something to <see cref="Form"/>.</summary>
	public void Note(string what) => Form += (Form == "" ? How + ": " : " ") + what;

	/// <summary>Everybody gets a bed. Puts the place into the world.</summary>
	/// <returns>Null when the key is taken or nothing was built.</returns>
	public Place Settle()
	{
		var place = new Place(Key) { Name = Name, Area = Area, Tags = Tags, Spots = Spots };
		if (!Atlas.Add(place))
			return null;
		if (Rank != null)
			place.Get<Standing>().Rank = Rank;
		int people = Math.Min(People, CountOf("bed"));
		for (int i = 0; i < people; i++)
			place.Get<Population>().Add(Jobs.Count > 0 ? Jobs[i % Jobs.Count] : ModContent.GetInstance<Resting>(), seed: Random.Next(1, int.MaxValue));
		return place;
	}
}
