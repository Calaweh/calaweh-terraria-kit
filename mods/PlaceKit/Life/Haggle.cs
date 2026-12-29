using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Law;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>What a player has talked somebody's price down to, or up to. It holds for a day, and until then they do not talk about it again.</summary>
public class Haggle : PlaceData
{
	private const int Day = 1440; // Seconds.

	private readonly Dictionary<string, (int Percent, int Left)> all = new();

	/// <summary>How chance falls, from 0 to 1.</summary>
	internal static Func<float> Roll = () => Main.rand.NextFloat();

	private static string KeyOf(Player player, Persona persona) => $"{persona.Id}/{player.name}";

	public bool IsSettled(Player player, Persona persona) => all.ContainsKey(KeyOf(player, persona));

	/// <summary>In percent of the usual price.</summary>
	public int Percent(Player player, Persona persona) => all.TryGetValue(KeyOf(player, persona), out var mine) ? mine.Percent : 100;

	internal void Settle(Player player, Persona persona, int percent)
	{
		all[KeyOf(player, persona)] = (percent, Day);
		Sync();
	}

	public override void UpdateSecond()
	{
		if (all.Count == 0)
			return;
		bool isOver = false;
		foreach (string key in all.Keys.ToList())
		{
			(int percent, int left) = all[key];
			if (left > 1)
				all[key] = (percent, left - 1);
			else
				isOver |= all.Remove(key);
		}
		if (isOver)
			Sync();
	}

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			(tag["who"], tag["percent"], tag["left"]) = (all.Keys.ToList(), all.Values.Select(one => one.Percent).ToList(), all.Values.Select(one => one.Left).ToList());
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		(IList<string> who, IList<int> percent, IList<int> left) = (tag.GetList<string>("who"), tag.GetList<int>("percent"), tag.GetList<int>("left"));
		for (int i = 0; i < who.Count; i++)
			all[who[i]] = (percent[i], left[i]);
	}
}

/// <summary>Asks for a better price from somebody who works for money. One try a day.</summary>
public abstract class Bargain : ServerTopic
{
	public override TopicGroup Group => TopicGroup.Work;
	public override LocalizedText Question => Text(nameof(Question), () => "?");

	/// <summary>In percent of the usual price, when it works.</summary>
	protected abstract int Cheaper { get; }

	/// <summary>The chance for a stranger.</summary>
	protected abstract float Chance { get; }

	/// <summary>In percent of the usual price, when it does not work.</summary>
	protected virtual int Otherwise => 100;

	public override bool Fits(Talk talk) => base.Fits(talk) && PlaceKitConfig.Rules.PeopleCanBeHired && talk.Job.CanBeHired && talk.Persona.Order == null && !talk.Persona.IsHired
		&& !talk.Place.State.IsDangerous && !talk.Place.Get<Haggle>().IsSettled(talk.Player, talk.Persona);

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = false;
		var favour = talk.Place.Get<Favour>();
		var haggle = talk.Place.Get<Haggle>();
		if (favour.Of(talk.Player) <= -30)
			return Say("Dislikes");
		if (haggle.IsSettled(talk.Player, talk.Persona))
			return NetworkText.FromKey("Mods.PlaceKit.Haggle.Again");
		float chance = Chance + favour.Of(talk.Player) / 250f + (talk.Temper is Friendly ? 0.15f : 0);
		works = Haggle.Roll() < chance;
		haggle.Settle(talk.Player, talk.Persona, works ? Cheaper : Otherwise);
		if (!works && Otherwise > 100)
			favour.Do<PushedTooHard>(talk.Player);
		return NetworkText.FromKey($"Mods.PlaceKit.Haggle.{(works ? "Yes" : Otherwise > 100 ? "Offended" : "No")}", Math.Abs(100 - (works ? Cheaper : Otherwise)));
	}
}

public class HaggleGently : Bargain
{
	public override float Order => 18;
	protected override int Cheaper => 90;
	protected override float Chance => 0.6f;
}

public class HaggleHard : Bargain
{
	public override float Order => 19;
	protected override int Cheaper => 70;
	protected override float Chance => 0.25f;
	protected override int Otherwise => 115;
}
