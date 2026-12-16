/// <summary>
/// Our side of the player. Sits next to the built in PlayerController,
/// picks what E interacts with, hands the controls over while a workstation is in use,
/// carries supply crates, parcels and finished coffee around and keeps the money.
/// </summary>
public sealed class InternPlayer : Component, PlayerController.IEvents
{
	[RequireComponent] public PlayerController Controller { get; set; }

	/// <summary>
	/// The workstation we're standing at, or null when walking around.
	/// </summary>
	public Workstation ActiveStation { get; private set; }

	/// <summary>
	/// The supply crate in our hands, if any.
	/// </summary>
	public SupplyType? Carrying { get; private set; }

	/// <summary>
	/// The cup of coffee in our hands, taken off the counter to bring to someone.
	/// </summary>
	public CoffeeCup HeldCup { get; private set; }

	/// <summary>
	/// The delivery parcel in our hands, on its way to a storage rack.
	/// </summary>
	public Parcel HeldParcel { get; private set; }

	/// <summary>
	/// Holding a crate, a parcel or a cup, so nothing else can be taken (and no station used) until it's put away.
	/// </summary>
	public bool HandsFull => Carrying is not null || HeldCup.IsValid() || HeldParcel.IsValid();

	public int Money { get; private set; }

	/// <summary>
	/// The last payment, for the HUD's "+$5".
	/// </summary>
	public int LastEarned { get; private set; }

	public TimeSince SinceEarned { get; private set; } = 100f;

	public string Message { get; private set; }

	/// <summary>
	/// Where the middle of a carried cup is held, from our eyes (forward, left, up as we look). The right hand reaches
	/// out to it, so others see the cup in our hand, and in first person we still see it in front of us.
	/// </summary>
	[Property, Group( "Carrying" )] public Vector3 CupCarrySpot { get; set; } = new( 20f, -8f, -8f );

	/// <summary>
	/// A carried cup or crate follows our look up only this far (degrees above level). Looking higher, it drops out of view.
	/// </summary>
	[Property, Group( "Carrying" ), Range( 0f, 60f )] public float CarryLookUp { get; set; } = 0f;

	/// <summary>
	/// The cup follows our look down only this far (degrees below level), so it stays in front of the chest.
	/// </summary>
	[Property, Group( "Carrying" ), Range( 0f, 80f )] public float CarryLookDown { get; set; } = 40f;

	/// <summary>
	/// Where the middle of a carried cup sits from the right hand's hold point (forward, left, up as we look).
	/// </summary>
	[Property, Group( "Carrying" )] public Vector3 CupInHand { get; set; } = new( 1f, 0.5f, 0f );

	/// <summary>
	/// How the right hand is turned (from the way we look) to grip a cup, taken from the citizen's hold item pose.
	/// </summary>
	static readonly Rotation CupGrip = new Angles( 1.22f, -19.62f, 84.45f ).ToRotation();

	/// <summary>
	/// How far from our eyes a cup can be put down (G). Looking further, it goes down this far along the look.
	/// </summary>
	[Property, Group( "Carrying" ), Range( 20f, 200f )] public float DropReach { get; set; } = 100f;

	/// <summary>
	/// Where the middle of a carried crate is held, from our eyes (forward, left, up as we look). Both hands reach out
	/// to its sides, so others see it in our hands, and in first person we see it in front of us.
	/// </summary>
	[Property, Group( "Carrying" )] public Vector3 CrateCarrySpot { get; set; } = new( 18f, 0f, -12f );

	/// <summary>
	/// A crate follows our look down only this far (degrees below level), so it doesn't go into the belly.
	/// </summary>
	[Property, Group( "Carrying" ), Range( 0f, 80f )] public float CrateLookDown { get; set; } = 15f;

	/// <summary>
	/// Where each hand (its wrist) holds a crate: forward from the crate's middle, out from its side, and up.
	/// </summary>
	[Property, Group( "Carrying" )] public Vector3 CrateHandOnSide { get; set; } = new( -3f, 1.2f, -1f );

	/// <summary>
	/// How the hands are turned (from the way we look) to hold a crate by its sides, palms in, measured on the citizen's two handed hold pose.
	/// </summary>
	static readonly Rotation CrateGripRight = new Angles( 14.26f, -9.86f, 104.47f ).ToRotation();
	static readonly Rotation CrateGripLeft = new Angles( 12.64f, 6.02f, 71.53f ).ToRotation();

