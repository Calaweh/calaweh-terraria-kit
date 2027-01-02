using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>
/// Where something comes from that is not made of anything else, such as a field or the sea, and how that comes back.
/// Every <see cref="Product"/> without material names one, so that no work can use up its place. A new one is one more class.
/// </summary>
public abstract class Source : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>From 0 to 1: how much there is now, against the most that this place can have.</summary>
	public abstract float Left(Place place);

	/// <summary>Somebody wants so much.</summary>
	/// <returns>How much they get.</returns>
	public abstract int Take(Place place, Persona who, int count);

	public static Source Of(Product product) => product.Source == null ? null : All<Source>().Cast<Source>().FirstOrDefault(source => source.GetType() == product.Source);

	public override void SetStaticDefaults() => _ = DisplayName;
}

/// <summary>Grows again by itself, but only so much each day. Whoever takes more finds less and less.</summary>
public abstract class Renewing : Source
{
	/// <summary>Pieces that come back in a day for each person who lives from it.</summary>
	public virtual int PerDay => 120;

	/// <summary>Days without anybody until it is full again.</summary>
	public virtual int Days => 3;

	public override float Left(Place place) => 1 - place.Get<Stocks>().Used(this);

	public override int Take(Place place, Persona who, int count) => place.Get<Stocks>().Take(this, count);

	internal int Users(Place place) => Math.Max(1, place.Get<Population>().All.Count(who => who.Job.Products.Any(product => product.Source == GetType())));
}

/// <summary>The trees around the place, see <see cref="Garden"/>. What falls from them, such as acorns.</summary>
public class Woods : Source
{
	public override float Left(Place place)
	{
		IReadOnlyList<Microsoft.Xna.Framework.Point> trees = place.Get<Garden>().Trees;
		return trees.Count == 0 ? 0 : trees.Count(Garden.IsTree) / (float)trees.Count;
	}

	public override int Take(Place place, Persona who, int count) => place.Get<Garden>().Trees.Count > 0 ? count : 0;
}

/// <summary>How much of each <see cref="Renewing"/> has been taken. Only where the world is calculated.</summary>
public class Stocks : PlaceData
{
	public override bool NeedsGround => true;

	private const float Day = 1440;

	private readonly Dictionary<string, (float Used, int Time)> all = new(); // Days of what grows in a day, and the second when it was counted.
	private int time;

	public override void UpdateSecond() => time++;

	private float Taken(Renewing source) => all.TryGetValue(source.FullName, out var one) ? Math.Max(0, one.Used - (time - one.Time) / Day) : 0;

	/// <summary>From 0 to 1.</summary>
	internal float Used(Renewing source) => Math.Min(1, Taken(source) / source.Days);

	internal int Take(Renewing source, int count)
	{
		float each = 1f / (source.PerDay * source.Users(Place)), used = Taken(source);
		int more = Math.Clamp((int)((source.Days - used) / each), 0, count);
		all[source.FullName] = (used + more * each, time);
		return more;
	}

	public override void Save(TagCompound tag)
	{
		var used = all.Select(pair => (pair.Key, Used: Math.Max(0, pair.Value.Used - (time - pair.Value.Time) / Day))).Where(one => one.Used > 0).ToList();
		if (used.Count > 0)
			(tag["sources"], tag["used"]) = (used.Select(one => one.Key).ToList(), used.Select(one => one.Used).ToList());
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		(time, _) = (0, 0);
		all.Clear();
		foreach ((string source, float used) in tag.GetList<string>("sources").Zip(tag.GetList<float>("used")))
			all[source] = (used, 0);
	}
}
