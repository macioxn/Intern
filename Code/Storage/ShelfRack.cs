/// <summary>
/// A rack in the storage room. Its letter is on a sign in its colour, and parcels that belong on it
/// carry that letter and tape in that colour. Its spots (<see cref="ShelfSlot"/>) are child objects,
/// numbered from the top shelf down, left to right: 1 to 3 on top, 7 to 9 at the bottom.
/// </summary>
public sealed class ShelfRack : Component
{
	[Property] public string Letter { get; set; } = "A";

	[Property] public Color Color { get; set; } = Color.White;

	public IEnumerable<ShelfSlot> Slots => Components.GetAll<ShelfSlot>( FindMode.EnabledInSelfAndDescendants ).OrderBy( x => x.Number );
}