	/// <summary>
	/// A carried crate is this big: 12 wide and deep, 9 high.
	/// </summary>
	static Vector3 CrateSize => SupplyCrate.Size;

	/// <summary>
	/// Where the middle of a carried parcel is held, from our eyes (forward, left, up as we look). Like the crate,
	/// both hands hold it by its sides; it follows our look down only as far as <see cref="CrateLookDown"/>.
	/// </summary>
	[Property, Group( "Carrying" )] public Vector3 ParcelCarrySpot { get; set; } = new( 20f, 0f, -15f );

	TimeSince _sinceMessage = 100f;

	/// <summary>
	/// The last message, while it's still fresh enough to show.
	/// </summary>
	public string ActiveMessage => _sinceMessage < 3f ? Message : null;

	GameObject _carried;

	public static InternPlayer Local => Game.ActiveScene?.GetAllComponents<InternPlayer>().FirstOrDefault();

	public static InternPlayer From( Component source ) => source?.GameObject.Components.Get<InternPlayer>( FindMode.EnabledInSelf | FindMode.InAncestors );

	Component PlayerController.IEvents.GetUsableComponent( GameObject go )
	{
		// Models are usually child objects, so look up the parents too, and take the first
		// thing that can be used right now: a sugar jar when carrying sugar, otherwise its station.
		var e = new IPressable.Event( Controller, null );

		foreach ( var pressable in go.Components.GetAll<IPressable>( FindMode.Enabled | FindMode.InSelf | FindMode.InAncestors ) )
		{
			if ( pressable.CanPress( e ) ) return pressable as Component;
		}

		return null;
	}

	/// <summary>
	/// Where the crosshair points. In first person that's straight out of our eyes. In third person the camera sits
	/// behind us and a bit to the side, so the ray goes from the camera through the middle of the screen; it starts
	/// level with our eyes, so nothing between the camera and us gets in the way.
	/// </summary>
	public Ray AimRay
	{
		get
		{
			var eye = Controller.EyePosition;
			var camera = Scene.Camera;

			if ( IsProxy || !Controller.ThirdPerson || !Controller.UseCameraControls || !camera.IsValid() )
			{
				return new Ray( eye, Controller.EyeAngles.Forward );
			}

			var forward = camera.WorldRotation.Forward;
			var start = camera.WorldPosition + forward * MathF.Max( 0f, forward.Dot( eye - camera.WorldPosition ) );
			return new Ray( start, forward );
		}
	}

	float Reach => Controller.ReachLength * MathF.Abs( WorldTransform.UniformScale );

	/// <summary>
	/// How far along <paramref name="aim"/> things are still within <paramref name="reach"/>, which is measured from our eyes.
	/// </summary>
	float ReachAlong( Ray aim, float reach )
	{
		var toEye = Controller.EyePosition - aim.Position;
		var along = aim.Forward.Dot( toEye );
		var room = along * along - toEye.LengthSquared + reach * reach;
		return room > 0f ? along + MathF.Sqrt( room ) : 0f;
	}

	/// <summary>
	/// What E does, in place of the controller's own pressing (which only looks straight out of the eyes):
	/// hover what the crosshair is on, press it on E, and keep pressing while E is held.
	/// </summary>
	void UpdatePressing()
	{
		if ( IsProxy ) return;

		if ( ActiveStation is not null )
		{
			SetHovered( null );
			return;
		}

		var pressed = Controller.Pressed;
		if ( pressed.IsValid() )
		{
			var keep = Input.Down( Controller.UseButton );
			if ( keep && pressed is IPressable pressable ) keep = pressable.Pressing( new IPressable.Event { Ray = AimRay, Source = Controller } );
			if ( !keep ) Controller.StopPressing();
			return;
		}

		SetHovered( FindLookedAt() );

		if ( Input.Pressed( Controller.UseButton ) ) Controller.StartPressing( Controller.Hovered );
	}

	void SetHovered( Component target )
	{
		var hovered = Controller.Hovered;
		var e = new IPressable.Event { Ray = AimRay, Source = Controller };

		if ( hovered == target )
		{
			(target as IPressable)?.Look( e );
			return;
		}

		(hovered as IPressable)?.Blur( e );
		Controller.Hovered = target;

		if ( target is IPressable started )
		{
			started.Hover( e );
			started.Look( e );
		}
	}

