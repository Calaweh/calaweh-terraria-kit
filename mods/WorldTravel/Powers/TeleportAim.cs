using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Powers;

/// <summary>Shows where a teleport would end: middle click in the world, right click on the large map.</summary>
[Autoload(Side = ModSide.Client)]
public class TeleportAim : ModSystem
{
	private const int NearSearch = 4, MapSearch = 40, WorldBorder = 42, DashLength = 10, DashGap = 8;

	private Vector2 target; // Top left corner of the player after the teleport.
	private bool visible, possible, middleWasDown, rightWasDown;

	private static Player Player => Main.LocalPlayer;

	public override void PostUpdateEverything()
	{
		bool middle = Main.mouseMiddle, clicked = middle && !middleWasDown;
		middleWasDown = middle;
		visible = ActivePowers.Teleport && !Main.gameMenu && !Main.mapFullscreen && !Player.dead;
		if (!visible)
			return;

		possible = TryFindSpace(Main.MouseWorld, NearSearch, out target);
		if (clicked && possible && !Player.mouseInterface && !Main.drawingPlayerChat)
			Teleport(target);
	}

	/// <summary>Looks for the free space nearest to a point where the player's feet should be.</summary>
	internal static bool TryFindSpace(Vector2 feet, int distance, out Vector2 corner)
	{
		Vector2 wanted = feet - new Vector2(Player.width / 2f, Player.height);
		for (int ring = 0; ring <= distance; ring++)
		{
			for (int i = -ring; i <= ring; i++)
			{
				for (int j = -ring; j <= ring; j += Math.Abs(i) == ring || ring == 0 ? 1 : 2 * ring)
				{
					corner = wanted + new Vector2(i, j) * 16;
					if (IsFree(corner))
						return true;
				}
			}
		}
		corner = wanted;
		return false;
	}

	private static bool IsFree(Vector2 corner)
	{
		Point tile = corner.ToTileCoordinates();
		return WorldGen.InWorld(tile.X, tile.Y, WorldBorder) && !Collision.SolidCollision(corner, Player.width, Player.height);
	}

	internal static void Teleport(Vector2 position)
	{
		Player.RemoveAllGrapplingHooks();
		Player.Teleport(position, TeleportationStyleID.RodOfDiscord);
		Player.velocity = Vector2.Zero;
		Player.fallStart = (int)(position.Y / 16);
		if (Main.netMode == NetmodeID.MultiplayerClient)
			NetMessage.SendData(MessageID.TeleportEntity, number: 0, number2: Player.whoAmI, number3: position.X, number4: position.Y, number5: TeleportationStyleID.RodOfDiscord);
	}

	public override void PostDrawTiles()
	{
		if (!visible)
			return;

		Color color = possible ? new Color(90, 255, 220) : new Color(255, 80, 80);
		float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5);
		var body = new Rectangle((int)(target.X - Main.screenPosition.X), (int)(target.Y - Main.screenPosition.Y), Player.width, Player.height);
		Vector2 from = Player.Center - Main.screenPosition, to = body.Center.ToVector2();

		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		DrawDashes(from, to, color * 0.45f);
		Fill(body, color * (0.15f + 0.15f * pulse));
		int grow = 3 + (int)(pulse * 4);
		body.Inflate(grow, grow);
		DrawCorners(body, color);
		Main.spriteBatch.End();
	}

	private static void DrawDashes(Vector2 from, Vector2 to, Color color)
	{
		float length = Vector2.Distance(from, to), angle = (to - from).ToRotation();
		if (length < 1)
			return;
		Vector2 direction = (to - from) / length;
		float flow = Main.GlobalTimeWrappedHourly * 60 % (DashLength + DashGap); // The dashes run towards the target.
		for (float at = flow; at < length; at += DashLength + DashGap)
			Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, from + direction * at, new Rectangle(0, 0, 1, 1), color, angle, Vector2.Zero, new Vector2(Math.Min(DashLength, length - at), 2), SpriteEffects.None, 0);
	}

	private static void DrawCorners(Rectangle box, Color color)
	{
		const int length = 9, thick = 2;
		foreach (int x in new[] { box.Left, box.Right - length })
		{
			foreach (int y in new[] { box.Top, box.Bottom - thick })
				Fill(new Rectangle(x, y, length, thick), color);
		}
		foreach (int x in new[] { box.Left, box.Right - thick })
		{
			foreach (int y in new[] { box.Top, box.Bottom - length })
				Fill(new Rectangle(x, y, thick, length), color);
		}
	}

	private static void Fill(Rectangle area, Color color) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, new Rectangle(0, 0, 1, 1), color);

	public override void PostDrawFullscreenMap(ref string mouseText)
	{
		bool right = Main.mouseRight, clicked = right && !rightWasDown;
		rightWasDown = right;
		if (!ActivePowers.Teleport || Player.dead)
			return;

		var mouse = new Vector2(Terraria.GameInput.PlayerInput.MouseX, Terraria.GameInput.PlayerInput.MouseY);
		var screen = new Vector2(Terraria.GameInput.PlayerInput.RealScreenWidth, Terraria.GameInput.PlayerInput.RealScreenHeight);
		Vector2 feet = (Main.mapFullscreenPos + (mouse - screen / 2) / Main.mapFullscreenScale) * 16;
		bool free = TryFindSpace(feet, MapSearch, out Vector2 place);
		if (string.IsNullOrEmpty(mouseText))
			mouseText = Mod.GetLocalization(free ? "Powers.tp.MapHint" : "Powers.tp.NoSpace").Value;
		if (!clicked || !free)
			return;
		Main.mapFullscreen = false;
		Teleport(place);
	}
}
