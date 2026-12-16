/// <summary>
/// What a coworker asked for: one of the coffees on the menu and how many sugar cubes.
/// </summary>
public sealed class CoffeeOrder
{
	/// <summary>
	/// Taken off the pay for each sugar cube too many or too few.
	/// </summary>
	public const int SugarPenalty = 1;

	/// <summary>
	/// Taken off the pay when the milk isn't what the recipe wants.
	/// </summary>
	public const int MilkPenalty = 2;

	/// <summary>
	/// Paid on top when everything is just right.
	/// </summary>
	public const int PerfectTip = 2;

	/// <summary>
	/// Spilling less than this share of the drink goes unnoticed.
	/// </summary>
	public const float SpillAllowance = 0.05f;

	/// <summary>
	/// Taken off the pay for a cup spilled nearly empty, less for a smaller spill (at least $1 once it's noticed).
	/// </summary>
	public const int SpillPenalty = 5;

	public CoffeeType Type { get; init; }
	public int Sugar { get; init; }

	public CoffeeRecipe Recipe => CoffeeRecipes.Get( Type );

	public string SugarText => Sugar switch
	{
		0 => "No Sugar",
		_ => $"{Sugar} Sugar",
	};

	/// <summary>
	/// Like "Latte, 2 Sugar".
	/// </summary>
	public string Text => $"{Recipe.Name}, {SugarText}";

	public static CoffeeOrder Random( int maxSugar )
	{
		var menu = CoffeeRecipes.Menu;

		return new CoffeeOrder
		{
			Type = menu[Game.Random.Int( 0, menu.Length - 1 )],
			Sugar = Game.Random.Int( 0, Math.Max( 0, maxSugar ) ),
		};
	}

	/// <summary>
	/// What this cup (of the right coffee, not spilled out) is worth: the menu price, less for every sugar cube off,
	/// for wrong milk and for what got spilled, never under $1, and a tip when it's exactly right.
	/// </summary>
	public CoffeeReview Review( CoffeeCup cup )
	{
		var recipe = Recipe;
		var problems = new List<string>();
		var pay = recipe.Price;

		var sugarOff = cup.Sugar - Sugar;
		if ( sugarOff > 0 ) problems.Add( "Too sweet." );
		if ( sugarOff < 0 ) problems.Add( "Needs more sugar." );
		pay -= Math.Abs( sugarOff ) * SugarPenalty;

		var milkOff = cup.Milk - recipe.Milk;
		if ( milkOff > 0 ) problems.Add( "Too much milk." );
		if ( milkOff < 0 ) problems.Add( "Not enough milk." );
		if ( milkOff != 0 ) pay -= MilkPenalty;

		var spilled = cup.Spilled;
		if ( spilled >= SpillAllowance )
		{
			pay -= Math.Max( 1, (int)MathF.Round( spilled * SpillPenalty, MidpointRounding.AwayFromZero ) );
			problems.Add( spilled < 0.2f ? "Some of it got spilled." : spilled < 0.5f ? "A good part of it is gone." : "Most of it is gone." );
		}

		pay = Math.Max( 1, pay );

		if ( problems.Count == 0 )
		{
			return new CoffeeReview( pay + PerfectTip, true, "Perfect, thank you!" );
		}

		return new CoffeeReview( pay, false, $"Thanks. {string.Join( " ", problems )}" );
	}
}

/// <summary>
/// How a delivered coffee went down: what it paid (tip included) and what the coworker said.
/// </summary>
public readonly record struct CoffeeReview( int Pay, bool Perfect, string Comment );
