using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Game;

/// <summary>
/// An item of the game or of a mod in the hand of a monster. The game itself decides where it is and how far it is turned, as for a player who swings it, so the monster needs no pictures with the item.
/// The monster draws its body, then this, then the arm that holds it, in the picture that <see cref="ArmFor"/> names.
/// </summary>
public sealed class ToolInHand : ILoadable
{
	private const int Length = 60; // Steps of a swing.
	private static readonly Vector2 PlayerSize = new(20, 42);

	private static Player holder;
	private static Item item;

	public void Load(Mod mod)
	{
	}

	public void Unload() => (holder, item) = (null, null);

	/// <summary>Which arm fits: 0 is up and behind the head, 1 is up in front, 2 is straight ahead. The same thirds as for a player.</summary>
	/// <param name="progress">From 0 to 1 through the swing.</param>
	public static int ArmFor(float progress) => progress < 1 / 3f ? 0 : progress < 2 / 3f ? 1 : 2;

	/// <param name="type">The item.</param>
	/// <param name="progress">From 0, where it is lifted, to 1, where it is down.</param>
	/// <param name="shift">From the hand of a player to the hand of this monster, for one that faces right.</param>
	/// <param name="lean">How far the body leans forward in the picture, besides the rotation of the NPC.</param>
	public static void Draw(SpriteBatch batch, NPC npc, Vector2 screen, Color light, int type, float progress, Vector2 shift = default, float lean = 0)
	{
		if (item?.type != type)
			item = new Item(type) { useStyle = ItemUseStyleID.Swing };
		Main.instance.LoadItem(type);
		holder ??= new Player();
		int direction = npc.spriteDirection < 0 ? -1 : 1;
		holder.direction = direction;
		holder.position = new Vector2(npc.Center.X - PlayerSize.X / 2, npc.Bottom.Y - PlayerSize.Y);
		holder.itemAnimationMax = Length;
		holder.itemAnimation = System.Math.Clamp((int)((1 - progress) * Length), 1, Length);
		Rectangle frame = holder.GetItemDrawFrame(type);
		holder.ItemCheck_ApplyUseStyle(0, item, frame);

		Vector2 hand = holder.itemLocation + new Vector2(shift.X * direction, shift.Y);
		Put(batch, npc, screen, light, type, frame, hand, holder.itemRotation, direction, lean * direction);
	}

	/// <summary>On the back, while it is not used. Draw it before the body.</summary>
	/// <param name="place">The lower end of the handle, seen from the middle of a monster that faces right.</param>
	/// <param name="turn">0 is as in the inventory, towards the upper front.</param>
	public static void DrawOnBack(SpriteBatch batch, NPC npc, Vector2 screen, Color light, int type, Vector2 place, float turn)
	{
		Main.instance.LoadItem(type);
		holder ??= new Player();
		int direction = npc.spriteDirection < 0 ? -1 : 1;
		Put(batch, npc, screen, light, type, holder.GetItemDrawFrame(type), npc.Center + new Vector2(place.X * direction, place.Y), turn * direction, direction);
	}

	private static void Put(SpriteBatch batch, NPC npc, Vector2 screen, Color light, int type, Rectangle frame, Vector2 hand, float turn, int direction, float lean = 0)
	{
		hand = npc.Center + (hand - npc.Center).RotatedBy(npc.rotation + lean) + new Vector2(0, npc.gfxOffY); // It leans with the body.
		var origin = new Vector2(direction > 0 ? 0 : frame.Width, frame.Height);
		batch.Draw(TextureAssets.Item[type].Value, (hand - screen).Floor(), frame, npc.GetAlpha(light), npc.rotation + lean + turn, origin, npc.scale, direction > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
	}
}
