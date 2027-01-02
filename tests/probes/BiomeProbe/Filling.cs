using System;
using System.Collections.Generic;
using System.Linq;
using BiomeKit;
using BiomeKit.Biomes;
using BiomeKit.Hazards;
using BiomeKit.Lands;
using BiomeKit.Life;
using BiomeKit.Looks;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeProbe;

/// <summary>A biome with everything in it.</summary>
public class Orchard : Biome
{
	protected override Trait MakeTrait() => Trait.Tiles(100, 800, TileID.Sunplate);
	protected override Look MakeLook() => new() { Music = MusicID.Jungle, Light = new Color(255, 128, 255), Air = new[] { new Mote(DustID.Snow, 20) }, Torch = ItemID.PinkTorch };
	public override (int Far, int Middle, int Near)? SurfacePictures => (22, 23, 24);
	public override int[] UndergroundPictures => new[] { 1, 2, 3, 4, 5, 6, 7 };
	protected override IEnumerable<Dweller> MakeDwellers() => new[] { new Dweller(NPCID.Bunny, 2), new Dweller(NPCID.Zombie, 5) { When = _ => !Main.dayTime }, new Dweller(NPCID.Goldfish, 1) { When = info => info.Water }, new Dweller(NPCID.Squirrel, 1) { Most = 1 } };
	protected override IEnumerable<Catch> MakeCatches() => new[] { new Catch(ItemID.Honeyfin, 1) };
	protected override IEnumerable<Treasure> MakeTreasures() => new[] { new Treasure(ItemID.Apple, 1, 3, 5), new Treasure(ItemID.Grapes, 0), new Treasure(ItemID.GoldCoin, 1, 1, 1) };
	protected override IEnumerable<Sprout> MakeSprouts() => new[] { new Sprout(TileID.Pumpkins, 3, TileID.Grass) };
	protected override IEnumerable<Exposure> MakeExposures() => new[] { new Exposure(ModContent.GetInstance<Itch>()) { To = Affected.Monsters } };
	protected override Origin MakeOrigin() => new(60, 40) { When = Arrival.ByHand, Build = plot =>
	{
		for (int x = plot.Area.Left; x < plot.Area.Right; x++)
		{
			for (int y = plot.Area.Top; y < plot.Area.Bottom; y++)
			{
				if (y > plot.Area.Center.Y)
					plot.Place(x, y, TileID.Sunplate);
				else
					plot.Dig(x, y);
			}
		}
		Filling.Chest = plot.Chest(plot.Area.Center.X, plot.Area.Center.Y);
		Filling.Ore = plot.Vein(plot.Area.Center.X, plot.Area.Bottom - 10, TileID.Gold, 30);
	} };
	public override float Crowd => 3;
}

/// <summary>Inside it, and above its look.</summary>
public class OldOrchard : Layer
{
	public static bool IsHere;
	public override Biome Of => ModContent.GetInstance<Orchard>();
	public override int Depth => 1;
	protected override Trait MakePlace() => Trait.When(_ => IsHere);
	protected override Look MakeLook() => new() { Music = MusicID.Eerie };
	protected override IEnumerable<Dweller> MakeDwellers() => new[] { new Dweller(NPCID.Wolf, 1) };
	public override bool KeepsOthersOut => true;
}

public static class Filling
{
	public static Chest Chest;
	public static int Ore;

	/// <summary>What the game would take for this player.</summary>
	private static (int Music, int Surface, int Torch) Scene(Player who)
	{
		LoaderManager.Get<SceneEffectLoader>().UpdateSceneEffect(who);
		return (who.CurrentSceneEffect.music.value, who.CurrentSceneEffect.surfaceBackground.value, who.CurrentSceneEffect.biomeTorchItemType.value);
	}

