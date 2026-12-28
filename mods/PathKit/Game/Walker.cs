using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Core;
using Terraria;
using Terraria.ModLoader;

namespace PathKit.Game;

/// <summary>
/// Leads one NPC on the ground: over steps and through doors, up and down ropes, and down through platforms.
/// Its logic only says where it wants to be:
/// <code>
/// Walker walker = Walker.Of(NPC);
/// if (walker.Follow(NPC, goal, out int direction) &amp;&amp; !walker.IsClimbing)
/// 	NPC.velocity.X = direction * speed;
/// </code>
/// It has to open doors by itself, and to jump when it walks into something.
/// </summary>
public sealed class Walker
{
	private const int Again = 60, AgainWithoutWay = 180, LostAfter = 120, Patience = 60; // Updates.
	private const int Refill = 12; // Asks for more when so few steps are left.
	private const float ClimbSpeed = 2, Weight = 0.3f;

	private readonly List<Step> steps = new();
	private Question question = new();
	private Planner planner;
	private Spot goal;
	private int heading = 1; // Where it walked last.
	private int next, beyond, age = AgainWithoutWay, lost;
	private bool isNew;

	/// <summary>What this NPC can do. Null for what its size allows.</summary>
	public Body? Body { get; set; }

	/// <summary>Hangs on a rope now.</summary>
	public bool IsClimbing { get; private set; }

	/// <summary>Wants to go down through a platform.</summary>
	public bool IsGoingDown { get; private set; }

	/// <summary>Tiles from the feet up to the next step of a walk. An edge of a platform is no wall: only whoever wants to go up can step or jump on it.</summary>
	public int Rise { get; private set; }

	/// <summary>About how many tiles until the end of the way.</summary>
	public int Left => steps.Count - next + beyond;

	/// <summary>No way leads to the goal. It goes to the nearest place instead.</summary>
	public bool IsBlocked { get; private set; }

	public static Walker Of(NPC npc) => npc.GetGlobalNPC<Walkers>().Get();

	public static Body BodyOf(NPC npc) => new(npc.width <= 40 ? 0 : (npc.width + 15) / 32, Math.Max(2, (npc.height + 15) / 16)); // Whoever is a little wider than one block still fits.

	public void Stop()
	{
		planner?.Forget(question);
		steps.Clear();
		(next, beyond, age, lost, isNew, IsClimbing, IsGoingDown, IsBlocked, Rise) = (0, 0, AgainWithoutWay, 0, false, false, false, false, 0);
	}

	/// <summary>Climbs by itself. Walking is left to the caller, who knows the speed.</summary>
	/// <param name="to">The ground somebody wants to stand on, or something above it.</param>
	/// <param name="direction">Where to walk: -1, 1, or 0 to stay in this column.</param>
	/// <param name="tolerance">In tiles. Many who hunt the same moving target should use about 6, so that they share one way.</param>
	/// <returns>False when no way is known, or at its end.</returns>
	public bool Follow(NPC npc, Point to, out int direction, int tolerance = 0)
	{
		(direction, IsGoingDown, Rise) = (0, false, 0);
		Ask(npc, new Spot(to.X, to.Y), tolerance);
		Advance(npc);
		if (next >= steps.Count)
		{
			IsClimbing &= question.Answer == Answer.Waiting;
			if (IsClimbing)
				npc.velocity = new Vector2(0, -Weight); // Holds the rope until the answer comes.
			return question.Answer == Answer.Waiting && age < Patience;
		}

		lost++;
		Step step = steps[next];
		float away = step.Spot.X * 16 + 8 - npc.Center.X;
		if (step.How is How.Walk or How.Dig)
		{
			(IsClimbing, Rise) = (false, Math.Max(0, (int)Math.Round(npc.Bottom.Y / 16 - step.Spot.Y)));
			bool isOverEdge = step.Spot.Y * 16 - npc.Bottom.Y > 8; // Still on the last block with a heel: a bit further, and they come down.
			if (InTheWay(npc) != null)
				return true; // They stand still until it is gone.
			bool isAtWall = npc.collideX && npc.oldVelocity.X * heading > 0;
			if (Math.Abs(away) >= (isOverEdge && !isAtWall ? 16 : 4)) // Nobody turns round while they step down, unless a wall stops them.
				heading = Math.Sign(away);
			direction = Math.Abs(away) >= 4 || isOverEdge ? heading : 0;
			return true;
		}
		if (Math.Abs(away) > 5 && !IsClimbing)
		{
			direction = Math.Sign(away);
			return true;
		}
		if (step.How == How.Drop)
		{
			(IsClimbing, IsGoingDown) = (false, true);
			npc.velocity.X = away * 0.2f;
			return true;
		}
		int last = next;
		while (last + 1 < steps.Count && steps[last + 1].How == How.Climb)
			last++;
		float up = npc.Bottom.Y - steps[last].Spot.Y * 16;
		(IsClimbing, IsGoingDown) = (true, up < 0);
		npc.velocity = new Vector2(away * 0.2f, Math.Clamp(-up, -ClimbSpeed, ClimbSpeed) - Weight); // Exactly to the edge: whoever is a little too low falls through a platform.
		return true;
	}

