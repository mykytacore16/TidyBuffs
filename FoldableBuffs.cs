using System;
using System.Collections.Generic;
using System.Reflection;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace TidyBuffs
{
	/// <summary>Decides which effects go into the drawer.</summary>
	internal static class FoldableBuffs
	{
		/// <summary>Buffs given by something you drink or eat, including modded potions.</summary>
		private static bool[] potion;

		/// <summary>Effects of things standing nearby. The game flags them as debuffs only to forbid cancelling them.</summary>
		private static readonly HashSet<int> Surroundings = new()
		{
			BuffID.Campfire, BuffID.HeartLamp, BuffID.StarInBottle, BuffID.Sunflower,
			BuffID.MonsterBanner, BuffID.CatBast,
			BuffID.PeaceCandle, BuffID.WaterCandle, BuffID.ShadowCandle,
		};

		public static bool IsSurroundings(int type) => Surroundings.Contains(type);

		public static bool IsHarmful(int type) => Main.debuff[type] && !IsSurroundings(type);

		public static bool IsFoldable(int type)
		{
			switch (TidyBuffsConfig.Instance.Fold)
			{
				case FoldMode.Everything:
					return true;
				case FoldMode.AllHelpful:
					return !IsHarmful(type);
			}

			potion ??= FindPotions();
			return type < potion.Length && potion[type];
		}

		private static bool[] FindPotions()
		{
			var result = new bool[BuffLoader.BuffCount];
			foreach (Item item in ContentSamples.ItemsByType.Values)
			{
				int type = item.buffType;
				if (type <= 0 || type >= result.Length || item.buffTime <= 0)
					continue;
				bool swallowed = item.consumable
					|| item.useStyle is ItemUseStyleID.DrinkLiquid or ItemUseStyleID.EatFood or ItemUseStyleID.DrinkLong;
				if (swallowed && !Main.debuff[type] && !Main.vanityPet[type] && !Main.lightPet[type])
					result[type] = true;
			}
			return result;
		}

		public static void Unload()
		{
			potion = null;
			improveGameLooked = false;
			improveGamePlayer = null;
			improveGameFlags = null;
			improveGameConfig = null;
			improveGameHide = null;
		}

		#region ImproveGame

		// ImproveGame can hide the icons of its endless potions. It still asks the game to draw them and
		// blanks the picture later, so without this check they would leave empty cells in the drawer.
		private static bool improveGameLooked;
		private static ModPlayer improveGamePlayer;
		private static PropertyInfo improveGameFlags;
		private static ModConfig improveGameConfig;
		private static FieldInfo improveGameHide;

		public static bool IsHiddenByImproveGame(int type)
		{
			if (!improveGameLooked)
			{
				improveGameLooked = true;
				if (ModLoader.TryGetMod("ImproveGame", out Mod mod) && mod.TryFind("InfiniteBuffModPlayer", out improveGamePlayer))
				{
					improveGameFlags = improveGamePlayer.GetType().GetProperty("ActivationFlags");
					improveGameConfig = mod.GetConfig("UIConfigs");
					improveGameHide = improveGameConfig?.GetType().GetField("HideNoConsumeBuffs");
				}
			}
			return improveGameHide?.GetValue(improveGameConfig) is true
				&& Main.LocalPlayer.TryGetModPlayer(improveGamePlayer, out ModPlayer player)
				&& improveGameFlags?.GetValue(player) is bool[] flags
				&& type < flags.Length && flags[type];
		}

		#endregion
	}
}
