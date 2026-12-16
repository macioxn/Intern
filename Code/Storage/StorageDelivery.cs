/// <summary>
/// Brings parcels to the storage room's drop zone now and then. Each parcel belongs on a free spot of one of the racks
/// (the <see cref="ShelfRack"/>s under this object). The delivery is done once all of them sit on their own spots, and the
/// next one comes a while after that. Every parcel is worth a few dollars, all paid at once when the last one is sorted;
/// a parcel on a wrong spot doesn't count until it's moved to the right one.
/// </summary>
public sealed class StorageDelivery : Component
{
	[Property] public GameObject ParcelPrefab { get; set; }

	/// <summary>
	/// The middle of the pallet's top in the drop zone. New parcels land around it, in rows along its forward and right.
	/// </summary>
	[Property] public GameObject DropPoint { get; set; }

	/// <summary>
	/// Seconds from the start until the first delivery.
	/// </summary>
	[Property, Group( "Timing" )] public float FirstDelay { get; set; } = 20f;

	/// <summary>
	/// Seconds between a delivery being sorted and the next one arriving: somewhere from <see cref="MinGap"/> to <see cref="MaxGap"/>.
	/// </summary>
	[Property, Group( "Timing" )] public float MinGap { get; set; } = 90f;

	[Property, Group( "Timing" )] public float MaxGap { get; set; } = 180f;

	[Property, Group( "Parcels" ), Range( 1, 20 )] public int MinParcels { get; set; } = 2;

	[Property, Group( "Parcels" ), Range( 1, 20 )] public int MaxParcels { get; set; } = 15;

	/// <summary>
	/// Parcels land on a square grid of this many places a side on the pallet. When there are more parcels than places,
	/// the rest land on top of the ones below.
	/// </summary>
	[Property, Group( "Parcels" ), Range( 2, 6 )] public int GridSize { get; set; } = 3;

	/// <summary>
	/// How many parcels carry only their rack's letter ("B", any free spot on that rack) instead of a spot ("B3").
	/// 0 is none, 1 is all of them.
	/// </summary>
	[Property, Group( "Parcels" ), Range( 0f, 1f )] public float LetterOnlyChance { get; set; } = 0.35f;

	/// <summary>
	/// Distance between the middles of parcels side by side on the pallet.
	/// </summary>
	[Property, Group( "Parcels" )] public float Spacing { get; set; } = 19f;

	/// <summary>
	/// How high above the pallet parcels start falling.
	/// </summary>
	[Property, Group( "Parcels" )] public float DropHeight { get; set; } = 70f;

	/// <summary>
	/// Seconds between one parcel landing and the next.
	/// </summary>
	[Property, Group( "Parcels" )] public float DropInterval { get; set; } = 0.18f;

	/// <summary>
	/// Dollars a parcel is worth: somewhere from <see cref="MinReward"/> to <see cref="MaxReward"/>, all of the delivery's
	/// paid together once it's sorted.
	/// </summary>
	[Property, Group( "Pay" )] public int MinReward { get; set; } = 1;

	[Property, Group( "Pay" )] public int MaxReward { get; set; } = 5;

	readonly List<Parcel> _parcels = new();

	/// <summary>
	/// Parcels of the delivery still on their way down: where they land and when.
	/// </summary>
	readonly List<(ShelfSlot Slot, Transform Spot, float At, int Reward)> _incoming = new();

	TimeUntil _nextDelivery;
	TimeSince _sinceDelivery;

	public bool IsActive => _parcels.Count > 0 || _incoming.Count > 0;

	public int Total => _parcels.Count + _incoming.Count;

	public int Sorted => _parcels.Count( x => x.IsValid() && x.IsSorted );

	/// <summary>
	/// What sorting the whole delivery pays, the parcels still falling in included.
	/// </summary>
	public int Reward => _parcels.Where( x => x.IsValid() ).Sum( x => x.Reward ) + _incoming.Sum( x => x.Reward );

	/// <summary>
	/// Seconds until the next delivery arrives, while none is waiting to be sorted.
	/// </summary>
	public float NextIn => IsActive ? 0f : MathF.Max( 0f, _nextDelivery.Relative );

	IEnumerable<ShelfRack> Racks => Components.GetAll<ShelfRack>( FindMode.EnabledInSelfAndDescendants );

	protected override void OnStart()
	{
		_nextDelivery = FirstDelay;
	}

	protected override void OnUpdate()
	{
		if ( IsProxy ) return;

		_parcels.RemoveAll( x => !x.IsValid() );

		if ( _incoming.Count > 0 )
		{
			DropDue();
			return;
		}

		if ( !IsActive && _nextDelivery ) Deliver();
	}

