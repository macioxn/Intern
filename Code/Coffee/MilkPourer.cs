/// <summary>
/// Lets the milk jug pour while it's held over a cup. With the cursor on the cup the jug moves beside it,
/// spout towards it, and leans over; once it leans far enough, milk runs for as long as it's kept there.
/// Moving the cursor off the cup stops it at once. Milk counts in portions (one portion takes
/// <see cref="PourTime"/>), and the HUD shows how far the current portion got.
/// </summary>
public sealed class MilkPourer : Component
{
	/// <summary>
	/// Where the milk leaves the jug, in the jug's own space. The spout is on the jug's −X side,
	/// which gets turned towards the cup.
	/// </summary>
	[Property] public Vector3 SpoutTip { get; set; } = new( -2.5f, 0f, 5.9f );

	/// <summary>
	/// Thin box shown as the falling milk. Found by name "Milk Stream" among the children when not set.
	/// </summary>
	[Property] public GameObject Stream { get; set; }

	[Property] public float StreamWidth { get; set; } = 0.55f;

	/// <summary>
	/// How far the jug leans over while pouring.
	/// </summary>
	[Property, Range( 30f, 110f )] public float TiltAngle { get; set; } = 70f;

	/// <summary>
	/// How long the jug has to be held over the cup before milk starts running.
	/// </summary>
	[Property, Group( "Timing" )] public float TiltTime { get; set; } = 0.7f;

	/// <summary>
	/// Seconds of pouring per portion of milk.
	/// </summary>
	[Property, Group( "Timing" )] public float PourTime { get; set; } = 1.6f;

	/// <summary>
	/// The cup the jug is held over, null when it isn't over one.
	/// </summary>
	public CoffeeCup Cup { get; private set; }

	public bool IsPouring { get; private set; }

	/// <summary>
	/// How far it leans over, 0 (upright) to 1 (pouring).
	/// </summary>
	float _tilt;

	/// <summary>
	/// The side of the cup the jug stands on while pouring.
	/// </summary>
	Vector3 _side;

	/// <summary>
	/// Milk still in the jug from the last portion taken from its supply, so stopping halfway wastes nothing.
	/// </summary>
	float _portionLeft;

	TimeSince _sincePourStart;
	bool _warnedEmpty;

	protected override void OnStart()
	{
		Stream ??= GameObject.Children.FirstOrDefault( x => x.Name == "Milk Stream" );
		SetPouring( false );
	}

	protected override void OnDisabled() => Stop();

	/// <summary>
	/// Called every frame while the jug is held, with the cup under the cursor that takes milk (or null).
	/// True while it's over a cup: then <paramref name="pose"/> is where the jug's origin should be.
	/// </summary>
	public bool HoldOver( CoffeeCup cup, Workstation station, out Transform pose )
	{
		pose = default;

		if ( !cup.IsValid() )
		{
			Stop();
			return false;
		}

		if ( cup != Cup )
		{
			Stop();
			Cup = cup;
			_side = PourSide( cup.WorldPosition );
			_warnedEmpty = false;
		}

		_tilt = Math.Min( 1f, _tilt + Time.Delta / MathF.Max( TiltTime, 0.01f ) );
		pose = PoseOver( cup, _tilt );

		if ( _tilt >= 1f ) Pour( cup, station );
		else SetPouring( false );

		return true;
	}

	/// <summary>
	/// The jug was let go (or the station left): stop pouring.
	/// </summary>
	public void Release() => Stop();

	void Stop()
	{
		Cup = null;
		_tilt = 0f;
		SetPouring( false );
	}

	void Pour( CoffeeCup cup, Workstation station )
	{
		var room = cup.MilkRoom;
		if ( room <= 0.001f )
		{
			SetPouring( false );
			return;
		}

		if ( _portionLeft <= 0.0001f )
		{
			var supply = Components.Get<SupplyContainer>();
			if ( supply is not null && !supply.TryTake() )
			{
				if ( !_warnedEmpty ) station?.ShowMessage( "The milk jug is empty. Bring Milk from the Supplies rack in the storage room." );
				_warnedEmpty = true;
				SetPouring( false );
				return;
			}

			_portionLeft += 1f;
		}

		if ( !IsPouring )
		{
			SetPouring( true );
			_sincePourStart = 0;
		}

		var amount = MathF.Min( Time.Delta / MathF.Max( PourTime, 0.01f ), MathF.Min( _portionLeft, room ) );
		cup.AddMilk( amount );
		_portionLeft -= amount;

		UpdateStream( cup );
	}

	/// <summary>
	/// Where the jug stands over the cup: upright beside it at 0, leaning with the spout tip just inside the rim at 1.
	/// </summary>
	Transform PoseOver( CoffeeCup cup, float tilt )
	{
		var center = cup.WorldPosition;
		var top = cup.GameObject.GetBounds().Maxs.z;

		var restRotation = Rotation.LookAt( _side );
		var restPosition = center.WithZ( top + 1f ) + _side * (MathF.Abs( SpoutTip.x ) + 1f);

		var pourTip = center.WithZ( top + 1.5f ) + _side * 0.6f;
		var pourRotation = restRotation * Rotation.FromPitch( -TiltAngle );
		var pourPosition = pourTip - pourRotation * SpoutTip;

		var t = tilt * tilt * (3f - 2f * tilt);
		return new Transform( Vector3.Lerp( restPosition, pourPosition, t ), Rotation.Slerp( restRotation, pourRotation, t ) );
	}

	/// <summary>
	/// Pour across the view so the lean is easy to see, from the side the jug came from.
	/// </summary>
	Vector3 PourSide( Vector3 cupCenter )
	{
		var right = Scene.Camera.IsValid() ? Scene.Camera.WorldRotation.Right.WithZ( 0f ) : Vector3.Zero;
		if ( right.Length < 0.01f ) right = Vector3.Right;
		right = right.Normal;

		return Vector3.Dot( WorldPosition - cupCenter, right ) >= 0f ? right : -right;
	}

	void SetPouring( bool pouring )
	{
		IsPouring = pouring;
		if ( Stream.IsValid() ) Stream.Enabled = pouring;
	}

	void UpdateStream( CoffeeCup cup )
	{
		if ( !Stream.IsValid() ) return;

		var tip = WorldPosition + WorldRotation * SpoutTip;
		var bottom = MathF.Min( cup.LiquidTop, tip.z - 0.1f );
		var length = tip.z - bottom;

		// Thin as it starts.
		var width = StreamWidth * Math.Clamp( _sincePourStart * 6f, 0.2f, 1f );

		Stream.WorldRotation = Rotation.Identity;
		Stream.WorldPosition = tip.WithZ( bottom + length * 0.5f );
		Stream.WorldScale = new Vector3( width / 50f, width / 50f, length / 50f );
	}

	protected override void DrawGizmos()
	{
		Gizmo.Draw.Color = Color.White;
		Gizmo.Draw.SolidSphere( SpoutTip, 0.25f, 8, 8 );
	}
}
