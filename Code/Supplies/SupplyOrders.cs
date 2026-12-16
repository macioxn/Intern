/// <summary>
/// Supplies ordered on the computer. Each order is one crate that falls in at the drop zone
/// <see cref="DeliveryTime"/> seconds later, next to the pallet. Crates left lying are gone after <see cref="CrateLifetime"/> seconds.
/// </summary>
public sealed class SupplyOrders : Component
{
	/// <summary>
	/// Seconds from ordering until the crate is there.
	/// </summary>
	[Property, Range( 1f, 120f )] public float DeliveryTime { get; set; } = 30f;

	/// <summary>
	/// How many crates can be on the way at once.
	/// </summary>
	[Property, Range( 1, 12 )] public int MaxOrders { get; set; } = 4;

	/// <summary>
	/// Seconds a crate lies on the floor (from arriving or being put down) before it's gone.
	/// </summary>
	[Property, Range( 5f, 300f )] public float CrateLifetime { get; set; } = 60f;

	/// <summary>
	/// Middle of the area the crates land in, on the floor. They land in two strips, left and right of it
	/// (<see cref="StripOffset"/> to the side), so the pallet in the middle stays free for the deliveries.
	/// </summary>
	[Property] public GameObject DropPoint { get; set; }

	/// <summary>
	/// How far to the side (along the drop point's left) the middle of each landing strip is.
	/// </summary>
	[Property] public float StripOffset { get; set; } = 52f;

	[Property] public float DropHeight { get; set; } = 60f;

	public sealed class Order
	{
		public SupplyType Type { get; init; }
		public TimeUntil Arrives { get; init; }
	}

	readonly List<Order> _orders = new();

	/// <summary>
	/// Crates on the way, the next to arrive first.
	/// </summary>
	public IEnumerable<Order> Pending => _orders.OrderBy( x => x.Arrives.Relative );

	public bool CanOrder => _orders.Count < MaxOrders;

	public static SupplyOrders Find( Scene scene ) => scene?.GetAllComponents<SupplyOrders>().FirstOrDefault();

	public bool Place( SupplyType type )
	{
		if ( !CanOrder ) return false;

		_orders.Add( new Order { Type = type, Arrives = DeliveryTime } );
		return true;
	}

	protected override void OnUpdate()
	{
		for ( var i = _orders.Count - 1; i >= 0; i-- )
		{
			var order = _orders[i];
			if ( !order.Arrives ) continue;

			_orders.RemoveAt( i );
			Arrive( order.Type );
		}
	}

	void Arrive( SupplyType type )
	{
		var spot = FindLandingSpot();
		var yaw = DropPoint.IsValid() ? DropPoint.WorldRotation.Yaw() : 0f;
		SupplyCrate.Spawn( type, spot, Rotation.FromYaw( yaw + Game.Random.Float( -10f, 10f ) ), DropHeight, lifetime: CrateLifetime );

		InternPlayer.Local?.ShowMessage( $"Your {SupplyInfo.Name( type )} arrived at the drop zone." );
	}

	/// <summary>
	/// The first free place in the landing strips: two columns of four places on each side of the drop point.
	/// When every place is taken, one of them a little off, on top of what's there.
	/// </summary>
	Vector3 FindLandingSpot()
	{
		var origin = DropPoint.IsValid() ? DropPoint.WorldTransform : WorldTransform;
		var taken = Scene.GetAllComponents<SupplyCrate>().Select( x => x.WorldPosition )
			.Concat( Scene.GetAllComponents<Parcel>().Where( x => !x.IsCarried ).Select( x => x.WorldPosition ) )
			.ToList();

		var places = new List<Vector3>();
		foreach ( var side in new[] { 1f, -1f } )
			foreach ( var column in new[] { -7f, 7f } )
				foreach ( var row in new[] { -24f, -8f, 8f, 24f } )
					places.Add( origin.PointToWorld( new Vector3( row, side * StripOffset + column, 0f ) ) );

		foreach ( var place in places )
		{
			if ( taken.All( x => (x - place).WithZ( 0f ).Length > 13f ) ) return OnFloor( place );
		}

		var any = Game.Random.FromList( places );
		return OnFloor( any + new Vector3( Game.Random.Float( -3f, 3f ), Game.Random.Float( -3f, 3f ), 0f ) );
	}

	/// <summary>
	/// Straight down onto whatever is there.
	/// </summary>
	Vector3 OnFloor( Vector3 point )
	{
		var tr = Scene.Trace.Ray( point + Vector3.Up * 40f, point + Vector3.Down * 40f ).WithoutTags( "player" ).Run();
		return tr.Hit ? tr.EndPosition : point;
	}

	protected override void DrawGizmos()
	{
		if ( !DropPoint.IsValid() ) return;

		Gizmo.Transform = DropPoint.WorldTransform;
		Gizmo.Draw.Color = Color.Orange.WithAlpha( 0.6f );
		foreach ( var side in new[] { 1f, -1f } )
			Gizmo.Draw.LineBBox( BBox.FromPositionAndSize( new Vector3( 0f, side * StripOffset, 4.5f ), new Vector3( 64f, 26f, 9f ) ) );
	}
}
