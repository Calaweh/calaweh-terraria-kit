using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using ActionKit;
using ActionKit.Game;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ModLoader;

namespace ActionProbe;

/// <summary>The limits and the cost of effects. What they look like needs a picture and a person.</summary>
public partial class Checks
{
	private void CheckEffects()
	{
		const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic;
		FieldInfo shows = typeof(Effects).GetField("Shows", hidden);
		MethodInfo clear = typeof(Effects).GetMethod("Clear", hidden);
		var system = ModContent.GetInstance<Effects>();
		var choice = ActionEffects.Choice;
		(int amount, bool shakes) = (choice.Amount, choice.Shakes);
		Vector2 here = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) / 2;

		Say("Z17", "a server makes effects", Effects.Spark(here, Color.Red, 50) == 0 && !Effects.Ready(ParticleOrchestraType.Excalibur, here) && !Effects.Shake(here, 4) && Effects.Sparks == 0);
		shows.SetValue(null, true);
		(choice.Amount, choice.Shakes) = (100, true);

		Say("Z15", "sparks are made out of sight", Effects.Spark(here + new Vector2(20000, 0), Color.Red, 50) == 0);
		int made = Effects.Spark(here, Color.Red, 100);
		Say("Z15", $"sparks are not made: {made}", made == 100 && Effects.Sparks == 100);
		for (int i = 0; i < 100; i++)
			Effects.Spark(here, Color.Red, 100);
		Say("Z15", "sparks at once", Effects.Sparks, Effects.MostSparks);
		int begun = Enumerable.Range(0, 100).Count(_ => Effects.Ready(ParticleOrchestraType.Excalibur, here));
		Say("Z15", "ready-made effects in one update", begun, Effects.MostReady);

		double Best(Action action) => Enumerable.Range(0, 25).Min(_ =>
		{
			long begin = Stopwatch.GetTimestamp();
			action();
			return Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
		});
		Say("Z16", $"{Effects.Sparks} sparks, time for one update", Best(system.PostUpdateDusts), 0.3, "ms");
		Say("Z16", "1000 more are asked for while it is full, time", Best(() =>
		{
			for (int i = 0; i < 1000; i++)
				Effects.Spark(here, Color.Red, 5);
		}), 1, "ms");
		for (int i = 0; i < 200 && Effects.Sparks > 0; i++)
			system.PostUpdateDusts();
		Say("Z15", "sparks left after their time", Effects.Sparks, 0);
		Say("Z16", "1000 updates with nothing to show, time", Best(() =>
		{
			for (int i = 0; i < 1000; i++)
				system.PostUpdateDusts();
		}), 0.5, "ms");

		choice.Amount = 25;
		clear.Invoke(null, null);
		int quarter = Enumerable.Range(0, 40).Sum(_ => Effects.Spark(here, Color.Red, 1));
		Say("Z18", $"a quarter is not a quarter: {quarter} of 40", quarter == 10);
		(choice.Amount, choice.Shakes) = (0, false);
		Say("Z18", "something is shown although it is switched off", Effects.Spark(here, Color.Red, 100) == 0 && !Effects.Ready(ParticleOrchestraType.Excalibur, here) && !Effects.Shake(here, 4));

		clear.Invoke(null, null);
		(choice.Amount, choice.Shakes) = (amount, shakes);
		(choice.Amount, choice.Canvas) = (100, true);
		CheckCanvas(here, hidden, Best);
		choice.Amount = amount;
		shows.SetValue(null, false);
	}

	/// <summary>Only what the processor does. The drawing itself needs a screen.</summary>
	private void CheckCanvas(Vector2 here, BindingFlags hidden, Func<Action, double> best)
	{
		var advance = typeof(Canvas).GetMethod("Advance", hidden).CreateDelegate<Action>();
		var shape = typeof(Canvas).GetMethod("Shape", hidden).CreateDelegate<Func<Vector2, int>>();
		Trail New() => new(along => 8 * (1 - along), along => Color.Lerp(Color.White, Color.Transparent, along), Trail.Longest);

		Trail[] all = Enumerable.Range(0, 150).Select(_ => New()).ToArray();
		int shown = 0;
		for (int time = 0; time < 60; time++)
		{
			advance();
			shown = all.Count(trail => trail.Follow(here + new Vector2(time * 4, MathF.Sin(time * 0.3f) * 60)));
		}
		Say("GA12", $"not as many trails as allowed: {shown} of {Canvas.MostTrails}", shown == Canvas.MostTrails && Canvas.Trails == shown);
		Say("GA12", $"a trail has the wrong length: {all[0].Count}", all[0].Count == Trail.Longest);
		int painted = Enumerable.Range(0, 1000).Count(_ => Canvas.Paint(here, _ => { }));
		Say("GA12", $"not as many pictures as allowed: {painted} of {Canvas.MostPictures}", painted == Canvas.MostPictures);
		Say("GA12", "something is drawn out of sight", !Canvas.Paint(here + new Vector2(20000, 0), _ => { }));
		int corners = shape(here);
		Say("GA12", $"the trails have the wrong shape: {corners} corners", corners == Canvas.MostTrails * ActionKit.Core.Ribbon.CutsFor(Trail.Longest) * 2);
		Say("GA12", $"{Canvas.Trails} trails with {corners} corners, time for each frame", best(() => shape(here)), 1, "ms");

		advance();
		Say("GA12", $"it is still there in the next update: {Canvas.Trails}, {Canvas.Pictures}", Canvas.Trails == 0 && Canvas.Pictures == 0);
		all[0].Follow(here);
		all[0].Leave();
		advance();
		int after = Canvas.Trails;
		for (int i = 0; i < Trail.Longest; i++)
			advance();
		Say("GA12", $"a trail that was left does not fade: {after}, then {Canvas.Trails}", after == 1 && Canvas.Trails == 0 && !all[0].Follow(here));
		Say("GA12", "1000 frames with nothing on it, time", best(() =>
		{
			for (int i = 0; i < 1000; i++)
			{
				advance();
				shape(here);
			}
		}), 0.5, "ms");

		ActionEffects.Choice.Canvas = false;
		Say("GA12", "something is drawn although it is switched off", !New().Follow(here) && !Canvas.Paint(here, _ => { }));
		ActionEffects.Choice.Canvas = true;
	}
}
