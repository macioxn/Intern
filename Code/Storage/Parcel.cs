/// <summary>
/// A parcel from a delivery. It belongs on one spot of a storage rack, and its labels say which (like "B3"),
/// with tape in the rack's colour. Some only carry the rack's letter ("B"): those go on any free spot of that rack.
/// E picks it up (also off a shelf again), E on any free spot puts it there, G puts it down anywhere, on other parcels
/// too. A loose parcel whose support is taken away falls onto whatever is below it.
/// Only on its own spot does it count as sorted; anywhere else it just waits to be moved. Its <see cref="Reward"/> is
/// paid with the rest of the delivery's once every parcel of it is sorted.
/// </summary>
public sealed class Parcel : Component, Component.IPressable
{
	/// <summary>
	/// Outside size: deep (forward), wide (left) and high. The carrying hands hold it by its sides.
	/// </summary>
	[Property] public Vector3 Size { get; set; } = new( 16f, 16f, 12f );

	/// <summary>
	/// The rack spot this parcel belongs on.
	/// </summary>
	public ShelfSlot Target { get; private set; }

	/// <summary>
	/// The rack spot it sits on, right or wrong, or null.
	/// </summary>
	public ShelfSlot Slot { get; private set; }

	/// <summary>
	/// Sitting on its own spot.
	/// </summary>
	public bool IsSorted => Slot.IsValid() && Slot == Target;

	/// <summary>
	/// Dollars it adds to its delivery's reward.
	/// </summary>
	public int Reward { get; private set; }

	public StorageDelivery Delivery { get; private set; }

	public bool IsShelved => Slot.IsValid();

	public bool IsCarried { get; private set; }

	/// <summary>
	/// Still dropping in, settling or sliding onto a shelf.
	/// </summary>
	public bool IsMoving => _moving;

	public TimeSince SinceShelved { get; private set; }

	/// <summary>
	/// Only the rack's letter is printed on it: any free spot on that rack will do, not only <see cref="Target"/>.
	/// </summary>
	public bool AnySpot { get; private set; }

	/// <summary>
	/// Where it goes, as printed on it: "B3", or just "B" when any spot on the rack will do.
	/// </summary>
	public string Code
	{
		get
		{
			if ( !Target.IsValid() ) return "?";
			return AnySpot ? Target.Rack?.Letter ?? "?" : Target.Code;
		}
	}

	/// <summary>
	/// On a shelf the parcel stands turned a quarter, so a label on its side faces out of the rack.
	/// </summary>
	static readonly Rotation OnShelf = Rotation.FromYaw( 90f );

	Vector3 _from, _to;
	Rotation _fromRotation, _toRotation;
	float _duration, _arc;
	bool _fall, _moving, _vanishing;
	TimeSince _sinceMove, _sinceSupportCheck;

	/// <summary>
	/// Called by the delivery right after the parcel is made.
	/// </summary>
	/// <param name="anySpot">Print only the rack's letter, so any free spot on it will do.</param>
	internal void Setup( StorageDelivery delivery, ShelfSlot target, bool anySpot, int reward )
	{
		Delivery = delivery;
		Reward = reward;
		AnySpot = anySpot;
		SetTarget( target );
	}

	/// <summary>
	/// Make <paramref name="target"/> the spot this parcel belongs on, and relabel it. The spot stays kept for it
	/// (<see cref="ShelfSlot.Reserved"/>) for as long as the parcel is around, so no new delivery picks it.
	/// </summary>
	internal void SetTarget( ShelfSlot target )
	{
		if ( Target.IsValid() && Target.Reserved == this ) Target.Reserved = null;

		Target = target;
		if ( target.IsValid() ) target.Reserved = this;

		ApplyLabels();
	}

	/// <summary>
	/// Print where it goes on every label and colour the tape like its rack.
	/// </summary>
	public void ApplyLabels()
	{
		var color = Target?.Rack?.Color ?? Color.White;

		foreach ( var text in Components.GetAll<TextRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			text.Text = Code;
		}

		foreach ( var renderer in Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( renderer.GameObject.Name.StartsWith( "Tape" ) ) renderer.Tint = color;
		}
	}

	protected override void OnStart() => ApplyLabels();

	/// <summary>
	/// Fall from <paramref name="height"/> above onto <paramref name="position"/>, like it was just thrown off the truck.
	/// </summary>
	internal void DropIn( Vector3 position, Rotation rotation, float height )
	{
		var time = MathF.Sqrt( 2f * height / 800f );
		StartMove( position + Vector3.Up * height, rotation, position, rotation, time, 0f, true );
	}

	/// <summary>
	/// Into someone's hands, off the shelf if it was on one (so it no longer counts as sorted).
	/// </summary>
	internal void StartCarry()
	{
		var wasOn = Slot;
		if ( Slot.IsValid() && Slot.Parcel == this ) Slot.Parcel = null;
		Slot = null;

		IsCarried = true;
		_moving = false;
		SetCollidersEnabled( false );

		if ( wasOn.IsValid() ) Delivery?.OnParcelMoved( this, null );
	}

