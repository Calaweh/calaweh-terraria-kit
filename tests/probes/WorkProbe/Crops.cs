using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Crops;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

/// <summary>A way of growing that PlaceKit does not know: one tile higher with every step.</summary>
public class Climbing : Growing
{
	public override bool Grow(Place place, Crop crop, Point at, float chance)
	{
		if (Main.rand.NextFloat() >= chance)
			return false;
		WorldGen.PlaceTile(at.X, at.Y - 1 - Vine.Height(at), TileID.SilkRope, true, true);
		return true;
	}
}

/// <summary>A crop that PlaceKit does not know, with that way of growing.</summary>
public class Vine : Crop
{
	public const int Full = 4;

	internal static int Height(Point at)
	{
		int height = 0;
		while (height < Full && Main.tile[at.X, at.Y - 1 - height] is { HasTile: true, TileType: TileID.SilkRope })
			height++;
		return height;
	}

	public override int Seed => ItemID.PumpkinSeed;
	public override Growing Growth => ModContent.GetInstance<Climbing>();
	public override int GrowsIn => 20;
	public override int MostInPlace => 3;
	public override int CrowdedWithin => 5;
	public override int Crowded => 1;
	public override bool CanPlantAt(Place place, Point at) => Main.tile[at.X, at.Y] is { HasTile: true, TileType: TileID.Grass } && Enumerable.Range(1, Full).All(up => !Main.tile[at.X, at.Y - up].HasTile);
	public override void Plant(Place place, Point at) => WorldGen.PlaceTile(at.X, at.Y - 1, TileID.SilkRope, true, true);
	public override bool IsYoung(Place place, Point at) => Height(at) is > 0 and < Full;
	public override bool IsGrown(Place place, Point at) => Height(at) == Full;
	public override bool Occupies(Place place, Point tile) => Main.tile[tile.X, tile.Y].TileType == TileID.SilkRope;
	public override int Produce(Place place, Point at) => ItemID.SilkRope;

	public override void Take(Place place, Point at)
	{
		for (int up = Full; up > 0; up--)
			WorldGen.KillTile(at.X, at.Y - up);
	}
}

/// <summary>Spreads through stone, and the people look after it.</summary>
public class Glitter : Crop
{
	public override int Seed => ItemID.Sapphire;
	public override Growing Growth => ModContent.GetInstance<Spreading>();
	public override int GrowsIn => 40;
	public override int MostInPatch => 6;
	public override int MostInPlace => 2;
	public override Point PlantAt(Point at) => at;
	public override bool CanPlantAt(Place place, Point at) => Main.tile[at.X, at.Y] is { HasTile: true, TileType: TileID.Stone } && Main.tile[at.X, at.Y - 1] is { HasTile: false } && Ground.MayDig(place, at.X, at.Y);
	public override void Plant(Place place, Point at) => Main.tile[at.X, at.Y].ResetToType(TileID.Sapphire);
	public override bool IsGrown(Place place, Point at) => Main.tile[at.X, at.Y] is { HasTile: true, TileType: TileID.Sapphire };
	public override bool CanSpreadTo(Place place, Point from, Point to) => Main.tile[to.X, to.Y] is { HasTile: true, TileType: TileID.Stone };
	public override int Produce(Place place, Point at) => ItemID.Sapphire;
}

[Autoload(false)]
public class Endless : Crop
{
	public override int Seed => ItemID.Acorn;
	public override int MostInPatch => 1; // Says nothing about the whole place.
	public override Growing Growth => null;
	public override bool CanPlantAt(Place place, Point at) => true;
}

/// <summary>Everything that grows uses the same base (docs/requirements/CROPS.md).</summary>
public partial class Checks
{
	private static void Surface(ushort type, int deep = 1)
	{
		for (int x = Left - 5; x < Left + Width + 5; x++)
		{
			for (int y = Floor; y < Floor + deep; y++)
				Main.tile[x, y].ResetToType(type);
		}
	}

	private static void Seconds(Place place, int count, Func<bool> until = null)
	{
		for (int i = 0; i < count && until?.Invoke() != true; i++)
			Atlas.UpdateSecond(place);
	}

