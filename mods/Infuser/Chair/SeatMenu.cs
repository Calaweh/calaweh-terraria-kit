using System;
using System.Collections.Generic;
using System.Linq;
using ClassKit.Game;
using Infuser.Core;
using Infuser.Medicine;
using Infuser.Talents;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.UI;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Infuser.Chair;

/// <summary>The tree of talents. Open whenever the player sits, the chair is ready and the inventory is closed.</summary>
[Autoload(Side = ModSide.Client)]
public class SeatMenu : ModSystem
{
	private static UserInterface window;
	private static Sitter sitter;

	public static string Text(string key, params object[] values) => ModContent.GetInstance<Infuser>().GetLocalization("Menu." + key).Format(values);

	public override void Load() => window = new UserInterface();
	public override void Unload() => (window, sitter) = (null, null);
	public override void OnWorldUnload() => window.SetState(null);

	public override void UpdateUI(GameTime gameTime)
	{
		Sitter now = Main.LocalPlayer.GetModPlayer<Sitter>();
		bool open = now.IsReady && !Main.playerInventory && !Main.LocalPlayer.dead;
		if (open && (window.CurrentState == null || sitter != now))
		{
			sitter = now;
			window.SetState(Build(now));
		}
		else if (!open && window.CurrentState != null)
			window.SetState(null);
		if (open)
			window.Update(gameTime);
	}

	private static UIState Build(Sitter sitter)
	{
		var state = new UIState();
		state.Append(new TalentPanel(sitter) { HAlign = 0.5f, VAlign = 0.16f });
		return state;
	}

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int mouse = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
		if (mouse < 0)
			return;
		layers.Insert(mouse, new LegacyGameInterfaceLayer("Infuser: Talents", () =>
		{
			if (window.CurrentState != null)
				window.Draw(Main.spriteBatch, new GameTime());
			return true;
		}, InterfaceScaleType.UI));
	}
}

internal class TalentPanel : UIPanel
{
	private const int Column = 76, Row = 68, Edge = 20, Top = 44, Least = 340;

	private readonly Sitter sitter;
	private readonly Dictionary<Talent, Vector2> places = new();

	public TalentPanel(Sitter sitter)
	{
		this.sitter = sitter;
		BackgroundColor = new Color(18, 26, 44) * 0.92f;
		BorderColor = new Color(47, 192, 208);
		SetPadding(0);

		List<Talent> talents = TalentRules.All.ToList();
		int[] parents = talents.Select(talent => talent is SeatTalent { Requires.Count: > 0 } seat ? talents.IndexOf(seat.Requires[0]) : -1).ToArray();
		(float Column, int Row)[] tree = Tree.Place(parents);
		float width = Math.Max(Least, Edge * 2 + Column * (tree.Length == 0 ? 1 : tree.Max(place => place.Column) + 1));
		float left = (width - Column * (tree.Length == 0 ? 0 : tree.Max(place => place.Column))) / 2;
		int bottom = Top + Row * (tree.Length == 0 ? 0 : tree.Max(place => place.Row) + 1);
		for (int i = 0; i < talents.Count; i++)
		{
			places[talents[i]] = new Vector2(left + tree[i].Column * Column, Top + Row * (tree[i].Row + 0.5f));
			Append(new TalentButton(sitter, talents[i]).At(places[talents[i]]));
		}

		// Drugs of other mods, which the chair does not give by itself.
		List<Drug> drugs = Drug.All.Where(drug => !drug.GivenAtFirst).ToList();
		for (int i = 0; i < drugs.Count; i++)
			Append(new DrugButton(sitter, drugs[i]).At(new Vector2(width / 2 + (i - (drugs.Count - 1) / 2f) * Column, bottom + Row / 2)));
		Width.Set(width, 0);
		Height.Set(bottom + (drugs.Count > 0 ? Row : 0) + 34, 0);
	}

	public override void Update(GameTime gameTime)
	{
		base.Update(gameTime);
		if (IsMouseHovering)
			Main.LocalPlayer.mouseInterface = true;
	}

	protected override void DrawSelf(SpriteBatch spriteBatch)
	{
		base.DrawSelf(spriteBatch);
		Rectangle area = GetDimensions().ToRectangle();
		int grade = sitter.Seat is Point corner ? ChairTile.Grade(corner) : 1;
		Write(spriteBatch, SeatMenu.Text("Title", grade), new Vector2(area.X + Edge, area.Y + 14), Color.White, 0.9f);
		string points = SeatMenu.Text("Points", TalentRules.PointsLeft(sitter.Player));
		Write(spriteBatch, points, new Vector2(area.Right - Edge - FontAssets.MouseText.Value.MeasureString(points).X * 0.9f, area.Y + 14), new Color(255, 208, 92), 0.9f);
		Write(spriteBatch, SeatMenu.Text("Hint"), new Vector2(area.X + Edge, area.Bottom - 28), Color.Gray, 0.72f);

		foreach ((Talent talent, Vector2 to) in places)
		{
			if (talent is not SeatTalent seat)
				continue;
			foreach (Talent needed in seat.Requires)
			{
				if (places.TryGetValue(needed, out Vector2 from))
					Connect(spriteBatch, area.Location.ToVector2(), from, to, sitter.Player.Build().Talents.Contains(needed) ? new Color(47, 192, 208) : new Color(70, 84, 110));
			}
		}
	}