	/// <summary>
	/// Out of our hands onto the floor or whatever is below <paramref name="position"/>.
	/// </summary>
	internal void PutDown( Vector3 position, Rotation rotation )
	{
		IsCarried = false;
		SetCollidersEnabled( true );
		StartMove( WorldPosition, WorldRotation, position, rotation, 0.18f, 0f, false );
	}

	/// <summary>
	/// Onto <paramref name="slot"/>, any free spot. It's sorted when that's its spot (<see cref="ShelfSlot.Accepts"/>),
	/// otherwise it sits there until someone moves it.
	/// </summary>
	internal void Shelve( ShelfSlot slot, InternPlayer player )
	{
		IsCarried = false;

		// Only a letter on it, so any spot on the rack does: this one becomes ours, and the letter only parcel
		// that was meant for it (never a numbered one, see ShelfSlot.Accepts) gets our old spot.
		if ( Target != slot && slot.Accepts( this ) )
		{
			var other = slot.Reserved;
			var oldTarget = Target;

			SetTarget( slot );
			if ( other.IsValid() && other != this ) other.SetTarget( oldTarget );
		}

		slot.Parcel = this;
		Slot = slot;
		SinceShelved = 0;

		SetCollidersEnabled( true );
		StartMove( WorldPosition, WorldRotation, slot.WorldPosition, slot.WorldRotation * OnShelf, 0.25f, 3f, false );

		Delivery?.OnParcelMoved( this, player );
	}

	/// <summary>
	/// Taken off the shelf to be used (to make room for a new delivery): it shrinks away.
	/// </summary>
	internal void UseUp()
	{
		ReleaseSpots();

		_vanishing = true;
		SetCollidersEnabled( false );
		StartMove( WorldPosition, WorldRotation, WorldPosition, WorldRotation, 0.35f, 0f, false );
	}

	void ReleaseSpots()
	{
		if ( Slot.IsValid() && Slot.Parcel == this ) Slot.Parcel = null;
		if ( Target.IsValid() && Target.Reserved == this ) Target.Reserved = null;
		Slot = null;
	}

	protected override void OnDestroy() => ReleaseSpots();

	void StartMove( Vector3 from, Rotation fromRotation, Vector3 to, Rotation toRotation, float duration, float arc, bool fall )
	{
		_from = from;
		_to = to;
		_fromRotation = fromRotation;
		_toRotation = toRotation;
		_duration = duration;
		_arc = arc;
		_fall = fall;
		_moving = true;
		_sinceMove = 0;

		WorldPosition = from;
		WorldRotation = fromRotation;
	}

	protected override void OnUpdate()
	{
		if ( IsCarried ) return;

		if ( !_moving )
		{
			if ( !IsShelved && !_vanishing ) KeepSupported();
			return;
		}

		var t = _duration <= 0f ? 1f : Math.Clamp( _sinceMove / _duration, 0f, 1f );

		// Falling speeds up like under gravity; everything else eases in and out.
		var eased = _fall ? t * t : t * t * (3f - 2f * t);

		WorldPosition = Vector3.Lerp( _from, _to, eased ) + Vector3.Up * (_arc * 4f * t * (1f - t));
		WorldRotation = Rotation.Slerp( _fromRotation, _toRotation, eased );

		if ( _vanishing ) WorldScale = MathF.Max( 0.01f, 1f - eased );

		if ( t < 1f ) return;

		_moving = false;
		if ( _vanishing ) GameObject.Destroy();
	}

	/// <summary>
	/// Lying loose (on the floor, the pallet, another parcel) with nothing right under it any more, like when the parcel
	/// below was picked up: fall onto whatever is below now.
	/// </summary>
	void KeepSupported()
	{
		if ( _sinceSupportCheck < 0.1f ) return;
		_sinceSupportCheck = 0;

		// The middle of its bottom, a bit smaller than the parcel so the neighbours beside it don't count.
		var half = new Vector3( Size.x, Size.y, 0f ) * 0.375f;
		var footprint = new BBox( -half, half + Vector3.Up );

		var bottom = WorldPosition;
		var tr = Scene.Trace.Box( footprint, bottom + Vector3.Up * 2f, bottom + Vector3.Down * 500f )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		if ( !tr.Hit || tr.StartedSolid ) return;

		var drop = bottom.z - tr.EndPosition.z;
		if ( drop < 0.5f ) return;

		StartMove( bottom, WorldRotation, bottom.WithZ( tr.EndPosition.z ), WorldRotation, MathF.Sqrt( 2f * drop / 800f ), 0f, true );
	}

	void SetCollidersEnabled( bool enabled )
	{
		foreach ( var collider in Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			collider.Enabled = enabled;
		}
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		if ( IsCarried || _moving ) return false;

		var player = InternPlayer.From( e.Source );
		return player is not null && !player.HandsFull && player.ActiveStation is null;
	}

	bool IPressable.Press( IPressable.Event e ) => InternPlayer.From( e.Source )?.PickUpParcel( this ) == true;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( $"Pick Up Parcel {Code}", "inventory_2", "" );
}