	private void CheckOwnCrop()
	{
		Place place = Build("farm");
		Surface(TileID.Grass);
		Persona one = Add<Cutter>(place);
		Live(2);
		var (fields, store) = (place.Get<Fields>(), place.Get<Storehouse>());
		Vine vine = ModContent.GetInstance<Vine>();
		store.Nearest(place.Center);
		store.Put(vine.Seed, 1);
		int Standing() => fields.Plots.Count(plot => plot.Crop == vine && Vine.Height(plot.At) > 0);
		int time = Live(200, () => Standing() > 0);
		Say("CR1", "nobody plants the crop of another mod: " + About(place), Standing() == 1 && store.Count(vine.Seed) + one.Bag.Count(vine.Seed) == 0);
		if (Standing() == 0)
			return;
		Point at = fields.Plots[0].At;
		int grew = Live(300, () => vine.IsGrown(place, at));
		Say("CR8", $"its own way of growing does nothing: {Vine.Height(at)}", grew < 300);
		int taken = Live(300, () => Vine.Height(at) < Vine.Full);
		int again = Live(300, () => vine.IsYoung(place, at) && store.Count(ItemID.SilkRope) >= Vine.Full);
		Note($"planted after {time} s, grown after {grew} s, taken after {taken} s, planted again and brought home after {again} s");
		Say("CR8", $"what has grown does not come home, {store.Count(ItemID.SilkRope)}: " + About(place), store.Count(ItemID.SilkRope) >= Vine.Full);
		Say("CR4", "it is not planted again after it was taken: " + About(place), vine.IsYoung(place, at) || vine.IsGrown(place, at));
		store.Put(vine.Seed, 20);
		int most = 0;
		Live(500, () => (most = Math.Max(most, fields.Plots.Count)) > vine.MostInPlace);
		Say("CR3", $"more or less than the most in a place: {most}", most == vine.MostInPlace && Standing() <= vine.MostInPlace);
		Say("CR3", "too close to each other", fields.Plots.All(plot => fields.Plots.All(other => plot == other || Math.Abs(plot.At.X - other.At.X) > vine.CrowdedWithin)));

		// Saving, also of a crop whose mod is missing now.
		var tag = new TagCompound();
		fields.Save(tag);
		var copy = (Fields)Activator.CreateInstance(typeof(Fields));
		tag.GetList<TagCompound>("plots").Add(new TagCompound { ["crop"] = "GoneMod/Gone", ["x"] = 1, ["y"] = 2 });
		copy.Load(tag);
		var second = new TagCompound();
		copy.Save(second);
		Say("CR5", "the fields are not saved", copy.Plots.SequenceEqual(fields.Plots));
		Say("CR5", "a crop whose mod is missing is forgotten", second.GetList<TagCompound>("plots").Any(plot => plot.GetString("crop") == "GoneMod/Gone"));

		// A player has planted something of their own on the same tile.
		typeof(Ground).GetMethod("Note", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { at.X, at.Y - 1 });
		Seconds(place, 20);
		Say("CR6", "what a player has planted there is taken", place.Get<Ground>().IsFromPlayer(at.X, at.Y - 1) && !fields.Plots.Any(plot => plot.At == at));
	}

