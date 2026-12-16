/// <summary>
/// Something the player can step into with E: the camera flies to <see cref="CameraPoint"/>,
/// the cursor shows up and the mouse works on the station: <see cref="Draggable"/> items inside
/// <see cref="WorkArea"/> can be moved, <see cref="ItemDispenser"/>s hand out new items and
/// <see cref="IItemDropTarget"/>s take items dropped onto them. E leaves and gives the camera back.
/// </summary>
public sealed class Workstation : Component, Component.IPressable
{
	[Property] public string DisplayName { get; set; } = "Coffee Machine";

	/// <summary>
	/// Where the camera sits while the station is in use. Its forward is the view direction.
	/// </summary>
	[Property] public GameObject CameraPoint { get; set; }

	/// <summary>
	/// Horizontal field of view while the station is in use, so the view looks the same whatever the player's FOV setting is.
	/// </summary>
	[Property, Range( 20f, 120f )] public float FieldOfView { get; set; } = 60f;

	[Property, Range( 0.05f, 2f )] public float TransitionTime { get; set; } = 0.4f;

	/// <summary>
	/// What the left mouse button does here, for the HUD's hint ("Drag" at the coffee machine, "Click" at the computer).
	/// </summary>
	[Property] public string MouseHint { get; set; } = "Drag";

	/// <summary>
	/// Area (in this object's local space, only X and Y matter) that items can be dragged around in.
	/// </summary>
	[Property, Group( "Dragging" )] public BBox WorkArea { get; set; } = new( new Vector3( -27f, -50f, 0f ), new Vector3( -2.5f, 50f, 0f ) );

	/// <summary>
	/// How high a held item floats above the surface under the cursor. It lands right below when let go.
	/// </summary>
	[Property, Group( "Dragging" )] public float HoverLift { get; set; } = 1.5f;

	/// <summary>
	/// Surfaces higher than this above the counter (this object's origin) don't count, so items
	/// don't climb onto the machine. The counter is used instead.
	/// </summary>
	[Property, Group( "Dragging" )] public float MaxSurfaceHeight { get; set; } = 12f;

	/// <summary>
	/// Draws a red dot where the station thinks the cursor is, plus the numbers behind it.
	/// If the dot isn't under the cursor, the cursor ray is off.
	/// </summary>
	[Property, Group( "Debug" )] public bool ShowCursorDebug { get; set; }

	enum Phase { Idle, Entering, Inside, Leaving }

	Phase _phase = Phase.Idle;
	TimeSince _sincePhase;
	Transform _cameraFrom;
	float _fovFrom;
	float _playerFov;
	Vector3 _grabOffset;
	float? _grabHeight;
	GameObject _highlighted;
	GameObject _targetHighlighted;
	TimeSince _sinceMessage;

	public InternPlayer User { get; private set; }
	public bool IsInUse => _phase != Phase.Idle;
	public bool IsInside => _phase == Phase.Inside;

	/// <summary>
	/// The item under the cursor that would be picked up on click.
	/// </summary>
	public Draggable Hovered { get; private set; }

	/// <summary>
	/// The dispenser under the cursor that would hand out an item on click.
	/// </summary>
	public ItemDispenser HoveredDispenser { get; private set; }

	public Draggable Held { get; private set; }

	/// <summary>
	/// What the held item would go onto (or the cup the jug pours into), for the HUD.
	/// </summary>
	public IItemDropTarget HeldTarget { get; private set; }

	public string Message { get; private set; }

	/// <summary>
	/// The last message, while it's still fresh enough to show.
	/// </summary>
	public string ActiveMessage => _sinceMessage < 3f ? Message : null;

