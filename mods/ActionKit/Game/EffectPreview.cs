using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Drawing;
using Terraria.Graphics.CameraModifiers;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>
/// Shows the effects that the game brings, one after the other, so that somebody can choose which to use.
/// Only on the computer of who asks, and nothing in the world changes.
/// </summary>
public class EffectPreview : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "fx";
	public override string Usage => "/fx [number] | next | back | auto | stop";
	public override string Description => Mod.GetLocalization("Fx.Description").Value;

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		var list = EffectShow.All;
		string word = args.FirstOrDefault()?.ToLowerInvariant() ?? "";
		int number = 0;
		if (word == "stop")
			EffectShow.Stop();
		else if (word == "auto")
			EffectShow.Auto(EffectShow.Chosen);
		else if (word == "next" || word == "back" || int.TryParse(word, out number) && number >= 1 && number <= list.Count)
		{
			int chosen = EffectShow.Chosen;
			EffectShow.Show(word == "next" ? (chosen + 1) % list.Count : word == "back" ? (Math.Max(chosen, 0) + list.Count - 1) % list.Count : number - 1);
		}
		else
		{
			int first = 1;
			foreach (IGrouping<string, EffectShow.Effect> group in list.GroupBy(effect => effect.Group))
			{
				caller.Reply($"{first}-{first + group.Count() - 1}  {EffectShow.NameOf(group.Key)}", Color.LightGray);
				first += group.Count();
			}
			caller.Reply(Mod.GetLocalization("Fx.Help").Value, Color.LightGray);
		}
	}
}

/// <summary>What <see cref="EffectPreview"/> can show, and what of it lasts for a while.</summary>
public class EffectShow : ModSystem
{
	public sealed record Effect(string Group, string Name, Action<Player, Vector2> Play);

	private const int Lasting = 180, Between = 120; // Updates.

	private static List<Effect> all;
	private static Action<int> running;
	private static Action ending;
	private static int left, next = -1, wait;

	/// <summary>What was shown last, or -1.</summary>
	internal static int Chosen { get; private set; } = -1;

	public static IReadOnlyList<Effect> All => all ??= Make();

	internal static string NameOf(string group) => ModContent.GetInstance<ActionKit>().GetLocalization("Fx.Groups." + group).Value;

	internal static void Show(int index)
	{
		Stop();
		Play(index);
	}

	internal static void Auto(int from)
	{
		Stop();
		(next, wait) = (from + 1, 0);
	}

	internal static void Stop()
	{
		ending?.Invoke();
		(running, ending, left, next) = (null, null, 0, -1);
	}

	private static void Play(int index)
	{
		Effect effect = All[Chosen = index];
		Player player = Main.LocalPlayer;
		Main.NewText($"{index + 1}/{All.Count}  {NameOf(effect.Group)}: {effect.Name}", Color.Gold);
		try
		{
			effect.Play(player, player.Center + new Vector2(player.direction * 160, -40));
		}
		catch (Exception error)
		{
			Main.NewText(ModContent.GetInstance<ActionKit>().GetLocalization("Fx.Failed").Format(error.GetType().Name), Color.OrangeRed);
		}
	}

	public override void PostUpdateEverything()
	{
		if (Main.dedServ)
			return;
		if (left > 0)
		{
			running(Lasting - left);
			if (--left == 0)
			{
				ending?.Invoke();
				(running, ending) = (null, null);
			}
		}
		if (next < 0 || --wait > 0)
			return;
		if (next >= All.Count)
		{
			next = -1;
			return;
		}
		ending?.Invoke();
		(running, ending, left) = (null, null, 0);
		wait = Between;
		Play(next++);
	}

	public override void ClearWorld() => Stop();

	public override void Unload() => (all, running, ending) = (null, null, null);

	private static void For(Action<int> each, Action end = null) => (running, ending, left) = (each, end, Lasting);