	/// <summary>
	/// The usable thing under the crosshair and within reach. Like the controller: a thin ray first, then wider ones
	/// (up to 4 across) so small things aren't fiddly, never past the first solid thing the ray hit.
	/// </summary>
	Component FindLookedAt()
	{
		var aim = AimRay;
		var reach = ReachAlong( aim, Reach );

		for ( var radius = 0f; radius <= 4f; radius += 2f )
		{
			var length = reach - radius;
			if ( length <= 0f ) break;

			var hits = Scene.Trace.Ray( aim.Position, aim.Position + aim.Forward * length )
				.IgnoreGameObjectHierarchy( GameObject )
				.Radius( radius )
				.HitTriggers()
				.RunAll()
				.OrderBy( x => x.Distance );

			foreach ( var hit in hits )
			{
				var hitObject = hit.Collider?.GameObject ?? hit.GameObject;
				if ( !hitObject.IsValid() ) continue;

				var usable = ((PlayerController.IEvents)this).GetUsableComponent( hitObject );
				if ( usable.IsValid() ) return usable;

				var solid = hit.Collider is null || !hit.Collider.IsTrigger;
				if ( !solid ) continue;

				if ( radius == 0f ) reach = hit.Distance;
				break;
			}
		}

		return null;
	}

	/// <summary>
	/// Called by a workstation when we step in, and with null once the camera is back in our head.
	/// </summary>
	public void SetStation( Workstation station )
	{
		ActiveStation = station;

		var locked = station is not null;
		Controller.UseInputControls = !locked;
		Controller.UseLookControls = !locked;
		Controller.UseCameraControls = !locked;

		// Back in first person the controller hides the body itself, from this same frame on.
		if ( !locked ) ShowBodyAgain();

		if ( locked )
		{
			Controller.StopPressing();
			Controller.WishVelocity = Vector3.Zero;
		}
	}

	public void ShowMessage( string message )
	{
		Message = message;
		_sinceMessage = 0;
	}

	public void AddMoney( int amount )
	{
		if ( amount <= 0 ) return;

		Money += amount;
		LastEarned = amount;
		SinceEarned = 0;
	}

	public void StartCarrying( SupplyType type )
	{
		StopCarrying();

		Carrying = type;

		// Looks like a crate lying around, its name on the side facing us. Its origin is its bottom middle.
		_carried = new GameObject( true, $"Carried {SupplyInfo.Name( type )}" );
		SupplyCrate.BuildLook( _carried, type );

		UpdateCarriedTransform();
	}

	public void StopCarrying()
	{
		if ( _carried.IsValid() ) _carried.Destroy();

		_carried = null;
		Carrying = null;
	}

	/// <summary>
	/// G with a crate: onto the empty supply rack spot under the crosshair, else down where we look.
	/// Left lying, it's gone after a while (<see cref="SupplyOrders.CrateLifetime"/>).
	/// </summary>
	public void DropCrate()
	{
		if ( Carrying is not SupplyType type ) return;

		if ( Controller.Hovered is SupplySpot rackSpot && rackSpot.PutCrate( this ) ) return;

		Vector3? from = _carried.IsValid() ? _carried.WorldPosition : null;
		StopCarrying();

		// Far enough from us and from walls that the whole crate stands clear (half its diagonal).
		var margin = new Vector2( CrateSize.x, CrateSize.y ).Length * 0.5f + 1f;
		var spot = FindDropSpot( null, margin );
		SupplyCrate.Spawn( type, spot, Rotation.FromYaw( Controller.EyeAngles.yaw ), from: from, lifetime: SupplyOrders.Find( Scene )?.CrateLifetime ?? 60f );
	}

	/// <summary>
	/// Take a cup off the counter into our hands. Its colliders go off while it's carried,
	/// so it doesn't get in the way of what we look at.
	/// </summary>
	public bool PickUpCup( CoffeeCup cup )
	{
		if ( HandsFull || !cup.IsValid() ) return false;

		HeldCup = cup;
		cup.Components.Get<Draggable>()?.StartCarry();
		SetCollidersEnabled( cup.GameObject, false );

		UpdateCarriedTransform();
		return true;
	}

	/// <summary>
	/// Hand the cup over to someone: it's no longer ours, and the caller decides what happens to it.
	/// </summary>
	public CoffeeCup GiveCup()
	{
		var cup = HeldCup;
		HeldCup = null;
		return cup;
	}

