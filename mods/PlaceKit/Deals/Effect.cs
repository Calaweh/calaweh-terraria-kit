using System;
using PlaceKit.Events;
using PlaceKit.Life;
using PlaceKit.People;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PlaceKit.Deals;

/// <summary>
/// Something that happens because of a conversation. They are put together like a <see cref="Need"/>, and then all of them happen or none:
/// <code>Effect.Favour(5) &amp; Effect.Give(ItemID.Torch, 10)</code>
/// Everything else is a function: <c>Effect.That(talk => …)</c>. They run where the world is calculated.
/// </summary>
public sealed class Effect
{
	private readonly Func<Talk, LocalizedText> hinders;
	private readonly Action<Talk> act;

	private Effect(Action<Talk> act, Func<Talk, LocalizedText> hinders) => (this.act, this.hinders) = (act, hinders);

	/// <summary>Why it cannot happen now, or null when it can.</summary>
	public LocalizedText Hinders(Talk talk) => hinders?.Invoke(talk);

	/// <summary>Ask <see cref="Hinders"/> first.</summary>
	public void Happen(Talk talk) => act(talk);

	/// <param name="hinders">Returns what the other one says when it cannot happen now, or null.</param>
	public static Effect That(Action<Talk> act, Func<Talk, LocalizedText> hinders = null) => new(act, hinders);

	public static Effect Nothing { get; } = new(_ => { }, null);

	public static Effect Favour(int points) => new(talk => talk.Place.Get<Favour>().Change(talk.Player, points), null);

	/// <summary>At the feet of the player.</summary>
	public static Effect Give(int item, int count = 1) => new(talk => Item.NewItem(null, talk.Player.Hitbox, item, count), null);

	/// <summary>An event begins where the person lives.</summary>
	public static Effect Begin<T>() where T : PlaceEvent => new(talk => talk.Place.Get<Happening>().Start<T>(), talk => talk.Place.Get<Happening>().Event == null && talk.Place.State.IsNormal ? null : Text("NotNow"));

	/// <summary>A boss comes for this player, as if they had called it. Not while it is there already.</summary>
	public static Effect Boss(int npc) => new(talk => NPC.SpawnOnPlayer(talk.Player.whoAmI, npc), _ => NPC.AnyNPCs(npc) ? Text("NotNow") : null);

	public static Effect operator &(Effect a, Effect b) => new(talk =>
	{
		a.act(talk);
		b.act(talk);
	}, talk => a.Hinders(talk) ?? b.Hinders(talk));

	internal static LocalizedText Text(string key) => Language.GetText("Mods.PlaceKit.Deals." + key);
}