	/// <summary>
	/// A new delivery arrives now: picks free rack spots for its parcels (making room by taking away the oldest
	/// stock when the racks are full) and drops the parcels onto the pallet one by one.
	/// </summary>
	public void Deliver()
	{
		if ( ParcelPrefab is null || !DropPoint.IsValid() || IsActive ) return;

		var slots = Racks.SelectMany( x => x.Slots ).ToList();
		if ( slots.Count == 0 ) return;

		var grid = Math.Clamp( GridSize, 2, 6 );
		var places = grid * grid;
		var low = Math.Max( MinParcels, 1 );
		var count = Math.Min( Game.Random.Int( low, Math.Max( MaxParcels, low ) ), slots.Count );

		// Full racks: old parcels were used up and go, to make room. Ones left lying around or on a wrong spot first,
		// then the longest sorted. Never one in someone's hands.
		var free = slots.Where( x => x.IsFree ).ToList();
		if ( free.Count < count )
		{
			var oldest = Scene.GetAllComponents<Parcel>()
				.Where( x => !x.IsCarried && !x.IsMoving )
				.OrderBy( x => x.IsSorted ? 1 : 0 )
				.ThenByDescending( x => x.SinceShelved.Relative );
			foreach ( var parcel in oldest.Take( count - free.Count ).ToList() ) parcel.UseUp();

			free = slots.Where( x => x.IsFree ).ToList();
		}

		var targets = free.OrderBy( _ => Game.Random.Float() ).Take( count ).ToList();
		// Every layer fills random places of the grid, the next one goes on top of it.
		var cells = new List<(int Cell, int Layer)>();
		for ( var layer = 0; cells.Count < targets.Count; layer++ )
		{
			var picked = Enumerable.Range( 0, places ).OrderBy( _ => Game.Random.Float() ).Take( targets.Count - cells.Count );
			cells.AddRange( picked.Select( cell => (cell, layer) ) );
		}

		var height = ParcelPrefab.Components.Get<Parcel>()?.Size.z ?? 12f;
		var minReward = Math.Max( 0, Math.Min( MinReward, MaxReward ) );
		var maxReward = Math.Max( minReward, MaxReward );

		var drop = DropPoint.WorldTransform;

		for ( var i = 0; i < targets.Count; i++ )
		{
			// A grid on the pallet, each parcel turned a little so it looks thrown there.
			var position = drop.Position + CellOffset( cells[i].Cell, grid, drop.Rotation ) + drop.Rotation.Up * (cells[i].Layer * height);
			var rotation = drop.Rotation * Rotation.FromYaw( Game.Random.Float( -10f, 10f ) );

			_incoming.Add( (targets[i], new Transform( position, rotation ), i * DropInterval, Game.Random.Int( minReward, maxReward )) );
		}

		_sinceDelivery = 0;
	}

	/// <summary>
	/// From the middle of the pallet to the middle of place <paramref name="cell"/> of a <paramref name="grid"/> by
	/// <paramref name="grid"/> grid, in rows along the drop point's forward.
	/// </summary>
	Vector3 CellOffset( int cell, int grid, Rotation rotation )
	{
		var half = (grid - 1) * 0.5f;
		var row = cell / grid - half;
		var column = cell % grid - half;
		return rotation.Forward * (row * Spacing) + rotation.Right * (column * Spacing);
	}

	void DropDue()
	{
		for ( var i = _incoming.Count - 1; i >= 0; i-- )
		{
			var (slot, spot, at, reward) = _incoming[i];
			if ( _sinceDelivery < at ) continue;

			_incoming.RemoveAt( i );

			var go = ParcelPrefab.Clone( spot.Position, spot.Rotation );
			go.Name = "Parcel";

			var parcel = go.Components.Get<Parcel>();
			if ( parcel is null )
			{
				go.Destroy();
				continue;
			}

			parcel.Setup( this, slot, Game.Random.Float() < LetterOnlyChance, reward );
			go.Name = $"Parcel {parcel.Code}";
			parcel.DropIn( spot.Position, spot.Rotation, DropHeight );
			_parcels.Add( parcel );
		}
	}

	/// <summary>
	/// A parcel of ours was put on a spot (by <paramref name="player"/>) or taken off one. Once all of them are sorted
	/// the delivery is done: <paramref name="player"/> gets the whole <see cref="Reward"/>.
	/// </summary>
	internal void OnParcelMoved( Parcel parcel, InternPlayer player )
	{
		if ( !_parcels.Contains( parcel ) ) return;

		var done = _incoming.Count == 0 && _parcels.All( x => !x.IsValid() || x.IsSorted );
		if ( !done ) return;

		if ( player.IsValid() ) player.AddMoney( Reward );

		_parcels.Clear();
		_nextDelivery = Game.Random.Float( MathF.Min( MinGap, MaxGap ), MathF.Max( MinGap, MaxGap ) );
	}

	protected override void DrawGizmos()
	{
		if ( !DropPoint.IsValid() ) return;

		// The landing grid on the pallet, in this object's space.
		Gizmo.Draw.Color = Color.Yellow.WithAlpha( 0.5f );
		var drop = WorldTransform.ToLocal( DropPoint.WorldTransform );

		var grid = Math.Clamp( GridSize, 2, 6 );

		for ( var cell = 0; cell < grid * grid; cell++ )
		{
			var center = drop.Position + CellOffset( cell, grid, drop.Rotation );
			Gizmo.Draw.LineBBox( BBox.FromPositionAndSize( center + Vector3.Up * 6f, new Vector3( 16f, 16f, 12f ) ) );
		}
	}
}
