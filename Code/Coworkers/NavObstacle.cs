/// <summary>
/// Makes coworkers walking on the navmesh steer round this object, like a player. It's a navmesh agent without a speed
/// of its own: it only tells the crowd where it stands and how fast it moves, and others give it room wherever it is.
/// <see cref="InternPlayer"/> adds one to every player.
/// </summary>
public sealed class NavObstacle : Component
{
	/// <summary>
	/// How much room others leave round it.
	/// </summary>
	[Property] public float Radius { get; set; } = 16f;

	[Property] public float Height { get; set; } = 72f;

	NavMeshAgent _agent;
	Vector3 _lastPosition;

	protected override void OnStart()
	{
		_agent = Components.GetOrCreate<NavMeshAgent>();
		_agent.Radius = Radius;
		_agent.Height = Height;

		// No speed of its own: the crowd never moves it, it just gets walked round.
		_agent.MaxSpeed = 0f;
		_agent.UpdatePosition = false;
		_agent.UpdateRotation = false;

		_lastPosition = WorldPosition;
	}

	protected override void OnUpdate()
	{
		if ( !_agent.IsValid() ) return;

		var position = WorldPosition;
		var dt = Time.Delta;

		_agent.SetAgentPosition( position );
		if ( dt > 0f ) _agent.Velocity = (position - _lastPosition) / dt;

		_lastPosition = position;
	}
}
