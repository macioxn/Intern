/// <summary>
/// A cup and what's in it. The machine brews coffee into it, and it takes sugar cubes and finally
/// a lid when they're dropped onto it. Milk runs in from the jug held over it (see <see cref="MilkPourer"/>).
/// Brewed, E outside the station picks it up to bring to whoever ordered it. Carried roughly it spills
/// (see <see cref="CupSpill"/>), a lid makes that harder.
/// </summary>
public sealed class CoffeeCup : Component, IItemDropTarget, Component.IPressable
{
	public const int MaxSugar = 5;

	/// <summary>
	/// How much one portion of milk fills the cup (1 is full).
	/// </summary>
	public const float MilkFill = 0.2f;

	/// <summary>
	/// Box that shows the drink. It's stretched upwards as the cup fills. Found by name "Liquid" when not set.
	/// </summary>
	[Property] public GameObject Liquid { get; set; }

	/// <summary>
	/// Shown once a lid was put on. Found by name "Lid" when not set.
	/// </summary>
	[Property] public GameObject Lid { get; set; }

	/// <summary>
	/// Height of the cup's floor, where the drink starts.
	/// </summary>
	[Property] public float FloorHeight { get; set; } = 0.4f;

	/// <summary>
	/// How high the drink reaches in a full cup, measured from the floor.
	/// </summary>
	[Property] public float InnerHeight { get; set; } = 3.9f;

	/// <summary>
	/// Draw the drink as a flat round surface at its level instead of a stretched box,
	/// for a round cup model that's narrower at the bottom. Only changes the look.
	/// </summary>
	[Property, Group( "Liquid Look" )] public bool LiquidAsSurface { get; set; }

	/// <summary>
	/// Radius of the drink's surface at the cup's floor and when the cup is full, when <see cref="LiquidAsSurface"/> is on.
	/// </summary>
	[Property, Group( "Liquid Look" )] public float SurfaceRadiusAtFloor { get; set; } = 1.25f;
	[Property, Group( "Liquid Look" )] public float SurfaceRadiusWhenFull { get; set; } = 1.9f;
	[Property, Group( "Liquid Look" )] public float SurfaceThickness { get; set; } = 0.2f;

	public CoffeeType Coffee { get; private set; }
	public int Sugar { get; private set; }
	public bool HasLid { get; private set; }
	public bool IsBrewing { get; private set; }
	/// <summary>
	/// How full the cup was made (1 is full), what's in it counts from this. Spilling doesn't change it, see <see cref="Level"/>.
	/// </summary>
	public float Fill { get; private set; }

	/// <summary>
	/// Share of the drink that got spilled on the way, 0 to 1.
	/// </summary>
	public float Spilled { get; private set; }

	/// <summary>
	/// How full the cup really is now, after spilling.
	/// </summary>
	public float Level => Math.Clamp( Fill, 0f, 1f ) * (1f - Spilled);

	/// <summary>
	/// So little is left that nobody would take it.
	/// </summary>
	public bool IsSpilledOut => Spilled >= SpilledOutShare;

	public const float SpilledOutShare = 0.95f;

	/// <summary>
	/// Milk poured in, in portions. Pouring stops whenever the jug leaves the cup, so it can be 1.4 and so on.
	/// </summary>
	public float MilkAmount { get; private set; }

	/// <summary>
	/// Whole portions of milk in the cup.
	/// </summary>
	public int Milk => (int)MathF.Floor( MilkAmount + 0.001f );

	/// <summary>
	/// Time since the last whole portion was completed, for the HUD's "+1 Milk".
	/// </summary>
	public TimeSince SinceMilkPortion { get; private set; } = 100f;

	/// <summary>
	/// How many portions of milk still fit before the cup is full.
	/// </summary>
	public float MilkRoom => Math.Max( 0f, (1f - Fill) / MilkFill );

	/// <summary>
	/// World height of the drink's surface (or of the cup's floor when it's empty).
	/// </summary>
	public float LiquidTop => WorldPosition.z + FloorHeight + InnerHeight * Level;

	public bool IsEmpty => Coffee == CoffeeType.None && !IsBrewing && Fill <= 0f;

	/// <summary>
	/// Brewed and out of the machine's hands, so it can be picked up and carried.
	/// </summary>
	public bool IsReady => Coffee != CoffeeType.None && !IsBrewing;

	/// <summary>
	/// Colour of the drink: coffee, lighter with every bit of milk.
	/// </summary>
	public Color DrinkColor
	{
		get
		{
			var fill = Math.Clamp( Fill, 0f, 1f );
			var milkShare = fill > 0f ? Math.Clamp( MilkAmount * MilkFill / fill, 0f, 1f ) : 0f;
			return Color.Lerp( CoffeeRecipes.CoffeeColor, CoffeeRecipes.MilkColor, milkShare * 0.8f );
		}
	}
	public CoffeeRecipe Recipe => CoffeeRecipes.Get( Coffee );

	Vector3 _liquidScale;
	ModelRenderer _liquidRenderer;

	protected override void OnAwake()
	{
		Liquid ??= GameObject.Children.FirstOrDefault( x => x.Name == "Liquid" );
		Lid ??= GameObject.Children.FirstOrDefault( x => x.Name == "Lid" );

		if ( Liquid.IsValid() )
		{
			_liquidScale = Liquid.LocalScale;
			_liquidRenderer = Liquid.Components.Get<ModelRenderer>();
		}

		UpdateVisuals();
	}

	public void StartBrewing()
	{
		IsBrewing = true;
		Fill = 0f;
		UpdateVisuals();
	}

	public void SetBrewFill( float fill )
	{
		Fill = fill;
		UpdateVisuals();
	}

