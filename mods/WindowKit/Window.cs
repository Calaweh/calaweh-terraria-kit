using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace WindowKit;

/// <summary>
/// A window in the game. Write a class for each and say what is in it; opening, closing, drawing, scaling, the mouse and the gamepad are done here.
/// Open it with <c>ModContent.GetInstance&lt;MyWindow&gt;().Open()</c>. Give the class <c>[Autoload(Side = ModSide.Client)]</c>.
/// Whatever a gamepad should reach has a snap point of the game: <see cref="UIElement.SetSnapPoint"/>.
/// </summary>
public abstract class Window : ModType
{
	internal static readonly List<Window> All = new();

	internal readonly UserInterface Interface = new();

	public bool IsOpen => Interface.CurrentState != null;

	/// <summary>Called each time it opens.</summary>
	protected abstract UIState Build();

	/// <summary>Asked in every update. It closes when this is no longer true, for example because the player has walked away.</summary>
	protected virtual bool MayStay => true;

	/// <summary>Such a window opens by itself whenever <see cref="MayStay"/> is true, without a sound. Other windows do not close it.</summary>
	protected virtual bool IsAutomatic => false;

	/// <summary>Opening the inventory closes it, which is what Escape does.</summary>
	protected virtual bool ClosesWithInventory => true;

	/// <summary>Whether a gamepad moves through its buttons. Not for windows beside something of the game that needs the gamepad.</summary>
	internal protected virtual bool UsesGamepad => true;

	/// <summary>The layer of the game on which it lies, or null for the top, just below the text at the mouse.</summary>
	internal protected virtual string After => null;

	/// <summary>Again, when it is open already.</summary>
	public void Open()
	{
		foreach (Window other in All)
		{
			if (other != this && !other.IsAutomatic)
				other.Interface.SetState(null);
		}
		if (ClosesWithInventory)
			Main.playerInventory = false;
		Main.npcChatText = "";
		Main.LocalPlayer.SetTalkNPC(-1);
		Interface.SetState(Build());
		SoundEngine.PlaySound(SoundID.MenuOpen);
	}

	public void Close()
	{
		if (!IsOpen)
			return;
		Interface.SetState(null);
		if (!IsAutomatic)
			SoundEngine.PlaySound(SoundID.MenuClose);
	}

	/// <summary>Opens or closes it when it is time.</summary>
	internal void Look()
	{
		if (!IsOpen && !IsAutomatic)
			return;
		bool may = !Main.LocalPlayer.dead && !(ClosesWithInventory && Main.playerInventory) && MayStay;
		if (IsOpen && !may)
			Close();
		else if (!IsOpen && may)
			Interface.SetState(Build());
	}

	protected sealed override void Register()
	{
		ModTypeLookup<Window>.Register(this);
		All.Add(this);
	}

	public sealed override void SetupContent() => SetStaticDefaults();
}
