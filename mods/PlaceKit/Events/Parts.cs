using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Places;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Events;

/// <summary>Does something once, and goes on at once with the next part.</summary>
public sealed class Do(Action<Place> action) : Phase
{
	private bool isDone;

	public override void Begin()
	{
		if (!isDone)
			action(Place);
		isDone = true;
	}

	public override Outcome Update() => Outcome.Next;
	public override void Save(TagCompound tag) => tag["done"] = isDone;
	public override void Load(TagCompound tag) => isDone = tag.GetBool("done");
}

/// <summary>Waits for something, such as the night, or that nobody is hurt.</summary>
/// <param name="seconds">The longest time.</param>
/// <param name="late">What it means when that time is over.</param>
public sealed class Until(Need need, int seconds, Outcome late = Outcome.Lost, PlaceState state = null) : Phase
{
	public override PlaceState State => state;
	public override float Progress => (float)Time / seconds;
	public override Outcome Update() => need.IsTrue(Place) ? Outcome.Next : Time >= seconds ? late : Outcome.GoesOn;
}

/// <summary>Several parts that go on at the same time. The first one that is won or lost decides; otherwise it lasts until all of them are over.</summary>
public sealed class AtOnce(params Phase[] parts) : Phase
{
	private readonly bool[] isOver = new bool[parts.Length];

	/// <summary>Players see the first of them.</summary>
	public override float Progress => parts[0].Progress;
	public override (int, int) Count => parts.Select(part => part.Count).FirstOrDefault(count => count.All > 0);
	public override int Direction => parts.Select(part => part.Direction).FirstOrDefault(direction => direction != 0);
	public override PlaceState State => parts.Select(part => part.State).FirstOrDefault(state => state != null);

	/// <summary>For the parts, which want to know each other.</summary>
	public IReadOnlyList<Phase> Parts => parts;

	public override void Begin()
	{
		for (int i = 0; i < parts.Length; i++)
		{
			parts[i].Happening = Happening;
			if (!isOver[i])
				parts[i].Begin();
		}
	}

	public override Outcome Update()
	{
		for (int i = 0; i < parts.Length; i++)
		{
			if (isOver[i])
				continue;
			parts[i].Time++;
			Outcome outcome = parts[i].Update();
			if (outcome is Outcome.Won or Outcome.Lost)
				return outcome;
			if (outcome != Outcome.Next)
				continue;
			isOver[i] = true;
			parts[i].End();
		}
		return isOver.All(over => over) ? Outcome.Next : Outcome.GoesOn;
	}

	public override void End()
	{
		for (int i = 0; i < parts.Length; i++)
		{
			if (!isOver[i])
				parts[i].End();
			isOver[i] = true;
		}
	}

	public override void Save(TagCompound tag)
	{
		tag["over"] = isOver.ToList();
		tag["parts"] = parts.Select(part => part.Keep()).ToList();
	}

	public override void Load(TagCompound tag)
	{
		IList<bool> over = tag.GetList<bool>("over");
		IList<TagCompound> kept = tag.GetList<TagCompound>("parts");
		for (int i = 0; i < parts.Length && i < kept.Count && i < over.Count; i++)
		{
			isOver[i] = over[i];
			parts[i].Restore(kept[i]);
		}
	}
}

/// <summary>What an event leaves behind. An event can have several, and they can be shared by many events.</summary>
/// <param name="When">True after a victory, false after a defeat, null for both.</param>
public sealed record Ending(bool? When, Action<Place> Do)
{
	public static Ending Won(Action<Place> action) => new(true, action);
	public static Ending Lost(Action<Place> action) => new(false, action);
	public static Ending Always(Action<Place> action) => new(null, action);
}
