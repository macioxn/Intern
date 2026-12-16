/// <summary>
/// Decides when the coworkers want coffee. One of these goes in the scene; without it nobody orders.
/// <para>
/// Orders come at random moments, the way customers walk into a shop: at every moment each coworker without
/// an order has the same small chance to ask for one. That makes the gaps uneven. Most are around the average,
/// but now and then two orders come within seconds and now and then nobody orders for a long while.
/// </para>
/// <para>
/// Every free coworker adds to the chance, so the gaps shrink as the office fills with coworkers and grow
/// again while most of them are already waiting for a cup.
/// </para>
/// </summary>
public sealed class OrderScheduler : Component
{
	/// <summary>
	/// On average one free coworker asks for a coffee after this many seconds. Six free coworkers together
	/// order every 40 seconds on average at 240, three of them every 80.
	/// </summary>
	[Property, Group( "Timing" )] public float AverageWait { get; set; } = 240f;

	/// <summary>
	/// Makes every coworker order this many times as often (2: twice as often). For upgrades and a busier office later on.
	/// </summary>
	[Property, Group( "Timing" ), Range( 0.1f, 5f )] public float Pace { get; set; } = 1f;

	/// <summary>
	/// With this many orders waiting nobody else orders until one is handed out. 0: no limit.
	/// </summary>
	[Property, Group( "Timing" ), Range( 0, 10 )] public int MaxWaiting { get; set; } = 3;

	/// <summary>
	/// Seconds before the first order once the game starts. That one always comes, the rest come at random.
	/// </summary>
	[Property, Group( "Timing" )] public float FirstOrderDelay { get; set; } = 3f;

	/// <summary>
	/// After any order, the chance that another coworker wants one too a moment later.
	/// It can happen again after that one, so now and then three come at once.
	/// </summary>
	[Property, Group( "Together" ), Range( 0f, 1f )] public float TogetherChance { get; set; } = 0.08f;

	/// <summary>
	/// The "me too" order comes 0.5 seconds to this many seconds after the one before it.
	/// </summary>
	[Property, Group( "Together" )] public float TogetherDelay { get; set; } = 3f;

	/// <summary>
	/// With no order waiting for this many seconds, someone orders right away. 0: no limit, a quiet spell can last any time.
	/// </summary>
	[Property, Group( "Quiet" )] public float LongestQuiet { get; set; } = 75f;

	/// <summary>
	/// How long no order has been waiting.
	/// </summary>
	public TimeSince SinceQuiet { get; private set; }

	TimeSince _sinceStart;
	bool _firstOrderPlaced;
	bool _togetherPending;
	TimeUntil _together;

	protected override void OnStart()
	{
		_sinceStart = 0;
		SinceQuiet = 0;
	}

	protected override void OnUpdate()
	{
		// Only whoever owns the office decides, not every client.
		if ( IsProxy ) return;

		var customers = Scene.GetAllComponents<CoffeeCustomer>().ToList();
		if ( customers.Any( x => x.Order is not null ) ) SinceQuiet = 0;

		if ( !_firstOrderPlaced )
		{
			if ( _sinceStart >= FirstOrderDelay ) _firstOrderPlaced = PlaceOrder( customers );
			return;
		}

		if ( _togetherPending && _together )
		{
			_togetherPending = false;
			PlaceOrder( customers );
		}

		// Each free coworker adds their share to the chance of an order coming this frame.
		var rate = customers.Where( x => x.CanOrder ).Sum( x => x.Thirst ) * Pace / MathF.Max( AverageWait, 1f );
		var due = Game.Random.Float( 0f, 1f ) < 1f - MathF.Exp( -rate * Time.Delta );

		if ( LongestQuiet > 0f && SinceQuiet > LongestQuiet ) due = true;
		if ( due ) PlaceOrder( customers );
	}

	/// <summary>
	/// One of the free coworkers orders (the thirstier ones more likely). False when all of them are waiting or resting,
	/// or <see cref="MaxWaiting"/> orders are waiting already.
	/// </summary>
	public bool PlaceOrder( List<CoffeeCustomer> customers )
	{
		if ( MaxWaiting > 0 && customers.Count( x => x.Order is not null ) >= MaxWaiting ) return false;

		var free = customers.Where( x => x.CanOrder ).ToList();
		if ( free.Count == 0 ) return false;

		var roll = Game.Random.Float( 0f, free.Sum( x => x.Thirst ) );
		var customer = free[^1];

		foreach ( var candidate in free )
		{
			roll -= candidate.Thirst;
			if ( roll > 0f ) continue;

			customer = candidate;
			break;
		}

		customer.PlaceOrder();
		SinceQuiet = 0;

		if ( Game.Random.Float( 0f, 1f ) < TogetherChance )
		{
			_togetherPending = true;
			_together = Game.Random.Float( 0.5f, MathF.Max( 0.5f, TogetherDelay ) );
		}

		return true;
	}
}