	/// <summary>
	/// Take a delivery parcel into both hands.
	/// </summary>
	public bool PickUpParcel( Parcel parcel )
	{
		if ( HandsFull || !parcel.IsValid() || parcel.IsShelved || parcel.IsCarried ) return false;

		HeldParcel = parcel;
		parcel.StartCarry();

		UpdateCarriedTransform();
		return true;
	}

	/// <summary>
	/// Put the parcel in our hands onto <paramref name="slot"/> of a storage rack, if that's where it belongs.
	/// </summary>
	public bool ShelveParcel( ShelfSlot slot )
	{
		var parcel = HeldParcel;
		if ( !parcel.IsValid() || !slot.IsValid() || slot.Parcel.IsValid() ) return false;

		if ( !slot.Accepts( parcel ) )
		{
			// The right rack, but a numbered parcel is meant for this spot.
			var kept = parcel.AnySpot && slot.Rack == parcel.Target?.Rack;
			ShowMessage( kept ? $"Another parcel is meant for {slot.Code}. Try a different spot on rack {slot.Rack.Letter}."
				: $"Wrong spot. This parcel goes on {parcel.WhereText}." );
			return false;
		}

		HeldParcel = null;
		parcel.Shelve( slot, this );
		return true;
	}

	/// <summary>
	/// G with a parcel: onto the rack spot under the crosshair, else down where we look.
	/// </summary>
	public void DropParcel()
	{
		var parcel = HeldParcel;
		if ( !parcel.IsValid() )
		{
			HeldParcel = null;
			return;
		}

		if ( Controller.Hovered is ShelfSlot slot )
		{
			ShelveParcel( slot );
			return;
		}

		HeldParcel = null;

		// Far enough from us and from walls that the whole box stands clear (half its diagonal).
		var margin = new Vector2( parcel.Size.x, parcel.Size.y ).Length * 0.5f + 1f;
		var spot = FindDropSpot( parcel.GameObject, margin );
		parcel.PutDown( spot, Rotation.FromYaw( Controller.EyeAngles.yaw ) );
	}

	/// <summary>
	/// Put the cup down where we look (a counter, a desk, the floor), or just in front of us.
	/// </summary>
	public void DropCup()
	{
		var cup = HeldCup;
		HeldCup = null;
		if ( !cup.IsValid() ) return;

		var spot = FindDropSpot( cup.GameObject );
		SetCollidersEnabled( cup.GameObject, true );

		var item = cup.Components.Get<Draggable>();
		if ( item is not null ) item.EndCarry( spot );
		else cup.WorldPosition = spot;
	}

	/// <param name="margin">How far the middle of what we put down must stay from our body and from a wall we look at.</param>
	Vector3 FindDropSpot( GameObject ignore, float margin = 4f )
	{
		var aim = AimRay;
		var eye = aim.Position;
		var forward = aim.Forward;

		var reach = ReachAlong( aim, DropReach );
		var tr = Ignoring( Scene.Trace.Ray( eye, eye + forward * reach ), ignore ).Run();

		// Looking at the top of something: put it right there, unless that's at our own feet.
		if ( tr.Hit && tr.Normal.z > 0.7f && IsClearOfBody( tr.EndPosition, margin ) ) return tr.EndPosition;

		// Otherwise as far as we look, up to the drop reach (or just off the wall we look at), on whatever is below.
		var flat = forward.WithZ( 0f );
		flat = flat.Length > 0.01f ? flat.Normal : WorldRotation.Forward;

		var point = tr.Hit ? tr.EndPosition + tr.Normal * margin : eye + forward * reach;
		if ( !IsClearOfBody( point, margin ) ) point = (WorldPosition + flat * (Controller.BodyRadius + 6f + margin)).WithZ( Controller.EyePosition.z );

		var down = Ignoring( Scene.Trace.Ray( point, point + Vector3.Down * 300f ), ignore ).Run();
		return down.Hit ? down.EndPosition : point.WithZ( WorldPosition.z );
	}

	/// <summary>
	/// Far enough from the middle of our body that something <paramref name="margin"/> across from its middle won't stand inside us.
	/// </summary>
	bool IsClearOfBody( Vector3 point, float margin ) => (point - WorldPosition).WithZ( 0f ).Length > Controller.BodyRadius + margin;

