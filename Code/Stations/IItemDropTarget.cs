/// <summary>
/// Something a dragged item can be dropped onto, like a cup taking a sugar cube or a bin taking trash.
/// The workstation looks for one right under the held item.
/// </summary>
public interface IItemDropTarget
{
	bool CanAccept( Draggable item );

	/// <summary>
	/// Take the item. Return false when it got refused after all, the item is then put down as usual.
	/// </summary>
	bool Accept( Draggable item, Workstation station );
}
