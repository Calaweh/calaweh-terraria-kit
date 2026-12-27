using System.Collections.Generic;
using Microsoft.Xna.Framework;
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