	public void ShowMessage( string message )
	{
		Message = message;
		_sinceMessage = 0;
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		if ( _phase != Phase.Idle || _sincePhase < 0.3f || !CameraPoint.IsValid() ) return false;

		var player = InternPlayer.From( e.Source );
		return player is not null && player.ActiveStation is null && !player.HandsFull;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( $"Use {DisplayName}", "touch_app", "" );

	bool IPressable.Press( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		if ( !player.IsValid() || player.ActiveStation is not null ) return false;

		Enter( player );
		return true;
	}

	void Enter( InternPlayer player )
	{
		User = player;
		User.SetStation( this );

		_cameraFrom = Scene.Camera.WorldTransform;
		_playerFov = Scene.Camera.FieldOfView;
		_fovFrom = _playerFov;
		SetPhase( Phase.Entering );
	}

	void Leave()
	{
		if ( Held.IsValid() ) LetGo( Held, null );
		Held = null;
		HeldTarget = null;
		SetHovered( null, null );
		SetTargetHighlight( null );

		Mouse.Visibility = MouseVisibility.Auto;
		_cameraFrom = Scene.Camera.WorldTransform;
		_fovFrom = Scene.Camera.FieldOfView;
		SetPhase( Phase.Leaving );
	}

	void SetPhase( Phase phase )
	{
		_phase = phase;
		_sincePhase = 0;
	}

	protected override void OnUpdate()
	{
		if ( _phase == Phase.Idle ) return;

		if ( !User.IsValid() )
		{
			SetPhase( Phase.Idle );
			return;
		}

		var t = Smooth( _sincePhase / TransitionTime );

		switch ( _phase )
		{
			case Phase.Entering:
				SetCamera( Lerp( _cameraFrom, CameraPoint.WorldTransform, t ), MathX.Lerp( _fovFrom, FieldOfView, t ) );

				// E on the way in turns straight back (not the press that got us in, from this same frame).
				if ( _sincePhase > 0.1f && LeavePressed )
				{
					Leave();
					break;
				}

				if ( t >= 1f ) SetPhase( Phase.Inside );
				break;

			case Phase.Inside:
				SetCamera( CameraPoint.WorldTransform, FieldOfView );
				Mouse.Visibility = MouseVisibility.Visible;
				FreeKeyboard();

				// Checked before the mouse work, so nothing that goes wrong there can keep us in.
				if ( LeavePressed )
				{
					Leave();
					break;
				}

				UpdateMouse();
				break;

			case Phase.Leaving:
				SetCamera( Lerp( _cameraFrom, User.EyeCameraTransform, t ), MathX.Lerp( _fovFrom, _playerFov, t ) );
				if ( t >= 1f )
				{
					User.SetStation( null );
					User = null;
					SetPhase( Phase.Idle );
				}
				break;
		}
	}

	/// <summary>
	/// E, or whatever the player's use button is.
	/// </summary>
	bool LeavePressed => Input.Pressed( User?.Controller?.UseButton ?? "use" );

	/// <summary>
	/// Keys go to the game only while no UI panel has the keyboard focus. Nothing at a station needs typing,
	/// so a panel that took it (a click on the screen) gives it back, or E couldn't get us out.
	/// </summary>
	static void FreeKeyboard()
	{
		if ( Sandbox.UI.InputFocus.Current is { } focused ) Sandbox.UI.InputFocus.Clear( focused );
	}

	protected override void OnDisabled()
	{
		if ( _phase == Phase.Idle ) return;

		Mouse.Visibility = MouseVisibility.Auto;
		if ( User.IsValid() ) User.SetStation( null );
		User = null;
		_phase = Phase.Idle;
	}

	void UpdateMouse()
	{
		var ray = CursorRay.Get( Scene.Camera );

		if ( ShowCursorDebug ) DrawCursorDebug( ray );

		if ( Held.IsValid() && !Held.IsConsumed )
		{
			UpdateHeld( ray );
			return;
		}

		Held = null;
		HeldTarget = null;

		// The cursor is over a world panel (the machine's screen) or the HUD wants it (the upgrades button and window): clicks belong to them.
		if ( IsPointerOverWorldPanel || IsHudUsingMouse )
		{
			SetHovered( null, null );
			return;
		}

		var tr = Scene.Trace.Ray( ray, 1000f )
			.IgnoreGameObjectHierarchy( User.GameObject )
			.Run();

		var item = tr.Hit ? tr.GameObject?.Components.Get<Draggable>( FindMode.EnabledInSelf | FindMode.InAncestors ) : null;
		if ( item is not null && (item.Locked || !IsInWorkArea( item.WorldPosition )) ) item = null;

		var dispenser = item is null && tr.Hit ? tr.GameObject?.Components.Get<ItemDispenser>( FindMode.EnabledInSelf | FindMode.InAncestors ) : null;

		SetHovered( item, dispenser );

		if ( !Input.Pressed( "attack1" ) ) return;

		if ( Hovered is not null )
		{
			// Keep the spot we grabbed (lifted a little) on the cursor, so even the tall jug doesn't jump away.
			var grabPoint = tr.EndPosition;
			Grab( Hovered, (Hovered.BottomPosition - grabPoint).WithZ( 0 ), grabPoint.z + HoverLift );
		}
		else if ( HoveredDispenser is not null )
		{
			var spawned = HoveredDispenser.Dispense( this );
			if ( spawned is not null ) Grab( spawned, Vector3.Zero, null );
		}
	}

	/// <summary>
	/// True while the WorldInput on the camera points at a world panel.
	/// </summary>
	bool IsPointerOverWorldPanel => Scene.Camera?.Components.Get<WorldInput>()?.Hovered is not null;

	bool IsHudUsingMouse => Scene.GetAllComponents<Sandbox.UI.InternHud>().Any( x => x.WantsMouse );

	/// <param name="offset">Where the item's bottom centre is from the grabbed spot, flat.</param>
	/// <param name="grabHeight">Height the grabbed spot is held at, or null to put the item on whatever the cursor points at (new items).</param>
	void Grab( Draggable item, Vector3 offset, float? grabHeight )
	{
		SetHovered( null, null );

		Held = item;
		_grabOffset = offset;
		_grabHeight = grabHeight;
		Held.StartDrag();
	}

	void UpdateHeld( Ray ray )
	{
		var cursor = GetCursorSurfacePoint( ray, Held.GameObject, out var underCursor );

		// An item picked up from the counter keeps the grabbed spot on the cursor ray. Behind a tall
		// item like the jug the cursor points at the counter far away, which would leave it hanging off the cursor.
		var anchor = _grabHeight is float height && RayAtHeight( ray, height ) is Vector3 onRay ? onRay : cursor;
		var below = GetSurfaceBelow( anchor + _grabOffset, Held.GameObject, out var surface );

		// What the cursor points at counts first (the cursor on a cup means that cup), then what's under the item.
		var target = DropTargetOn( underCursor ) ?? DropTargetOn( below.Hit ? below.GameObject : null );

		var targetObject = (target as Component)?.GameObject;
		HeldTarget = target;

		// The milk jug over a cup leans over it and pours for as long as it's kept there.
		var pourer = Held.Components.Get<MilkPourer>();

		if ( pourer is not null && pourer.HoldOver( target as CoffeeCup, this, out var pose ) )
		{
			Held.MoveTo( pose.Position, pose.Rotation );
		}
		else if ( targetObject.IsValid() )
		{
			// Over something that takes the item (a cup, the trash): hang it centred right above it.
			var bounds = targetObject.GetBounds();
			Held.DragTo( bounds.Center.WithZ( bounds.Maxs.z ) + Vector3.Up * HoverLift );
		}
		else
		{
			Held.DragTo( surface + Vector3.Up * HoverLift );
		}

		SetTargetHighlight( targetObject );

		if ( Input.Down( "attack1" ) ) return;

		var item = Held;
		Held = null;
		HeldTarget = null;
		SetTargetHighlight( null );
		LetGo( item, target );
	}

	/// <summary>
	/// Put the item down: onto the target when there is one, otherwise it lands (or goes home).
	/// </summary>
	void LetGo( Draggable item, IItemDropTarget target )
	{
		// The jug does its work while held: let go, it stops pouring and goes home.
		var pourer = item.Components.Get<MilkPourer>();
		if ( pourer is not null )
		{
			pourer.Release();
			item.Drop();
			return;
		}

		var accepted = target is not null && target.Accept( item, this );

		// Consumed items are gone, the rest land (or go home after being used, like the jug).
		if ( !item.IsConsumed )
		{
			if ( accepted ) item.GoHome();
			else item.Drop();
		}
	}

	/// <summary>
	/// The drop target on this object (or its parents) that takes the held item, if any.
	/// </summary>
	IItemDropTarget DropTargetOn( GameObject go )
	{
		if ( !go.IsValid() || !Held.IsValid() ) return null;

		var target = go.Components.Get<IItemDropTarget>( FindMode.EnabledInSelf | FindMode.InAncestors );
		return target is not null && target.CanAccept( Held ) ? target : null;
	}

	/// <summary>
	/// Where the ray passes the given height, if it gets there.
	/// </summary>
	static Vector3? RayAtHeight( Ray ray, float height )
	{
		if ( MathF.Abs( ray.Forward.z ) < 0.0001f ) return null;

		var distance = (height - ray.Position.z) / ray.Forward.z;
		return distance > 0f ? ray.Position + ray.Forward * distance : null;
	}

	void SetHovered( Draggable item, ItemDispenser dispenser )
	{
		Hovered = item;
		HoveredDispenser = dispenser;

		var go = item?.GameObject ?? dispenser?.GameObject;
		if ( go == _highlighted ) return;

		Highlighter.Set( _highlighted, false );
		_highlighted = go;
		Highlighter.Set( _highlighted, true );
	}

	void SetTargetHighlight( GameObject go )
	{
		if ( go == _targetHighlighted ) return;

		Highlighter.Set( _targetHighlighted, false );
		_targetHighlighted = go;
		Highlighter.Set( _targetHighlighted, true );
	}

	/// <summary>
	/// The point the cursor is on: the top of the counter or of something low standing on it.
	/// When it points at the side of something (or at the tall machine), where the ray meets the counter instead.
	/// </summary>
	Vector3 GetCursorSurfacePoint( Ray ray, GameObject ignore ) => GetCursorSurfacePoint( ray, ignore, out _ );

	/// <param name="surfaceObject">What the point lies on, null when it's the counter height in the air.</param>
	Vector3 GetCursorSurfacePoint( Ray ray, GameObject ignore, out GameObject surfaceObject )
	{
		var tr = Ignoring( Scene.Trace.Ray( ray, 1000f ), ignore ).Run();

		var counter = WorldPosition.z;
		surfaceObject = null;

		if ( tr.Hit && tr.Normal.z > 0.7f && tr.EndPosition.z - counter <= MaxSurfaceHeight )
		{
			surfaceObject = tr.GameObject;
			return tr.EndPosition;
		}

		if ( tr.Hit )
		{
			// Pointing at the side of something low, like a cup: use its top right there,
			// otherwise the ray would carry on to the counter behind it and hide the item.
			// Under the machine's head this finds the drip tray or the cup standing on it.
			var inside = tr.EndPosition - tr.Normal * 0.2f;
			var down = Ignoring( Scene.Trace.Ray( inside.WithZ( counter + MaxSurfaceHeight ), inside.WithZ( counter - 1f ) ), ignore ).Run();

			if ( down.Hit && !down.StartedSolid && down.Normal.z > 0.7f )
			{
				surfaceObject = down.GameObject;
				return down.EndPosition;
			}
		}

		if ( MathF.Abs( ray.Forward.z ) > 0.0001f )
		{
			var distance = (counter - ray.Position.z) / ray.Forward.z;
			if ( distance > 0f ) return ray.Position + ray.Forward * distance;
		}

		return tr.EndPosition;
	}

	/// <summary>
	/// Clamp a point into the work area and find what's right below it (ignoring the held item).
	/// <paramref name="surface"/> is where an item put there would stand.
	/// </summary>
	SceneTraceResult GetSurfaceBelow( Vector3 point, GameObject ignore, out Vector3 surface )
	{
		var local = WorldTransform.PointToLocal( point );
		var area = WorkArea;

		local.x = Math.Clamp( local.x, area.Mins.x, area.Maxs.x );
		local.y = Math.Clamp( local.y, area.Mins.y, area.Maxs.y );
		local.z = MaxSurfaceHeight;

		var top = WorldTransform.PointToWorld( local );

		var tr = Ignoring( Scene.Trace.Ray( top, top + Vector3.Down * (MaxSurfaceHeight + 4f) ), ignore ).Run();

		surface = tr.Hit ? tr.EndPosition : top.WithZ( WorldPosition.z );
		return tr;
	}

	/// <summary>
	/// A trace that skips the player and, when given, one more object (the held item).
	/// </summary>
	SceneTrace Ignoring( SceneTrace trace, GameObject ignore )
	{
		if ( User.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( User.GameObject );
		if ( ignore.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( ignore );
		return trace;
	}

	void DrawCursorDebug( Ray ray )
	{
		var point = GetCursorSurfacePoint( ray, Held.IsValid() ? Held.GameObject : null );
		DebugOverlay.Sphere( new Sphere( point, 0.4f ), Color.Red, 0f, new Transform( Vector3.Zero ), true );

		var camera = Scene.Camera;
		var text = $"Mouse {Mouse.Position}  Screen {Screen.Size}  Desktop scale {Screen.DesktopScale}  Camera {camera.ScreenRect.Size}  Cursor {CursorRay.Position}  From HUD {CursorRay.Normalized is not null}";
		DebugOverlay.ScreenText( new Vector2( 20f, Screen.Size.y - 60f ), text, 16f, TextFlag.LeftTop, Color.White, 0f );
	}

	bool IsInWorkArea( Vector3 worldPoint )
	{
		var local = WorldTransform.PointToLocal( worldPoint );
		var area = WorkArea;

		return local.x >= area.Mins.x - 1f && local.x <= area.Maxs.x + 1f
			&& local.y >= area.Mins.y - 1f && local.y <= area.Maxs.y + 1f;
	}

	void SetCamera( Transform transform, float fieldOfView )
	{
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;

		camera.WorldPosition = transform.Position;
		camera.WorldRotation = transform.Rotation;
		camera.FieldOfView = fieldOfView;
	}

	static Transform Lerp( Transform a, Transform b, float t )
	{
		return new Transform( Vector3.Lerp( a.Position, b.Position, t ), Rotation.Slerp( a.Rotation, b.Rotation, t ) );
	}

	static float Smooth( float t )
	{
		t = Math.Clamp( t, 0f, 1f );
		return t * t * (3f - 2f * t);
	}

	protected override void DrawGizmos()
	{
		var area = WorkArea;

		Gizmo.Draw.Color = Color.Cyan.WithAlpha( 0.6f );
		Gizmo.Draw.LineBBox( new BBox( area.Mins.WithZ( 0f ), area.Maxs.WithZ( MaxSurfaceHeight ) ) );
	}
}