	private static List<Effect> Make()
	{
		var list = new List<Effect>();
		void Add(string group, string name, Action<Player, Vector2> play) => list.Add(new Effect(group, name, play));

		foreach ((string name, int type) in new[] { ("Torch", DustID.Torch), ("IceTorch", DustID.IceTorch), ("Electric", DustID.Electric), ("MagicMirror", DustID.MagicMirror), ("Blood", DustID.Blood), ("Smoke", DustID.Smoke), ("GemRuby", DustID.GemRuby), ("RainbowMk2", DustID.RainbowMk2) })
		{
			Add("Dust", name, (_, at) => For(time =>
			{
				for (int i = 0; i < 3 && time < 60; i++)
					Dust.NewDustPerfect(at, type, Main.rand.NextVector2Circular(5, 5), 0, default, 1.4f);
			}));
		}

		Add("Gore", "Smoke", (player, at) =>
		{
			for (int i = 0; i < 12; i++)
				Gore.NewGore(player.GetSource_FromThis(), at, Main.rand.NextVector2Circular(4, 4), GoreID.Smoke1 + i % 3, 1.2f);
		});

		foreach (ParticleOrchestraType type in Enum.GetValues<ParticleOrchestraType>().Where(type => type != ParticleOrchestraType.ItemTransfer))
		{
			Add("Ready", type.ToString(), (player, at) => For(time =>
			{
				if (time % 30 == 0 && time < 90)
					ParticleOrchestrator.SpawnParticlesDirect(type, new ParticleOrchestraSettings { PositionInWorld = at, MovementVector = new Vector2(player.direction * 3, 0), IndexOfPlayerWhoInvokedThis = (byte)player.whoAmI });
			}));
		}

		foreach ((string name, int type) in new[] { ("MagicMissile", ProjectileID.MagicMissile), ("Flamelash", ProjectileID.Flamelash), ("RainbowRod", ProjectileID.RainbowRodBullet) })
		{
			Add("Trail", name, (player, _) =>
			{
				var shot = Projectile.NewProjectileDirect(player.GetSource_FromThis(), player.Center, new Vector2(player.direction * 7, -2), type, 0, 0, Main.maxPlayers); // Of nobody: the game would send that of a player to everybody.
				(shot.friendly, shot.hostile, shot.timeLeft) = (false, false, 120);
			});
		}

		foreach ((string name, float strength) in new[] { ("Light", 6f), ("Strong", 20f) })
			Add("Shake", name, (player, _) => Main.instance.CameraModifiers.Add(new PunchCameraModifier(player.Center, Vector2.UnitY, strength, 8, 30, 1000, "ActionKit/fx")));

		foreach (string key in new[] { "Sepia", "BloodMoon", "Sandstorm", "HeatDistortion" })
		{
			Add("Filter", key, (player, _) =>
			{
				bool was = Filters.Scene[key].IsActive();
				For(_ =>
				{
					if (!Filters.Scene[key].IsActive())
						Filters.Scene.Activate(key, player.Center);
				}, () =>
				{
					if (!was)
						Filters.Scene.Deactivate(key);
				});
			});
		}

		foreach (string key in new[] { "Nebula", "Vortex", "Stardust", "Solar", "Slime", "Martian", "Party", "Lantern" })
		{
			Add("Sky", key, (player, _) =>
			{
				bool was = SkyManager.Instance[key].IsActive();
				For(_ =>
				{
					if (!SkyManager.Instance[key].IsActive())
						SkyManager.Instance.Activate(key, player.Center);
				}, () =>
				{
					if (!was)
						SkyManager.Instance.Deactivate(key);
				});
			});
		}

		foreach ((string name, Color color) in new[] { ("White", Color.White), ("Red", Color.Red), ("Green", Color.LimeGreen), ("Blue", Color.DodgerBlue) })
			Add("Light", name, (_, at) => For(_ => Lighting.AddLight(at, color.ToVector3() * 2)));

		Add("Text", "CombatText", (player, _) => CombatText.NewText(player.Hitbox, Color.Orange, 999, true));
		Add("Text", "PopupText", (player, _) => PopupText.NewText(new AdvancedPopupRequest { Text = "PopupText", Color = Color.Cyan, DurationInFrames = 120, Velocity = new Vector2(0, -6) }, player.Top));

		foreach ((string name, SoundStyle sound) in new[] { ("Item1", SoundID.Item1), ("Item14", SoundID.Item14), ("Item29", SoundID.Item29), ("Item35", SoundID.Item35), ("Roar", SoundID.Roar), ("Thunder", SoundID.Thunder) })
			Add("Sound", name, (_, at) => SoundEngine.PlaySound(sound, at));

		foreach ((string name, Color color) in new[] { ("Gold", Color.Gold), ("Ice", Color.LightSkyBlue), ("Violet", Color.MediumPurple) })
			Add("Particle", name, (_, at) => For(time =>
			{
				if (time < 90)
					Effects.Spark(at, color, 4, 5);
			}));
		Add("Warning", "Area", (player, at) => For(time => Warnings.Area(new Rectangle((int)at.X - 96, (int)player.Bottom.Y - 48, 192, 48), time / (float)Lasting)));
		Add("Warning", "Line", (player, _) => For(time => Warnings.Line(player.Center, player.Center + new Vector2(player.direction * 480, 0), 32, time / (float)Lasting)));

		Add("Pixel", "Trail", (player, at) =>
		{
			var trail = new Trail(along => 10 * (1 - along), along => Color.Lerp(Color.MediumPurple, Color.Transparent, along), 30);
			For(time => trail.Follow(at + new Vector2(MathF.Cos(time * 0.09f) * 120, MathF.Sin(time * 0.18f) * 50)), trail.Leave);
		});
		Add("Pixel", "Square", (_, at) => For(time => Canvas.Paint(at, batch => batch.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value, at, new Rectangle(0, 0, 1, 1), Color.Gold, time * 0.03f, new Vector2(0.5f), 60, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0))));
		return list;
	}
}
