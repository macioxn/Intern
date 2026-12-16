/// <summary>
/// Sits next to <see cref="CoffeeCustomer"/> and gives the coworker their day. Most of the time they stand at their
/// <see cref="WorkSpot"/>. Now and then they take a break: they walk (on the navmesh) to a <see cref="VisitSpot"/>
/// like the toilet or the water cooler, or over to another coworker's desk for a chat, stay a while and come back.
/// <para>
/// They only leave with no coffee order waiting and don't order while away, so an order is always picked up at the desk.
/// A coworker someone came over to chat with stays put until the chat is over.
/// </para>
/// </summary>
public sealed class CoworkerRoutine : Component
{
	enum Plan { Working, Walking, Staying, Returning }

	/// <summary>
	/// Where they work and spend most of the time: they stand here facing its forward.
	/// When not set, it's wherever they stand when the game starts.
	/// </summary>
	[Property] public GameObject WorkSpot { get; set; }

	/// <summary>
	/// Shortest time at the desk between two breaks, in seconds.
	/// </summary>
	[Property, Group( "Breaks" )] public float MinWorkTime { get; set; } = 20f;

	/// <summary>
	/// Longest time at the desk between two breaks, in seconds.
	/// </summary>
	[Property, Group( "Breaks" )] public float MaxWorkTime { get; set; } = 80f;

	/// <summary>
	/// How often a break is a chat with another coworker, weighed against the <see cref="VisitSpot.Weight"/> of every place.
	/// </summary>
	[Property, Group( "Breaks" ), Range( 0f, 5f )] public float ChatWeight { get; set; } = 1.5f;

	[Property, Group( "Breaks" )] public float MinChatTime { get; set; } = 8f;

	[Property, Group( "Breaks" )] public float MaxChatTime { get; set; } = 20f;

	/// <summary>
	/// They stand this far beside the coworker they chat with.
	/// </summary>
	[Property, Group( "Breaks" )] public float ChatDistance { get; set; } = 45f;

	[Property, Group( "Walking" )] public float WalkSpeed { get; set; } = 90f;

	/// <summary>
	/// Standing at their own desk, not on a break.
	/// </summary>
	public bool AtDesk => _plan == Plan.Working;

	/// <summary>
	/// The coworker who came over (or is on the way) to chat.
	/// </summary>
	public CoworkerRoutine Visitor { get; private set; }

	/// <summary>
	/// What they're doing away from the desk ("Toilet", "Chatting with Linda"), null at the desk.
	/// </summary>
	public string Activity => _plan == Plan.Working ? null
		: _plan == Plan.Returning ? "Going Back to Work"
		: _partner.IsValid() ? $"Chatting with {_partner.Name}"
		: _spot?.DisplayName;

	public string Name => _customer?.DisplayName ?? GameObject.Name;

	public Transform HomeTransform => WorkSpot.IsValid() ? WorkSpot.WorldTransform : _home;

	Plan _plan;
	Transform _home;
	TimeUntil _nextBreak;
	TimeUntil _stayOver;
	TimeSince _sinceWalk;
	VisitSpot _spot;
	CoworkerRoutine _partner;
	Vector3 _target;
	Rotation _facing;
	Vector3 _velocity;
	NavMeshAgent _agent;
	CoffeeCustomer _customer;
	readonly List<Component> _hidden = new();

	SkinnedModelRenderer Body => _customer?.Body ?? Components.Get<SkinnedModelRenderer>();

	Vector3 Eyes => WorldPosition + Vector3.Up * 64f;

	protected override void OnStart()
	{
		_customer = Components.Get<CoffeeCustomer>();
		_home = WorldTransform;

		var home = HomeTransform;
		_target = home.Position;
		_facing = home.Rotation;

		_agent = Components.GetOrCreate<NavMeshAgent>();
		_agent.Height = 72f;
		_agent.Radius = 12f;
		_agent.MaxSpeed = WalkSpeed;
		_agent.Acceleration = 400f;
		_agent.UpdateRotation = false;
		StopWalking();

		// Not everybody leaves at once at the start.
		_nextBreak = Game.Random.Float( 10f, MathF.Max( 10f, MaxWorkTime ) );
	}

	protected override void OnDisabled() => EndBreak();

