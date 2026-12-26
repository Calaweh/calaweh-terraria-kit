using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonsterKit.Game;
using Terraria;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace MonsterProbe;

/// <summary>
/// Plays by itself in a real client and writes down what the player sees. Used by tools/client_test.py.
/// Started with: -join ADDRESS -port PORT -player NAME -probe FILE -probeseconds SECONDS
/// With -probeuncapped the game draws as often as it can, still with 60 updates per second.
/// </summary>
public class ClientProbe : ModSystem
{
	private const int WarmUp = 5 * 60, PositionInterval = 6, HardLimitSeconds = 200;

	private static readonly List<string> Lines = new();
	private static readonly Vector2[] LastPosition = new Vector2[Main.maxNPCs], LastVisible = new Vector2[Main.maxNPCs];
	private static readonly float[] LastSpeed = new float[Main.maxNPCs];
	private static readonly int[] KnownType = new int[Main.maxNPCs];
	private static string file;
	private static int ticks, lastTick, frames;
	private static double drawTime;
	private static bool uncapped, teleports;
	private static int resets;
	private static bool screenshotTaken;
	private static string pictureName;

	public static bool Active => file != null;
	public static int Ticks => ticks;
	private static bool Recording => Active && ticks > WarmUp;

	public override void PostSetupContent()
	{
		if (Main.dedServ || !Program.LaunchParameters.TryGetValue("-probe", out file))
			return;

		uncapped = Program.LaunchParameters.ContainsKey("-probeuncapped");
		if (uncapped)
		{
			DrawTimes.Install();
			MonoModHooks.Add(typeof(GraphicsDeviceManager).GetProperty("SynchronizeWithVerticalRetrace").SetMethod, NeverSynchronize);
		}
		if (Program.LaunchParameters.TryGetValue("-probesmooth", out string limit))
			SmoothProbe.Install(int.Parse(limit));
		if (Program.LaunchParameters.TryGetValue("-probeboat", out string pier))
			BoatProbe.Install(pier);
		teleports = Program.LaunchParameters.ContainsKey("-probeteleport");
		On_Main.DoUpdate += RemoveLimit;
		On_Main.DoDraw += MeasureDraw;
		lastTick = WarmUp + int.Parse(Program.LaunchParameters["-probeseconds"]) * 60;
		PlayerFileData.CreateAndSave(new Player { name = Program.LaunchParameters["-player"] });
		// Never leaves a game window behind, whatever goes wrong.
		new Thread(() =>
		{
			Thread.Sleep(HardLimitSeconds * 1000);
			Environment.Exit(1);
		}) { IsBackground = true }.Start();
	}

	private static void RemoveLimit(On_Main.orig_DoUpdate orig, Main self, ref GameTime time)
	{
		orig(self, ref time);
		if (!uncapped || Main.netMode != 1)
			return;

		Main.FrameSkipMode = Terraria.Enums.FrameSkipMode.Off;
		self.IsFixedTimeStep = SmoothProbe.Limit > 0;
		if (SmoothProbe.Limit > 0)
			self.TargetElapsedTime = TimeSpan.FromSeconds(1.0 / SmoothProbe.Limit);
		GraphicsDevice device = Main.graphics.GraphicsDevice;
		if (device.PresentationParameters.PresentationInterval != PresentInterval.Immediate)
		{
			PresentationParameters settings = device.PresentationParameters.Clone();
			settings.PresentationInterval = PresentInterval.Immediate;
			device.Reset(settings);
			resets++;
		}
	}

	// The game turns vertical sync on again in every update.
	private static void NeverSynchronize(Action<GraphicsDeviceManager, bool> orig, GraphicsDeviceManager self, bool value) => orig(self, false);

	private static void MeasureDraw(On_Main.orig_DoDraw orig, Main self, GameTime time)
	{
		long start = System.Diagnostics.Stopwatch.GetTimestamp();
		if (SmoothProbe.Limit > 0)
			SmoothProbe.BeginFrame();
		orig(self, time);
		if (SmoothProbe.Limit > 0)
			SmoothProbe.EndFrame();
		drawTime += System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
		frames++;
	}

