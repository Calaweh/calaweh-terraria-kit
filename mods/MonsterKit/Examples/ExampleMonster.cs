using MonsterKit.Core;
using MonsterKit.Game;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Examples;

/// <summary>Shared by the examples: looks like a vanilla monster and never appears naturally. Use <c>/monsters</c> to try them.</summary>
public abstract class ExampleMonster(int looksLike) : ModNPC, ICoordinatedMonster
{
	protected const float Speed = 5;

	public abstract MonsterTraits Traits { get; }

	public override string Texture => "Terraria/Images/NPC_" + looksLike;

	/// <summary>The monster of the game whose banner and drops it shares.</summary>
	protected virtual int Kin => looksLike;

	/// <summary>Whether the bestiary has an entry for it, with the text "Bestiary.(its name)".</summary>
	protected virtual bool IsInBestiary => false;

	public override void SetStaticDefaults()
	{
		Main.npcFrameCount[Type] = Main.npcFrameCount[looksLike];
		if (!IsInBestiary)
			NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
	}

	public override void SetDefaults()
	{
		NPC.width = 30;
		NPC.height = 30;
		NPC.lifeMax = 60;
		NPC.damage = 15;
		NPC.defense = 4;
		NPC.knockBackResist = 0.5f;
		NPC.noGravity = true;
		NPC.noTileCollide = true;
		NPC.HitSound = SoundID.NPCHit1;
		NPC.DeathSound = SoundID.NPCDeath1;
		AnimationType = looksLike;
		Banner = Item.NPCtoBanner(Kin);
		BannerItem = Item.BannerToItem(Banner);
	}

	public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
	{
		if (IsInBestiary)
			entry.Info.AddRange(new IBestiaryInfoElement[] { BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Invasions.Goblins, new FlavorTextBestiaryInfoElement(Mod.GetLocalizationKey("Bestiary." + Name)) });
	}

	public override void ModifyNPCLoot(NPCLoot loot)
	{
		foreach (IItemDropRule rule in Main.ItemDropsDB.GetRulesForNPCID(Kin, false))
			loot.Add(rule);
	}

	public override void AI() => Movement.Fly(NPC, Speed, acceleration: 0.2f);
}