	public static IEnumerable<int> Run()
	{
		(Biome orchard, Biome old) = (ModContent.GetInstance<Orchard>(), ModContent.GetInstance<OldOrchard>());
		Rectangle sky = Probe.Clear(Main.maxTilesX / 2 + 300, 60, 200, 140);
		Probe.Fill(new Rectangle(sky.Center.X - 30, sky.Center.Y - 20, 60, 40), TileID.Dirt);
		Point middle = sky.Center;
		Player who = Seeing.Visitor(middle), nobody = Main.player[Main.myPlayer];
		Main.player[Main.myPlayer] = who;
		try
		{
			// BI11: land with a chest and ore.
			Probe.Is("BI11", "it can be made where there is only land", Grounds.Raise(orchard, middle) == null);
			Probe.Is("BI11", "the chest has what it must have and not what it must not", Chest != null && Chest.item[0].type == ItemID.Apple && Chest.item[0].stack is >= 3 and <= 5 && Chest.item[1].type == ItemID.GoldCoin && Chest.item[2].IsAir);
			int gold = 0;
			for (int x = middle.X - 30; x < middle.X + 30; x++)
			{
				for (int y = middle.Y - 20; y < middle.Y + 20; y++)
					gold += Main.tile[x, y].TileType == TileID.Gold ? 1 : 0;
			}
			Probe.Check("BI11", "tiles of ore that are missing", Math.Abs(30 - gold) + Math.Abs(30 - Ore));

			// BI10: the game takes the look, a layer comes first, a covered one is not seen.
			Reading here = Seeing.Look(who);
			var scene = Scene(who);
			Probe.Is("BI10", "the game takes music, background and torch", here.In(orchard) && scene == (MusicID.Jungle, orchard.Scene.Surface.Slot, ItemID.PinkTorch));
			var slots = new int[7];
			orchard.Scene.Underground.FillTextureArray(slots);
			Probe.Is("BI10", "backgrounds of the game above and below the ground", slots.SequenceEqual(new[] { 1, 2, 3, 4, 5, 6, 7 }) && orchard.Scene.Surface.ChooseFarTexture() == 22);
			var fades = new float[orchard.Scene.Surface.Slot + 2];
			fades[0] = 1;
			for (int i = 0; i < 100; i++)
				orchard.Scene.Surface.ModifyFarFades(fades, 0.05f);
			Probe.Is("BI10", "the old background goes and the new one comes", fades[0] == 0 && fades[orchard.Scene.Surface.Slot] == 1);
			Probe.Is("BI10", "the light changes with the strength", Air.LightOf(orchard, 1).Y < 0.51f && Air.LightOf(orchard, 0.5f).Y is > 0.7f and < 0.8f && Air.LightOf(null, 0) == Vector3.One);
			OldOrchard.IsHere = true;
			here = Seeing.Look(who);
			Probe.Is("BI10", "the layer comes before the whole, and what it does not say stays", Scene(who) is var inside && inside.Music == MusicID.Eerie && inside.Surface == orchard.Scene.Surface.Slot && Air.Best(here) == old);
			OldOrchard.IsHere = false;

			// BI11: who comes.
			here = Seeing.Look(who);
			var pool = new Dictionary<int, float> { [0] = 1 };
			var spawn = new NPCSpawnInfo { Player = who, SpawnTileX = middle.X, SpawnTileY = middle.Y };
			var dwellers = ModContent.GetInstance<Dwellers>();
			bool day = Main.dayTime;
			Main.dayTime = true;
			dwellers.EditSpawnPool(pool, spawn);
			Probe.Is("BI11", "those of the day come, with those of the game", pool.ContainsKey(NPCID.Bunny) && pool.ContainsKey(NPCID.Squirrel) && !pool.ContainsKey(NPCID.Zombie) && !pool.ContainsKey(NPCID.Goldfish) && pool[0] == 1);
			Main.dayTime = false;
			NPC squirrel = Main.npc[NPC.NewNPC(null, middle.X * 16, middle.Y * 16 - 100, NPCID.Squirrel)];
			pool = new() { [0] = 1 };
			dwellers.EditSpawnPool(pool, spawn);
			Main.dayTime = day;
			Probe.Is("BI11", "others at night, and no more than the limit", pool.ContainsKey(NPCID.Zombie) && !pool.ContainsKey(NPCID.Squirrel));
			squirrel.active = false;
			pool = new() { [0] = 1 };
			dwellers.EditSpawnPool(pool, spawn with { Invasion = true });
			Probe.Is("BI11", "nobody during an invasion", pool.Count == 1);
			OldOrchard.IsHere = true;
			Seeing.Look(who);
			pool = new() { [0] = 1 };
			dwellers.EditSpawnPool(pool, spawn);
			Probe.Is("BI11", "a layer can keep the others out", pool[0] == 0 && pool[NPCID.Wolf] > 0);
			OldOrchard.IsHere = false;
			Seeing.Look(who);
			(int rate, int most) = (600, 5);
			dwellers.EditSpawnRate(who, ref rate, ref most);
			Probe.Is("BI11", "more of them, as the biome says", rate < 300 && most > 10);
			NPC model = new();
			model.SetDefaults(NPCID.Wolf);
			bool isHome = orchard.IsHome(model) && old.IsHome(model);
			model.SetDefaults(NPCID.Harpy);
			Probe.Is("BI9", "who comes here is at home, also in the layers", isHome && !orchard.IsHome(model));

			// Fishing.
			(int item, int npc, AdvancedPopupRequest sonar, Vector2 at) = (ItemID.Bass, 0, default(AdvancedPopupRequest), Vector2.Zero);
			var fishing = who.GetModPlayer<Fishing>();
			fishing.CatchFish(new FishingAttempt { inLava = true }, ref item, ref npc, ref sonar, ref at);
			bool notInLava = item == ItemID.Bass;
			for (int i = 0; i < 200 && item == ItemID.Bass; i++)
				fishing.CatchFish(default, ref item, ref npc, ref sonar, ref at);
			bool caught = item == ItemID.Honeyfin;
			item = ItemID.Batfish;
			for (int i = 0; i < 50; i++)
				fishing.CatchFish(new FishingAttempt { questFish = ItemID.Batfish }, ref item, ref npc, ref sonar, ref at);
			Probe.Is("BI11", "its fish is caught, not in lava, and a fish for the angler stays", notInLava && caught && item == ItemID.Batfish);

			// Plants.
			Sprout sprout = orchard.Sprouts[0];
			for (int x = middle.X - 30; x < middle.X + 30; x++)
				Main.tile[x, middle.Y + 1].ResetToType(TileID.Grass);
			for (int i = 0; i < 300; i++)
			{
				int x = middle.X - 15 + Main.rand.Next(30);
				Sprouts.Grow(orchard, sprout, x, middle.Y);
			}
			var plants = new HashSet<Point>();
			for (int x = middle.X - 30; x < middle.X + 30; x++)
			{
				for (int y = middle.Y - 20; y < middle.Y + 20; y++)
				{
					if (Main.tile[x, y] is { HasTile: true, TileType: TileID.Pumpkins } tile)
						plants.Add(new Point(x - tile.TileFrameX % 36 / 18, y - tile.TileFrameY % 36 / 18));
				}
			}
			Probe.Check("BI11", "difference of the plants from their limit", Math.Abs(plants.Count - 3));
			bool refused = false;
			try
			{
				_ = new Sprout(TileID.Pumpkins, 0, TileID.Dirt);
			}
			catch (ArgumentException)
			{
				refused = true;
			}
			Probe.Is("BI7", "a plant without a limit is refused", refused);

			// BI18: everything that one player costs in an update.
			double time = Probe.Time(500, () =>
			{
				_ = Air.Best(here);
				foreach (BiomeScene one in ModContent.GetContent<BiomeScene>())
					_ = one.GetWeight(who) + one.Music;
			});
			Probe.Check("BI18", "looks of one player in an update", time, 0.1, "ms");
			var ground = ModContent.GetInstance<Sprouts>();
			Probe.Check("BI18", "a thousand looks of the game at other tiles", 1000 * Probe.Time(20000, () => ground.RandomUpdate(middle.X, middle.Y - 40, TileID.Stone)), 0.1, "ms");
		}
		finally
		{
			Main.player[Main.myPlayer] = nobody;
		}
		if (Chest != null)
			Main.chest[Array.IndexOf(Main.chest, Chest)] = null;
		Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
		Ecology.Renew();
		yield break;
	}
}
