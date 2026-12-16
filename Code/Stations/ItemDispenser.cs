/// <summary>
/// Hands out a new item when clicked at a workstation, like the stack of cups or the sugar jar.
/// Each item uses up one from the <see cref="SupplyContainer"/> on the same object, if there is one.
/// </summary>
public sealed class ItemDispenser : Component
{
	/// <summary>
	/// The item to hand out. Its root needs a <see cref="Draggable"/>.
	/// </summary>
	[Property] public GameObject Prefab { get; set; }

	/// <summary>
	/// Where new items appear, relative to this object.
	/// </summary>
	[Property] public Vector3 SpawnOffset { get; set; } = new( 0f, 0f, 8f );

	public SupplyContainer Supply => Components.Get<SupplyContainer>();

	public Draggable Dispense( Workstation station )
	{
		if ( !Prefab.IsValid() ) return null;

		var supply = Supply;
		if ( supply is not null && !supply.TryTake() )
		{
			station?.ShowMessage( $"Out of {SupplyInfo.Name( supply.Type )}. Bring more from the Supplies rack in the storage room." );
			return null;
		}

		var item = Prefab.Clone( WorldTransform.PointToWorld( SpawnOffset ) );
		return item.Components.Get<Draggable>();
	}
}
