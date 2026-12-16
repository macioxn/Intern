/// <summary>
/// A spot that a <see cref="Draggable"/> snaps into when dropped close enough, like the place under a coffee machine's nozzle.
/// The item's bottom lands on this object's position.
/// </summary>
public sealed class SnapSocket : Component
{
	/// <summary>
	/// Which <see cref="Draggable.ItemType"/> this socket takes.
	/// </summary>
	[Property] public string Accepts { get; set; } = "Cup";

	[Property] public float SnapRadius { get; set; } = 6f;

	public Draggable Item { get; private set; }
	public bool IsOccupied => Item.IsValid();

	public event Action<Draggable> ItemPlaced;
	public event Action<Draggable> ItemRemoved;

	public bool CanTake( Draggable item ) => !IsOccupied && item.ItemType == Accepts;

	public void Take( Draggable item )
	{
		Item = item;
		ItemPlaced?.Invoke( item );
	}

	public void Release( Draggable item )
	{
		if ( Item != item ) return;

		Item = null;
		ItemRemoved?.Invoke( item );
	}

	/// <summary>
	/// The closest free socket that takes this item, measured flat on the ground.
	/// </summary>
	public static SnapSocket FindFor( Draggable item, Vector3 bottom )
	{
		return item.Scene.GetAllComponents<SnapSocket>()
			.Where( x => x.Active && x.CanTake( item ) )
			.Select( x => (Socket: x, Distance: x.WorldPosition.WithZ( 0 ).Distance( bottom.WithZ( 0 ) )) )
			.Where( x => x.Distance <= x.Socket.SnapRadius )
			.OrderBy( x => x.Distance )
			.Select( x => x.Socket )
			.FirstOrDefault();
	}

	protected override void DrawGizmos()
	{
		Gizmo.Draw.Color = Color.Green.WithAlpha( 0.6f );
		Gizmo.Draw.LineCircle( Vector3.Zero, SnapRadius, 0f, 360f, 24 );
	}
}
