/// <summary>
/// Brings parcels to the storage room's drop zone now and then. Each parcel belongs on a free spot of one of the racks
/// (the <see cref="ShelfRack"/>s under this object). The delivery is done once all of them are put away, and the next one
/// comes a while after that. Pays a little per parcel and a bonus for the last one.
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

	[Property, Group( "Parcels" ), Range( 1, 9 )] public int MinParcels { get; set; } = 4;

	[Property, Group( "Parcels" ), Range( 1, 9 )] public int MaxParcels { get; set; } = 7;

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

	[Property, Group( "Pay" )] public int PayPerParcel { get; set; } = 1;

	/// <summary>
	/// Extra for putting away the delivery's last parcel.
	/// </summary>
	[Property, Group( "Pay" )] public int SortedBonus { get; set; } = 4;

	readonly List<Parcel> _parcels = new();

	/// <summary>
	/// Parcels of the delivery still on their way down: where they land and when.
	/// </summary>
	readonly List<(ShelfSlot Slot, Transform Spot, float At)> _incoming = new();

	TimeUntil _nextDelivery;
	TimeSince _sinceDelivery;

	public bool IsActive => _parcels.Count > 0 || _incoming.Count > 0;

	public int Total => _parcels.Count + _incoming.Count;

	public int Sorted => _parcels.Count( x => x.IsShelved );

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

		var low = Math.Clamp( MinParcels, 1, 9 );
		var count = Math.Min( Game.Random.Int( low, Math.Clamp( MaxParcels, low, 9 ) ), slots.Count );

		// Full racks: the oldest parcels were used up and go, to make room.
		var free = slots.Where( x => x.IsFree ).ToList();
		if ( free.Count < count )
		{
			var oldest = slots.Select( x => x.Parcel ).Where( x => x.IsValid() ).OrderByDescending( x => x.SinceShelved.Relative );
			foreach ( var parcel in oldest.Take( count - free.Count ).ToList() ) parcel.UseUp();

			free = slots.Where( x => x.IsFree ).ToList();
		}

		var targets = free.OrderBy( _ => Game.Random.Float() ).Take( count ).ToList();
		var cells = Enumerable.Range( 0, 9 ).OrderBy( _ => Game.Random.Float() ).Take( targets.Count ).ToList();

		var drop = DropPoint.WorldTransform;

		for ( var i = 0; i < targets.Count; i++ )
		{
			// A 3 by 3 grid on the pallet, each parcel turned a little so it looks thrown there.
			var row = cells[i] / 3 - 1;
			var column = cells[i] % 3 - 1;
			var position = drop.Position + drop.Rotation.Forward * (row * Spacing) + drop.Rotation.Right * (column * Spacing);
			var rotation = drop.Rotation * Rotation.FromYaw( Game.Random.Float( -12f, 12f ) );

			_incoming.Add( (targets[i], new Transform( position, rotation ), i * DropInterval) );
		}

		_sinceDelivery = 0;

		foreach ( var player in Scene.GetAllComponents<InternPlayer>() )
		{
			player.ShowMessage( $"A delivery of {targets.Count} parcels arrived in the storage room." );
		}
	}

	void DropDue()
	{
		for ( var i = _incoming.Count - 1; i >= 0; i-- )
		{
			var (slot, spot, at) = _incoming[i];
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

			parcel.Setup( this, slot, Game.Random.Float() < LetterOnlyChance );
			go.Name = $"Parcel {parcel.Code}";
			parcel.DropIn( spot.Position, spot.Rotation, DropHeight );
			_parcels.Add( parcel );
		}
	}

	/// <summary>
	/// A parcel of ours was put away by <paramref name="player"/>: pay them, and finish the delivery with the last one.
	/// </summary>
	internal void OnShelved( Parcel parcel, InternPlayer player )
	{
		if ( !_parcels.Contains( parcel ) ) return;

		var done = _incoming.Count == 0 && _parcels.All( x => !x.IsValid() || x.IsShelved );
		var pay = PayPerParcel + (done ? SortedBonus : 0);

		if ( player.IsValid() )
		{
			player.AddMoney( pay );
			if ( done ) player.ShowMessage( "Delivery sorted. Good job!" );
		}

		if ( !done ) return;

		_parcels.Clear();
		_nextDelivery = Game.Random.Float( MathF.Min( MinGap, MaxGap ), MathF.Max( MinGap, MaxGap ) );
	}

	protected override void DrawGizmos()
	{
		if ( !DropPoint.IsValid() ) return;

		// The landing grid on the pallet, in this object's space.
		Gizmo.Draw.Color = Color.Yellow.WithAlpha( 0.5f );
		var drop = WorldTransform.ToLocal( DropPoint.WorldTransform );

		for ( var cell = 0; cell < 9; cell++ )
		{
			var center = drop.Position + drop.Rotation.Forward * ((cell / 3 - 1) * Spacing) + drop.Rotation.Right * ((cell % 3 - 1) * Spacing);
			Gizmo.Draw.LineBBox( BBox.FromPositionAndSize( center + Vector3.Up * 6f, new Vector3( 16f, 16f, 12f ) ) );
		}
	}
}
