using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Roles;
using Terraria;
using Terraria.ModLoader;

namespace PlaceKit.Voices;

/// <summary>
/// Points from which somebody further away can be talked to, for example in front of a gate: whoever stands there speaks with a guard behind the wall, however thick it is.
/// Put a spot of the kind <see cref="Spot"/> there. Who answers is somebody with an <see cref="Office"/> that <see cref="Office.Answers"/>, or else a guard. When nobody can, nobody does.
/// </summary>
public class VoicePoints : PlaceData
{
	/// <summary>The tile is the ground, as for all spots.</summary>
	public const string Spot = "voice";

	private const int Most = 8, Within = 120; // Points of a place; tiles to who answers.

	private readonly Dictionary<Point, int> voices = new(); // To the NPC.

	public override bool NeedsGround => true;

	/// <summary>Somebody can speak through this point from now on.</summary>
	/// <returns>False when there are enough already.</returns>
	public bool Open(Point ground)
	{
		if (!Atlas.IsAuthority || Place.Spots.Contains(new Spot(Spot, ground)) || Place.SpotsOf(Spot).Count() >= Most)
			return false;
		Place.Spots.Add(new Spot(Spot, ground));
		if (!WorldGen.gen)
			Atlas.TellAgain(Place);
		return true;
	}

	public bool Close(Point ground)
	{
		if (!Atlas.IsAuthority || !Place.Spots.Remove(new Spot(Spot, ground)))
			return false;
		if (voices.Remove(ground, out int slot))
			Silence(slot);
		Atlas.TellAgain(Place);
		return true;
	}

	/// <summary>Who answers there now, or null.</summary>
	/// <param name="before">Who has answered until now. Among equals it stays this one.</param>
	public Resident SpeakerAt(Point ground, int before = 0)
	{
		Vector2 here = ground.ToWorldCoordinates();
		var offices = Place.Get<Offices>();
		Resident best = null;
		(bool IsMeant, float Far) score = default;
		foreach (Persona who in Place.Get<Population>().All)
		{
			if (who.Down > 0 || who.IsAway || who.IsHired)
				continue;
			bool isMeant = offices.Of(who).Any(office => office.Answers);
			if (!isMeant && !who.Job.IsGuard || Place.Get<Population>().BodyOf(who)?.ModNPC is not Resident { IsDown: false } body)
				continue;
			float far = body.NPC.Distance(here);
			if (far > Within * 16)
				continue;
			if (who.Id == before)
				far = 0;
			if (best == null || isMeant && !score.IsMeant || isMeant == score.IsMeant && far < score.Far)
				(best, score) = (body, (isMeant, far));
		}
		return best;
	}

	public override void UpdateSecond()
	{
		if (voices.Count == 0 && !Place.Spots.Exists(spot => spot.Kind == Spot))
			return;
		bool isShown = Place.Get<Population>().IsShown;
		foreach (Point gone in voices.Keys.Where(point => !Place.Spots.Contains(new Spot(Spot, point))).ToList())
		{
			voices.Remove(gone, out int slot);
			Silence(slot);
		}
		foreach (Spot spot in Place.SpotsOf(Spot).Take(Most))
		{
			NPC npc = voices.TryGetValue(spot.Tile, out int slot) && IsVoice(slot) ? Main.npc[slot] : null;
			if (isShown && npc?.ModNPC is Voice { IsUsed: true, Speaker: { IsDown: false } })
				continue; // Nobody changes in the middle of a sentence.
			Resident speaker = isShown ? SpeakerAt(spot.Tile, npc == null ? 0 : (int)npc.ai[0]) : null;
			if (speaker == null)
			{
				if (npc != null)
					Silence(slot);
				voices.Remove(spot.Tile);
			}
			else if (npc == null)
				voices[spot.Tile] = Voice.Put(Place, spot.Tile, speaker.PersonaId);
			else if (npc.ai[0] != speaker.PersonaId)
			{
				npc.ai[0] = speaker.PersonaId;
				npc.netUpdate = true;
			}
		}
	}

	private bool IsVoice(int slot) => slot < Main.maxNPCs && Main.npc[slot] is { active: true, ModNPC: Voice } npc && (int)npc.ai[1] == Place.Id;

	private void Silence(int slot)
	{
		if (IsVoice(slot))
			Resident.Vanish(Main.npc[slot]);
	}
}
