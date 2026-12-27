using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceProbe;

public class PlaceProbe : Mod;

// Only for the tests: another mod adds everything here without a change in PlaceKit. None of it is a village.

public class Camp : WorldPlace
{
	public override Place Create() => new(Key)
	{
		Name = "Camp",
		Area = new Rectangle(Main.spawnTileX - 30, Main.spawnTileY - 40, 60, 60),
		Tags = { "camp" },
		Spots = { new Spot("fire", new Point(Main.spawnTileX, Main.spawnTileY)) },
	};
}

public class Party : PlaceState
{
	public override int Seconds => 2;
}

public class Visits : PlaceData
{
	public int Count;

	public override void Save(TagCompound tag)
	{
		if (Count > 0)
			tag["count"] = Count;
	}

	public override void Load(TagCompound tag) => Count = tag.GetInt("count");
}

public class Listener : GlobalPlace
{
	public static readonly List<string> Heard = new();

	public override void OnAdded(Place place) => Heard.Add("added " + place.Key);
	public override void OnRemoved(Place place) => Heard.Add("removed " + place.Key);
	public override void OnStateChanged(Place place, PlaceState before) => Heard.Add($"{before.Name} {place.State.Name}");
	public override void OnEntered(Place place, Player player) => Heard.Add($"entered {place.Key} {player.name}");
	public override void OnLeft(Place place, Player player) => Heard.Add($"left {place.Key} {player.name}");
}

/// <summary>Somebody who only stands there.</summary>
public class Person : ModNPC
{
	public override string Texture => "Terraria/Images/NPC_" + NPCID.Guide;

	public override void SetDefaults()
	{
		(NPC.width, NPC.height, NPC.lifeMax, NPC.friendly, NPC.aiStyle, NPC.noGravity) = (18, 40, 10000, true, -1, true);
	}

	public override bool CheckActive() => false;
}

public class Attacker : Person
{
	public override void SetDefaults()
	{
		base.SetDefaults();
		(NPC.friendly, NPC.damage) = (false, 20);
	}
}

// People.

public class Baker : Job
{
	public override string Spot => "oven";
	public override int[] Hats => new int[] { ItemID.ChefHat };
	public override int Tool => ItemID.WoodenHammer;
}

public class Watch : Job
{
	public override bool Fights => true;
	public override int[] Hats => new int[] { ItemID.IronHelmet };
	public override int Tool => ItemID.Spear;
}

public class Archer : Job
{
	public override int[] Weapons => new int[] { ItemID.WoodenBow };
}

/// <summary>A new thing to do, only while there is a party.</summary>
public class Dance : Habit
{
	public override float Wish(Resident who) => who.Home.State is Party ? 80 : 0;
	public override Pose Pose => Pose.Talk;
}

public class BreadJoke : Remark
{
	public override string Topic => nameof(AskBread);
	public override int Lines => 1;
	public override float Weight(Talk talk) => talk.Job is Baker ? 1 : 0;
}

public class AskBread : Topic
{
	public override float Order => 5;
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Job is Baker;
}

// Events.

/// <summary>Walks and fights. Used by the attack.</summary>
public class Raider : Attacker
{
	public override void SetDefaults()
	{
		base.SetDefaults();
		(NPC.lifeMax, NPC.noGravity, NPC.damage) = (60, false, 60);
	}

	public override void AI() => March.Walk(NPC, 2);
}

/// <summary>For all camps and villages. The second wave is made by a function, as with a team of MonsterKit.</summary>
public class Raid : AttackEvent
{
	public static Func<Goal> Goals = () => new Beat();
	public static int Seconds = 2;
	public static bool Deadly;
	public static readonly List<string> Ends = new();

	public override bool Fits(Place place) => place.Is("camp") || place.Is("village");
	public override int Warning => Seconds;
	public override int Rest => 100;
	public override bool PeopleCanDie => Deadly;
	public override Goal Goal(Place place) => Goals();
	public override IReadOnlyList<Wave> Waves(Place place) => new[] { Wave.Of<Raider>(2), new Wave(start => Enumerable.Range(0, 3).Select(_ => NPC.NewNPCDirect(null, (int)start.X, (int)start.Y, ModContent.NPCType<Raider>())).ToList()) };
	public override void OnEnd(Place place, bool? won) => Ends.Add($"{won}");
}

/// <summary>An event with a mistake: no phases at all, or one that fails after it has changed the place.</summary>
public class Broken : PlaceEvent
{
	public static bool IsEmpty;

	public override bool Fits(Place place) => place.Key == "test/hamlet";
	public override IReadOnlyList<Phase> Phases(Place place) => IsEmpty ? Array.Empty<Phase>() : new Phase[] { new Failing() };

	private class Failing : Phase
	{
		public override Outcome Update() => Outcome.GoesOn;

		public override void Begin()
		{
			Atlas.SetState<Attacked>(Place);
			throw new NotSupportedException("on purpose");
		}
	}
}

/// <summary>Nobody fights. For one place only.</summary>
public class Festival : PlaceEvent
{
	public static float Chance;

	public override bool Fits(Place place) => place.Key == "test/hamlet";
	public override float ChancePerDay(Place place) => Chance;
	public override int Rest => 50;
	public override bool Gathers => true;
	public override IReadOnlyList<Phase> Phases(Place place) => new Phase[] { new Lasting(10), new Lasting(90) };
}

/// <summary>Put together from parts, without a class for each of them.</summary>
public class Visit : PlaceEvent
{
	public static bool Open, HasCome;
	public static readonly List<string> Diary = new();

	public override Need Needs => Need.Only("test/hamlet") & Need.That(_ => Open);

	public override IReadOnlyList<Phase> Phases(Place place) => new Phase[]
	{
		new Do(_ => Diary.Add("lamp")),
		new Until(Need.That(_ => HasCome), seconds: 20),
		new AtOnce(new Lasting(10), new Do(_ => Diary.Add("bell"))),
	};

	public override IReadOnlyList<Ending> Endings => new[] { Ending.Won(_ => Diary.Add("gift")), Ending.Always(_ => Diary.Add("always")) };
}
