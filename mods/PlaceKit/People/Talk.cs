using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Events;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.People;

/// <summary>Everything that what somebody says may depend on.</summary>
/// <param name="TimesMet">0 for the first time.</param>
public sealed record Talk(Player Player, Resident Resident, int TimesMet)
{
	/// <summary>The point through which they talk when the other one stands elsewhere, or null. See <see cref="Voices.VoicePoints"/>.</summary>
	public Microsoft.Xna.Framework.Point? Through { get; init; }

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
	/// <summary>When it is said: the name of a <see cref="Topic"/>, "Greeting", "Bubble" for people among themselves, "Startled", or "Voice" to somebody outside.</summary>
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

/// <summary>The columns of <see cref="TalkWindow"/>.</summary>
public enum TopicGroup { Chat, Work, Peace }

/// <summary>Something that a player can ask or do in a conversation.</summary>
public abstract class Topic : PlaceContent
{
	public virtual LocalizedText Title => Text(nameof(Title), PrettyPrintName);

	/// <summary>Where it stands in the menu: to talk, to have something done, or war and peace.</summary>
	public virtual TopicGroup Group => TopicGroup.Chat;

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

/// <summary>The open conversation of the player on this computer. <see cref="TalkWindow"/> shows all topics; with a gamepad there are two buttons, this topic and another one.</summary>
public static class Conversation
{
	private static List<Topic> topics = new();
	private static int chosen;

	public static Talk Talk { get; private set; }

	/// <summary>What waits for a yes or no, or null.</summary>
	public static Topic Asked { get; private set; }

	private static string Text(string key, params object[] values) => Language.GetTextValue("Mods.PlaceKit.Talk." + key, values);

	/// <summary>Who speaks when this NPC is talked to, or null. It can be the voice of somebody who stands elsewhere.</summary>
	public static Resident SpeakerOf(NPC npc) => npc?.ModNPC switch
	{
		Resident body => body,
		Voices.Voice voice => voice.Speaker,
		_ => null,
	};

	/// <summary>The same for the one this player talks to.</summary>
	internal static bool Talks(Player player, Resident with) => player.talkNPC >= 0 && SpeakerOf(player.TalkNPC) == with;

	internal static string Begin(Resident resident, Microsoft.Xna.Framework.Point? through = null)
	{
		if (resident?.Persona == null)
			return "...";
		int times = Main.LocalPlayer.GetModPlayer<Memory>().Meet(resident.Home, resident.Persona);
		Talk = new Talk(Main.LocalPlayer, resident, times) { Through = through };
		(chosen, Asked) = (0, null);
		return Remark.Pick("Greeting", Talk) ?? "...";
	}

	/// <summary>All that can be chosen now, in order. Empty when somebody else is talked to.</summary>
	public static IReadOnlyList<Topic> TopicsWith(Resident resident)
	{
		if (Talk?.Resident != resident || resident.Persona == null)
			return Array.Empty<Topic>();
		return topics = PlaceContent.All<Topic>().Cast<Topic>().Where(topic => topic.Fits(Talk)).OrderBy(topic => topic.Order).ToList();
	}

	/// <summary>One click on a topic: it is answered, or asked first when it has a question.</summary>
	public static void Choose(Topic topic)
	{
		if (!TopicsWith(Talk?.Resident).Contains(topic))
			return;
		chosen = topics.IndexOf(topic);
		Asked = topic.Question == null ? null : topic;
		Main.npcChatText = Asked != null ? Talk.Fill(topic.Question, topic.PriceFor(Talk)) : topic.Answer(Talk);
	}

	private static void Confirm(bool isYes)
	{
		Topic topic = Asked;
		Asked = null;
		Main.npcChatText = !isYes ? Text(topic.Group == TopicGroup.Peace ? "Relieved" : "Never") : topic.Fits(Talk) ? topic.Answer(Talk) : "...";
	}

	internal static void SetButtons(ref string first, ref string second)
	{
		if (Asked != null)
			(first, second) = (Text("Yes"), Text("No"));
		else if (PlayerInput.UsingGamepad && TopicsWith(Talk?.Resident).Count > 0)
			(first, second) = (topics[chosen %= topics.Count].Title.Value, topics.Count > 1 ? Text("Other", chosen + 1, topics.Count) : "");
	}

	internal static void Press(bool isFirst)
	{
		if (Talk?.Resident.Persona == null)
			return;
		if (Asked != null)
			Confirm(isFirst);
		else if (!isFirst)
			chosen++;
		else if (TopicsWith(Talk.Resident).Count > 0)
			Choose(topics[chosen % topics.Count]);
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
