using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace HotReload;

// The game fixes the number of monsters, items and so on while it loads. These places are kept free for what is added later, see Slots.

[Autoload(false)]
internal class SpareNPC(int number) : ModNPC
{
	public override string Name => "Spare" + number;
	public override string Texture => "Terraria/Images/NPC_1";
	public override LocalizedText DisplayName => LocalizedText.Empty;
	protected override bool CloneNewInstances => true;
	public override void SetStaticDefaults() => NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
	public override void SetDefaults() => NPC.lifeMax = 1;
}

[Autoload(false)]
internal class SpareItem(int number) : ModItem
{
	public override string Name => "Spare" + number;
	public override string Texture => "Terraria/Images/Item_1";
	public override LocalizedText DisplayName => LocalizedText.Empty;
	public override LocalizedText Tooltip => LocalizedText.Empty;
	protected override bool CloneNewInstances => true;
}

[Autoload(false)]
internal class SpareProjectile(int number) : ModProjectile
{
	public override string Name => "Spare" + number;
	public override string Texture => "Terraria/Images/Projectile_1";
	public override LocalizedText DisplayName => LocalizedText.Empty;
	protected override bool CloneNewInstances => true;
}

[Autoload(false)]
internal class SpareTile(int number) : ModTile
{
	public const int MapEntries = 4;

	public override string Name => "Spare" + number;
	public override string Texture => "Terraria/Images/Tiles_0";
	public override void SetStaticDefaults()
	{
		for (int i = 0; i < MapEntries; i++)
			AddMapEntry(Color.Gray);
	}
}

[Autoload(false)]
internal class SpareWall(int number) : ModWall
{
	public override string Name => "Spare" + number;
	public override string Texture => "Terraria/Images/Wall_1";
	public override void SetStaticDefaults()
	{
		for (int i = 0; i < SpareTile.MapEntries; i++)
			AddMapEntry(Color.DimGray);
	}
}

[Autoload(false)]
internal class SpareBuff(int number) : ModBuff
{
	public override string Name => "Spare" + number;
	public override string Texture => "Terraria/Images/Buff_1";
	public override LocalizedText DisplayName => LocalizedText.Empty;
	public override LocalizedText Description => LocalizedText.Empty;
}

[Autoload(false)]
internal class SpareDust(int number) : ModDust
{
	public override string Name => "Spare" + number;
	public override string Texture => null;
}

internal static class Spares
{
	public const int Count = 33; // Of each kind. The last one stays unused.

	private static readonly Func<int, ModType>[] Makers = [n => new SpareNPC(n), n => new SpareItem(n), n => new SpareProjectile(n), n => new SpareTile(n), n => new SpareWall(n), n => new SpareBuff(n), n => new SpareDust(n)];

	public static void Add(Mod mod)
	{
		foreach (Func<int, ModType> make in Makers)
		{
			for (int i = 0; i < Count; i++)
				mod.AddContent(make(i));
		}
	}
}
