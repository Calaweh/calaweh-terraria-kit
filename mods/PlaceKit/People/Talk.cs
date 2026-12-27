using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Events;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.People;

/// <summary>Everything that what somebody says may depend on.</summary>
/// <param name="TimesMet">0 for the first time.</param>
public sealed record Talk(Player Player, Resident Resident, int TimesMet)
{
	public Place Place => Resident.Home;
	public Persona Persona => Resident.Persona;
	public Job Job => Persona.Job;
	public Temper Temper => Persona.Temper;
	public float Hour => Habit.Hour;
	/// <summary>What is going on here, or null.</summary>
	public PlaceEvent Event => Place.Get<Happening>().Event;
	public bool IsRaining => Main.raining;
	public bool IsAtWar => War.IsAtWar(Player, Place);
	public bool IsAngry => !IsAtWar && Place.Get<Relations>().HoldsGrudge(Side.Of(Player));

	/// <summary>Fills {Player}, {Place}, {Name}, {Job} and, where something is for sale, {Price}.</summary>
	public string Fill(LocalizedText text, int price = 0)
		=> text.FormatWith(new { Player = Player.name, Place = Place.DisplayName, Name = Persona.DisplayName, Job = Job.DisplayName.Value, Price = price > 0 ? Main.ValueToCoins(price) : "" });
}

/// <summary>Something that people say. Who says it, and when, is decided by <see cref="Weight"/>. The texts stand in the language files.</summary>
public abstract class Remark : PlaceContent
{
	/// <summary>When it is said: the name of a <see cref="Topic"/>, "Greeting", "Bubble" for people among themselves, or "Startled".</summary>
	public virtual string Topic => "Greeting";

	/// <summary>0 for never. The others share the chance; a much larger one makes the rest rare.</summary>
	public virtual float Weight(Talk talk) => 1;

	/// <summary>The number of texts: Line1, Line2 and so on.</summary>
	public virtual int Lines => 3;

	private LocalizedText Line(int number) => Text("Line" + number, () => "...");

	public override void SetStaticDefaults()
	{
		for (int i = 1; i <= Lines; i++)
			_ = Line(i);
	}

	/// <summary>Something that fits, or null.</summary>
	public static string Pick(string topic, Talk talk)
	{
		var fitting = PlaceContent.All<Remark>().Cast<Remark>().Where(remark => remark.Topic == topic).Select(remark => (Remark: remark, Weight: remark.Weight(talk))).Where(pair => pair.Weight > 0).ToList();
		float place = Main.rand.NextFloat() * fitting.Sum(pair => pair.Weight);
		foreach ((Remark remark, float weight) in fitting)
		{
			if ((place -= weight) <= 0)
				return talk.Fill(remark.Line(Main.rand.Next(remark.Lines) + 1));
		}
		return null;
	}
}

/// <summary>Something that a player can ask or do in a conversation.</summary>
public abstract class Topic : PlaceContent
{
	public virtual LocalizedText Title => Text(nameof(Title), PrettyPrintName);

	/// <summary>Small numbers come first.</summary>
	public virtual float Order => 10;

	public virtual bool Fits(Talk talk) => !talk.IsAtWar && !talk.IsAngry;

	/// <summary>Not null: this is asked first, and only a second click does it.</summary>
	public virtual LocalizedText Question => null;

	/// <summary>In copper, for the question.</summary>
	public virtual int PriceFor(Talk talk) => 0;

	/// <summary>Runs on the computer of the player and returns what the other one says.</summary>
	public virtual string Answer(Talk talk) => Remark.Pick(Name, talk) ?? "...";

	public override void SetStaticDefaults() => (_, _) = (Title, Question);
}

/// <summary>The open conversation of the player on this computer. Two buttons: this topic, and another one.</summary>
internal static class Conversation
{
	private static Talk talk;
	private static List<Topic> topics = new();
	private static int chosen;
	private static bool asksAgain;

	private static string Text(string key, params object[] values) => Language.GetTextValue("Mods.PlaceKit.Talk." + key, values);

	public static string Begin(Resident resident)
	{
		int times = Main.LocalPlayer.GetModPlayer<Memory>().Meet(resident.Home, resident.Persona);
		talk = new Talk(Main.LocalPlayer, resident, times);
		(chosen, asksAgain) = (0, false);
		return Remark.Pick("Greeting", talk) ?? "...";
	}

	private static Topic Now()
	{
		topics = PlaceContent.All<Topic>().Cast<Topic>().Where(topic => topic.Fits(talk)).OrderBy(topic => topic.Order).ToList();
		return topics.Count == 0 ? null : topics[chosen %= topics.Count];
	}

	public static void SetButtons(ref string first, ref string second)
	{
		if (talk?.Resident.Persona == null || Now() is not Topic topic)
			return;
		first = asksAgain ? Text("Yes") : topic.Title.Value;
		second = asksAgain ? Text("No") : topics.Count > 1 ? Text("Other", chosen + 1, topics.Count) : "";
	}

	public static void Press(bool isFirst)
	{
		if (talk?.Resident.Persona == null || Now() is not Topic topic)
			return;
		if (!isFirst)
		{
			if (asksAgain)
				Main.npcChatText = Text("Relieved");
			else
				chosen++;
			asksAgain = false;
		}
		else if (topic.Question is LocalizedText question && !asksAgain)
		{
			Main.npcChatText = talk.Fill(question, topic.PriceFor(talk));
			asksAgain = true;
		}
		else
		{
			asksAgain = false;
			Main.npcChatText = topic.Answer(talk);
		}
	}
}

/// <summary>Whom a player has met. Belongs to the player, so nothing has to be sent.</summary>
public class Memory : ModPlayer
{
	private const int Pause = 60 * 60; // Updates. Closing and opening the window at once is one meeting.

	private Dictionary<string, int> met = new();
	private readonly Dictionary<string, uint> last = new();

	private static string KeyOf(Place place, Persona persona) => $"{place.Key}#{persona.Id}";

	public int TimesMet(Place place, Persona persona) => met.GetValueOrDefault(KeyOf(place, persona));

	/// <returns>How often they had met before.</returns>
	internal int Meet(Place place, Persona persona)
	{
		string key = KeyOf(place, persona);
		int before = met.GetValueOrDefault(key);
		if (last.TryGetValue(key, out uint time) && Main.GameUpdateCount - time < Pause)
			return Math.Max(0, before - 1);
		last[key] = Main.GameUpdateCount;
		met[key] = before + 1;
		return before;
	}

	public override void SaveData(TagCompound tag)
	{
		tag["who"] = met.Keys.ToList();
		tag["times"] = met.Values.ToList();
	}

	public override void LoadData(TagCompound tag) => met = tag.GetList<string>("who").Zip(tag.GetList<int>("times")).ToDictionary(pair => pair.First, pair => pair.Second);
}
