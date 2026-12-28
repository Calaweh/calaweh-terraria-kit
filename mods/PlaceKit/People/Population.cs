using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Core;
using PlaceKit.Life;
using PlaceKit.Places;
using PlaceKit.Sides;
using PlaceKit.Orders;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.People;

/// <summary>The people who live at a place. They only stand in the world while a player is near; otherwise only this list is kept.</summary>
public class Population : PlaceData
{
	private const int ShowWithin = 110, HideBeyond = 150; // Tiles from the area to the nearest player.
	private const int DownFor = 720; // Seconds: half a day.
	private const int Names = 48;

	private readonly List<Persona> all = new();
	private readonly Dictionary<int, Persona> byId = new();
	private bool isShown = true; // Some may stand in the world. True at first, because this can be a new object for a place that has people.
	private readonly Dictionary<int, int> bodies = new(); // Persona to NPC.
	private int nextId = 1; // Never used twice.

	public override int Version => 2; // 2: age, experience, clothes and stats.

	public IReadOnlyList<Persona> All => all;

	/// <summary>A player is near, and people have bodies.</summary>
	public bool IsShown => isShown;

	public Persona ById(int id) => byId.GetValueOrDefault(id);

	/// <summary>The NPC of this person, or null while there is none.</summary>
	public NPC BodyOf(Persona persona)
	{
		if (bodies.TryGetValue(persona.Id, out int slot) && IsBody(Main.npc[slot], persona))
			return Main.npc[slot];
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (IsBody(npc, persona))
			{
				bodies[persona.Id] = npc.whoAmI;
				return npc;
			}
		}
		return null;
	}

	private bool IsBody(NPC npc, Persona persona) => npc.active && npc.ModNPC is Resident body && body.PersonaId == persona.Id && npc.GetGlobalNPC<Member>().Home == Place;

	// Changing. Only where the world is calculated.

	/// <summary>Lets somebody move in. Name, temper and looks are chosen by chance when they are not given.</summary>
	public Persona Add(Job job, string name = null, Temper temper = null, int? seed = null)
	{
		if (!Atlas.IsAuthority)
			return null;
		int bed = BedFor(job);
		string[] free = Enumerable.Range(1, Names).Select(i => $"Mods.PlaceKit.Names.N{i}").Where(key => all.All(persona => persona.Name != key)).ToArray();
		var added = new Persona
		{
			Id = nextId++,
			Name = name ?? (free.Length > 0 ? Main.rand.Next(free) : $"Mods.PlaceKit.Names.N{Main.rand.Next(Names) + 1}"),
			Seed = seed ?? Main.rand.Next(),
			Bed = bed,
			Job = job,
			Temper = temper ?? (Temper)Main.rand.Next(PlaceContent.All<Temper>().ToArray()),
		};
		added.Home = Place;
		added.Food = 55 + (uint)added.Seed % 41; // So that they do not all get hungry in the same second.
		added.TakeGear();
		all.Add(added);
		byId[added.Id] = added;
		SyncIfOpen();
		return added;
	}

	/// <summary>The free bed that is nearest to the work. Storeys count more, because they are climbed.</summary>
	private int BedFor(Job job)
	{
		Spot[] beds = Place.SpotsOf("bed").ToArray(), work = Place.SpotsOf(job.Spot).ToArray();
		int[] free = Enumerable.Range(0, beds.Length).Where(i => all.All(persona => persona.Bed != i)).ToArray();
		if (free.Length == 0)
			return beds.Length > 0 ? all.Count % beds.Length : -1;
		return free.MinBy(i => work.Length == 0 ? 0 : work.Min(spot => Math.Abs(spot.Tile.X - beds[i].Tile.X) + 3 * Math.Abs(spot.Tile.Y - beds[i].Tile.Y)));
	}

	public void Remove(Persona persona)
	{
		if (!Atlas.IsAuthority || !all.Contains(persona))
			return;
		Place.Get<Board>().Leave(persona);
		Place.Get<Economy>().Leave(persona);
		Resident.Vanish(BodyOf(persona));
		all.Remove(persona);
		byId.Remove(persona.Id);
		SyncIfOpen();
	}

	internal void KnockOut(Persona persona)
	{
		(persona.Down, persona.Returns) = (DownFor, true);
		if (persona.Order is Life.Journey way)
			Place.Get<Board>().End(way, false); // Nobody goes on with empty hands later.
		else
			Place.Get<Board>().Leave(persona);
		SyncIfOpen();
	}

	private void SyncIfOpen()
	{
		if (!WorldGen.gen && Atlas.ById(Place.Id) == Place) // Otherwise the place is sent as a whole later.
			Sync();
	}

	public override void UpdateSecond()
	{
		if (all.Count == 0)
			return;
		float nearest = float.MaxValue;
		foreach (Player player in Main.ActivePlayers)
			nearest = Math.Min(nearest, Place.DistanceTo(player.Center));

		bool woke = false;
		if (nearest > HideBeyond && !isShown)
		{
			foreach (Persona persona in all)
			{
				woke |= persona.Down > 0 && --persona.Down == 0;
				persona.Returns &= persona.Down > 0; // Has been back for a while when somebody comes.
				HideFarOne(persona);
			}
			if (woke)
				Sync();
			return;
		}
		isShown = nearest <= HideBeyond;
		foreach (Persona persona in all)
		{
			if (persona.Down > 0 && --persona.Down == 0)
				woke = true;
			if (HideFarOne(persona))
				continue;
			if (nearest > HideBeyond)
				Resident.Vanish(BodyOf(persona));
			else if (nearest < ShowWithin && persona.Down == 0 && BodyOf(persona) == null)
			{
				Resident.Appear(Place, persona, persona.Returns ? Hearts.Heart.RevivalOf(Place) : null);
				persona.Returns = false;
			}
		}
		if (woke)
			Sync();
	}

	/// <summary>Those who are away have a body as long as a player is near them, wherever that is.</summary>
	/// <returns>True for them.</returns>
	private bool HideFarOne(Persona persona)
	{
		if (!persona.IsAway)
			return false;
		if (BodyOf(persona) is not NPC body)
			return persona.Order is not Commission; // A journey brings its own body when somebody comes near.
		bool isSeen = false;
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.Distance(body.Center) < HideBeyond * 16)
			{
				Atlas.Need(player.whoAmI, Place); // Whoever meets them has to know them.
				isSeen = true;
			}
		}
		if (isSeen)
			return true;
		Resident.Vanish(body);
		return true;
	}

	// Saving.

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			tag["people"] = all.Select(persona => persona.Save()).ToList();
		if (nextId > 1)
			tag["next"] = nextId;
	}

	public override void Send(TagCompound tag)
	{
		if (all.Count > 0)
			tag["people"] = all.Select(persona => persona.Send()).ToList();
		tag["next"] = nextId;
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		all.AddRange(tag.GetList<TagCompound>("people").Select(saved => new Persona(saved)));
		byId.Clear();
		foreach (Persona persona in all)
			(byId[persona.Id], persona.Home) = (persona, Place);
		nextId = Math.Max(tag.GetInt("next"), all.Count == 0 ? 1 : all.Max(persona => persona.Id) + 1);
	}
}
