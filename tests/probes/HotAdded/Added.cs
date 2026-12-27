using System;
using System.Collections.Generic;
using System.Linq;
using ClassKit.Game;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;

namespace HotProbe.Added;

// tests/added_test.py gives this file to a running game that has never heard of these things. Numbers between marks change later.

[AutoloadBossHead]
public class Ogre : ModNPC
{
	public override string BossHeadTexture => "Terraria/Images/NPC_Head_Boss_0";
	private int age;
	private readonly List<int> notes = new() { 1 };

	public override string Texture => "Terraria/Images/NPC_1";
	public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 4;
	public override void SetDefaults() { NPC.lifeMax = /*life*/1000/**/; NPC.damage = 5; NPC.width = NPC.height = 20; NPC.aiStyle = -1; NPC.noGravity = true; }
	public override bool CheckActive() => false;
	public override void AI() { age++; NPC.velocity = default; }
	public override void ModifyNPCLoot(NPCLoot loot) => loot.Add(Terraria.GameContent.ItemDropRules.ItemDropRule.Common(ModContent.ItemType<Brick>()));
	public int Age => age * notes[0];
	public int Strength => /*strength*/3/**/;
}

public class Brick : ModItem
{
	public int Written;

	public override string Texture => "Terraria/Images/Item_3";
	public override void SetDefaults() { Item.DefaultToPlaceableTile(ModContent.TileType<Bricks>()); Item.value = /*value*/70/**/; Item.maxStack = 99; }
	public override void SaveData(TagCompound tag) => tag["written"] = Written;
	public override void LoadData(TagCompound tag) => Written = tag.GetInt("written");
	public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Wood, /*wood*/2/**/).Register();
}

public class Bricks : ModTile
{
	public override string Texture => "Terraria/Images/Tiles_38";
	public override void SetStaticDefaults()
	{
		Main.tileSolid[Type] = /*solid*/true/**/;
		Main.tileMergeDirt[Type] = true;
		DustType = ModContent.DustType<Crumb>();
		AddMapEntry(new(200, 30, 30), CreateMapEntryName());
	}
}

public class Statue : ModTile
{
	public override string Texture => "Terraria/Images/Tiles_105";
	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = true;
		TileObjectData.newTile.CopyFrom(TileObjectData.Style2x2);
		TileObjectData.addTile(Type);
	}
}

public class Paper : ModWall { public override string Texture => "Terraria/Images/Wall_4"; }
public class Stone : ModProjectile
{
	public override string Texture => "Terraria/Images/Projectile_1";
	public override void SetDefaults() { Projectile.width = Projectile.height = 8; Projectile.timeLeft = 6000; Projectile.damage = 9; }
}
public class Slow : ModBuff { public override string Texture => "Terraria/Images/Buff_32"; public override void Update(NPC npc, ref int index) => Checker.Buffed++; }
public class Crumb : ModDust { public override string Texture => null; }
public class Say : ModCommand
{
	public override CommandType Type => CommandType.Console;
	public override string Command => "sayhot";
	public override void Action(CommandCaller caller, string input, string[] args) => Console.WriteLine("SAID /*said*/1/**/");
}
public class Visitor : ModPlayer
{
	public int Seen;
	public override void PostUpdate() => Seen++;
}

// Kinds of content that belong to another mod.
public class Shaman : CharacterClass { public override string[] Tags => new[] { "magic" }; }
public class Echo : Bond { public override bool Connects(CharacterClass giver, CharacterClass receiver) => giver.Is("magic"); }
public class Might : Talent { public override int Cost => /*cost*/2/**/; }
public class Fury : Meter { public override int Duration(Player player) => 60; }

public class Checker : ModSystem
{
	private static ModKeybind shout;
	private static int updates, counted; // Would grow twice as fast if the former version still listened.

	public override void Load()
	{
		shout = KeybindLoader.RegisterKeybind(Mod, "Shout", "P");
		On_WorldGen.UpdateWorld += (orig) => { orig(); updates++; };
	}
	public override void PostUpdateEverything() => (counted, updates) = (updates, 0);

	public static int Buffed;
	private int ticks;

