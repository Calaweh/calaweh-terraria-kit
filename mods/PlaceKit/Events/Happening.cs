using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Core;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Events;

/// <summary>What is going on at one place. All players know it, also those who join later.</summary>
public class Happening : PlaceData
{
	/// <summary>In tiles from the place: who is so near sees the event and keeps it going.</summary>
	public const int Near = 100;
	private const int Lesson = 20; // Experience for everybody who lives through it.
	private const int GiveUpAfter = 60; // Seconds without anybody near.

	/// <summary>Null when nothing happens.</summary>
	public PlaceEvent Event { get; private set; }
	public int PhaseNumber { get; private set; }

	// What players see of the phase.
	public float Progress { get; private set; }
	public (int Now, int All) Count { get; private set; }
	public int Direction { get; private set; }

	// Only where the world is calculated.
	private IReadOnlyList<Phase> phases;
	private Phase phase;
	private int rest, alone;
	private bool isBroken; // Its mod is not there anymore.
	private TagCompound kept; // How far the part was when the world was closed.
	private Lottery<PlaceEvent> lottery;
	private int counted; // Seconds until the chances are added up again.

	/// <summary>The running part, only where the world is calculated.</summary>
	public Phase Phase => phase;

	/// <returns>False when something happens already, it does not fit, or it cannot begin.</returns>
	public bool Start(PlaceEvent what)
	{
		if (!Atlas.IsAuthority || Event != null || !what.Fits(Place))
			return false;
		PlaceState before = Place.State;
		int time = Place.StateTime;
		(Event, alone) = (what, 0);
		try
		{
			phases = what.Phases(Place);
			if (phases == null || phases.Count == 0)
				throw new InvalidOperationException("The event has no phases.");
			Enter(0);
		}
		catch (Exception error)
		{
			ModContent.GetInstance<PlaceKit>().Logger.Error($"The event {what.FullName} could not start at {Place.Key}.", error);
			(Event, phase, phases, alone) = (null, null, null, 0);
			(PhaseNumber, Progress, Count, Direction) = (0, 0, (0, 0), 0);
			Atlas.SetState(Place, before);
			Place.StateTime = time;
			return false;
		}
		Tell(what.Started);
		Sync();
		what.OnBegin(Place);
		return true;
	}

	public bool Start<T>() where T : PlaceEvent => Start(ModContent.GetInstance<T>());

	/// <summary>Ends it without a result.</summary>
	public void Stop() => End(null);

	private void Enter(int number)
	{
		phases ??= Event.Phases(Place);
		PhaseNumber = number;
		phase = phases[number];
		(phase.Happening, phase.Time) = (this, 0);
		if (kept != null)
			phase.Restore(kept);
		kept = null;
		phase.Begin();
		SetState();
		Look();
	}

	private void SetState()
	{
		if ((phase.State ?? Event.During) is PlaceState wanted)
			Atlas.SetState(Place, wanted);
	}

	private void End(bool? won)
	{
		if (!Atlas.IsAuthority || Event is not PlaceEvent over)
			return;
		phase?.End();
		(Event, phase, phases, kept, rest) = (null, null, null, null, over.Rest);
		(PhaseNumber, Progress, Count, Direction) = (0, 0, (0, 0), 0);
		if (won is bool result)
			Tell(result ? over.Won : over.Lost);
		PlaceState next = won switch { true => over.AfterWin, false => over.AfterLoss, null => ModContent.GetInstance<Calm>() };
		if (next != null)
			Atlas.SetState(Place, next);
		Sync();
		over.OnEnd(Place, won);
		if (won != null)
		{
			foreach (Persona who in Place.Get<Population>().All)
				who.Learn(who.Down > 0 ? Lesson / 2 : Lesson);
		}
		if (won == null)
			return;
		foreach (Ending ending in over.Endings)
		{
			if (ending.When == null || ending.When == won)
				ending.Do(Place);
		}
	}

