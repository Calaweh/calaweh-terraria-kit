using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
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
	private readonly int[] armour;
	private readonly Item tool, weapon, nothing = new();
	private Item hand = new();

	private Look(Persona persona)
	{
		(job, armour) = (persona.Job, persona.Armour);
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
			whoAmI = Main.maxPlayers, // With number 0, other mods take it for the player at this computer.
		};
		(tool, weapon) = (InHand(job.Tool), InHand(persona.Weapon));
		int[] worn = { job.Hats.Length > 0 ? chance.Next(job.Hats) : 0, job.Top, job.Bottom };
		for (int i = 0; i < worn.Length; i++)
		{
			if (armour[i] > 0 || worn[i] > 0)
				model.armor[i] = new Item(armour[i] > 0 ? armour[i] : worn[i]);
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
		if (known.TryGetValue(persona, out Look look) && look.job == persona.Job && look.weapon.type == persona.Weapon && MemoryExtensions.SequenceEqual<int>(look.armour, persona.Armour))
			return look;
		known.AddOrUpdate(persona, look = new Look(persona));
		return look;
	}

	/// <param name="walked">Grows while they walk, null when they stand.</param>
	/// <param name="time">Updates since they began to do this.</param>
	/// <param name="aim">Where they shoot.</param>
	/// <param name="hand">The item they work with, or 0 for the tool of their job.</param>
	public void Draw(SpriteBatch batch, NPC npc, Vector2 screen, Color light, Pose pose, float? walked, int time, Vector2 aim, int hand = 0)
	{
		int legs = walked is float way ? FirstStep + (int)(way / 8) % Steps : 0;
		bool lies = pose == Pose.Lie;
		model.direction = npc.spriteDirection < 0 ? -1 : 1;
		model.sitting.isSitting = pose == Pose.Sit;
		model.sleeping.isSleeping = lies; // Only closes the eyes.
		model.eyeHelper.Update(model);
		model.sleeping.isSleeping = false;
		model.position = new Vector2(npc.Center.X - model.width / 2, npc.Bottom.Y - model.height + npc.gfxOffY + (lies ? 14 : pose == Pose.Sit ? 6 : 0));
		int arms = pose switch
		{
			Pose.Fight => Use(weapon, true, time, aim),
			Pose.Work when hand > 0 => Use(this.hand.type == hand ? this.hand : this.hand = InHand(hand), true, (int)(Main.GameUpdateCount % 100000) + npc.whoAmI * 17, Vector2.Zero),
			Pose.Work => Use(tool, job.Swings, (int)(Main.GameUpdateCount % 100000) + npc.whoAmI * 17, Vector2.Zero),
			_ => Use(nothing, false, 0, Vector2.Zero),
		} ?? (pose == Pose.Talk ? 3 : legs);
		(model.legFrame.Y, model.bodyFrame.Y, model.headFrame.Y) = (legs * FrameHeight, arms * FrameHeight, arms * FrameHeight);
		model.fullRotationOrigin = model.Size / 2;
		Main.PlayerRenderer.DrawPlayer(Main.Camera, model, model.position, lies ? -MathHelper.PiOver2 * model.direction : 0, model.fullRotationOrigin);
	}

	private static Item InHand(int type)
	{
		var item = new Item(type) { noUseGraphic = false };
		if (item.useStyle != ItemUseStyleID.Shoot)
			item.useStyle = ItemUseStyleID.Swing; // Also for things that are not made to be used, such as thread.
		item.useAnimation = Math.Max(item.useAnimation, 15);
		return item;
	}

	/// <summary>Puts something into the hand. The game itself moves and draws it, as for a player who uses this item.</summary>
	/// <returns>The picture of the arms, or null when the hands are free.</returns>
	private int? Use(Item item, bool swings, int time, Vector2 aim)
	{
		int length = item.useAnimation, left = length - time % Defend.Pace(item);
		bool isBow = Defend.IsBow(item);
		if (item.IsAir || swings && left <= 0 && !isBow)
		{
			(model.lastVisualizedSelectedItem, model.itemAnimation) = (nothing, 0);
			return null;
		}
		if (!swings || left <= 0)
			left = length * 2 / 5; // Held in front.
		Main.instance.LoadItem(item.type);
		model.inventory[model.selectedItem] = item;
		(model.lastVisualizedSelectedItem, model.itemAnimation, model.itemAnimationMax, model.itemRotation) = (item, left, length, (aim * model.direction).ToRotation());
		model.ItemCheck_ApplyUseStyle(0, item, model.GetItemDrawFrame(item.type));
		if (isBow) // The same as Player.PlayerFrame.
			return aim.Y < -0.6f ? 2 : aim.Y > 0.6f ? 4 : 3;
		return left < length / 3f ? 3 : left < length * 2 / 3f ? 2 : 1;
	}
}
