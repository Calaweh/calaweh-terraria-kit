using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace HotReload;

/// <summary>Monsters and items that are in the world when a new version of their class arrives, and the class itself was added while the game ran.</summary>
internal static class Living
{
	public static void Renew(ModType content)
	{
		if (Main.gameMenu && !Main.dedServ)
			return;
		switch (content)
		{
			case ModNPC { Type: int type }:
				foreach (NPC npc in Main.npc.Where(n => n.active && n.type == type))
					Renew(npc);
				break;
			case ModItem { Type: int type }:
				foreach (Item item in Items().Where(i => i != null && i.type == type).Distinct().ToList())
					Renew(item);
				break;
			case ModProjectile { Type: int type }:
				foreach (Projectile projectile in Main.projectile.Where(p => p.active && p.type == type))
					projectile.active = false; // They are made anew soon enough.
				break;
		}
	}

	private static void Renew(NPC npc)
	{
		ModNPC old = npc.ModNPC;
		(Vector2 center, Vector2 velocity, int target, int direction, int place) = (npc.Center, npc.velocity, npc.target, npc.direction, npc.whoAmI);
		float[] ai = [.. npc.ai], localAI = [.. npc.localAI];
		int[] buffs = [.. npc.buffType], times = [.. npc.buffTime];
		float share = npc.life / (float)npc.lifeMax;
		npc.SetDefaults(npc.type);
		(npc.Center, npc.velocity, npc.target, npc.direction, npc.whoAmI, npc.active) = (center, velocity, target, direction, place, true);
		ai.CopyTo(npc.ai, 0);
		localAI.CopyTo(npc.localAI, 0);
		buffs.CopyTo(npc.buffType, 0);
		times.CopyTo(npc.buffTime, 0);
		npc.life = Math.Max(1, (int)(share * npc.lifeMax));
		CopyValues(old, npc.ModNPC);
	}

	private static void Renew(Item item)
	{
		ModItem old = item.ModItem;
		(int stack, int prefix, bool favorite, Vector2 center) = (item.stack, item.prefix, item.favorited, item.Center);
		TagCompound data = [];
		old.SaveData(data);
		object others = Hidden.Call(typeof(ItemIO), "SaveGlobals", null, item);
		item.SetDefaults(item.type);
		if (prefix > 0)
			item.Prefix(prefix);
		(item.stack, item.favorited, item.Center) = (stack, favorite, center);
		CopyValues(old, item.ModItem);
		item.ModItem.LoadData(data);
		if (others != null)
			Hidden.Call(typeof(ItemIO), "LoadGlobals", null, item, others);
	}

	private static IEnumerable<Item> Items()
	{
		IEnumerable<Item> all = Main.item.Concat(Main.chest.Where(c => c != null).SelectMany(c => c.item)).Append(Main.mouseItem).Append(Main.guideItem).Append(Main.reforgeItem);
		foreach (Player player in Main.player.Where(p => p.active))
		{
			all = all.Concat(player.inventory).Concat(player.armor).Concat(player.dye).Concat(player.miscEquips).Concat(player.miscDyes)
				.Concat(player.bank.item).Concat(player.bank2.item).Concat(player.bank3.item).Concat(player.bank4.item).Append(player.trashItem)
				.Concat(player.Loadouts.SelectMany(l => l.Armor.Concat(l.Dye)));
		}
		return all;
	}

	/// <summary>Numbers, texts and so on of fields that both versions have. Everything else starts fresh, because it may still belong to the old version.</summary>
	public static void CopyValues(object old, object fresh)
	{
		const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
		for (Type type = fresh.GetType(); type.Assembly != typeof(Main).Assembly; type = type.BaseType)
		{
			Type before = old.GetType();
			while (before != null && before.FullName != type.FullName)
				before = before.BaseType;
			foreach (FieldInfo field in type.GetFields(Own).Where(f => !f.IsInitOnly && (f.FieldType.IsValueType || f.FieldType == typeof(string))))
			{
				if (before?.GetField(field.Name, Own) is { } source && source.FieldType == field.FieldType)
					field.SetValue(fresh, source.GetValue(old));
			}
		}
	}
}
