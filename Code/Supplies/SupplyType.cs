public enum SupplyType
{
	Cups,
	Lids,
	Sugar,
	Milk,
	Coffee,
	Paper,
}

public static class SupplyInfo
{
	public static string Name( SupplyType type ) => type switch
	{
		SupplyType.Cups => "Cups",
		SupplyType.Lids => "Lids",
		SupplyType.Sugar => "Sugar",
		SupplyType.Milk => "Milk",
		SupplyType.Coffee => "Coffee",
		SupplyType.Paper => "Paper",
		_ => type.ToString(),
	};

	/// <summary>
	/// Colour of the crate you carry around, so it's clear what you're holding.
	/// </summary>
	public static Color CrateColor( SupplyType type ) => type switch
	{
		SupplyType.Cups => new Color( 0.76f, 0.6f, 0.42f ),
		SupplyType.Lids => new Color( 0.3f, 0.3f, 0.33f ),
		SupplyType.Sugar => new Color( 0.95f, 0.95f, 0.95f ),
		SupplyType.Milk => new Color( 0.6f, 0.75f, 0.95f ),
		SupplyType.Coffee => new Color( 0.42f, 0.27f, 0.17f ),
		SupplyType.Paper => new Color( 0.93f, 0.9f, 0.78f ),
		_ => Color.Gray,
	};

	/// <summary>
	/// Text on a crate of this colour: dark on light crates, white on dark ones.
	/// </summary>
	public static Color LabelColor( SupplyType type )
	{
		var c = CrateColor( type );
		var light = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
		return light > 0.5f ? new Color( 0.1f, 0.1f, 0.12f ) : Color.White;
	}
}
