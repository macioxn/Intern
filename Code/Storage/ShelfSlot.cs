/// <summary>
/// One spot on a storage rack, like B3. E (or G) with a parcel in hand puts it here, whether it belongs here or not.
/// Stands on the shelf board: its position is where the parcel's bottom middle goes, its forward points out of the rack.
/// A trigger box over the spot is what the crosshair finds.
/// </summary>
public sealed class ShelfSlot : Component, Component.IPressable
{
	[Property] public int Number { get; set; } = 1;

	public ShelfRack Rack => Components.Get<ShelfRack>( FindMode.EnabledInSelf | FindMode.InAncestors );

	public string Code => $"{Rack?.Letter}{Number}";

	/// <summary>
	/// The parcel sitting here.
	/// </summary>
	public Parcel Parcel { get; internal set; }

	/// <summary>
	/// The parcel that belongs here, wherever it is right now (here, on the floor, in someone's hands).
	/// </summary>
	public Parcel Reserved { get; internal set; }

	public bool IsFree => !Parcel.IsValid() && !Reserved.IsValid();

	/// <summary>
	/// <paramref name="parcel"/> is sorted when put here: this is its spot, or it carries only the rack's letter and no
	/// numbered parcel is meant for this spot.
	/// </summary>
	public bool Accepts( Parcel parcel )
	{
		if ( !parcel.IsValid() || Parcel.IsValid() ) return false;
		if ( parcel.Target == this ) return true;

		return parcel.AnySpot && parcel.Target?.Rack == Rack && (!Reserved.IsValid() || Reserved.AnySpot);
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		if ( Parcel.IsValid() ) return false;

		var player = InternPlayer.From( e.Source );
		return player is not null && player.HeldParcel.IsValid() && player.ActiveStation is null;
	}

	bool IPressable.Press( IPressable.Event e ) => InternPlayer.From( e.Source )?.ShelveParcel( this ) == true;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( $"Put Parcel on {Code}", "shelves", "" );

	protected override void DrawGizmos()
	{
		Gizmo.Draw.Color = (Rack?.Color ?? Color.White).WithAlpha( 0.6f );
		Gizmo.Draw.LineBBox( BBox.FromPositionAndSize( Vector3.Up * 6f, new Vector3( 16f, 16f, 12f ) ) );
		Gizmo.Draw.Text( Code, new Transform( Vector3.Up * 16f ), size: 14 );
	}
}