	private void CheckSpreading()
	{
		Place place = Build("glitter");
		Surface(TileID.Stone, 6);
		Add<Cutter>(place);
		Live(2);
		var (fields, store) = (place.Get<Fields>(), place.Get<Storehouse>());
		Glitter glitter = ModContent.GetInstance<Glitter>();
		store.Nearest(place.Center);
		store.Put(glitter.Seed, 5);
		Live(300, () => fields.Plots.Count == 2);
		int most = 0;
		bool keeps = true;
		for (int i = 0; i < 60; i++)
		{
			Live(10);
			foreach ((Point at, Crop crop) in fields.Plots)
			{
				int tiles = 0;
				for (int x = at.X - 8; x <= at.X + 8; x++)
				{
					for (int y = at.Y - 8; y <= at.Y + 8; y++)
						tiles += Main.tile[x, y] is { HasTile: true, TileType: TileID.Sapphire } ? 1 : 0;
				}
				most = Math.Max(most, tiles);
				keeps &= glitter.IsGrown(place, at);
			}
		}
		Say("CR2", $"spreading does not work, at most {most}: " + About(place), most > 2);
		Say("CR3", $"a patch is larger than it may be: {most}", fields.Plots.Count <= 2 && (most <= glitter.MostInPatch || fields.Plots.Count == 2 && Math.Abs(fields.Plots[0].At.X - fields.Plots[1].At.X) < 17 && most <= 2 * glitter.MostInPatch));
		Say("CR4", "nothing stays of a patch", keeps && fields.Plots.Count > 0);
		Say("CR2", $"what has spread is not brought home: {store.Count(ItemID.Sapphire)}", store.Count(ItemID.Sapphire) > 4);

		try
		{
			new Endless().SetStaticDefaults();
			Say("CR3", "a crop without a limit is accepted", false);
		}
		catch (InvalidOperationException error)
		{
			Say("CR3", "the error does not name the crop", error.Message.Contains(nameof(Endless)));
		}
	}

	private void CheckGemTrees()
	{
		double surface = Main.worldSurface;
		Main.worldSurface = Floor - 60;
		try
		{
			Place place = Build("gems", Left, Width, new Spot("pit", new Point(Left + 30, Floor)));
			Surface(TileID.Stone, 6);
			Persona digger = Add<Digger>(place);
			digger.Bag.Add(ItemID.IronAxe);
			Live(2);
			var (fields, store) = (place.Get<Fields>(), place.Get<Storehouse>());
			store.Nearest(place.Center);
			RubyTree ruby = ModContent.GetInstance<RubyTree>();

			// One of a player, which has always been there.
			var theirs = new Point(Left + 150, Floor);
			ruby.Plant(place, theirs);
			Say("CR6", "the game does not grow the sapling", ruby.IsYoung(place, theirs) && ruby.Growth.Grow(place, ruby, theirs, 1) && ruby.IsGrown(place, theirs));

			foreach (GemTree tree in PlaceContent.All<Crop>().OfType<GemTree>())
			{
				var at = new Point(Left + 100, Floor);
				bool grows = true;
				var got = new Bag();
				for (int i = 0; i < 12 && grows && got.Count(tree.Gem) == 0; i++) // By the rules of the game not every tree has a gem.
				{
					tree.Plant(place, at);
					grows = tree.IsYoung(place, at) && tree.Growth.Grow(place, tree, at, 1) && tree.IsGrown(place, at);
					Hands.Catch(got, null, () => tree.Take(place, at));
				}
				Say("CR6", $"{tree.Name} does not grow or gives the wrong gem: {string.Join(",", got.Items.Select(item => item.Name + item.stack))}", grows && got.Count(tree.Gem) > 0 && !Main.tile[at.X, at.Y - 1].HasTile);
			}

			store.Put(ruby.Seed, 1);
			bool Young() => fields.Plots.Any(plot => ruby.IsYoung(place, plot.At));
			int planted = Live(400, Young);
			Say("CR6", "no miner plants the seed: " + About(place), Young());
			if (!Young())
				return;
			Point own = fields.Plots[0].At;
			while (!ruby.Growth.Grow(place, ruby, own, 1) && planted < 1000)
				planted++;
			Say("CR2", "it does not become a tree", ruby.IsGrown(place, own));
			int Gains() => store.Count(ItemID.Ruby) + store.Count(ItemID.StoneBlock); // Not every tree has a gem.
			int before = Gains();
			SetHour(10);
			int felled = Live(300, () => !ruby.IsGrown(place, own));
			int again = Live(300, () => ruby.IsYoung(place, own) && Gains() > before);
			Note($"gem tree: planted after {planted} s, felled after {felled} s, {store.Count(ItemID.Ruby)} rubies at home and planted again after {again} s");
			Say("CR6", "what falls down does not come home: " + About(place), Gains() > before);
			Say("CR4", "no new gem tree where one was: " + About(place), ruby.IsYoung(place, own) || ruby.IsGrown(place, own));

			// While nobody is there, with seeds of all kinds. The first one of them is made of a gem and an acorn.
			Main.player[0].Center = new Vector2(3000, 3000);
			Seconds(place, 3);
			Say("CR6", "people still have bodies", Body(digger, place) == null);
			store.Put(ItemID.Topaz, 20);
			store.Put(ItemID.Acorn, 20);
			SetHour(10);
			Seconds(place, 900, () => fields.Plots.Any(plot => plot.Crop is TopazTree));
			Say("CR6", "no seed is made of a gem and an acorn", fields.Plots.Any(plot => plot.Crop is TopazTree));
			foreach (GemTree tree in PlaceContent.All<Crop>().OfType<GemTree>().Where(tree => tree is not TopazTree))
				store.Put(tree.Seed, 3);
			int most = 0, felling = 0;
			for (int i = 0; i < 4000; i++)
			{
				SetHour(10);
				int grown = fields.Plots.Count(plot => plot.Crop.IsGrown(place, plot.At));
				Atlas.UpdateSecond(place);
				felling += fields.Plots.Count(plot => plot.Crop.IsGrown(place, plot.At)) < grown ? 1 : 0;
				most = Math.Max(most, fields.Plots.Count);
			}
			Note($"unseen: {most} trees at once, {felling} felled");
			Say("CR6", $"not six gem trees in a place: {most}", most == 6);
			Say("CR6", "nobody fells them while no player is there", felling > 0);
			Say("CR6", "the tree of a player was felled", ruby.IsGrown(place, theirs) && !fields.Plots.Any(plot => plot.At == theirs));
		}
		finally
		{
			Main.worldSurface = surface;
		}
	}

