using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace PlaceKit.People;

/// <summary>
/// All that can be said or done in a conversation, below its text: one column for each <see cref="TopicGroup"/>, and one click for each topic.
/// Whoever plays with a gamepad has the two buttons of the game instead.
/// </summary>
[Autoload(Side = ModSide.Client)]
public class TalkMenu : ModSystem
{
	private const int Column = 208, Head = 30, Row = 26, RowWithPrice = 42, Edge = 12, Gap = 6;
	private const int TextTop = 100, TextWidth = 460, TextRow = 30, MostRows = 10; // Where the game draws what is said.
	private const float Scale = 0.85f, Small = 0.7f;

	private static readonly Color Panel = new Color(40, 45, 92) * 0.9f, Hovered = new Color(96, 112, 190) * 0.8f, Asked = new Color(150, 116, 40) * 0.8f;
	private static readonly Color Title = new(255, 214, 110), Danger = new(255, 130, 118), Price = new(200, 196, 170);

	private static Topic under;

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int talk = layers.FindIndex(layer => layer.Name == "Vanilla: NPC / Sign Dialog");
		if (talk >= 0)
			layers.Insert(talk + 1, new LegacyGameInterfaceLayer("PlaceKit: Topics", Draw, InterfaceScaleType.UI));
	}

	private static bool Draw()
	{
		if (Main.LocalPlayer.TalkNPC?.ModNPC is not Resident body || PlayerInput.UsingGamepad || Main.InGameUI.CurrentState != null)
			return true;
		IReadOnlyList<Topic> topics = Conversation.TopicsWith(body);
		var columns = topics.GroupBy(topic => topic.Group).OrderBy(group => group.Key).Select(group => (Group: group.Key, Topics: group.Select(topic => (Topic: topic, Price: topic.PriceFor(Conversation.Talk))).ToArray())).ToArray();
		if (columns.Length == 0)
			return true;

		int HeightOf(int price) => price > 0 ? RowWithPrice : Row;
		int height = Head + 2 * Edge + columns.Max(column => column.Topics.Sum(one => HeightOf(one.Price)));
		int width = columns.Length * (Column + Gap) - Gap + 2 * Edge;
		Utils.WordwrapString(Main.npcChatText, FontAssets.MouseText.Value, TextWidth, MostRows, out int last);
		var box = new Rectangle((Main.screenWidth - width) / 2, TextTop + (last + 3) * TextRow + Gap, width, height);
		if (box.Bottom > Main.screenHeight) // A long text on a small screen.
			box.Y = Math.Max(0, Main.screenHeight - height);

		SpriteBatch batch = Main.spriteBatch;
		Point mouse = new(Main.mouseX, Main.mouseY);
		Utils.DrawInvBG(batch, box, Panel);
		if (box.Contains(mouse))
			Main.LocalPlayer.mouseInterface = true;
		Topic found = null;
		for (int i = 0; i < columns.Length; i++)
		{
			int x = box.X + Edge + i * (Column + Gap), y = box.Y + Edge;
			Utils.DrawBorderString(batch, Language.GetTextValue("Mods.PlaceKit.Talk.Groups." + columns[i].Group), new Vector2(x + 8, y), Title, 0.95f);
			y += Head;
			foreach ((Topic topic, int price) in columns[i].Topics)
			{
				var row = new Rectangle(x, y, Column, HeightOf(price));
				bool isUnder = row.Contains(mouse);
				found = isUnder ? topic : found;
				if (isUnder || topic == Conversation.Asked)
					batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(row.X, row.Y, row.Width, row.Height - 2), topic == Conversation.Asked ? Asked : Hovered);
				Color color = topic.Group == TopicGroup.Peace ? Danger : Color.White;
				string title = topic.Title.Value;
				float scale = Math.Min(Scale, (Column - 16) / Math.Max(1, FontAssets.MouseText.Value.MeasureString(title).X)); // In every language.
				Utils.DrawBorderString(batch, title, new Vector2(row.X + 8, row.Y + 3), color, scale);
				if (price > 0)
					Utils.DrawBorderString(batch, Main.ValueToCoins(price), new Vector2(row.X + 8, row.Y + 22), Price, Small);
				y += row.Height;
			}
		}
		if (found != under && found != null)
			SoundEngine.PlaySound(SoundID.MenuTick);
		under = found;
		if (found != null && Main.mouseLeft && Main.mouseLeftRelease)
		{
			Main.mouseLeftRelease = false;
			SoundEngine.PlaySound(SoundID.Chat);
			Conversation.Choose(found);
		}
		return true;
	}
}
