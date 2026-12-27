using System;
using System.Linq;
using ClassKit.Game;
using Infuser.Core;
using Infuser.Medicine;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace Infuser.Chair;

/// <summary>Sounds, sparks, glow and shaking.</summary>
public static class Effects
{
	private const float Near = 1000; // Pixels in which the strike shakes the screen.

	public static void StageBegins(Player player, Stage stage, Drug drug)
	{
		Vector2 place = player.Center;
		switch (stage)
		{
			case Stage.Clamp:
				SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.4f }, place);
				break;
			case Stage.Reach:
				SoundEngine.PlaySound(SoundID.Item149 with { Pitch = -0.2f }, place);
				break;
			case Stage.Charge:
				SoundEngine.PlaySound(SoundID.Item93 with { Volume = 0.6f }, place);
				break;
			case Stage.Blast:
				Strike(player, drug);
				break;
			case Stage.Release:
				SoundEngine.PlaySound(SoundID.Unlock with { Pitch = 0.3f }, place);
				break;
		}
	}

	private static void Strike(Player player, Drug drug)
	{
		SoundEngine.PlaySound(SoundID.Item122, player.Center);
		SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.6f, Pitch = -0.3f }, player.Center);
		for (int i = 0; i < 36; i++)
		{
			Vector2 side = (MathHelper.TwoPi * i / 36).ToRotationVector2();
			Dust.NewDustPerfect(player.Center + side * 14, DustID.TintableDustLighted, side * Main.rand.NextFloat(4, 8), 0, drug.Colors[i % 2 + 2], 1.4f).noGravity = true;
		}
		if (InfuserConfig.Mine.Shake && Main.LocalPlayer.Distance(player.Center) < Near)
			Main.instance.CameraModifiers.Add(new PunchCameraModifier(player.Center, new Vector2(0.3f, 1), 9, 8, 24, Near, "Infuser"));
	}

	/// <summary>How bright the player shines: rises while the medicine flows, jumps at the strike and fades.</summary>
	public static float Shine(Sitter sitter) => sitter.Injection.Stage switch
	{
		Stage.Charge => 0.35f * sitter.Injection.Progress,
		Stage.Blast => MathF.Pow(1 - sitter.Injection.Progress, 1.5f),
		_ => 0,
	};

	internal static void DrawGlow(SpriteBatch batch, Sitter sitter)
	{
		float shine = Shine(sitter);
		Texture2D glow = ModContent.Request<Texture2D>("Infuser/Art/Glow", AssetRequestMode.ImmediateLoad).Value;
		Color color = sitter.Drug.Colors[3] * (shine * (InfuserConfig.Mine.Flash ? 0.9f : 0.3f));
		color.A = 0; // Adds light.
		batch.Draw(glow, sitter.Player.Center - Main.screenPosition, null, color, 0, glow.Size() / 2, InfuserConfig.Mine.Flash ? 3 + 5 * shine : 3, SpriteEffects.None, 0);
		Lighting.AddLight(sitter.Player.Center, sitter.Drug.Colors[3].ToVector3() * shine * 2);
	}
}

/// <summary>The body jumps when the medicine strikes and shines.</summary>
public class ShiningBody : PlayerDrawLayer
{
	public override Position GetDefaultPosition() => PlayerDrawLayers.AfterLastVanillaLayer;

	public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
		=> drawInfo.shadow == 0 && !Main.gameMenu && Effects.Shine(drawInfo.drawPlayer.GetModPlayer<Sitter>()) > 0;

	protected override void Draw(ref PlayerDrawSet drawInfo)
	{
		Sitter sitter = drawInfo.drawPlayer.GetModPlayer<Sitter>();
		float shine = Effects.Shine(sitter) * (InfuserConfig.Mine.Flash ? 1 : 0.3f);
		Color color = Color.Lerp(sitter.Drug.Colors[3], Color.White, shine) * shine;
		color.A = 0; // The same pictures once more, but adding light.
		int count = drawInfo.DrawDataCache.Count;
		for (int i = 0; i < count; i++)
		{
			DrawData copy = drawInfo.DrawDataCache[i];
			copy.color = color;
			drawInfo.DrawDataCache.Add(copy);
		}
	}
}

/// <summary>Burning eyes, after an injection and as long as a bar of a drug is released.</summary>
public class ShiningEyes : PlayerDrawLayer
{
	public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

	private static (Drug Drug, float Strength) Look(Player player)
	{
		Sitter sitter = player.GetModPlayer<Sitter>();
		if (sitter.Injection.Stage == Stage.Blast)
			return (sitter.Drug, Math.Min(1, 2 - 2 * sitter.Injection.Progress));
		DrugMeter meter = player.Build().Meters.OfType<DrugMeter>().FirstOrDefault(meter => player.Build().Gauge(meter).Released);
		return meter == null ? (null, 0) : (meter.Drug, 0.75f + 0.25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9));
	}

	public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
		=> drawInfo.shadow == 0 && !Main.gameMenu && !drawInfo.drawPlayer.dead && Look(drawInfo.drawPlayer).Strength > 0;

	protected override void Draw(ref PlayerDrawSet drawInfo)
	{
		Player player = drawInfo.drawPlayer;
		(Drug drug, float strength) = Look(player);
		Vector2 place = new Vector2(
			(int)(drawInfo.Position.X - Main.screenPosition.X - player.bodyFrame.Width / 2 + player.width / 2),
			(int)(drawInfo.Position.Y - Main.screenPosition.Y + player.height - player.bodyFrame.Height + 4)) + player.headPosition + drawInfo.headVect;
		place += Main.OffsetsPlayerHeadgear[player.bodyFrame.Y / player.bodyFrame.Height]; // The head moves while walking.
		Color light = drug.Colors[3] * strength;
		light.A = 0;
		Add(ref drawInfo, "Eyes", light);
		Add(ref drawInfo, "EyesMiddle", Color.White * strength);

		void Add(ref PlayerDrawSet info, string file, Color color)
		{
			Texture2D picture = ModContent.Request<Texture2D>("Infuser/Art/" + file, AssetRequestMode.ImmediateLoad).Value;
			info.DrawDataCache.Add(new DrawData(picture, place, null, color, player.headRotation, info.headVect, 1, info.playerEffect, 0));
		}
	}
}

public class Jolt : ModPlayer
{
	public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
	{
		if (Main.gameMenu || Player.GetModPlayer<Sitter>() is not { Injection.Stage: Stage.Blast } sitter)
			return;
		float left = 1 - sitter.Injection.Progress;
		int time = sitter.Injection.Time;
		drawInfo.Position += new Vector2(time / 2 % 2 == 0 ? 2 : -2, time < 8 ? -4 : 0) * (left * left > 0.25f ? 1 : 0);
	}
}