	public void FinishBrewing( CoffeeType type )
	{
		IsBrewing = false;
		Coffee = type;
		Fill = Math.Max( Fill, CoffeeRecipes.Get( type ).Fill );
		UpdateVisuals();
	}

	/// <summary>
	/// Lose some of the drink: <paramref name="share"/> of what was made. What's in it stays the same, there's just less.
	/// </summary>
	public void Spill( float share )
	{
		if ( share <= 0f || Fill <= 0f ) return;

		Spilled = Math.Clamp( Spilled + share, 0f, 1f );

		// The last few drops go with it.
		if ( Spilled >= SpilledOutShare ) Spilled = 1f;

		UpdateVisuals();
	}

	/// <summary>
	/// Milk can be poured in: there's coffee and it isn't full.
	/// </summary>
	public bool CanTakeMilk => !HasLid && !IsBrewing && Coffee != CoffeeType.None && Fill < 0.99f;

	/// <summary>
	/// Pour some milk in (in portions). The drink rises and lightens with it.
	/// </summary>
	public void AddMilk( float portions )
	{
		if ( portions <= 0f ) return;

		var before = Milk;
		MilkAmount += portions;
		Fill = Math.Min( 1f, Fill + portions * MilkFill );

		if ( Milk > before ) SinceMilkPortion = 0;

		UpdateVisuals();
	}

	public bool CanAccept( Draggable item )
	{
		if ( item.ItemType == "MilkJug" ) return CanTakeMilk;
		if ( HasLid || IsBrewing || item.GameObject == GameObject ) return false;

		return item.ItemType switch
		{
			"Sugar" => Sugar < MaxSugar,
			"Lid" => Coffee != CoffeeType.None,
			_ => false,
		};
	}

	public bool Accept( Draggable item, Workstation station )
	{
		switch ( item.ItemType )
		{
			case "Sugar":
				Sugar++;
				item.Consume();
				return true;

			case "MilkJug":
				// Only for a jug without a MilkPourer: one portion at once.
				var jug = item.Components.Get<SupplyContainer>();
				if ( jug is not null && !jug.TryTake() ) return false;

				AddMilk( 1f );
				return true;

			case "Lid":
				HasLid = true;
				item.Consume();
				UpdateVisuals();
				return true;
		}

		return false;
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		if ( player is null || player.ActiveStation is not null || player.HandsFull || !IsReady ) return false;

		var item = Components.Get<Draggable>();
		return item is null || (!item.Locked && !item.IsCarried && !item.IsHeld);
	}

	bool IPressable.Press( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		return player is not null && player.PickUpCup( this );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( $"Pick Up {Title}", "coffee", "" );

	/// <summary>
	/// Short name of the drink, like "Latte" or "Americano with Milk".
	/// </summary>
	public string Title
	{
		get
		{
			if ( IsBrewing ) return "Brewing...";
			if ( Coffee == CoffeeType.None ) return "Empty Cup";
			if ( IsSpilledOut ) return "Spilled Cup";

			var recipe = Recipe;

			if ( recipe.Milk > 0 )
			{
				if ( Milk < recipe.Milk ) return $"{recipe.Name} (Needs Milk)";
				if ( Milk > recipe.Milk ) return $"{recipe.Name} with Extra Milk";
				return recipe.Name;
			}

			return Milk > 0 ? $"{recipe.Name} with Milk" : recipe.Name;
		}
	}

	/// <summary>
	/// Extra lines for the cup's tooltip: milk, sugar, lid.
	/// </summary>
	public IEnumerable<string> Details => GetDetails( true );

	public IEnumerable<string> GetDetails( bool withMilk )
	{
		var recipe = Recipe;

		if ( withMilk )
		{
			if ( Coffee != CoffeeType.None && recipe.Milk > 0 ) yield return $"Milk: {Milk}/{recipe.Milk}";
			else if ( Milk > 0 ) yield return $"Milk: {Milk}";
		}

		if ( Sugar > 0 ) yield return $"Sugar: {Sugar}";
		if ( Spilled >= 0.01f ) yield return $"Spilled: {(int)MathF.Round( Spilled * 100f )}%";
		if ( HasLid ) yield return "Lid on";
	}

	void UpdateVisuals()
	{
		if ( Lid.IsValid() ) Lid.Enabled = HasLid;
		if ( !Liquid.IsValid() ) return;

		var fill = Math.Clamp( Fill, 0f, 1f );
		var level = Level;
		Liquid.Enabled = level > 0.01f;

		var height = InnerHeight * level;

		if ( LiquidAsSurface )
		{
			// a thin disc at the drink's level, as wide as the cup is there
			// the liquid object starts disabled, so look its renderer up including disabled ones
			if ( !_liquidRenderer.IsValid() ) _liquidRenderer = Liquid.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
			var size = _liquidRenderer.IsValid() && _liquidRenderer.Model is not null ? _liquidRenderer.Model.Bounds.Size : new Vector3( 50f );
			var radius = MathX.Lerp( SurfaceRadiusAtFloor, SurfaceRadiusWhenFull, level );
			Liquid.LocalScale = new Vector3( radius * 2f / size.x, radius * 2f / size.y, SurfaceThickness / size.z );
			Liquid.LocalPosition = Liquid.LocalPosition.WithZ( FloorHeight + height - SurfaceThickness * 0.5f );
			if ( _liquidRenderer.IsValid() ) _liquidRenderer.Tint = DrinkColor;
			return;
		}

		Liquid.LocalScale = _liquidScale.WithZ( height / 50f );
		Liquid.LocalPosition = Liquid.LocalPosition.WithZ( FloorHeight + height * 0.5f );

		if ( _liquidRenderer.IsValid() ) _liquidRenderer.Tint = DrinkColor;
	}
}
