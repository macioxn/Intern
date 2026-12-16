/// <summary>
/// A place coworkers walk to on a break, like the toilet, a trash bin or the water cooler (see <see cref="CoworkerRoutine"/>).
/// This object is where they stand and its forward is where they face. Up to <see cref="Capacity"/> coworkers
/// can be here at once, side by side; a full spot isn't picked.
/// </summary>
public sealed class VisitSpot : Component
{
	const int MostVisitors = 4;

	[Property] public string DisplayName { get; set; } = "Break Spot";

	/// <summary>
	/// How often a break goes here compared with the other places and with chatting (<see cref="CoworkerRoutine.ChatWeight"/>).
	/// </summary>
	[Property, Range( 0f, 5f )] public float Weight { get; set; } = 1f;

	[Property, Range( 1, MostVisitors )] public int Capacity { get; set; } = 1;

	/// <summary>
	/// Room between coworkers standing here together.
	/// </summary>
	[Property] public float Spacing { get; set; } = 34f;

	/// <summary>
	/// Shortest stay, in seconds.
	/// </summary>
	[Property] public float MinStay { get; set; } = 4f;

	/// <summary>
	/// Longest stay, in seconds.
	/// </summary>
	[Property] public float MaxStay { get; set; } = 10f;

	/// <summary>
	/// Coworkers go out of sight while they're here, like behind the toilet door.
	/// </summary>
	[Property] public bool HideInside { get; set; }

	readonly CoworkerRoutine[] _visitors = new CoworkerRoutine[MostVisitors];

	int Slots => Math.Clamp( Capacity, 1, MostVisitors );

	public bool HasRoom => FreeSlot() >= 0;

	/// <summary>
	/// The coworkers here or on their way.
	/// </summary>
	public IEnumerable<CoworkerRoutine> Visitors => _visitors.Take( Slots ).Where( x => x.IsValid() );

	/// <summary>
	/// Keep a place for this coworker. The slot to stand at, or -1 when it's full.
	/// </summary>
	public int Reserve( CoworkerRoutine coworker )
	{
		var slot = FreeSlot();
		if ( slot >= 0 ) _visitors[slot] = coworker;
		return slot;
	}

	public void Release( CoworkerRoutine coworker )
	{
		for ( var i = 0; i < _visitors.Length; i++ )
		{
			if ( _visitors[i] == coworker ) _visitors[i] = null;
		}
	}

	/// <summary>
	/// Where the coworker in this slot stands, the slots side by side across the spot.
	/// </summary>
	public Vector3 SlotPosition( int slot ) => WorldPosition + WorldRotation.Right * SlotOffset( slot );

	float SlotOffset( int slot ) => (slot - (Slots - 1) * 0.5f) * Spacing;

	int FreeSlot()
	{
		for ( var i = 0; i < Slots; i++ )
		{
			if ( !_visitors[i].IsValid() ) return i;
		}

		return -1;
	}

	protected override void DrawGizmos()
	{
		Gizmo.Draw.Color = Color.Cyan;

		for ( var i = 0; i < Slots; i++ )
		{
			var at = Vector3.Right * SlotOffset( i ) + Vector3.Up;
			Gizmo.Draw.LineCylinder( at, at + Vector3.Up * 64f, 11f, 11f, 12 );
			Gizmo.Draw.Arrow( at + Vector3.Up * 2f, at + Vector3.Up * 2f + Vector3.Forward * 20f );
		}

		Gizmo.Draw.Text( DisplayName, new Transform( Vector3.Up * 74f ) );
	}
}
