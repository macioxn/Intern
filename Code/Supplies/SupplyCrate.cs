/// <summary>
/// A supply crate lying around: just arrived from an order, or put down with G. E picks it up.
/// Left lying, it's gone after <see cref="Lifetime"/> seconds, counted again each time it lands.
/// Built in code (<see cref="Spawn"/>), like the crate carried in our hands.
/// </summary>
public sealed class SupplyCrate : Component, Component.IPressable
{
	/// <summary>
	/// Every crate is this big: 12 deep and wide, 9 high. Its origin is its bottom middle.
	/// </summary>
	public static readonly Vector3 Size = new( 12f, 12f, 9f );

	[Property] public SupplyType Type { get; set; }

	/// <summary>
	/// Seconds it lies there before it's gone.
	/// </summary>
	[Property] public float Lifetime { get; set; } = 60f;

	/// <summary>
	/// Since it landed: arrived or was put down.
	/// </summary>
	public TimeSince SinceLanded { get; private set; }

	/// <summary>
	/// Falling in, settling or shrinking away: not to be picked up.
	/// </summary>
	public bool IsMoving => _moving;

	Vector3 _from, _to;
	float _duration;
	bool _fall, _moving, _vanishing;
	TimeSince _sinceMove;

	/// <summary>
	/// A crate of <paramref name="type"/> standing at <paramref name="position"/>. With a <paramref name="dropHeight"/>
	/// it falls in from that high, like the parcels off the truck; otherwise it glides there from <paramref name="from"/>
	/// (out of our hands), or just appears.
	/// </summary>
	public static SupplyCrate Spawn( SupplyType type, Vector3 position, Rotation rotation, float dropHeight = 0f, Vector3? from = null, float lifetime = 60f )
	{
		var go = new GameObject( true, $"Supply Crate ({SupplyInfo.Name( type )})" );
		go.Tags.Add( "crate" );
		go.WorldPosition = position;
		go.WorldRotation = rotation;

		BuildLook( go, type );

		var collider = go.Components.Create<BoxCollider>();
		collider.Scale = Size;
		collider.Center = Vector3.Up * (Size.z * 0.5f);

		var crate = go.Components.Create<SupplyCrate>();
		crate.Type = type;
		crate.Lifetime = lifetime;
		crate.SinceLanded = 0;

		if ( dropHeight > 0f ) crate.StartMove( position + Vector3.Up * dropHeight, position, MathF.Sqrt( 2f * dropHeight / 800f ), true );
		else if ( from is { } start ) crate.StartMove( start, position, 0.18f, false );

		return crate;
	}

	/// <summary>
	/// The crate's look under <paramref name="go"/> (whose origin is the crate's bottom middle): a box in the supply's
	/// colour named "Box", and its name on two sides and the top.
	/// </summary>
	public static void BuildLook( GameObject go, SupplyType type, bool labels = true )
	{
		var box = new GameObject( go, true, "Box" );
		box.LocalPosition = Vector3.Up * (Size.z * 0.5f);
		box.LocalScale = Size / 50f; // The dev box is 50 units on each side.
		var renderer = box.Components.Create<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		renderer.Tint = SupplyInfo.CrateColor( type );

		if ( !labels ) return;

		// Text reads from its object's back: the side labels face out of the front and back, the top one up.
		Label( go, "Label Front", new Vector3( Size.x * 0.5f + 0.1f, 0f, Size.z * 0.5f ), Rotation.FromYaw( 180f ), type );
		Label( go, "Label Back", new Vector3( -Size.x * 0.5f - 0.1f, 0f, Size.z * 0.5f ), Rotation.Identity, type );
		Label( go, "Label Top", new Vector3( 0f, 0f, Size.z + 0.1f ), new Rotation( 0f, 0.70710677f, 0f, 0.70710677f ), type );
	}

	static void Label( GameObject parent, string name, Vector3 position, Rotation rotation, SupplyType type )
	{
		var go = new GameObject( parent, true, name );
		go.LocalPosition = position;
		go.LocalRotation = rotation;
		var text = go.Components.Create<TextRenderer>();
		text.Text = SupplyInfo.Name( type );
		text.FontSize = 64;
		text.FontWeight = 800;
		text.Color = SupplyInfo.LabelColor( type );
		text.Scale = 0.04f;
	}

	void StartMove( Vector3 from, Vector3 to, float duration, bool fall )
	{
		_from = from;
		_to = to;
		_duration = duration;
		_fall = fall;
		_moving = true;
		_sinceMove = 0;
		WorldPosition = from;
	}

	protected override void OnUpdate()
	{
		if ( !_moving )
		{
			if ( SinceLanded >= Lifetime ) Vanish();
			return;
		}

		var t = _duration <= 0f ? 1f : Math.Clamp( _sinceMove / _duration, 0f, 1f );

		if ( _vanishing )
		{
			WorldScale = MathF.Max( 0.01f, 1f - t * t * (3f - 2f * t) );
		}
		else
		{
			// Falling speeds up like under gravity; out of our hands it eases in and out.
			var eased = _fall ? t * t : t * t * (3f - 2f * t);
			WorldPosition = Vector3.Lerp( _from, _to, eased );
		}

		if ( t < 1f ) return;

		_moving = false;
		SinceLanded = 0;

		if ( _vanishing ) GameObject.Destroy();
	}

	/// <summary>
	/// Shrink away and be gone.
	/// </summary>
	public void Vanish()
	{
		if ( _vanishing ) return;

		_vanishing = true;
		foreach ( var collider in Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) ) collider.Enabled = false;
		StartMove( WorldPosition, WorldPosition, 0.35f, false );
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		if ( _moving ) return false;

		var player = InternPlayer.From( e.Source );
		return player is not null && !player.HandsFull && player.ActiveStation is null;
	}

	bool IPressable.Press( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		if ( player is null || player.HandsFull || _moving ) return false;

		player.StartCarrying( Type );
		GameObject.Destroy();
		return true;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( $"Pick Up {SupplyInfo.Name( Type )}", "inventory_2", "" );
}
