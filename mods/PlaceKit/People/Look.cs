using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace PlaceKit.People;

/// <summary>
/// How somebody looks: a character like those that players create, with hair, skin, clothes and colours chosen by their number, and what their job wears.
/// The game draws it in the same way as a mannequin. This player never enters the world.
/// </summary>
public sealed class Look
{
	private const int FirstStep = 6, Steps = 14; // Pictures of walking.
	private const int StartHairs = 51; // The styles that every new character can have.
	private const int FrameHeight = 56;

	private static readonly int[] bodies =
	{
		PlayerVariantID.MaleStarter, PlayerVariantID.MaleSticker, PlayerVariantID.MaleGangster, PlayerVariantID.MaleCoat, PlayerVariantID.MaleDress,
		PlayerVariantID.FemaleStarter, PlayerVariantID.FemaleSticker, PlayerVariantID.FemaleGangster, PlayerVariantID.FemaleCoat, PlayerVariantID.FemaleDress,
	};

	private static readonly Color[] skins = { new(255, 214, 180), new(255, 188, 146), new(236, 160, 118), new(194, 124, 86), new(146, 92, 66), new(104, 68, 52) };
	private static readonly Color[] hairs = { new(150, 88, 44), new(74, 58, 60), new(216, 130, 48), new(248, 204, 84), new(222, 86, 42), new(206, 210, 220) };
	private static readonly Color[] eyes = { new(60, 110, 180), new(70, 130, 70), new(120, 78, 44), new(80, 80, 96) };
	private static readonly Color[] clothes = { new(214, 66, 58), new(74, 124, 214), new(92, 168, 78), new(240, 178, 62), new(156, 92, 196), new(236, 226, 194), new(122, 132, 172), new(226, 124, 60), new(64, 172, 170) };
	private static readonly Color[] shoes = { new(110, 74, 50), new(74, 62, 60), new(146, 108, 72) };

	private static readonly ConditionalWeakTable<Persona, Look> known = new();

	private readonly Player model;
	private readonly Job job;

	private Look(Persona persona)
	{
		job = persona.Job;
		var chance = new UnifiedRandom(persona.Seed);
		model = new Player
		{
			skinVariant = chance.Next(bodies),
			hair = chance.Next(StartHairs),
			skinColor = chance.Next(skins),
			hairColor = chance.Next(hairs),
			eyeColor = chance.Next(eyes),
			shirtColor = chance.Next(clothes),
			underShirtColor = chance.Next(clothes),
			pantsColor = chance.Next(clothes),
			shoeColor = chance.Next(shoes),
			isDisplayDollOrInanimate = true,
		};
		int[] worn = { job.Hats.Length > 0 ? chance.Next(job.Hats) : 0, job.Top, job.Bottom };
		for (int i = 0; i < worn.Length; i++)
		{
			if (worn[i] > 0)
				model.armor[i] = new Item(worn[i]);
		}
		// What the game does for a mannequin. Once is enough, because they never change their clothes.
		model.ResetEffects();
		model.ResetVisibleAccessories();
		model.UpdateDyes();
		model.DisplayDollUpdate();
		model.PlayerFrame();
	}

	public static Look Of(Persona persona)
	{
		if (known.TryGetValue(persona, out Look look) && look.job == persona.Job)
			return look;
		known.AddOrUpdate(persona, look = new Look(persona));
		return look;
	}

	/// <param name="walked">Grows while they walk, null when they stand.</param>
	public void Draw(SpriteBatch batch, NPC npc, Vector2 screen, Color light, Pose pose, float? walked)
	{
		int legs = walked is float way ? FirstStep + (int)(way / 8) % Steps : 0, swing = (int)((Main.GameUpdateCount / 12 + (uint)npc.whoAmI) % 4);
		int arms = pose switch
		{
			Pose.Work => job.Swings ? new[] { 2, 3, 4, 3 }[swing] : 3,
			Pose.Talk => 3,
			_ => legs,
		};
		bool lies = pose == Pose.Lie;
		(model.legFrame.Y, model.bodyFrame.Y, model.headFrame.Y) = (legs * FrameHeight, arms * FrameHeight, arms * FrameHeight);
		model.direction = npc.spriteDirection < 0 ? -1 : 1;
		model.sitting.isSitting = pose == Pose.Sit;
		model.sleeping.isSleeping = lies; // Only closes the eyes.
		model.eyeHelper.Update(model);
		model.sleeping.isSleeping = false;
		model.position = new Vector2(npc.Center.X - model.width / 2, npc.Bottom.Y - model.height + npc.gfxOffY + (lies ? 14 : pose == Pose.Sit ? 6 : 0));

		if (pose == Pose.Work && job.Tool > 0)
			DrawTool(batch, screen, light, arms);
		model.fullRotationOrigin = model.Size / 2;
		Main.PlayerRenderer.DrawPlayer(Main.Camera, model, model.position, lies ? -MathHelper.PiOver2 * model.direction : 0, model.fullRotationOrigin);
	}

	/// <summary>Behind the front arm, held at its lower left corner like all tools of the game.</summary>
	private void DrawTool(SpriteBatch batch, Vector2 screen, Color light, int arms)
	{
		Main.instance.LoadItem(job.Tool);
		Texture2D picture = TextureAssets.Item[job.Tool].Value;
		Rectangle source = Main.itemAnimations[job.Tool]?.GetFrame(picture) ?? picture.Bounds;
		(Vector2 hand, float turn) = arms switch
		{
			2 => (new Vector2(6, -10), -0.3f),
			4 => (new Vector2(6, 6), 1.3f),
			_ => (new Vector2(8, 0), job.Swings ? 0.6f : 0),
		};
		hand.X *= model.direction;
		var origin = new Vector2(model.direction > 0 ? 2 : source.Width - 2, source.Height - 2);
		batch.Draw(picture, (model.Center + hand - screen).Floor(), source, light, turn * model.direction, origin, Math.Min(1, 40f / Math.Max(source.Width, source.Height)),
			model.direction > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
	}
}
