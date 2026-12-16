/// <summary>
/// Brews the selected coffee into the empty cup standing under the nozzle.
/// Driven from the machine panel that shows up while its workstation is in use.
/// </summary>
public sealed class CoffeeMachine : Component
{
	/// <summary>
	/// Where the cup has to stand. Found among the children when not set.
	/// </summary>
	[Property] public SnapSocket CupSocket { get; set; }

	/// <summary>
	/// Thin stream of coffee shown while brewing. Found by name "Stream" when not set.
	/// </summary>
	[Property] public GameObject Stream { get; set; }

	/// <summary>
	/// Brew time multiplier, for upgrades later (2 brews twice as fast).
	/// </summary>
	[Property] public float Speed { get; set; } = 1f;

	/// <summary>
	/// The coffee beans in the hopper on top, one portion per brew. Found among the children (a Coffee supply) when not set;
	/// without one the machine brews without beans.
	/// </summary>
	[Property] public SupplyContainer Beans { get; set; }

	public CoffeeType Selected { get; private set; } = CoffeeType.Espresso;
	public CoffeeType BrewingType { get; private set; }
	public float Progress { get; private set; }
	public bool IsBrewing => _cup.IsValid();

	CoffeeCup _cup;

	protected override void OnStart()
	{
		CupSocket ??= Components.Get<SnapSocket>( FindMode.EnabledInSelfAndDescendants );
		Beans ??= Components.GetAll<SupplyContainer>( FindMode.EnabledInSelfAndDescendants ).FirstOrDefault( x => x.Type == SupplyType.Coffee );
		Stream ??= GameObject.GetAllObjects( false ).FirstOrDefault( x => x.Name == "Stream" );

		if ( Stream.IsValid() ) Stream.Enabled = false;
	}

	public CoffeeCup CupInPlace => CupSocket?.Item?.Components.Get<CoffeeCup>();

	/// <summary>
	/// Beans for at least one more brew.
	/// </summary>
	public bool HasBeans => !Beans.IsValid() || !Beans.IsEmpty;

	public bool CanBrew => !IsBrewing && HasBeans && Selected != CoffeeType.None && CupInPlace is { IsEmpty: true, HasLid: false };

	/// <summary>
	/// What the machine's display says right now.
	/// </summary>
	public string Status
	{
		get
		{
			if ( IsBrewing ) return $"Brewing {CoffeeRecipes.Get( BrewingType ).Name}";
			if ( !HasBeans ) return "Out of Coffee";

			var cup = CupInPlace;
			if ( cup is null ) return "Place a cup under the nozzle";
			if ( !cup.IsEmpty ) return "This cup is not empty";

			return "Ready";
		}
	}

	public void Select( CoffeeType type )
	{
		if ( IsBrewing ) return;
		Selected = type;
	}

	public void Brew()
	{
		if ( !CanBrew ) return;
		if ( Beans.IsValid() && !Beans.TryTake() ) return;

		_cup = CupInPlace;
		BrewingType = Selected;
		Progress = 0f;

		_cup.StartBrewing();
		SetCupLocked( true );

		if ( Stream.IsValid() ) Stream.Enabled = true;
	}

	protected override void OnUpdate()
	{
		if ( _cup is null ) return;

		if ( !_cup.IsValid() )
		{
			StopBrewing();
			return;
		}

		var recipe = CoffeeRecipes.Get( BrewingType );
		Progress = Math.Min( 1f, Progress + Time.Delta * Speed / recipe.BrewTime );
		_cup.SetBrewFill( recipe.Fill * Progress );

		if ( Progress >= 1f )
		{
			_cup.FinishBrewing( BrewingType );
			SetCupLocked( false );
			StopBrewing();
		}
	}

	void StopBrewing()
	{
		_cup = null;
		if ( Stream.IsValid() ) Stream.Enabled = false;
	}

	void SetCupLocked( bool locked )
	{
		var item = _cup?.Components.Get<Draggable>();
		if ( item is not null ) item.Locked = locked;
	}
}