	SceneTrace Ignoring( SceneTrace trace, GameObject ignore )
	{
		trace = trace.IgnoreGameObjectHierarchy( GameObject );
		if ( ignore.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( ignore );
		return trace;
	}

	static void SetCollidersEnabled( GameObject go, bool enabled )
	{
		foreach ( var collider in go.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) )
		{
			collider.Enabled = enabled;
		}
	}

	protected override void OnStart()
	{
		// Walking coworkers steer round every player, this one and the others.
		Components.GetOrCreate<NavObstacle>();

		// We pick what E uses ourselves (UpdatePressing), along the crosshair also in third person.
		Controller.EnablePressing = false;
	}

	protected override void OnUpdate()
	{
		// The cup can be gone from under us, like when it was handed over.
		if ( HeldCup is not null && !HeldCup.IsValid() ) HeldCup = null;
		if ( HeldParcel is not null && !HeldParcel.IsValid() ) HeldParcel = null;

		UpdatePressing();
		UpdateHoldPose();

		if ( ActiveStation is not null || !Input.Pressed( "drop" ) ) return;

		if ( HeldCup.IsValid() ) DropCup();
		else if ( HeldParcel.IsValid() ) DropParcel();
		else if ( Carrying is not null ) DropCrate();
	}

	protected override void OnPreRender()
	{
		UpdateCarriedTransform();
		HideBodyAtStation();
	}

	protected override void OnDisabled() => ShowBodyAgain();

	protected override void OnDestroy() => StopCarrying();

	/// <summary>
	/// Body renderers we hid for the station camera.
	/// </summary>
	readonly HashSet<ModelRenderer> _hiddenAtStation = new();