	public override void PostUpdateWorld()
	{
		if (++ticks % 30 != 0)
			return;
		int x = Main.spawnTileX + 40, y = 100;
		NPC ogre = Main.npc.FirstOrDefault(n => n.active && n.ModNPC is Ogre);
		if (ticks == 30 && Main.tile[x, y].TileType != ModContent.TileType<Bricks>())
		{
			WorldGen.PlaceTile(x, y, ModContent.TileType<Bricks>(), forced: true);
			WorldGen.PlaceTile(x + 1, y, TileID.Dirt, forced: true);
			WorldGen.PlaceTile(x + 5, y, ModContent.TileType<Bricks>(), forced: true);
			WorldGen.PlaceTile(x + 6, y, ModContent.TileType<Bricks>(), forced: true);
			WorldGen.PlaceObject(x + 5, y - 1, ModContent.TileType<Statue>());
			WorldGen.PlaceWall(x, y + 1, ModContent.WallType<Paper>());
			Item brick = new(ModContent.ItemType<Brick>(), 7);
			((Brick)brick.ModItem).Written = 42;
			Main.chest[Chest.FindEmptyChest(x, y + 5) is >= 0 and int free ? free : 0] = new Chest { x = x, y = y + 5, item = Enumerable.Range(0, 40).Select(i => i == 3 ? brick : new Item()).ToArray() };
			WorldGen.PlaceTile(x, y + 7, TileID.Stone, forced: true);
			WorldGen.PlaceTile(x + 1, y + 7, TileID.Stone, forced: true);
			for (int i = 0; i < 4; i++)
			{
				Tile part = Main.tile[x + i % 2, y + 5 + i / 2];
				part.HasTile = true;
				part.TileType = TileID.Containers;
				part.TileFrameX = (short)(i % 2 * 18);
				part.TileFrameY = (short)(i / 2 * 18);
			}
		}
		if (ogre == null)
		{
			ogre = NPC.NewNPCDirect(new EntitySource_WorldEvent(), x * 16, y * 16 - 400, ModContent.NPCType<Ogre>());
			ogre.life /= 2;
			ogre.AddBuff(ModContent.BuffType<Slow>(), 6000);
			Projectile.NewProjectile(new EntitySource_WorldEvent(), x * 16, y * 16 - 800, 0, 0, ModContent.ProjectileType<Stone>(), 9, 0);
			return;
		}
		Item stored = Main.chest.Where(c => c != null && c.x == x && c.y == y + 5).Select(c => c.item[3]).FirstOrDefault();
		Recipe recipe = Main.recipe.Take(Recipe.numRecipes).SingleOrDefault(r => r.createItem.type == ModContent.ItemType<Brick>());
		Player visitor = Main.player.FirstOrDefault(p => p.active);
		Print("tile", Main.tile[x, y].TileType == ModContent.TileType<Bricks>() && Main.tile[x, y].HasTile);
		Print("statue", Main.tile[x + 5, y - 1].TileType == ModContent.TileType<Statue>() && Main.tile[x + 5, y - 1].HasTile);
		Print("solid", Main.tileSolid[ModContent.TileType<Bricks>()]);
		Print("merge", Main.tileMerge[ModContent.TileType<Bricks>()][TileID.Dirt] || Main.tileMergeDirt[ModContent.TileType<Bricks>()]);
		Print("drop", TileLoader.GetItemDropFromTypeAndStyle(ModContent.TileType<Bricks>()) == ModContent.ItemType<Brick>());
		Print("wall", Main.tile[x, y + 1].WallType == ModContent.WallType<Paper>());
		Print("stack", stored?.ModItem is Brick ? stored.stack : -1);
		Print("written", (stored?.ModItem as Brick)?.Written);
		Print("value", stored?.value);
		Print("wood", recipe?.requiredItem[0].stack);
		Print("life", ogre.lifeMax);
		Print("half", Math.Abs(ogre.life * 2 - ogre.lifeMax) < 3);
		Print("strength", ((Ogre)ogre.ModNPC).Strength);
		Print("age", ((Ogre)ogre.ModNPC).Age);
		Print("ticks", ticks);
		Print("loot", Main.ItemDropsDB.GetRulesForNPCID(ogre.type, false).Count);
		Print("buffed", Buffed > 0);
		Print("stone", Main.projectile.Any(p => p.active && p.ModProjectile is Stone));
		Print("name", ModContent.TryFind("HotProbe/Ogre", out ModNPC found) && found.Type == ogre.type && NPCID.Search.GetName(ogre.type) == "HotProbe/Ogre" && ContentSamples.NpcsByNetId[ogre.type].ModNPC is Ogre);
		Print("global", Watcher.Seen > 0);
		Print("visitor", visitor?.GetModPlayer<Visitor>().Seen > 0);
		Print("guest", visitor?.GetModPlayer<Guest>().Count > 0);
		BuildPlayer build = visitor?.Build();
		Print("cost", Perks.Find<Talent>("HotProbe/Might")?.Cost);
		Print("perks", Perks.All.Count + "/" + Perks.Classes.Count + "/" + Perks.Bonds.Count);
		Print("gauge", build?.Gauge(ModContent.GetInstance<Fury>()) != null && build.Strength<Might>() == 0);
		Print("head", NPCID.Sets.BossHeadTextures[ogre.type] > 0);
		Print("key", shout != null);
		Print("updates", counted);
		Print("numbers", string.Join("/", ogre.type, ModContent.ItemType<Brick>(), ModContent.TileType<Bricks>(), ModContent.TileType<Statue>(), ModContent.WallType<Paper>(), ModContent.ProjectileType<Stone>(), ModContent.BuffType<Slow>(), ModContent.DustType<Crumb>()));
		Console.WriteLine("ADDED end");
	}

	private static void Print(string name, object value) => Console.WriteLine($"ADDED {name} {value}");
}
