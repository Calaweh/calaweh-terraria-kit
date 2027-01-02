using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.Sides;
using Terraria;
using Terraria.GameContent;

namespace PlaceKit.People;

/// <summary>
/// What people say to each other, over their heads. Each computer makes it up by itself, because it changes nothing and need not be the same.
/// </summary>
internal static class Bubbles
{
	private const int Shown = 200, Answers = 150, Near = 7 * 16, Seldom = 1500, Calm = 300;
	private const int LineWidth = 190;

	private sealed class Mouth
	{
		public string Text;
		public int Left; // Updates that the text stays.
		public int Wait = Main.rand.Next(Seldom); // Until they say something again.
		public int Startled;
	}

	private static readonly ConditionalWeakTable<Resident, Mouth> mouths = new();

	public static void Update(Resident who)
	{
		Mouth mouth = mouths.GetOrCreateValue(who);
		mouth.Left = Math.Max(0, mouth.Left - 1);
		mouth.Startled = Math.Max(0, mouth.Startled - 1);
		Player player = Main.LocalPlayer;
		if (player.DistanceSQ(who.NPC.Center) > 1200 * 1200)
			return;

		if (mouth.Startled == 0 && player.itemAnimation > 0 && player.HeldItem.damage > 0 && !War.IsAtWar(player, who.Home)
			&& Math.Abs(player.Center.X + player.direction * 40 - who.NPC.Center.X) < 50 && Math.Abs(player.Center.Y - who.NPC.Center.Y) < 60)
		{
			mouth.Startled = Calm;
			Say(who, "Startled");
			if (who.NPC.velocity.Y == 0)
				who.NPC.velocity.Y = -3;
			return;
		}
		if (--mouth.Wait > 0 || who.Partner() != null)
			return;
		mouth.Wait = (int)(Main.rand.Next(Seldom / 2, Seldom) / Math.Max(0.1f, who.Persona.Temper.Talks));
		bool isDangerous = who.Home.State.IsDangerous;
		if (isDangerous)
			mouth.Wait /= 3;
		Resident other = FindOther(who);
		if (other == null && !isDangerous)
			return;
		Say(who, "Bubble");
		if (other != null && !isDangerous)
		{
			mouths.GetOrCreateValue(other).Wait = Answers;
			if (who.HasArrived && Math.Abs(who.NPC.velocity.X) < 0.1f)
				who.NPC.direction = who.NPC.spriteDirection = other.NPC.Center.X > who.NPC.Center.X ? 1 : -1;
		}
	}

	private static Resident FindOther(Resident who)
	{
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (npc.ModNPC is Resident { IsDown: false } other && other != who && npc.DistanceSQ(who.NPC.Center) < Near * Near)
				return other;
		}
		return null;
	}

	public static void Say(Resident who, string topic)
	{
		if (Remark.Pick(topic, new Talk(Main.LocalPlayer, who, 1)) is not string text)
			return;
		Mouth mouth = mouths.GetOrCreateValue(who);
		mouth.Text = text;
		mouth.Left = Shown;
	}

	public static void Draw(Resident who, SpriteBatch batch, Vector2 screen)
	{
		if (!mouths.TryGetValue(who, out Mouth mouth) || mouth.Left == 0)
			return;
		DrawText(mouth.Text, mouth.Left, who.NPC.Top - screen, batch);
	}

	/// <param name="left">Updates until it is gone.</param>
	/// <param name="above">On the screen. The text ends over it.</param>
	public static void DrawText(string text, int left, Vector2 above, SpriteBatch batch)
	{
		string[] lines = Utils.WordwrapString(text, FontAssets.MouseText.Value, LineWidth, 4, out int last);
		float shown = Math.Min(1, left / 30f);
		Vector2 place = above - new Vector2(0, 26 + 20 * last);
		for (int i = 0; i <= last; i++)
			Utils.DrawBorderString(batch, lines[i], place + new Vector2(0, 20 * i), Color.White * shown, 0.8f, 0.5f);
	}
}