	/// <summary>The next tile that a digger has to remove to go on, from the top. Null when the way is free.</summary>
	public Point? InTheWay(NPC npc)
	{
		if (next >= steps.Count || steps[next] is not { How: How.Dig } step)
			return null;
		Body body = Body ?? BodyOf(npc);
		int feet = (int)Math.Round(npc.Bottom.Y / 16), middle = (int)(npc.Center.X / 16);
		int top = Math.Min(feet, step.Spot.Y) - body.Height;
		if (body.DigsWide && step.Spot.Y > feet) // Down: the hole is two wide, or they would not sink into it.
			middle = next > 0 ? steps[next - 1].Spot.X : question.From.X;
		for (int y = top; y < step.Spot.Y; y++)
		{
			for (int x = Math.Min(middle, step.Spot.X) - body.Side; x <= Math.Max(middle, step.Spot.X) + body.Side; x++)
			{
				if ((body.DigsWide || x == step.Spot.X || y < feet) && Main.tile[x, y] is { HasUnactuatedTile: true } tile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && TileLoader.OpenDoorID(tile) < 0)
					return new Point(x, y);
			}
		}
		return null;
	}

	/// <summary>Asks for the way when it is needed, and takes the answer when it is there. Until then the old way is good enough.</summary>
	private void Ask(NPC npc, Spot to, int tolerance)
	{
		age++;
		Planner now = Paths.GetPlanner();
		if (planner != now) // Another world.
		{
			(planner, question) = (now, new Question());
			steps.Clear();
			(next, beyond) = (0, 0);
		}
		int slack = Math.Max(1, tolerance / 2);
		bool isElsewhere = Math.Abs(to.X - goal.X) > slack || Math.Abs(to.Y - goal.Y) > slack;
		int left = steps.Count - next;
		bool isDue = question.Answer switch
		{
			Answer.Waiting => isElsewhere && age > Again,
			Answer.Found => isElsewhere && age > Again || left < Refill && beyond > 0 && age > 10 || left <= 0 && age > Again || lost > LostAfter,
			_ => (left <= 0 || lost > LostAfter || isElsewhere) && age > AgainWithoutWay,
		};
		if (isDue)
		{
			(goal, age, lost, isNew) = (to, 0, 0, true);
			var from = new Spot((int)(npc.Center.X / 16), (int)Math.Round(npc.Bottom.Y / 16));
			planner.Ask(question, Body ?? BodyOf(npc), from, to, tolerance, DistanceToPlayer(npc));
		}
		if (!isNew || question.Answer == Answer.Waiting)
			return;
		isNew = false;
		steps.Clear();
		steps.AddRange(question.Way);
		IsBlocked = question.Answer == Answer.Nearest;
		(next, beyond) = (0, question.Answer == Answer.Found && question.Way.Count == Planner.Ahead ? Math.Max(1, question.Length - question.Way.Count) : 0);
		if (steps.Count > 0)
			Advance(npc, steps.Count); // They went on while they waited.
	}

	/// <summary>For finding mistakes.</summary>
	public override string ToString() => $"{question.Answer} to {goal.X},{goal.Y}, step {next} of {steps.Count} and {beyond} more, asked {age} ago, stuck {lost}, {(IsClimbing ? "on a rope, " : "")}next {string.Join(" ", steps.Skip(next).Take(4).Select(step => $"{step.How} {step.Spot.X},{step.Spot.Y}"))}";

	private static float DistanceToPlayer(NPC npc)
	{
		float nearest = float.MaxValue;
		foreach (Player player in Main.ActivePlayers)
			nearest = Math.Min(nearest, npc.DistanceSQ(player.Center));
		return nearest == float.MaxValue ? 10_000 : MathF.Sqrt(nearest) / 16;
	}

	/// <summary>Leaves out all steps that are done. They may be more than one, after a push or a jump.</summary>
	private void Advance(NPC npc, int most = 6)
	{
		for (int i = Math.Min(next + most, steps.Count - 1); i >= next; i--)
		{
			(Spot spot, How how) = steps[i];
			bool isEndOfRope = how == How.Climb && (i == steps.Count - 1 || steps[i + 1].How != How.Climb);
			float down = spot.Y * 16 - npc.Bottom.Y;
			bool isOverHole = Body is { DigsWide: true } && down is > 0 and < 40 && i + 1 < steps.Count && steps[i + 1].How == How.Dig; // Their own hole may be too narrow to fall into. The next blows make it wider.
			if (Math.Abs(spot.X * 16 + 8 - npc.Center.X) > 9 || Math.Abs(down) > (isEndOfRope ? 1 : 12) && !isOverHole)
				continue;
			(next, lost) = (i + 1, 0);
			return;
		}
	}
}
