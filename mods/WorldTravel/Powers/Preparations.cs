using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Hearts;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Powers;

/// <summary>What some of the checks of docs/MANUAL_TEST.md need before they can begin. The text about what to do then is Ready.NAME.</summary>
/// <param name="Checks">Their numbers.</param>
public sealed record Preparation(string Name, params int[] Checks)
{
	/// <summary>The world in which it is, or null for any.</summary>
	public string World { get; init; }

	public bool IsAtHome { get; init; }

	/// <summary>Whom or what to go to, see <see cref="Guide.Find"/>.</summary>
	public string Target { get; init; }

	/// <summary>In hours, or null to leave the clock alone.</summary>
	public float? Hour { get; init; }

	public int Gold { get; init; }
	public bool IsSafe { get; init; }

	/// <summary>Only what is missing is given.</summary>
	public (int Item, int Count)[] Items { get; init; } = Array.Empty<(int, int)>();

	public Action<Player> Then { get; init; }

	private const string Coast = "VillageCoast", Deep = "VillageDeep", Wide = "WideLands";

	/// <summary>A new one needs a line here and a text.</summary>
	public static readonly Preparation[] All =
	{
		new("Powers", 17, 18, 19, 20, 21, 22, 23, 24, 25) { IsAtHome = true, Hour = 12, Items = new (int, int)[] { (ItemID.IronPickaxe, 1) } },
		new("Boat", 26, 27) { IsAtHome = true, Hour = 12, Items = new (int, int)[] { (ItemID.WorkBench, 1), (ItemID.Wood, 100), (ItemID.Rope, 10) } },
		new("Gears", 28, 29, 41, 45, 46, 47, 49, 56) { World = "Island", Target = "winch", IsSafe = true },
		new("Goblins", 35, 36, 37, 38, 40, 59, 60, 61, 62, 113, 114) { IsAtHome = true, Hour = 12, IsSafe = true, Items = new (int, int)[] { (ItemID.TerraBlade, 1) } },
		new("People", 74, 75, 76, 77, 78) { IsAtHome = true, Hour = 12, Items = new (int, int)[] { (ItemID.IronBroadsword, 1) } },
		new("Raid", 79, 80, 91) { World = Coast, Target = "forest", Hour = 9, IsSafe = true, Items = new (int, int)[] { (ItemID.TerraBlade, 1) } },
		new("Coast", 81, 82, 83, 84, 87, 90, 111) { World = Coast, Hour = 9 },
		new("Night", 85) { World = Coast, Target = "market", Hour = 19 },
		new("Festival", 86) { World = Coast, Target = "market", Hour = 12 },
		new("Work", 88) { World = Coast, Target = "Beekeeper", Hour = 9 },
		new("Sheep", 89) { World = Coast, Target = "sheep", Hour = 9 },
		new("Repair", 93) { World = Coast, Target = "farming", Hour = 9, Items = new (int, int)[] { (ItemID.Dynamite, 10) } },
		new("House", 94, 97, 102) { World = Coast, Target = "market", Hour = 9 },
		new("Miner", 95) { World = Coast, Target = "Miner", Hour = 9, Gold = 100 },
		new("Guard", 96) { World = Coast, Target = "Guard", Hour = 9, Gold = 100 },
		new("Herbs", 98) { World = Coast, Target = "garden", Hour = 9 },
		new("Crowd", 99) { IsAtHome = true, Hour = 12, IsSafe = true, Items = new (int, int)[] { (ItemID.TerraBlade, 1), (ItemID.Tsunami, 1), (ItemID.WoodenArrow, 999) } },
		new("Ropes", 92, 100, 101) { IsAtHome = true, Hour = 19.6f, IsSafe = true, Items = new (int, int)[] { (ItemID.Rope, 99), (ItemID.Wood, 200) } },
		new("Digger", 103, 104) { IsAtHome = true, Hour = 12, IsSafe = true, Items = new (int, int)[] { (ItemID.IronPickaxe, 1), (ItemID.Wood, 200) } },
		new("Flag", 105, 106, 107) { World = Coast, Target = "farming", Hour = 9, Items = new (int, int)[] { (ItemID.WorkBench, 1), (ItemID.Wood, 110), (ItemID.Silk, 3), (ItemID.IronPickaxe, 1) } },
		new("Walls", 108, 109) { World = Coast, Target = "farming", Hour = 9, Items = new (int, int)[] { (ItemID.StoneWall, 200) } },
		new("Renew", 110, 112) { World = Coast, Hour = 9, Items = new (int, int)[] { (ItemID.IronPickaxe, 1) } },
		new("Talk", 115, 116) { World = Coast, Target = "Farmer", Hour = 9, Gold = 100 },
		new("Town", 117, 118, 119, 120, 127) { World = Deep, Hour = 9 },
		new("Defence", 121, 122) { World = Deep, Target = "loophole", Hour = 9, IsSafe = true, Items = new (int, int)[] { (ItemID.Dynamite, 10) } },
		new("Mayor", 123, 126) { World = Deep, Target = "Mayor", Hour = 9 },
		new("Taxes", 124) { World = Deep, Target = "TaxCollector", Hour = 8 },
		new("Meals", 125) { World = Deep, Target = "table", Hour = 11.8f },
		new("Armour", 128, 134) { World = Coast, Target = "Farmer", Hour = 9, Items = new (int, int)[] { (ItemID.IronHelmet, 1), (ItemID.IronChainmail, 1), (ItemID.IronGreaves, 1), (ItemID.CopperHelmet, 1) } },
		new("Lands", 130, 131) { World = Wide, Target = "village", Hour = 9 },
		new("Trees", 132) { World = Wide, Target = "Woodcutter", Hour = 9 },
		new("Ore", 133) { World = Deep, Target = "Miner", Hour = 9 },
		new("Thief", 135) { World = Coast, Target = "market", Hour = 9, Gold = 500, Items = new (int, int)[] { (ItemID.IronBroadsword, 1) }, Then = player => player.GetModPlayer<Pickpocket>().Expect() },
		new("War", 136, 137) { World = Wide, Target = "Guard", Hour = 9 },
		new("Voyage", 138, 139) { World = Wide, Target = "pier", Hour = 9 },
		new("Furniture", 140) { World = Deep, Target = "Mayor", Hour = 9 },
		new("Altar", 143, 144, 145) { World = Coast, Target = "market", Hour = 9, Items = new (int, int)[] { (ModContent.ItemType<RevivalAltar>(), 1), (ItemID.TerraBlade, 1), (ItemID.IronPickaxe, 1), (ItemID.Dynamite, 10) } },
		new("Law", 146, 147, 148) { World = Coast, Target = "market", Hour = 9, Gold = 20, Items = new (int, int)[] { (ItemID.MoltenPickaxe, 1) } },
	};