	protected override void OnUpdate()
	{
		if ( !_agent.IsValid() ) return;

		if ( !IsProxy ) Think();

		Move();
		Animate();
	}

	void Think()
	{
		switch ( _plan )
		{
			case Plan.Working:
				if ( _nextBreak && Visitor is null && _customer?.Order is null && !StartBreak() ) _nextBreak = 10f;
				break;

			case Plan.Walking:
				if ( Arrived() ) Arrive();
				break;

			case Plan.Staying:
				LookAround();
				if ( _stayOver || (_partner is not null && !_partner.IsValid()) ) GoBack();
				break;

			case Plan.Returning:
				if ( !Arrived() ) break;

				StopWalking();
				_plan = Plan.Working;
				_nextBreak = Game.Random.Float( MinWorkTime, MathF.Max( MinWorkTime, MaxWorkTime ) );
				break;
		}
	}

	/// <summary>
	/// Pick somewhere to go: a place with room (by its weight) or a chat with a coworker at their desk.
	/// </summary>
	bool StartBreak()
	{
		var spots = Scene.GetAllComponents<VisitSpot>().Where( x => x.Weight > 0f && x.HasRoom ).ToList();
		var partners = ChatWeight > 0f
			? Scene.GetAllComponents<CoworkerRoutine>().Where( x => x != this && x.AtDesk && x.Visitor is null ).ToList()
			: new List<CoworkerRoutine>();

		var chat = partners.Count > 0 ? ChatWeight : 0f;
		var roll = Game.Random.Float( 0f, spots.Sum( x => x.Weight ) + chat );
		if ( spots.Count == 0 && chat <= 0f ) return false;

		foreach ( var spot in spots )
		{
			roll -= spot.Weight;
			if ( roll <= 0f || chat <= 0f && spot == spots[^1] ) return GoTo( spot );
		}

		return GoChat( partners[Game.Random.Int( 0, partners.Count - 1 )] );
	}

	bool GoTo( VisitSpot spot )
	{
		var slot = spot.Reserve( this );
		if ( slot < 0 ) return false;

		_spot = spot;
		WalkTo( spot.SlotPosition( slot ), spot.WorldRotation, Plan.Walking );
		return true;
	}

	/// <summary>
	/// Walk over and stand beside them, on the side nearer to us, facing them.
	/// </summary>
	bool GoChat( CoworkerRoutine partner )
	{
		_partner = partner;
		partner.Visitor = this;

		var there = partner.WorldPosition;
		var side = partner.WorldRotation.Right;
		if ( side.Dot( WorldPosition - there ) < 0f ) side = -side;

		var stand = there + side * ChatDistance;
		WalkTo( stand, Rotation.LookAt( (there - stand).WithZ( 0f ) ), Plan.Walking );
		return true;
	}

	void WalkTo( Vector3 position, Rotation facing, Plan plan )
	{
		_target = position;
		_facing = facing;
		_plan = plan;
		_sinceWalk = 0;

		_agent.MaxSpeed = WalkSpeed;
		_agent.SetAgentPosition( WorldPosition );
		_agent.UpdatePosition = true;
		_agent.MoveTo( position );
	}

	/// <summary>
	/// Standing still the agent has no speed of its own: the crowd never moves or pushes it, only walks round it
	/// (we keep telling it where we stand, see <see cref="Move"/>).
	/// </summary>
	void StopWalking()
	{
		_agent.Stop();
		_agent.MaxSpeed = 0f;
		_agent.UpdatePosition = false;
	}

	/// <summary>
	/// Close to the spot and done walking (the route can end a little short of it), or walking for far too long.
	/// </summary>
	bool Arrived()
	{
		var distance = WorldPosition.WithZ( 0f ).Distance( _target.WithZ( 0f ) );
		if ( distance < 6f || _sinceWalk > 45f ) return true;

		return distance < 30f && _sinceWalk > 1f && !_agent.IsNavigating;
	}

	void Arrive()
	{
		StopWalking();
		_plan = Plan.Staying;

		if ( _partner.IsValid() )
		{
			_stayOver = Game.Random.Float( MinChatTime, MathF.Max( MinChatTime, MaxChatTime ) );
			return;
		}

		_stayOver = Game.Random.Float( _spot.MinStay, MathF.Max( _spot.MinStay, _spot.MaxStay ) );
		if ( _spot.HideInside ) Hide();
	}

