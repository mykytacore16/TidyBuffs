using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace TidyBuffs
{
	/// <summary>
	/// The row of effects under the hotbar: what always stays visible first, then the tab, then everything
	/// that folds. The game still draws every icon itself (time, tooltip, right click, other mods); this
	/// class only tells it where, so nothing is replaced.
	/// </summary>
	public class PotionDrawer : ModSystem
	{
		private const int CellWidth = 38;
		private const int CellHeight = 50;
		private const int CellsPerRow = 11;
		private const int IconSize = 32;
		/// <summary>The golden line around the tab, outside the usual black one: one "big" pixel.</summary>
		private const int Outline = 2;

		private const float SlideSeconds = 0.35f;
		/// <summary>Part of the animation during which icons are still setting off one after another.</summary>
		private const float Stagger = 0.65f;
		/// <summary>How far to the left of its cell an icon appears.</summary>
		private const int SlideDistance = 14;

		/// <summary>Brightness of an effect icon the mouse is not on, the same as in the game.</summary>
		private const float IdleAlpha = 0.4f;

		// Three frames each: folded, half open, open. The outline is part of the picture; 2 empty pixels between frames.
		private static Asset<Texture2D> potionsIcon;
		private static Asset<Texture2D> everythingIcon;
		private static Asset<Texture2D> everythingDebuffIcon;

		private static bool drawingRow;
		private static bool laidOut;
		private static Point firstCell;
		private static int tabCell;
		private static float tabAlpha = IdleAlpha;

		/// <summary>Cell of every buff slot; folding ones also have their number behind the tab (from 0), others have -1.</summary>
		private static int[] cells = Array.Empty<int>();
		private static int[] numbers = Array.Empty<int>();
		private static readonly List<(int type, int time)> folding = new();
		private static bool movingIcon;

		/// <summary>0 = folded, 1 = open.</summary>
		private static float openness = 1f;
		private static long lastFrame;

		private static TidyBuffsPlayer LocalState => Main.LocalPlayer.GetModPlayer<TidyBuffsPlayer>();

		public override void Load()
		{
			potionsIcon = Mod.Assets.Request<Texture2D>("Assets/Potions");
			everythingIcon = Mod.Assets.Request<Texture2D>("Assets/Everything");
			everythingDebuffIcon = Mod.Assets.Request<Texture2D>("Assets/EverythingDebuff");
			On_Main.DrawInterface_Resources_Buffs += DrawRow;
			On_Main.DrawBuffIcon += DrawIcon;
			On_Main.TryGetBuffTime += HideMovingTime;
		}

		public override void Unload()
		{
			potionsIcon = everythingIcon = everythingDebuffIcon = null;
			FoldableBuffs.Unload();
		}

		public override void OnWorldLoad()
		{
			// No animation when entering a world.
			lastFrame = 0;
		}

		private static void DrawRow(On_Main.orig_DrawInterface_Resources_Buffs orig, Main self)
		{
			drawingRow = true;
			laidOut = false;
			try
			{
				orig(self);
			}
			finally
			{
				drawingRow = false;
			}
			if (laidOut && folding.Count > 0)
				DrawTab();
		}

		/// <summary>
		/// Runs at the first icon and not earlier: Fargo's Mutant Mod takes its hidden buffs out of the
		/// player's list for the time of drawing, and only here the list is the one being drawn.
		/// </summary>
		private static void LayOut(int x, int y)
		{
			laidOut = true;
			firstCell = new Point(x, y);

			Player player = Main.LocalPlayer;
			int slots = player.buffType.Length;
			if (cells.Length != slots)
			{
				cells = new int[slots];
				numbers = new int[slots];
			}

			folding.Clear();
			tabCell = 0;
			for (int i = 0; i < slots; i++)
			{
				int type = player.buffType[i];
				cells[i] = 0;
				numbers[i] = -1;
				if (type <= 0 || FoldableBuffs.IsHiddenByImproveGame(type))
					continue;
				if (FoldableBuffs.IsFoldable(type))
				{
					numbers[i] = folding.Count;
					folding.Add((type, Main.TryGetBuffTime(i, out int time) ? time : 0));
				}
				else
				{
					cells[i] = tabCell++;
				}
			}
			for (int i = 0; i < slots; i++)
			{
				if (numbers[i] >= 0)
					cells[i] = tabCell + 1 + numbers[i];
			}

			Animate();
		}

		private static void Animate()
		{
			float target = LocalState.Folded ? 0f : 1f;
			long now = Stopwatch.GetTimestamp();
			if (lastFrame == 0)
			{
				openness = target;
			}
			else
			{
				// Real time, so the speed is the same at 60 and at 240 frames per second.
				float step = (float)Math.Min(Stopwatch.GetElapsedTime(lastFrame, now).TotalSeconds, 0.05) / SlideSeconds;
				openness = openness < target ? Math.Min(target, openness + step) : Math.Max(target, openness - step);
			}
			lastFrame = now;
		}

		private static Point CellPosition(int cell)
			=> new(firstCell.X + cell % CellsPerRow * CellWidth, firstCell.Y + cell / CellsPerRow * CellHeight);

		/// <summary>How far an icon has come out: 0 = folded, 1 = in its cell.</summary>
		private static float SlideOf(int number)
		{
			float delay = folding.Count > 1 ? Stagger * number / (folding.Count - 1) : 0f;
			float t = MathHelper.Clamp((openness - delay) / (1f - Stagger), 0f, 1f);
			return 1f - (1f - t) * (1f - t) * (1f - t);
		}

		private static int DrawIcon(On_Main.orig_DrawBuffIcon orig, int hovered, int slot, int x, int y)
		{
			if (!drawingRow)
				return orig(hovered, slot, x, y); // the effects page of the inventory keeps the full list

			if (!laidOut)
				LayOut(x, y);

			Point cell = CellPosition(cells[slot]);
			float slide = numbers[slot] < 0 ? 1f : SlideOf(numbers[slot]);
			if (slide >= 1f)
				return orig(hovered, slot, cell.X, cell.Y);
			if (slide <= 0f)
			{
				Main.buffAlpha[slot] = 0.4f;
				return hovered;
			}

			// The icons light up one after another, each gliding the last few pixels to its cell. A moving
			// icon has no time under it and does not see the mouse, so it cannot be cancelled by accident.
			float alpha = Main.buffAlpha[slot];
			int mouseX = Main.mouseX;
			bool opening = !LocalState.Folded;
			Main.buffAlpha[slot] = opening ? slide : alpha * slide;
			Main.mouseX = -10000;
			movingIcon = true;
			try
			{
				// Whole "big" pixels only, otherwise the picture shimmers.
				int offset = (int)MathF.Round(SlideDistance * (1f - slide) / 2f) * 2;
				orig(hovered, slot, cell.X - offset, cell.Y);
			}
			finally
			{
				movingIcon = false;
				Main.mouseX = mouseX;
				// An icon that has just arrived is bright and then dims by itself like after the mouse leaves it.
				Main.buffAlpha[slot] = opening ? Math.Max(slide, IdleAlpha) : alpha;
			}
			return hovered;
		}

		private static bool HideMovingTime(On_Main.orig_TryGetBuffTime orig, int slot, out int time)
		{
			if (!movingIcon)
				return orig(slot, out time);
			time = 0;
			return false;
		}

		/// <summary>The tab is one more effect icon with the same brightness and text; only the golden outline sets it apart.</summary>
		private static void DrawTab()
		{
			Point corner = CellPosition(tabCell);
			const int size = IconSize + Outline * 2;
			var area = new Rectangle(corner.X - Outline, corner.Y - Outline, size, size);
			bool hover = area.Contains(Main.mouseX, Main.mouseY)
				&& !PlayerInput.IgnoreMouseInterface && !PlayerInput.UsingGamepad;
			tabAlpha = MathHelper.Clamp(tabAlpha + (hover ? 0.1f : -0.05f), IdleAlpha, 1f);

			Vector2 position = area.TopLeft();
			int stage = openness < 0.2f ? 0 : openness < 0.8f ? 1 : 2;
			var frame = new Rectangle(stage * (size + 2), 0, size, size);
			bool potionsOnly = TidyBuffsConfig.Instance.Fold == FoldMode.Potions;
			// A hidden debuff turns the icon red, the colour the game itself uses for them. The two pictures
			// replace each other instead of lying on top of one another, or the red would come out pink.
			float red = folding.Exists(static effect => FoldableBuffs.IsHarmful(effect.type)) ? 1f - openness : 0f;
			Main.spriteBatch.Draw((potionsOnly ? potionsIcon : everythingIcon).Value, position, frame, Color.White * (tabAlpha * (1f - red)));
			if (red > 0f)
				Main.spriteBatch.Draw(everythingDebuffIcon.Value, position, frame, Color.White * (tabAlpha * red));

			if (openness < 1f)
			{
				Main.spriteBatch.DrawString(FontAssets.ItemStack.Value, "x" + folding.Count,
					new Vector2(corner.X, corner.Y + IconSize + Outline), Color.White * (tabAlpha * (1f - openness)),
					0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
			}

			if (!hover)
				return;

			Main.LocalPlayer.mouseInterface = true;
			if (Main.mouseLeft && Main.mouseLeftRelease)
			{
				Main.mouseLeftRelease = false;
				LocalState.Toggle();
			}
			string title = Language.GetTextValue(potionsOnly ? "Mods.TidyBuffs.UI.TitlePotions" : "Mods.TidyBuffs.UI.TitleEffects", folding.Count);
			Main.instance.MouseTextHackZoom(title, 0, 0, Tooltip());
		}

		private static string Tooltip()
		{
			if (!LocalState.Folded)
				return Language.GetTextValue("Mods.TidyBuffs.UI.Fold");

			string text = Language.GetTextValue("Mods.TidyBuffs.UI.Unfold");
			string debuffs = string.Join(", ", folding.Where(static effect => FoldableBuffs.IsHarmful(effect.type))
				.Select(static effect => Lang.GetBuffName(effect.type)));
			if (debuffs != "")
				text += "\n" + Language.GetTextValue("Mods.TidyBuffs.UI.Debuffs", debuffs);

			(int type, int time) next = (0, int.MaxValue);
			foreach ((int type, int time) effect in folding)
			{
				// Endless effects and those of the surroundings have no countdown worth showing.
				if (effect.time > 2 && effect.time < next.time && !FoldableBuffs.IsSurroundings(effect.type) && !FoldableBuffs.IsHarmful(effect.type))
					next = effect;
			}
			if (next.type > 0)
			{
				string left = Lang.LocalizedDuration(TimeSpan.FromSeconds(next.time / 60), abbreviated: true, showAllAvailableUnits: false);
				text += "\n" + Language.GetTextValue("Mods.TidyBuffs.UI.EndsFirst", Lang.GetBuffName(next.type), left);
			}
			return text;
		}
	}
}
