using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace TidyBuffs
{
	/// <summary>Remembers for every character whether the effects are folded, and handles the hotkey.</summary>
	public class TidyBuffsPlayer : ModPlayer
	{
		public static ModKeybind ToggleKey { get; private set; }

		public bool Folded { get; private set; }

		public override void Load()
			=> ToggleKey = KeybindLoader.RegisterKeybind(Mod, "ToggleFold", "None");

		public override void Unload() => ToggleKey = null;

		public void Toggle()
		{
			Folded = !Folded;
			SoundEngine.PlaySound(Folded ? SoundID.MenuClose : SoundID.MenuOpen);
		}

		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (ToggleKey.JustPressed)
				Toggle();
		}

		public override void SaveData(TagCompound tag)
		{
			if (Folded)
				tag["folded"] = true;
		}

		public override void LoadData(TagCompound tag) => Folded = tag.GetBool("folded");
	}
}