	public override void UpdateSecond()
	{
		if (isBroken)
		{
			isBroken = false;
			Atlas.SetState<Calm>(Place);
		}
		if (Event == null)
		{
			counted--;
			if (rest > 0)
				rest--;
			else if (!Place.IsBand && Place.State.IsNormal && IsAnybodyNear()) // To bands only what somebody begins.
				Roll();
			return;
		}
		bool isAnybodyNear = IsAnybodyNear();
		alone = isAnybodyNear ? 0 : alone + 1;
		if (alone >= GiveUpAfter)
		{
			Stop();
			return;
		}
		if (phase == null) // The world was closed in the meantime. This part goes on.
		{
			phases = Event.Phases(Place);
			Enter(Math.Min(PhaseNumber, phases.Count - 1));
		}
		phase.Time++;
		switch (phase.Update())
		{
			case Outcome.Won:
				End(true);
				break;
			case Outcome.Lost:
				End(false);
				break;
			case Outcome.Next when PhaseNumber + 1 >= phases.Count:
				End(true);
				break;
			case Outcome.Next:
				phase.End();
				Enter(PhaseNumber + 1);
				Sync();
				break;
			default:
				SetState();
				if (Look())
					Sync();
				break;
		}
	}

	private bool IsAnybodyNear()
	{
		foreach (Player player in Main.ActivePlayers)
		{
			if (Place.DistanceTo(player.Center) < Near)
				return true;
		}
		return false;
	}

	/// <summary>One number by chance each second, no matter how many events there are.</summary>
	private void Roll()
	{
		const int countAgain = 10, day = 1440; // Seconds.
		lottery ??= new();
		if (counted <= 0)
		{
			counted = countAgain;
			lottery.Clear();
			foreach (PlaceContent content in PlaceContent.All<PlaceEvent>())
			{
				var what = (PlaceEvent)content;
				if (what.ChancePerDay(Place) is > 0 and float chance && what.Fits(Place))
					lottery.Add(what, chance / day);
			}
		}
		if (lottery.Draw(Main.rand.NextDouble(), out PlaceEvent drawn))
			Start(drawn); // It looks again whether it still fits.
	}

	/// <returns>True when players would see a difference.</returns>
	private bool Look()
	{
		float progress = MathF.Round(Math.Clamp(phase.Progress, 0, 1), 2);
		if (progress == Progress && phase.Count == Count && phase.Direction == Direction)
			return false;
		(Progress, Count, Direction) = (progress, phase.Count, phase.Direction);
		return true;
	}

	/// <summary>Everybody near reads it in their own language.</summary>
	private void Tell(LocalizedText text)
	{
		if (Main.netMode == NetmodeID.SinglePlayer)
		{
			if (!Main.dedServ)
				Main.NewText(text.Format(Place.DisplayName), Color.Orange);
			return;
		}
		NetworkText name = Language.Exists(Place.Name) ? NetworkText.FromKey(Place.Name) : NetworkText.FromLiteral(Place.Name);
		foreach (Player player in Main.ActivePlayers)
		{
			if (Place.DistanceTo(player.Center) < Near)
				ChatHelper.SendChatMessageToClient(NetworkText.FromKey(text.Key, name), Color.Orange, player.whoAmI);
		}
	}

	// Saving. Also what players hear.

	public override void Save(TagCompound tag)
	{
		if (rest > 0 && Event == null)
			tag["rest"] = rest;
		if (Event == null)
			return;
		(tag["event"], tag["phase"], tag["progress"]) = (Event.FullName, PhaseNumber, Progress);
		if (Count.All > 0)
			(tag["count"], tag["of"]) = Count;
		if (Direction != 0)
			tag["from"] = Direction;
		if ((phase?.Keep() ?? kept) is TagCompound now)
			tag["part"] = now;
	}

	public override void Send(TagCompound tag)
	{
		Save(tag);
		tag.Remove("part"); // Only the server goes on with it.
	}

	public override void Load(TagCompound tag)
	{
		string name = tag.GetString("event");
		Event = PlaceContent.Find<PlaceEvent>(name);
		(phase, phases) = (null, null); // Made again when it goes on.
		kept = Event != null && tag.ContainsKey("part") ? tag.GetCompound("part") : null;
		isBroken = Event == null && name != "";
		(PhaseNumber, Progress, rest) = (tag.GetInt("phase"), tag.GetFloat("progress"), tag.GetInt("rest"));
		(Count, Direction) = ((tag.GetInt("count"), tag.GetInt("of")), tag.GetInt("from"));
	}
}
