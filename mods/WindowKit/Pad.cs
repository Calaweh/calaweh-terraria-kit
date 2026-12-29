using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using WindowKit.Core;

namespace WindowKit;

/// <summary>
/// Lets a gamepad use a window: the stick or the cross goes from button to button, A clicks, X is the right button of the mouse, B closes. It does so by moving the mouse, as the game does in its own menus,
/// so a window needs nothing but snap points. The player stands still meanwhile.
/// </summary>
internal static class Pad
{
	private const float Pushed = 0.5f;
	private const int FirstWait = 18, NextWait = 7; // Updates, while the stick is held.

	private static readonly (Buttons Button, System.Numerics.Vector2 Way)[] cross =
	{
		(Buttons.DPadUp, new(0, -1)), (Buttons.DPadDown, new(0, 1)), (Buttons.DPadLeft, new(-1, 0)), (Buttons.DPadRight, new(1, 0)),
	};

	private static Window steered;
	private static int chosen, wait;
	private static System.Numerics.Vector2 pushed;
	private static bool mustRelease;
	private static Vector2? target;

	public static bool IsSteering => target != null;

	/// <returns>False when nobody uses a gamepad, or nothing in the window can be chosen.</returns>
	public static bool Steer(Window window)
	{
		if (!PlayerInput.UsingGamepad)
			return false;
		List<SnapPoint> points = window.Interface.CurrentState.GetSnapPoints();
		if (points.Count == 0)
			return false;
		var places = points.Select(point => new System.Numerics.Vector2(point.Position.X, point.Position.Y)).ToArray();
		GamePadState now = Enum.GetValues<PlayerIndex>().Select(index => GamePad.GetState(index)).FirstOrDefault(state => state.IsConnected);
		if (steered != window || chosen >= places.Length)
		{
			(steered, chosen, wait, pushed) = (window, Steps.First(places), FirstWait, default);
			mustRelease = true; // The button that has opened it must not press something at once.
		}

		System.Numerics.Vector2 way = WayOf(now);
		if (way != pushed || --wait <= 0)
		{
			wait = way != pushed ? FirstWait : NextWait;
			pushed = way;
			if (way != default)
				chosen = Steps.Next(places, chosen, way);
		}
		target = new Vector2(places[chosen].X, places[chosen].Y);
		Point();
		mustRelease &= now.IsButtonDown(Buttons.A) || now.IsButtonDown(Buttons.B) || now.IsButtonDown(Buttons.X);
		(Main.mouseLeft, Main.mouseRight) = (!mustRelease && now.IsButtonDown(Buttons.A), !mustRelease && now.IsButtonDown(Buttons.X));
		if (!mustRelease && now.IsButtonDown(Buttons.B))
			window.Close();
		return true;
	}

	private static System.Numerics.Vector2 WayOf(GamePadState now)
	{
		foreach ((Buttons button, System.Numerics.Vector2 way) in cross)
		{
			if (now.IsButtonDown(button))
				return way;
		}
		Vector2 stick = now.ThumbSticks.Left;
		if (Math.Max(Math.Abs(stick.X), Math.Abs(stick.Y)) < Pushed)
			return default;
		return Math.Abs(stick.X) > Math.Abs(stick.Y) ? new(Math.Sign(stick.X), 0) : new(0, -Math.Sign(stick.Y)); // The stick grows upwards.
	}

	/// <summary>Before each drawing too, because the game sets the mouse again in between.</summary>
	public static void Point()
	{
		if (target is Vector2 place)
			(Main.mouseX, Main.mouseY) = ((int)place.X, (int)place.Y);
	}

	public static void Rest() => (steered, target) = (null, null);
}

/// <summary>Whoever chooses in a window with a gamepad does not walk, jump or fight with the same buttons.</summary>
[Autoload(Side = ModSide.Client)]
internal class Still : ModPlayer
{
	public override void SetControls()
	{
		if (Player.whoAmI != Main.myPlayer || !Pad.IsSteering)
			return;
		Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown = Player.controlJump = false;
		Player.controlUseItem = Player.controlUseTile = Player.controlHook = Player.controlMount = false;
	}
}
