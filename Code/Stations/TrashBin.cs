/// <summary>
/// Throws away whatever is dropped into it: a botched coffee, a spare lid or sugar cube.
/// Items that live at the station (like the milk jug) aren't taken.
/// </summary>
public sealed class TrashBin : Component, IItemDropTarget
{
	public bool CanAccept( Draggable item ) => !item.ReturnsHome;

	public bool Accept( Draggable item, Workstation station )
	{
		item.Consume();
		return true;
	}
}
