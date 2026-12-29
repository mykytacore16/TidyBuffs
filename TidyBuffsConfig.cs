using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace TidyBuffs
{
	public enum FoldMode
	{
		Potions,
		AllHelpful,
		Everything,
	}

	/// <summary>Client-only visual settings.</summary>
	public class TidyBuffsConfig : ModConfig
	{
		public override ConfigScope Mode => ConfigScope.ClientSide;

		public static TidyBuffsConfig Instance => ModContent.GetInstance<TidyBuffsConfig>();

		[DefaultValue(FoldMode.Potions)]
		[DrawTicks]
		public FoldMode Fold { get; set; } = FoldMode.Potions;

		[DefaultValue(true)]
		public bool WhiteSpelunker { get; set; } = true;

		[DefaultValue(80)]
		[Range(30, 100)]
		[Increment(5)]
		[Slider]
		public int SpelunkerBrightness { get; set; } = 80;
	}
}