	/// <summary>Down, to the side, and down again.</summary>
	private static void Connect(SpriteBatch batch, Vector2 corner, Vector2 from, Vector2 to, Color color)
	{
		int middle = (int)(from.Y + to.Y) / 2, left = (int)Math.Min(from.X, to.X), right = (int)Math.Max(from.X, to.X);
		foreach (var line in new Rectangle[] { new((int)from.X - 1, (int)from.Y, 2, middle - (int)from.Y), new(left - 1, middle, right - left + 2, 2), new((int)to.X - 1, middle, 2, (int)to.Y - middle) })
			batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)corner.X + line.X, (int)corner.Y + line.Y, line.Width, line.Height), color);
	}

	private static void Write(SpriteBatch batch, string text, Vector2 place, Color color, float scale)
		=> ChatManager.DrawColorCodedStringWithShadow(batch, FontAssets.MouseText.Value, text, place, color, 0, Vector2.Zero, new Vector2(scale));
}

/// <summary>A square of 48 pixels with a picture.</summary>
internal abstract class SeatButton : UIElement
{
	private const int Size = 48;

	protected readonly Sitter Sitter;

	protected SeatButton(Sitter sitter)
	{
		Sitter = sitter;
		Width.Set(Size, 0);
		Height.Set(Size, 0);
	}

	public SeatButton At(Vector2 middle)
	{
		Left.Set(middle.X - Size / 2, 0);
		Top.Set(middle.Y - Size / 2, 0);
		return this;
	}

	public override void MouseOver(UIMouseEvent evt)
	{
		base.MouseOver(evt);
		SoundEngine.PlaySound(SoundID.MenuTick);
	}

	protected abstract (Color Border, bool Bright, string Tooltip) Look();
	protected abstract void DrawPicture(SpriteBatch batch, Vector2 middle, Color color);

	protected override void DrawSelf(SpriteBatch spriteBatch)
	{
		Rectangle area = GetDimensions().ToRectangle();
		(Color border, bool bright, string tooltip) = Look();
		spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, IsMouseHovering ? Color.White : border);
		area.Inflate(-2, -2);
		spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, bright ? new Color(34, 50, 80) : new Color(20, 24, 38));
		DrawPicture(spriteBatch, area.Center.ToVector2(), bright ? Color.White : new Color(110, 110, 120));
		if (IsMouseHovering)
			UICommon.TooltipMouseText(tooltip);
	}
}

internal class TalentButton : SeatButton
{
	private readonly Talent talent;

	public TalentButton(Sitter sitter, Talent talent) : base(sitter) => this.talent = talent;

	public override void LeftClick(UIMouseEvent evt)
	{
		base.LeftClick(evt);
		if (!Sitter.TryChoose(talent))
			SoundEngine.PlaySound(SoundID.MenuClose);
	}

	public override void RightClick(UIMouseEvent evt)
	{
		base.RightClick(evt);
		if (TalentRules.Remove(Sitter.Player, talent))
			SoundEngine.PlaySound(SoundID.Grab);
	}

	protected override (Color, bool, string) Look()
	{
		Answer answer = Sitter.Ask(talent);
		string reason = answer switch
		{
			Answer.NeedsGrade => SeatMenu.Text("NeedsGrade", ((SeatTalent)talent).Grade),
			Answer.NeedsTalent => SeatMenu.Text("NeedsTalent", string.Join(", ", ((SeatTalent)talent).Requires.Select(needed => needed.DisplayName.Value))),
			_ => SeatMenu.Text(answer.ToString()),
		};
		Color border = answer switch
		{
			Answer.Chosen => new Color(255, 208, 92),
			Answer.Ready => new Color(47, 192, 208),
			_ => new Color(70, 84, 110),
		};
		return (border, answer is Answer.Chosen or Answer.Ready, $"{talent.DisplayName} ({SeatMenu.Text("Cost", talent.Cost)})\n{talent.Description}\n{reason}");
	}

	protected override void DrawPicture(SpriteBatch batch, Vector2 middle, Color color)
	{
		if (talent is SeatTalent seat && ModContent.RequestIfExists(seat.Picture, out ReLogic.Content.Asset<Texture2D> picture, ReLogic.Content.AssetRequestMode.ImmediateLoad))
			batch.Draw(picture.Value, middle, null, color, 0, picture.Size() / 2, 1, SpriteEffects.None, 0);
		else // Talents of other mods have no picture.
			Utils.DrawBorderString(batch, talent.DisplayName.Value[..1], middle, color, 1.1f, 0.5f, 0.4f);
	}
}

internal class DrugButton : SeatButton
{
	private readonly Drug drug;

	public DrugButton(Sitter sitter, Drug drug) : base(sitter) => this.drug = drug;

	public override void LeftClick(UIMouseEvent evt)
	{
		base.LeftClick(evt);
		if (!Sitter.TryTake(drug))
			SoundEngine.PlaySound(SoundID.MenuClose);
	}

	protected override (Color, bool, string) Look()
	{
		bool has = Sitter.Player.Build().IsUnlocked(drug.Meter), can = Sitter.CanTake(drug);
		string reason = has ? SeatMenu.Text("Chosen") : can ? SeatMenu.Text("Ready") : SeatMenu.Text("NeedsGrade", drug.Grade);
		return (has ? new Color(255, 208, 92) : drug.Colors[2], has || can, $"{drug.DisplayName}\n{drug.Meter.Description}\n{reason}");
	}

	protected override void DrawPicture(SpriteBatch batch, Vector2 middle, Color color)
	{
		var glass = new Rectangle((int)middle.X - 6, (int)middle.Y - 14, 12, 28);
		batch.Draw(TextureAssets.MagicPixel.Value, glass, drug.Colors[0]);
		glass.Inflate(-2, -2);
		batch.Draw(TextureAssets.MagicPixel.Value, glass, drug.Colors[2]);
		batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(glass.X + 2, glass.Y + 2, 2, glass.Height - 6), drug.Colors[4]);
	}
}