	/// <summary>Not on the ground: the player is brought away in the next moment, and it would stay behind.</summary>
	internal static void PutIntoBag(Player player, int type, int count)
	{
		var item = new Item(type);
		while (count > 0)
		{
			Item part = item.Clone();
			part.stack = Math.Min(count, item.maxStack);
			count -= part.stack;
			Item rest = player.GetItem(player.whoAmI, part, GetItemSettings.NPCEntityToPlayerInventorySettings);
			if (!rest.IsAir) // The bag is full.
				player.QuickSpawnItem(player.GetSource_Misc("Ready"), rest, rest.stack);
		}
	}

	public void Apply(Player player)
	{
		if (Hour is float hour)
			Guide.SetTime(hour);
		ActivePowers.God |= IsSafe;
		foreach ((int item, int count) in Items)
		{
			int missing = count - player.CountItem(item, count);
			if (missing > 0)
				PutIntoBag(player, item, missing);
		}
		if (Gold > 0)
			MoneyCommand.Give(player, Gold);
		Then?.Invoke(player);
	}
}

/// <summary><c>/ready 128</c> prepares check 128 of the list for people who test. Without a number: what there is.</summary>
public class ReadyCommand : ModCommand
{
	public override string Command => "ready";
	public override CommandType Type => CommandType.Chat;
	public override string Usage => "/ready <number>";

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		string word = args.FirstOrDefault() ?? "";
		Preparation chosen = Preparation.All.FirstOrDefault(one => one.Name.Equals(word, StringComparison.OrdinalIgnoreCase) || int.TryParse(word, out int number) && one.Checks.Contains(number));
		if (Main.netMode != NetmodeID.SinglePlayer)
			caller.Reply(Mod.GetLocalization("Guide.Alone").Value);
		else if (chosen != null)
			Guide.Prepare(chosen);
		else
			caller.Reply(Mod.GetLocalization("Guide.Checks").Format(string.Join(", ", Preparation.All.SelectMany(one => one.Checks).Order())), Color.LightGray);
	}
}

/// <summary>Lets somebody rob the player for certain, instead of waiting for a wicked person and for luck.</summary>
public class Pickpocket : ModPlayer
{
	private const int Longest = 1200;

	private int left;

	public void Expect() => left = Longest;

	public override void PostUpdate()
	{
		if (left <= 0 || Main.netMode != NetmodeID.SinglePlayer || --left % 60 != 0 || left > Longest - 180 || Atlas.At(Player.Center) is not Place here)
			return;
		var people = here.Get<Population>();
		Persona thief = people.All.Where(who => who.Order == null && who.Down <= 0 && !who.Job.Governs && people.BodyOf(who) != null).MinBy(who => people.BodyOf(who).Distance(Player.Center));
		if (thief == null)
			return;
		here.Get<Mischief>().Begin(thief, Player);
		left = 0;
	}
}
