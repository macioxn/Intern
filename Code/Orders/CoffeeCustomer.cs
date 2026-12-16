/// <summary>
/// A coworker who wants coffee now and then. When the <see cref="OrderScheduler"/> picks them they order one of
/// the coffees on the menu with some sugar, shown over their head (see <see cref="OrderBubble"/>) and in the HUD.
/// Walking up with the cup and pressing E hands it over and pays for it: the wrong coffee or an emptied cup
/// is refused, wrong sugar or milk and spilling pay less, and a coffee made just right pays a tip.
/// </summary>
public sealed class CoffeeCustomer : Component, Component.IPressable
{
	[Property] public string DisplayName { get; set; } = "Coworker";

	/// <summary>
	/// How often they want coffee compared with the others: 2 orders twice as often, 0 never.
	/// </summary>
	[Property, Group( "Orders" ), Range( 0f, 3f )] public float Thirst { get; set; } = 1f;

	/// <summary>
	/// After getting a coffee they don't order another one for at least this many seconds.
	/// </summary>
	[Property, Group( "Orders" )] public float RestAfterCoffee { get; set; } = 15f;

	[Property, Group( "Orders" ), Range( 0, 5 )] public int MaxSugar { get; set; } = 3;

	/// <summary>
	/// The citizen model. It stands idle and turns its head towards the player nearby. Found on this object or below when not set.
	/// </summary>
	[Property, Group( "Look" )] public SkinnedModelRenderer Body { get; set; }

	/// <summary>
	/// The player closer than this gets looked at.
	/// </summary>
	[Property, Group( "Look" )] public float LookDistance { get; set; } = 220f;

	/// <summary>
	/// How long something said stays in the bubble.
	/// </summary>
	public const float SpeechTime = 4f;

	/// <summary>
	/// What they want right now, or null when they don't want anything.
	/// </summary>
	public CoffeeOrder Order { get; private set; }

	/// <summary>
	/// Time since the order was placed, so the HUD can point out new ones.
	/// </summary>
	public TimeSince SinceOrder { get; private set; }

	public string Speech { get; private set; }

	/// <summary>
	/// What the last coffee paid, shown with what they said about it. 0 when they said something else.
	/// </summary>
	public int SpeechPay { get; private set; }

	TimeSince _sinceSpeech = 100f;
	TimeSince _sinceCoffee = 1000f;
	Vector3 _look;

	/// <summary>
	/// Free to order: at their desk (not on a break, see <see cref="CoworkerRoutine"/>), not waiting for a cup and not just done with one.
	/// </summary>
	public bool CanOrder => Order is null && Thirst > 0f && _sinceCoffee >= RestAfterCoffee && (Routine is null || Routine.AtDesk);

	/// <summary>
	/// Looked at instead of straight ahead, like the coworker they're chatting with. The player nearby still comes first.
	/// </summary>
	public Vector3? LookAtPoint { get; set; }

	CoworkerRoutine Routine => _routine ??= Components.Get<CoworkerRoutine>();
	CoworkerRoutine _routine;

	/// <summary>
	/// What they said last, while it's still in the bubble.
	/// </summary>
	public string ActiveSpeech => _sinceSpeech < SpeechTime ? Speech : null;

	protected override void OnStart()
	{
		Body ??= Components.Get<SkinnedModelRenderer>( FindMode.EverythingInSelfAndDescendants );
	}

	protected override void OnUpdate() => UpdateAnimation();

	public void PlaceOrder()
	{
		Order = CoffeeOrder.Random( MaxSugar );
		SinceOrder = 0;
		Speech = null;
	}

	public void Say( string text, int pay = 0 )
	{
		Speech = text;
		SpeechPay = pay;
		_sinceSpeech = 0;
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		return Order is not null && player is not null && player.ActiveStation is null && player.HeldCup.IsValid();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		var cup = InternPlayer.From( e.Source )?.HeldCup;
		return new IPressable.Tooltip( cup.IsValid() ? $"Give {cup.Title}" : DisplayName, "coffee", "" );
	}

	bool IPressable.Press( IPressable.Event e ) => Deliver( InternPlayer.From( e.Source ) );

	/// <summary>
	/// Take the cup the player is holding: refused when it's the wrong coffee, otherwise paid for.
	/// </summary>
	public bool Deliver( InternPlayer player )
	{
		var cup = player?.HeldCup;
		if ( Order is null || !cup.IsValid() ) return false;

		if ( cup.IsSpilledOut )
		{
			Say( "There's nothing left in it!" );
			return true;
		}

		if ( cup.Coffee != Order.Type )
		{
			var name = Order.Recipe.Name;
			Say( $"That's not what I ordered. I'd like {Article( name )} {name}." );
			return true;
		}

		var review = Order.Review( cup );

		player.GiveCup();
		cup.GameObject.Destroy();
		player.AddMoney( review.Pay );

		Say( review.Comment, review.Pay );
		Order = null;
		_sinceCoffee = 0;
		return true;
	}

	static string Article( string word ) => word.Length > 0 && "AEIOUaeiou".Contains( word[0] ) ? "an" : "a";

	void UpdateAnimation()
	{
		if ( !Body.IsValid() ) return;

		// Look at the player walking by (not at the station camera), otherwise at LookAtPoint or straight ahead.
		var camera = Scene.Camera;
		var player = InternPlayer.Local;
		var eyes = Body.WorldPosition + Vector3.Up * 64f;
		var look = camera.IsValid() && player.IsValid() && player.ActiveStation is null
			&& camera.WorldPosition.Distance( eyes ) < LookDistance;

		var target = look ? (camera.WorldPosition - eyes).Normal
			: LookAtPoint is { } point ? (point - eyes).Normal
			: Body.WorldRotation.Forward;
		_look = _look.Length < 0.5f ? target : Vector3.Lerp( _look, target, 1f - MathF.Exp( -6f * Time.Delta ) ).Normal;

		var animation = Body.Animation;

		if ( animation.Graph is not null )
		{
			if ( !animation.IsValid ) return;

			// Standing on the ground, otherwise the citizen plays its falling pose.
			var parameters = animation.Parameters;
			var local = Body.WorldRotation.Inverse * _look;

			parameters.TrySet( "b_grounded", true );
			parameters.TrySet( "aim_eyes", local );
			parameters.TrySet( "aim_eyes_weight", 1f );
			parameters.TrySet( "aim_head", local );
			parameters.TrySet( "aim_head_weight", 0.8f );
			parameters.TrySet( "aim_body", local );
			parameters.TrySet( "aim_body_weight", 0.25f );
			return;
		}

		// Models still on the old graph system.
#pragma warning disable CS0618
		Body.Set( "b_grounded", true );
		Body.SetLookDirection( "aim_eyes", _look, 1f );
		Body.SetLookDirection( "aim_head", _look, 0.8f );
		Body.SetLookDirection( "aim_body", _look, 0.25f );
#pragma warning restore CS0618
	}
}
