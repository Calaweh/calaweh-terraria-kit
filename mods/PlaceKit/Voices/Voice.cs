using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Voices;

/// <summary>
/// The mouth of somebody who stands elsewhere, see <see cref="VoicePoints"/>. Because it is an NPC, everything of the game works as with the person: the mouse, smart cursor, gamepad and the distance at which a conversation ends.
/// Nobody can hurt it, and it is never saved.
/// </summary>
public class Voice : ModNPC
{
	private const int Near = 14 * 16, Shown = 240, Again = 60 * 45; // Pixels; updates.

	private string said;
	private int left, wait;

	// These are sent by the game itself.
	private int PersonaId => (int)NPC.ai[0];
	private Place Place => Atlas.ById((int)NPC.ai[1]);

	/// <summary>Who is heard here, or null.</summary>
	public Resident Speaker => Place?.Get<Population>() is Population people && people.ById(PersonaId) is Persona who ? people.BodyOf(who)?.ModNPC as Resident : null;

	/// <summary>Some player talks through it now.</summary>
	public bool IsUsed
	{
		get
		{
			foreach (Player player in Main.ActivePlayers)
			{
				if (player.talkNPC == NPC.whoAmI)
					return true;
			}
			return false;
		}
	}

	public override string Texture => "Terraria/Images/Chat";
	public override string LocalizationCategory => "People";

	internal static int Put(Place place, Point ground, int persona) => NPC.NewNPC(null, ground.X * 16 + 8, ground.Y * 16, ModContent.NPCType<Voice>(), 0, persona, place.Id);

	public override void SetStaticDefaults()
	{
		NPCID.Sets.NoTownNPCHappiness[Type] = true;
		NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
		NPCID.Sets.ImmuneToAllBuffs[Type] = true;
	}

	public override void SetDefaults()
	{
		(NPC.width, NPC.height) = (40, 56);
		(NPC.lifeMax, NPC.damage, NPC.knockBackResist, NPC.npcSlots) = (100, 0, 0, 0);
		(NPC.friendly, NPC.aiStyle, NPC.noGravity, NPC.noTileCollide) = (true, -1, true, true);
		(NPC.dontTakeDamage, NPC.dontTakeDamageFromHostiles, NPC.dontCountMe) = (true, true, true);
	}

	public override bool CheckActive() => false;
	public override bool NeedSaving() => false;
	public override bool CanChat() => Speaker is { IsDown: false };
	public override bool? CanBeHitByItem(Player player, Item item) => false;
	public override bool? CanBeHitByProjectile(Projectile projectile) => false;
	public override bool CanBeHitByNPC(NPC attacker) => false;

	public override void AI()
	{
		NPC.velocity = Vector2.Zero;
		if (Atlas.IsAuthority && Place == null)
		{
			Resident.Vanish(NPC);
			return;
		}
		if (Main.dedServ || Speaker is not Resident speaker)
			return;
		NPC.GivenName = speaker.Persona.DisplayName;
		(left, wait) = (Math.Max(0, left - 1), Math.Max(0, wait - 1));
		// Whoever comes is spoken to first, so that they know that somebody hears them.
		Player player = Main.LocalPlayer;
		if (wait > 0 || player.dead || player.DistanceSQ(NPC.Center) > Near * Near || War.IsAtWar(player, speaker.Home))
			return;
		wait = Again;
		said = Remark.Pick("Voice", new Talk(player, speaker, 1) { Through = NPC.Bottom.ToTileCoordinates() });
		left = said == null ? 0 : Shown;
	}

	public override string GetChat() => Conversation.Begin(Speaker, NPC.Bottom.ToTileCoordinates());
	public override void SetChatButtons(ref string button, ref string button2) => Conversation.SetButtons(ref button, ref button2);
	public override void OnChatButtonClicked(bool firstButton, ref string shopName) => Conversation.Press(firstButton);

	/// <summary>A small speech bubble that moves up and down shows where to click.</summary>
	public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		if (Speaker is not { IsDown: false })
			return false;
		Texture2D picture = TextureAssets.Npc[Type].Value;
		var place = NPC.Center - screenPos + new Vector2(0, MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 2);
		spriteBatch.Draw(picture, place, null, Color.White * 0.85f, 0, picture.Size() / 2, 1, SpriteEffects.None, 0);
		return false;
	}

	public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		if (left > 0)
			Bubbles.DrawText(said, left, NPC.Top - screenPos, spriteBatch);
	}
}

/// <summary>What is called to somebody who stands outside.</summary>
public class WhoIsThere : Remark
{
	public override string Topic => "Voice";
}
