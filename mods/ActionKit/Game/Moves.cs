using System;
using System.Collections.Generic;
using ActionKit.Core;
using Terraria;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>For the <c>When</c> of an <see cref="Option{TBody}"/>.</summary>
public static class Only
{
	/// <summary>A move that is only used while all of these are true, for example <c>Only.If&lt;NPC&gt;(Condition.InExpertMode)</c>. Conditions about the world, not about a player.</summary>
	public static Func<TBody, bool> If<TBody>(params Condition[] all) where TBody : class => _ => Array.TrueForAll(all, one => one.IsMet());
}

/// <summary>
/// All moves of one kind of body. Classes that inherit from <see cref="MonsterMove"/> or <see cref="PlayerMove"/> are in here by themselves;
/// combined ones are added in the Load of a mod. All computers load the same mods in the same order, so the numbers are the same.
/// </summary>
public static class Moves<TBody> where TBody : class
{
	private static readonly List<Move<TBody>> all = new();
	private static readonly Dictionary<Move<TBody>, int> numbers = new();
	private static readonly Dictionary<string, Move<TBody>> names = new();

	static Moves() => Cleaner.Add(() =>
	{
		all.Clear();
		numbers.Clear();
		names.Clear();
	});

	public static IReadOnlyList<Move<TBody>> All => all;

	/// <param name="name">Must be used only once in this mod.</param>
	/// <returns>The move itself, to keep it.</returns>
	public static TMove Add<TMove>(Mod mod, string name, TMove move) where TMove : Move<TBody>
	{
		names.Add($"{mod.Name}/{name}", move);
		numbers.Add(move, all.Count);
		all.Add(move);
		return move;
	}

	/// <summary>Null when it does not exist, which another computer could say.</summary>
	public static Move<TBody> Get(int number) => number >= 0 && number < all.Count ? all[number] : null;

	/// <param name="fullName">Such as "SomeMod/Dash". Null when that mod is not loaded.</param>
	public static Move<TBody> Find(string fullName) => names.GetValueOrDefault(fullName);

	public static int NumberOf(Move<TBody> move) => numbers.TryGetValue(move, out int number) ? number : throw new InvalidOperationException($"{move.GetType().Name} was not added. Call Moves<{typeof(TBody).Name}>.Add in the Load of the mod.");
}

/// <summary>Forgets everything of the mods when they are unloaded.</summary>
internal sealed class Cleaner : ILoadable
{
	private static readonly List<Action> all = new();

	public static void Add(Action clear) => all.Add(clear);

	public void Load(Mod mod) { }

	public void Unload() => all.ForEach(clear => clear());
}

/// <summary>A move of a monster. Write a class, and it exists; <see cref="ModContent.GetInstance{T}"/> gives it.</summary>
public abstract class MonsterMove : Move<NPC>, ILoadable
{
	public virtual void Load(Mod mod) => Moves<NPC>.Add(mod, GetType().Name, this);
	public virtual void Unload() { }
}
