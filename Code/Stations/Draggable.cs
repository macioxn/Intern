/// <summary>
/// An item that can be moved with the mouse while a <see cref="Workstation"/> is in use.
/// Needs a collider so the mouse can find it. It doesn't use physics: it glides to where it's put.
/// </summary>
public sealed class Draggable : Component
{
	/// <summary>
	/// What this item is, so sockets and drop targets know whether they take it.
	/// </summary>
	[Property] public string ItemType { get; set; } = "Cup";

	/// <summary>
	/// How fast it glides into place after being let go.
	/// </summary>
	[Property] public float FollowSpeed { get; set; } = 25f;

	/// <summary>
	/// How fast it follows the cursor while held. Higher keeps it tighter under the cursor.
	/// </summary>
	[Property] public float HeldFollowSpeed { get; set; } = 50f;

	/// <summary>
	/// Glide back to where it started whenever it's let go, like a milk jug that lives in one spot.
	/// </summary>
	[Property] public bool ReturnsHome { get; set; }

	public bool IsHeld { get; private set; }

	/// <summary>
	/// Can't be picked up, for example while the machine is filling it.
	/// </summary>
	public bool Locked { get; set; }

	/// <summary>
	/// Used up (dropped into a cup or the trash) and about to disappear.
	/// </summary>
	public bool IsConsumed { get; private set; }

	public SnapSocket Socket { get; private set; }

	/// <summary>
	/// Taken off the station and carried around by the player (see <see cref="InternPlayer.PickUpCup"/>).
	/// The player moves it while it's carried, so it doesn't glide anywhere by itself.
	/// </summary>
	public bool IsCarried { get; private set; }

	/// <summary>
	/// Called when the item lands somewhere. The socket is null when it was put down on a surface.
	/// </summary>
	public event Action<Draggable, SnapSocket> Placed;

	bool _ready;
	float _bottomOffset;
	Vector3 _home;
	Rotation _homeRotation;
	Vector3 _target;
	bool _moving;
	Rotation _targetRotation;
	bool _rotating;

	/// <summary>
	/// Where the item started, and where <see cref="GoHome"/> sends it.
	/// </summary>
	public Vector3 HomePosition
	{
		get
		{
			EnsureReady();
			return _home;
		}
	}

	/// <summary>
	/// The centre of the item's bottom face, which is what sits on surfaces and sockets.
	/// </summary>
	public Vector3 BottomPosition
	{
		get
		{
			EnsureReady();
			return WorldPosition - Vector3.Up * _bottomOffset;
		}
	}

	/// <summary>
	/// Where the item's bottom is heading, which is under the cursor while it's held.
	/// </summary>
	public Vector3 TargetBottom => _moving ? _target - Vector3.Up * _bottomOffset : BottomPosition;

	protected override void OnStart() => EnsureReady();

	void EnsureReady()
	{
		if ( _ready ) return;
		_ready = true;

		_bottomOffset = WorldPosition.z - GameObject.GetBounds().Mins.z;
		_home = WorldPosition;
		_homeRotation = WorldRotation;
	}

	public void SetHighlighted( bool highlighted ) => Highlighter.Set( GameObject, highlighted );

	public void StartDrag()
	{
		EnsureReady();

		if ( Socket.IsValid() ) Socket.Release( this );
		Socket = null;

		IsHeld = true;
		SetHighlighted( true );
	}

	/// <summary>
	/// Move towards a point where the item's bottom should be.
	/// </summary>
	public void DragTo( Vector3 bottom )
	{
		EnsureReady();

		_target = bottom + Vector3.Up * _bottomOffset;
		_moving = true;
		_targetRotation = _homeRotation;
		_rotating = true;
	}

	/// <summary>
	/// Move towards a pose of the item's origin, like the jug leaning over a cup while it's held.
	/// </summary>
	public void MoveTo( Vector3 position, Rotation rotation )
	{
		EnsureReady();

		_target = position;
		_moving = true;
		_targetRotation = rotation;
		_rotating = true;
	}

	/// <summary>
	/// Let go after a drag: back home, into a socket, or down onto whatever is below.
	/// </summary>
	public void Drop()
	{
		IsHeld = false;
		SetHighlighted( false );

		if ( ReturnsHome )
		{
			GoHome();
			return;
		}

		var bottom = TargetBottom;

		var socket = SnapSocket.FindFor( this, bottom );
		if ( socket is not null )
		{
			Socket = socket;
			socket.Take( this );
			DragTo( socket.WorldPosition );
			Placed?.Invoke( this, socket );
			return;
		}

		var tr = Scene.Trace.Ray( bottom + Vector3.Up * 1f, bottom + Vector3.Down * 200f )
			.IgnoreGameObjectHierarchy( GameObject )
			.Run();

		DragTo( tr.Hit ? tr.EndPosition : bottom );
		Placed?.Invoke( this, null );
	}

	/// <summary>
	/// Leave the station to be carried around: out of its socket and no gliding until it's put down.
	/// </summary>
	public void StartCarry()
	{
		EnsureReady();

		if ( Socket.IsValid() ) Socket.Release( this );
		Socket = null;

		IsHeld = false;
		IsCarried = true;
		_moving = false;
		_rotating = false;
		SetHighlighted( false );
	}

	/// <summary>
	/// Put down by the player, upright with its bottom at <paramref name="bottom"/> (or in a socket close by).
	/// </summary>
	public void EndCarry( Vector3 bottom )
	{
		EnsureReady();

		IsCarried = false;
		_moving = false;
		_rotating = false;

		WorldRotation = _homeRotation;
		WorldPosition = bottom + Vector3.Up * _bottomOffset;

		var socket = SnapSocket.FindFor( this, bottom );
		if ( socket is not null && MathF.Abs( socket.WorldPosition.z - bottom.z ) < 4f )
		{
			Socket = socket;
			socket.Take( this );
			DragTo( socket.WorldPosition );
		}

		Placed?.Invoke( this, Socket );
	}

	public void GoHome()
	{
		EnsureReady();

		IsHeld = false;
		SetHighlighted( false );

		_target = _home;
		_moving = true;
		_targetRotation = _homeRotation;
		_rotating = true;
	}


	/// <summary>
	/// Remove the item for good, for example after it went into a cup or the trash.
	/// </summary>
	public void Consume()
	{
		if ( IsConsumed ) return;
		IsConsumed = true;
		IsHeld = false;

		if ( Socket.IsValid() ) Socket.Release( this );
		Socket = null;

		GameObject.Destroy();
	}

	protected override void OnUpdate()
	{
		if ( IsCarried ) return;

		var speed = IsHeld ? HeldFollowSpeed : FollowSpeed;

		if ( _rotating )
		{
			WorldRotation = Rotation.Slerp( WorldRotation, _targetRotation, 1f - MathF.Exp( -speed * 0.5f * Time.Delta ) );

			if ( !IsHeld && WorldRotation.Distance( _targetRotation ) < 0.2f )
			{
				WorldRotation = _targetRotation;
				_rotating = false;
			}
		}

		if ( !_moving ) return;

		WorldPosition = Vector3.Lerp( WorldPosition, _target, 1f - MathF.Exp( -speed * Time.Delta ) );

		if ( !IsHeld && WorldPosition.Distance( _target ) < 0.02f )
		{
			WorldPosition = _target;
			_moving = false;
		}
	}
}