	/// <summary>
	/// While chatting, both look at each other; at a shared place, at whoever else is there.
	/// </summary>
	void LookAround()
	{
		if ( _customer is null ) return;

		if ( _partner.IsValid() )
		{
			_customer.LookAtPoint = _partner.Eyes;
			if ( _partner._customer is not null ) _partner._customer.LookAtPoint = Eyes;
			return;
		}

		var other = _spot?.Visitors.FirstOrDefault( x => x != this && x._plan == Plan.Staying );
		_customer.LookAtPoint = other?.Eyes;
	}

	void GoBack()
	{
		EndBreak();

		var home = HomeTransform;
		WalkTo( home.Position, home.Rotation, Plan.Returning );
	}

	/// <summary>
	/// Leave the place or the chat: free it up and come back into sight.
	/// </summary>
	void EndBreak()
	{
		Show();
		_spot?.Release( this );
		_spot = null;

		if ( _partner.IsValid() && _partner.Visitor == this )
		{
			_partner.Visitor = null;
			if ( _partner._customer is not null ) _partner._customer.LookAtPoint = null;
		}

		_partner = null;
		if ( _customer is not null ) _customer.LookAtPoint = null;
	}

	void Hide()
	{
		foreach ( var renderer in Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) ) _hidden.Add( renderer );
		foreach ( var collider in Components.GetAll<Collider>( FindMode.EnabledInSelfAndDescendants ) ) _hidden.Add( collider );
		foreach ( var component in _hidden ) component.Enabled = false;
	}

	void Show()
	{
		foreach ( var component in _hidden )
		{
			if ( component.IsValid() ) component.Enabled = true;
		}

		_hidden.Clear();
	}

	/// <summary>
	/// The navmesh agent carries them while walking, round players (<see cref="NavObstacle"/>) and each other.
	/// Standing still they settle exactly onto the spot and turn to face it, and their agent stays where they stand
	/// so the others walk round them too.
	/// </summary>
	void Move()
	{
		var walking = _plan is Plan.Walking or Plan.Returning;
		var dt = Time.Delta;

		_velocity = _velocity.LerpTo( walking ? _agent.Velocity.WithZ( 0f ) : Vector3.Zero, 1f - MathF.Exp( -10f * dt ) );

		var facing = _facing;
		if ( walking && _velocity.Length > 10f ) facing = Rotation.LookAt( _velocity );
		WorldRotation = Rotation.Slerp( WorldRotation, facing, 1f - MathF.Exp( -8f * dt ) );

		if ( walking ) return;

		WorldPosition = WorldPosition.LerpTo( _target, 1f - MathF.Exp( -6f * dt ) );
		_agent.SetAgentPosition( WorldPosition );
	}

	/// <summary>
	/// Walking animation from how fast and which way they move.
	/// </summary>
	void Animate()
	{
		var body = Body;
		if ( !body.IsValid() ) return;

		var rotation = body.WorldRotation;
		var forward = rotation.Forward.Dot( _velocity );
		var sideward = rotation.Right.Dot( _velocity );
		var angle = MathF.Atan2( sideward, forward ) * (180f / MathF.PI);
		var speed = _velocity.Length;

		var animation = body.Animation;

		if ( animation.Graph is not null )
		{
			if ( !animation.IsValid ) return;

			var parameters = animation.Parameters;
			foreach ( var prefix in new[] { "move", "wish" } )
			{
				parameters.TrySet( $"{prefix}_direction", angle );
				parameters.TrySet( $"{prefix}_speed", speed );
				parameters.TrySet( $"{prefix}_groundspeed", speed );
				parameters.TrySet( $"{prefix}_x", forward );
				parameters.TrySet( $"{prefix}_y", sideward );
				parameters.TrySet( $"{prefix}_z", 0f );
			}

			return;
		}

		// Models still on the old graph system.
#pragma warning disable CS0618
		foreach ( var prefix in new[] { "move", "wish" } )
		{
			body.Set( $"{prefix}_direction", angle );
			body.Set( $"{prefix}_speed", speed );
			body.Set( $"{prefix}_groundspeed", speed );
			body.Set( $"{prefix}_x", forward );
			body.Set( $"{prefix}_y", sideward );
			body.Set( $"{prefix}_z", 0f );
		}
#pragma warning restore CS0618
	}
}
