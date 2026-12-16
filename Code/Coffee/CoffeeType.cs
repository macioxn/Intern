public enum CoffeeType
{
	None,
	Espresso,
	Americano,
	Cappuccino,
	Latte,
}

/// <summary>
/// How a coffee is made: how long the machine brews it, how full the cup gets
/// and how many portions of milk it needs from the jug afterwards. <see cref="Price"/> is what a coworker pays for it.
/// </summary>
public sealed class CoffeeRecipe
{
	public string Name { get; init; }
	public float BrewTime { get; init; }
	public float Fill { get; init; }
	public int Milk { get; init; }
	public int Price { get; init; }
}

public static class CoffeeRecipes
{
	public static readonly CoffeeType[] Menu = { CoffeeType.Espresso, CoffeeType.Americano, CoffeeType.Cappuccino, CoffeeType.Latte };

	public static readonly Color CoffeeColor = new( 0.24f, 0.13f, 0.07f );
	public static readonly Color MilkColor = new( 0.95f, 0.9f, 0.8f );

	static readonly CoffeeRecipe Espresso = new() { Name = "Espresso", BrewTime = 2.5f, Fill = 0.35f, Milk = 0, Price = 3 };
	static readonly CoffeeRecipe Americano = new() { Name = "Americano", BrewTime = 4f, Fill = 0.8f, Milk = 0, Price = 4 };
	static readonly CoffeeRecipe Cappuccino = new() { Name = "Cappuccino", BrewTime = 3f, Fill = 0.45f, Milk = 1, Price = 5 };
	static readonly CoffeeRecipe Latte = new() { Name = "Latte", BrewTime = 3f, Fill = 0.35f, Milk = 2, Price = 6 };
	static readonly CoffeeRecipe Nothing = new() { Name = "Nothing", BrewTime = 1f, Fill = 0f, Milk = 0 };

	public static CoffeeRecipe Get( CoffeeType type ) => type switch
	{
		CoffeeType.Espresso => Espresso,
		CoffeeType.Americano => Americano,
		CoffeeType.Cappuccino => Cappuccino,
		CoffeeType.Latte => Latte,
		_ => Nothing,
	};
}
