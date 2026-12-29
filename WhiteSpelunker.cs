using System;
using Microsoft.Xna.Framework;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;

namespace TidyBuffs
{
	/// <summary>
	/// The game shows ore to a player with the Spelunker effect by raising only the red and green parts of
	/// its light, which paints everything yellow. Here all three parts are raised equally: the ore looks the
	/// way it does under an ordinary white lamp.
	/// </summary>
	public class WhiteSpelunker : ModSystem
	{
		// The block that was lit last; DrawSingleTile_SlicedBlock draws the same block right after that.
		private static int litX = -1;
		private static int litY = -1;

		private delegate bool LightAnimatedTile(bool spelunkable, int x, int y, ref Color light, bool canDoDust);

		public override void Load()
		{
			IL_TileDrawing.DrawSingleTile += EditSingleTile;
			IL_TileDrawing.DrawAnimatedTile_AdjustForVisionChangers += EditAnimatedTile;
			IL_TileDrawing.DrawSingleTile_SlicedBlock += EditSlicedBlock;
		}

		private static bool Enabled => TidyBuffsConfig.Instance.WhiteSpelunker;

		/// <summary>
		/// The game makes glittering blocks (all ore) 1.6 times brighter after lighting them. Without the
		/// correction everything above 62% would look the same, and ore would outshine chests.
		/// </summary>
		private static float Brightness(int type)
			=> TidyBuffsConfig.Instance.SpelunkerBrightness / 100f / (Main.tileShine2[type] ? 1.6f : 1f);

		#region Edits

		// Both methods ask "is this ore?" and then light it yellow. After our answer "no, already done"
		// the game skips its own yellow part, and with the setting off its answer passes unchanged.
		private void EditSingleTile(ILContext il)
		{
			var c = new ILCursor(il);
			if (!GotoSpelunkerCheck(c))
				return;
			c.Emit(OpCodes.Ldarg_1);              // drawData
			c.Emit(OpCodes.Ldarg, 6);             // tileX
			c.Emit(OpCodes.Ldarg, 7);             // tileY
			c.EmitDelegate<Func<bool, TileDrawInfo, int, int, bool>>(static (spelunkable, drawData, x, y) =>
			{
				if (!spelunkable || !Enabled)
					return spelunkable;
				litX = x;
				litY = y;
				Light(x, y, ref drawData.tileLight, true);
				return false;
			});
		}

		private void EditAnimatedTile(ILContext il)
		{
			var c = new ILCursor(il);
			if (!GotoSpelunkerCheck(c))
				return;
			c.Emit(OpCodes.Ldarg_1);              // i
			c.Emit(OpCodes.Ldarg_2);              // j
			c.Emit(OpCodes.Ldarg, 7);             // ref tileLight
			c.Emit(OpCodes.Ldarg, 8);             // canDoDust
			c.EmitDelegate<LightAnimatedTile>(static (bool spelunkable, int x, int y, ref Color light, bool canDoDust) =>
			{
				if (!spelunkable || !Enabled)
					return spelunkable;
				Light(x, y, ref light, canDoDust);
				return false;
			});
		}

		// Solid blocks are drawn in small pieces, each mixed half and half with the real light around it.
		// In darkness that would leave the ore half as bright as asked, so the pieces are raised too.
		private void EditSlicedBlock(ILContext il)
		{
			var c = new ILCursor(il);
			int edited = 0;
			int slices = -1;
			while (c.TryGotoNext(MoveType.After,
				i => i.MatchLdloca(out slices),
				i => i.MatchCall(typeof(Lighting), nameof(Lighting.GetColor9Slice))
					|| i.MatchCall(typeof(Lighting), nameof(Lighting.GetColor4Slice))))
			{
				c.Emit(OpCodes.Ldloc, slices);
				c.Emit(OpCodes.Ldarg_2);          // tileX
				c.Emit(OpCodes.Ldarg_3);          // tileY
				c.EmitDelegate<Action<Vector3[], int, int>>(static (pieces, x, y) =>
				{
					if (x != litX || y != litY || !Main.LocalPlayer.findTreasure || !Enabled)
						return;
					var floor = new Vector3(Brightness(Main.tile[x, y].TileType));
					for (int i = 0; i < pieces.Length; i++)
						pieces[i] = Vector3.Max(pieces[i], floor);
				});
				edited++;
			}
			if (edited != 2)
				Mod.Logger.Warn($"White Spelunker light: {edited} of 2 places found in DrawSingleTile_SlicedBlock, ore may look dimmer");
		}

		private bool GotoSpelunkerCheck(ILCursor c)
		{
			if (c.TryGotoNext(MoveType.After, i => i.MatchCall<Main>(nameof(Main.IsTileSpelunkable))))
				return true;
			// Better the usual yellow light than a game that does not start after an update.
			Mod.Logger.Warn($"White Spelunker light: the place in {c.Method.Name} was not found, the light stays yellow");
			return false;
		}

		#endregion

		private static void Light(int x, int y, ref Color light, bool canDoDust)
		{
			byte floor = (byte)(Brightness(Main.tile[x, y].TileType) * 255f);
			light.R = Math.Max(light.R, floor);
			light.G = Math.Max(light.G, floor);
			light.B = Math.Max(light.B, floor);

			// The same rare sparkle as in the game, white instead of gold.
			if (canDoDust && Main.instance.IsActive && !Main.gamePaused && Main.rand.NextBool(60))
			{
				Dust dust = Dust.NewDustDirect(new Vector2(x * 16, y * 16), 16, 16, DustID.RainbowMk2, 0f, 0f, 150, Color.White, 0.3f);
				dust.fadeIn = 1f;
				dust.velocity *= 0.1f;
				dust.noGravity = true;
				dust.noLightEmittence = true;
			}
		}
	}
}