	/// <summary>
	/// The station camera looks over our head, so our own body would stand in its way. The controller hides it
	/// only while it runs the camera itself, so at a station we do it the same way: the "viewer" tag on the body's
	/// scene objects, which our camera leaves out. Scene objects live only in this game, nothing of it is networked,
	/// so other players still see us standing at the station. Done every frame, since a renderer can rebuild its scene object.
	/// </summary>
	void HideBodyAtStation()
	{
		if ( ActiveStation is null ) return;

		var body = Controller.Renderer;
		if ( !body.IsValid() ) return;

		var camera = Scene.Camera;
		if ( camera.IsValid() && !camera.RenderExcludeTags.Has( "viewer" ) ) camera.RenderExcludeTags.Add( "viewer" );

		foreach ( var renderer in body.GameObject.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
		{
			var so = renderer.SceneObject;
			if ( !so.IsValid() ) continue;

			if ( !so.Tags.Has( "viewer" ) ) so.Tags.Add( "viewer" );
			_hiddenAtStation.Add( renderer );
		}
	}

	/// <summary>
	/// Give the body's scene objects their own tags back, as the renderers set them.
	/// </summary>
	void ShowBodyAgain()
	{
		foreach ( var renderer in _hiddenAtStation )
		{
			if ( !renderer.IsValid() || !renderer.SceneObject.IsValid() ) continue;
			renderer.SceneObject.Tags.SetFrom( renderer.GameObject.Tags );
		}

		_hiddenAtStation.Clear();
	}

	/// <summary>
	/// We look out of our own eyes, with our body hidden. Otherwise (third person, or another player looking at us)
	/// the body and its hands are what's seen.
	/// </summary>
	bool SeenFromOwnEyes
	{
		get
		{
			var camera = Scene.Camera;
			return !IsProxy && Controller.UseCameraControls && camera.IsValid()
				&& camera.WorldPosition.DistanceSquared( Controller.EyePosition ) < 20f * 20f;
		}
	}

	/// <summary>
	/// Where the middle of something carried at <paramref name="spot"/> is, seen from <paramref name="eye"/> looking along
	/// <paramref name="look"/> (which counts up and down only within <see cref="CarryLookUp"/> and <paramref name="lookDown"/>),
	/// turned upright the way we look.
	/// </summary>
	Transform CarryTransform( Vector3 eye, Angles look, Vector3 spot, float lookDown )
	{
		var view = new Angles( Math.Clamp( look.pitch, -CarryLookUp, lookDown ), look.yaw, 0f ).ToRotation();
		return new Transform( eye + view * spot, Rotation.FromYaw( look.yaw ) );
	}

	Transform CupCarryTransform( Vector3 eye, Angles look ) => CarryTransform( eye, look, CupCarrySpot, CarryLookDown );

	Transform CrateCarryTransform( Vector3 eye, Angles look ) => CarryTransform( eye, look, CrateCarrySpot, CrateLookDown );

	Transform ParcelCarryTransform( Vector3 eye, Angles look ) => CarryTransform( eye, look, ParcelCarrySpot, CrateLookDown );

	void UpdateCarriedTransform()
	{
		if ( !_carried.IsValid() && !HeldCup.IsValid() && !HeldParcel.IsValid() ) return;

		var body = Controller.Renderer;
		var camera = Scene.Camera;
		var inHands = body.IsValid() && !SeenFromOwnEyes;

		// The crate is never networked: everyone makes their own from what we carry. It's always at the carry spot
		// both hands reach out to (see CrateHandTargets), worked out from the camera for us in first person
		// so it holds steady in view.
		if ( _carried.IsValid() )
		{
			Transform? crate = inHands ? CrateCarryTransform( Controller.EyePosition, Controller.EyeAngles )
				: camera.IsValid() ? CrateCarryTransform( camera.WorldPosition, camera.WorldRotation.Angles() )
				: null;

			if ( crate is { } spot )
			{
				_carried.WorldPosition = spot.Position + Vector3.Down * (CrateSize.z * 0.5f);
				_carried.WorldRotation = spot.Rotation;
			}
		}

		// The parcel is a real object, held at its carry spot the same way as the crate. Its origin is its bottom middle.
		if ( HeldParcel.IsValid() )
		{
			Transform? box = inHands ? ParcelCarryTransform( Controller.EyePosition, Controller.EyeAngles )
				: camera.IsValid() ? ParcelCarryTransform( camera.WorldPosition, camera.WorldRotation.Angles() )
				: null;

			if ( box is { } spot )
			{
				HeldParcel.WorldPosition = spot.Position + Vector3.Down * (HeldParcel.Size.z * 0.5f);
				HeldParcel.WorldRotation = spot.Rotation;
			}
		}

		if ( !HeldCup.IsValid() ) return;

		// The cup is always in the right hand, which reaches out to the carry spot (see CupHandTarget).
		// Seen from outside it follows that hand. In first person it goes straight to the spot, so it holds
		// steady in view; the hand is there too, just hidden with the body.
		Transform grip;

		if ( inHands && body.GetAttachment( "hold_R" ) is { } hand )
		{
			var yaw = Rotation.FromYaw( Controller.EyeAngles.yaw );
			grip = new Transform( hand.Position + yaw * CupInHand, yaw );
		}
		else if ( camera.IsValid() )
		{
			grip = CupCarryTransform( camera.WorldPosition, camera.WorldRotation.Angles() );
		}
		else return;

		var wobble = Components.Get<CupSpill>()?.Wobble ?? Rotation.Identity;
		HeldCup.WorldPosition = grip.Position + Vector3.Down * ((HeldCup.FloorHeight + HeldCup.InnerHeight) * 0.5f);
		HeldCup.WorldRotation = grip.Rotation * wobble;
	}

	/// <summary>
	/// Where the right hand goes so that the cup in it ends up at the carry spot in front of our eyes:
	/// turned to grip it like the hold pose does, with the cup's middle <see cref="CupInHand"/> from the hold point.
	/// Worked out from the eyes the controller keeps, not the camera, so it's the same for every player who sees us.
	/// </summary>
	Transform? CupHandTarget( SkinnedModelRenderer body )
	{
		// The hold point sits fixed on the hand bone, whatever the arm is doing.
		if ( !body.TryGetBoneTransform( "hand_R", out var hand ) || body.GetAttachment( "hold_R" ) is not { } hold ) return null;
		var holdOnHand = hand.PointToLocal( hold.Position );

		var spot = CupCarryTransform( Controller.EyePosition, Controller.EyeAngles );
		var rotation = spot.Rotation * CupGrip;
		var position = spot.Position - spot.Rotation * CupInHand - rotation * holdOnHand;
		return new Transform( position, rotation );
	}

	/// <summary>
	/// Where each hand goes to hold the crate (or parcel) by its sides, palms against it. Worked out from the eyes the
	/// controller keeps, like <see cref="CupHandTarget"/>.
	/// </summary>
	(Transform Right, Transform Left) CrateHandTargets()
	{
		var parcel = HeldParcel.IsValid();
		var crate = parcel ? ParcelCarryTransform( Controller.EyePosition, Controller.EyeAngles ) : CrateCarryTransform( Controller.EyePosition, Controller.EyeAngles );
		var width = parcel ? HeldParcel.Size.y : CrateSize.y;
		var side = width * 0.5f + CrateHandOnSide.y;
		var right = crate.Position + crate.Rotation * new Vector3( CrateHandOnSide.x, -side, CrateHandOnSide.z );
		var left = crate.Position + crate.Rotation * new Vector3( CrateHandOnSide.x, side, CrateHandOnSide.z );
		return (new Transform( right, crate.Rotation * CrateGripRight ), new Transform( left, crate.Rotation * CrateGripLeft ));
	}

	bool _holdPosed;

	/// <summary>
	/// The body's arms hold what we carry: the cup in the right hand, reaching out to the carry spot,
	/// a crate or parcel in both. Others see it, and so do we in third person (and in our shadow).
	/// </summary>
	void UpdateHoldPose()
	{
		var body = Controller.Renderer;
		if ( !body.IsValid() ) return;

		var cup = HeldCup.IsValid();
		var crate = _carried.IsValid() || HeldParcel.IsValid();

		if ( !cup && !crate )
		{
			if ( !_holdPosed ) return;

			SetHoldPose( body, "none", 0 );
			SetHandTarget( body, "hand_right", null );
			SetHandTarget( body, "hand_left", null );
			_holdPosed = false;
			return;
		}

		_holdPosed = true;

		// The cup: the hold item pose in the right hand (handedness 1) for its open, curved fingers.
		if ( cup )
		{
			SetHoldPose( body, "holditem", 1 );
			SetHandTarget( body, "hand_right", CupHandTarget( body ) );
			SetHandTarget( body, "hand_left", null );
			return;
		}

		// The crate: no hold pose at all, just both hands moved onto it. The arms bend from where they hang,
		// so the elbows stay out at the sides; the two handed hold pose tucks them in front of the belly.
		SetHoldPose( body, "none", 0 );
		var hands = CrateHandTargets();
		SetHandTarget( body, "hand_right", hands.Right );
		SetHandTarget( body, "hand_left", hands.Left );
	}

	/// <summary>
	/// Move a hand ("hand_right" or "hand_left") to <paramref name="target"/> (a world transform for the hand bone)
	/// by IK, or let it go with null.
	/// </summary>
	static void SetHandTarget( SkinnedModelRenderer body, string hand, Transform? target )
	{
		var animation = body.Animation;

		if ( animation.Graph is not null )
		{
			if ( !animation.IsValid ) return;

			var parameters = animation.Parameters;
			parameters.TrySet( $"ik.{hand}.enabled", target.HasValue );

			if ( target is { } world )
			{
				var local = body.WorldTransform.ToLocal( world );
				parameters.TrySet( $"ik.{hand}.position", local.Position );
				parameters.TrySet( $"ik.{hand}.rotation", local.Rotation );
			}

			return;
		}

#pragma warning disable CS0618
		if ( target is { } tx ) body.SetIk( hand, tx );
		else body.ClearIk( hand );
#pragma warning restore CS0618
	}

	/// <summary>
	/// The citizen's hold item hand: at 0 the fingers stay open and curved, as around a cup or against a crate;
	/// anything higher closes them into a fist.
	/// </summary>
	const float OpenHand = 0f;

	static void SetHoldPose( SkinnedModelRenderer body, string holdType, int handedness )
	{
		var animation = body.Animation;

		if ( animation.Graph is not null )
		{
			if ( !animation.IsValid ) return;

			var parameters = animation.Parameters;
			parameters.TrySet( "holdtype", holdType );
			parameters.TrySet( "holdtype_handedness", handedness );
			parameters.TrySet( "holdtype_pose", 0f );
			parameters.TrySet( "holdtype_pose_hand", OpenHand );
			return;
		}

		// Models still on the old graph system, like the citizen.
#pragma warning disable CS0618
		body.Set( "holdtype", holdType );
		body.Set( "holdtype_handedness", handedness );
		body.Set( "holdtype_pose", 0f );
		body.Set( "holdtype_pose_hand", OpenHand );
#pragma warning restore CS0618
	}

	/// <summary>
	/// Where the first person camera sits when we're walking around.
	/// </summary>
	public Transform EyeCameraTransform => new( Controller.EyePosition, Controller.EyeAngles.ToRotation() );
}
