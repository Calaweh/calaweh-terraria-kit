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
using WindowKit;

namespace PlaceKit.People;

/// <summary>
/// All that can be said or done in a conversation, below its text: one column for each <see cref="TopicGroup"/>, and one click for each topic.
/// Whoever plays with a gamepad has the two buttons of the game instead.
/// </summary>
[Autoload(Side = ModSide.Client)]
internal class TalkWindow : Window
{
	protected override bool IsAutomatic => true;
	protected override bool ClosesWithInventory => false;
	protected override bool UsesGamepad => false;
	protected override string After => "Vanilla: NPC / Sign Dialog";
	protected override bool MayStay => Conversation.SpeakerOf(Main.LocalPlayer.TalkNPC) != null && !PlayerInput.UsingGamepad && Main.InGameUI.CurrentState == null;

	protected override UIState Build()
	{
		var state = new UIState();
		state.Append(new TalkPanel());
		return state;
	}
}

/// <summary>Drew the window before <see cref="WindowKit"/> did. Does nothing any more.</summary>
[Obsolete("The window is drawn by WindowKit. This will go in a later version.")]
public class TalkMenu : ModSystem
{
	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) { }
}

internal class TalkPanel : UIElement
{
	private const int Column = 208, Head = 30, Row = 26, RowWithPrice = 42, Edge = 12, Gap = 6;
	private const int TextTop = 100, TextWidth = 460, TextRow = 30, MostRows = 10; // Where the game draws what is said.
	private const float Scale = 0.85f, Small = 0.7f;

	private static readonly Color Panel = new Color(40, 45, 92) * 0.9f, Hovered = new Color(96, 112, 190) * 0.8f, Asked = new Color(150, 116, 40) * 0.8f;
	private static readonly Color Title = new(255, 214, 110), Danger = new(255, 130, 118), Price = new(200, 196, 170);

	private (TopicGroup Group, (Topic Topic, int Price)[] Topics)[] columns = Array.Empty<(TopicGroup, (Topic, int)[])>();
	private Topic under;
	private string said;
	private int rows;

	private static int HeightOf(int price) => price > 0 ? RowWithPrice : Row;

	/// <summary>What can be said changes while they talk, and so does the length of the text above.</summary>
	public override void Update(GameTime time)
	{
		base.Update(time);
		if (Conversation.SpeakerOf(Main.LocalPlayer.TalkNPC) is not Resident body)
			return;
		columns = Conversation.TopicsWith(body).GroupBy(topic => topic.Group).OrderBy(group => group.Key).Select(group => (group.Key, group.Select(topic => (topic, topic.PriceFor(Conversation.Talk))).ToArray())).ToArray();
		if (columns.Length == 0)
		{
			Place(Rectangle.Empty);
			return;
		}
		int height = Head + 2 * Edge + columns.Max(column => column.Topics.Sum(one => HeightOf(one.Price)));
		int width = columns.Length * (Column + Gap) - Gap + 2 * Edge;
		if (!ReferenceEquals(said, Main.npcChatText))
			(said, rows) = (Main.npcChatText, Utils.WordwrapStringSmart(Main.npcChatText, Color.White, FontAssets.MouseText.Value, TextWidth, MostRows).Count); // As the game does it, with its tags.
		var box = new Rectangle((Main.screenWidth - width) / 2, TextTop + (rows + 2) * TextRow + Gap, width, height);
		if (box.Bottom > Main.screenHeight) // A long text on a small screen.
			box.Y = Math.Max(0, Main.screenHeight - height);
		Place(box);

		Topic found = TopicAt(new Point(Main.mouseX, Main.mouseY));
		if (found != under && found != null)
			SoundEngine.PlaySound(SoundID.MenuTick);
		under = found;
	}

	private void Place(Rectangle box)
	{
		if (GetDimensions().ToRectangle() == box)
			return;
		Left.Set(box.X, 0);
		Top.Set(box.Y, 0);
		Width.Set(box.Width, 0);
		Height.Set(box.Height, 0);
		Recalculate();
	}

	private Topic TopicAt(Point mouse)
	{
		Rectangle box = GetDimensions().ToRectangle();
		for (int i = 0; i < columns.Length; i++)
		{
			int y = box.Y + Edge + Head;
			foreach ((Topic topic, int price) in columns[i].Topics)
			{
				if (new Rectangle(box.X + Edge + i * (Column + Gap), y, Column, HeightOf(price)).Contains(mouse))
					return topic;
				y += HeightOf(price);
			}
		}
		return null;
	}

	public override void LeftMouseDown(UIMouseEvent what)
	{
		base.LeftMouseDown(what);
		if (TopicAt(what.MousePosition.ToPoint()) is not Topic chosen)
			return;
		Main.mouseLeftRelease = false; // The game must not take the same click for its own buttons.
		SoundEngine.PlaySound(SoundID.Chat);
		Conversation.Choose(chosen);
	}

	protected override void DrawSelf(SpriteBatch batch)
	{
		if (columns.Length == 0)
			return;
		Rectangle box = GetDimensions().ToRectangle();
		Utils.DrawInvBG(batch, box, Panel);
		for (int i = 0; i < columns.Length; i++)
		{
			int x = box.X + Edge + i * (Column + Gap), y = box.Y + Edge;
			Utils.DrawBorderString(batch, Language.GetTextValue("Mods.PlaceKit.Talk.Groups." + columns[i].Group), new Vector2(x + 8, y), Title, 0.95f);
			y += Head;
			foreach ((Topic topic, int price) in columns[i].Topics)
			{
				var row = new Rectangle(x, y, Column, HeightOf(price));
				if (topic == under || topic == Conversation.Asked)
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
	}
}