	private void CheckOldCrops()
	{
		Place place = Build("old");
		Surface(TileID.Grass);
		Add<Cutter>(place);
		var (garden, lodes) = (place.Get<Garden>(), place.Get<Lodes>());
		var trees = new List<Vector2> { new(Left + 20, Floor), new(Left + 30, Floor) };
		garden.Load(new TagCompound { ["looked"] = true, ["trees"] = trees });
		var tag = new TagCompound();
		garden.Save(tag);
		Say("CR5", "the trees of an old world are lost", garden.Trees.Count == 2 && tag.GetList<Vector2>("trees").SequenceEqual(trees) && tag.Count == 2);

		// Ripening, in a box as before.
		var box = new Point(Left + 50, Floor - 1);
		WorldGen.PlaceTile(box.X, box.Y, TileID.PlanterBox, true, true);
		Herb herb = PlaceContent.All<Crop>().OfType<Herb>().First(one => one.Seed == Garden.SeedFor(box));
		Say("CR5", "an herb does not belong into its box", herb.CanPlantAt(place, box));
		WorldGen.PlaceTile(box.X, box.Y - 1, TileID.ImmatureHerbs, true, style: herb.Style);
		bool first = herb.Growth.Grow(place, herb, box, 1) && Main.tile[box.X, box.Y - 1].TileType == TileID.MatureHerbs;
		bool second = herb.Growth.Grow(place, herb, box, 1) && Main.tile[box.X, box.Y - 1].TileType == TileID.BloomingHerbs;
		Say("CR2", "an herb does not ripen in two steps and then stop", first && second && !herb.Growth.Grow(place, herb, box, 1) && herb.IsRipe(place, box));

		// Nothing to plant and nothing planted.
		Live(2);
		Main.player[0].Center = new Vector2(3000, 3000);
		Seconds(place, 3);
		var fields = place.Get<Fields>();
		double Cost()
		{
			var watch = Stopwatch.StartNew();
			for (int i = 0; i < 6000; i++)
				fields.UpdateSecond();
			return watch.Elapsed.TotalMilliseconds / 6000;
		}
		Cost();
		double idle = Cost();
		Say("CR7", "a second of a place without crops", idle, 0.02, "ms");
		place.Get<Storehouse>().Nearest(place.Center);
		place.Get<Storehouse>().Put(ModContent.GetInstance<RubyTree>().Seed, 1); // There is no stone for it.
		Cost();
		Say("CR7", "a second of a place that finds no room", Cost(), 0.05, "ms");
		Say("CR7", "an order without anything to do", !place.Get<Board>().All.OfType<TendCrops>().Any());
	}
}