	public override void PostUpdateEverything()
	{
		if (!Active || Main.netMode != 1)
			return;

		ticks++;
		for (int slot = 0; slot < Main.maxNPCs; slot++) // Main.npc has one more, which is not a real monster.
		{
			NPC npc = Main.npc[slot];
			bool known = KnownType[npc.whoAmI] == npc.type;
			KnownType[npc.whoAmI] = npc.active && npc.ModNPC is ICoordinatedMonster ? npc.type : 0;
			if (KnownType[npc.whoAmI] == 0)
				continue;

			Vector2 visible = npc.position + npc.netOffset;
			float speed = npc.velocity.Length();
			if (known && Recording)
			{
				// Movement in one update that its own speed does not explain.
				float jump = Vector2.Distance(visible, LastVisible[npc.whoAmI]) - Math.Max(speed, LastSpeed[npc.whoAmI]);
				if (jump > 1)
					Write("jump", npc, jump);
			}
			if (Recording && ticks % PositionInterval == 0)
				Write("position", npc, visible.X, visible.Y);
			LastPosition[npc.whoAmI] = npc.position;
			LastVisible[npc.whoAmI] = visible;
			LastSpeed[npc.whoAmI] = speed;
		}

		if (Recording && ticks % 60 == 0)
			Lines.Add(string.Create(CultureInfo.InvariantCulture, $"fps {Now} {Main.frameRate} {frames} {drawTime / Math.Max(1, frames):F2}"));
		if (SmoothProbe.Limit > 0 && ticks % 60 == 0)
		{
			string smooth = SmoothProbe.Take();
			if (Recording)
				Lines.Add($"smooth {Now} {smooth}");
		}
		if (teleports && Recording)
		{
			Lines.AddRange(TeleportProbe.Update(ticks, Now));
			if (ticks % PositionInterval == 0)
				foreach (Player player in Main.ActivePlayers)
					Lines.Add(string.Create(CultureInfo.InvariantCulture, $"player {Now} {player.name} {Main.maxTilesX} {player.position.X:F0} {player.position.Y:F0}"));
		}
		if (BoatProbe.Enabled && Recording)
			Lines.AddRange(BoatProbe.Update(ticks, Now));
		if (uncapped && Recording && ticks % 60 == 0)
		{
			PresentInterval interval = Main.graphics.GraphicsDevice.PresentationParameters.PresentationInterval;
			Lines.Add($"times {Now} {DrawTimes.Take()}");
			Lines.Add($"state {Now} active={Main.instance.IsActive} fixed={Main.instance.IsFixedTimeStep} interval={interval} skip={Main.FrameSkipMode} size={Main.screenWidth}x{Main.screenHeight} light={Lighting.Mode} resets={resets}");
		}
		if (ticks % 60 == 0)
		{
			frames = 0;
			drawTime = 0;
		}
		if (teleports ? TeleportProbe.Done : BoatProbe.Enabled ? BoatProbe.Done && pictureName == null : ticks >= lastTick)
		{
			File.WriteAllLines(file + ".part", Lines);
			File.Move(file + ".part", file, true);
			Environment.Exit(0);
		}
	}

	internal static void Corrected(NPC npc)
	{
		if (Recording && KnownType[npc.whoAmI] == npc.type)
			Write("correction", npc, Vector2.Distance(npc.position, LastPosition[npc.whoAmI]));
	}

	public override void PostDrawInterface(SpriteBatch spriteBatch)
	{
		if (Recording && !BoatProbe.Enabled && !screenshotTaken && ticks >= lastTick / 2)
		{
			screenshotTaken = true;
			TakePicture("");
		}
		if (pictureName == null)
			return;

		string name = pictureName;
		pictureName = null;
		GraphicsDevice device = Main.graphics.GraphicsDevice;
		int width = device.PresentationParameters.BackBufferWidth, height = device.PresentationParameters.BackBufferHeight;
		var pixels = new Color[width * height];
		device.GetBackBufferData(pixels);
		using var picture = new Texture2D(device, width, height);
		picture.SetData(pixels);
		using FileStream stream = File.Create(file + name + ".png");
		picture.SaveAsPng(stream, width, height);
	}

	/// <summary>Saves the next frame.</summary>
	internal static void TakePicture(string name) => pictureName = name;

	private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

	private static void Write(string what, NPC npc, params float[] values)
		=> Lines.Add($"{what} {Now} {npc.whoAmI} {npc.ModNPC.Name} {string.Join(" ", Array.ConvertAll(values, v => v.ToString("F1", CultureInfo.InvariantCulture)))}");
}

public class CorrectionProbe : GlobalNPC
{
	// tModLoader only accepts both methods together.
	public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
	{
	}

	// Called right after the position from the server was applied.
	public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
	{
		if (ClientProbe.Active)
			ClientProbe.Corrected(npc);
	}
}

/// <summary>Walks left and right and cannot die.</summary>
public class AutomaticPlayer : ModPlayer
{
	public override void SetControls()
	{
		if (!ClientProbe.Active || BoatProbe.Enabled || Player.whoAmI != Main.myPlayer)
			return;

		// The first and second player walk in different rhythms, so monsters have to choose between them.
		bool right = ClientProbe.Ticks / (180 + 60 * (Player.whoAmI % 2)) % 2 == 0;
		Player.controlRight = right;
		Player.controlLeft = !right;
		Player.controlJump = ClientProbe.Ticks % 50 < 25;
	}

	public override void PreUpdate()
	{
		if (!ClientProbe.Active || Player.whoAmI != Main.myPlayer)
			return;

		Player.statLife = Player.statLifeMax2;
		Player.immune = true;
		Player.immuneTime = 60;
	}
}
