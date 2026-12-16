/// <summary>
/// Sits next to <see cref="InternPlayer"/> and watches how a cup in hand gets carried. Running, jumping
/// and whipping the camera around get the coffee sloshing (<see cref="Slosh"/>, 0 to 1); walking calmly
/// lets it settle again. From <see cref="CarefulAt"/> it's a warning, past <see cref="SpillAt"/> a third
/// of the drink goes over the rim, and at 1 all of it does. A fuller cup sloshes sooner,
/// a lid keeps it calmer and lets less out.
/// </summary>
public sealed class CupSpill : Component
{
	/// <summary>
	/// Moving faster than this sloshes the coffee. Walking is under it, running isn't.
	/// </summary>
	[Property, Group( "Moving" )] public float SafeSpeed { get; set; } = 150f;

	/// <summary>
	/// Slosh per second at full run speed.
	/// </summary>
	[Property, Group( "Moving" )] public float MoveSlosh { get; set; } = 0.8f;

	/// <summary>
	/// Slosh from jumping off the ground.
	/// </summary>
	[Property, Group( "Moving" )] public float JumpSlosh { get; set; } = 0.15f;

	/// <summary>
	/// Slosh from landing, for each 100 units per second of falling speed.
	/// </summary>
	[Property, Group( "Moving" )] public float LandingSlosh { get; set; } = 0.12f;

	/// <summary>
	/// Turning the camera faster than this (degrees per second) sloshes the coffee.
	/// </summary>
	[Property, Group( "Turning" )] public float SafeTurnRate { get; set; } = 220f;

	/// <summary>
	/// Slosh per second for turning twice as fast as <see cref="SafeTurnRate"/> (and so on).
	/// </summary>
	[Property, Group( "Turning" )] public float TurnSlosh { get; set; } = 0.7f;

	/// <summary>
	/// How fast the sloshing settles down, per second.
	/// </summary>
	[Property, Group( "Spilling" )] public float Settle { get; set; } = 0.7f;

	/// <summary>
	/// From here on the HUD warns: careful.
	/// </summary>
	[Property, Group( "Spilling" ), Range( 0f, 1f )] public float CarefulAt { get; set; } = 0.5f;

	/// <summary>
	/// Sloshing past this spills <see cref="SpillShare"/> of the drink. It can spill like that again
	/// only after settling back under <see cref="CarefulAt"/>. Reaching 1 spills all of it.
	/// </summary>
	[Property, Group( "Spilling" ), Range( 0f, 1f )] public float SpillAt { get; set; } = 0.75f;

	/// <summary>
	/// Share of the drink lost when sloshing past <see cref="SpillAt"/>.
	/// </summary>
	[Property, Group( "Spilling" ), Range( 0f, 1f )] public float SpillShare { get; set; } = 1f / 3f;

	/// <summary>
	/// With a lid on, sloshing builds up this much as fast.
	/// </summary>
	[Property, Group( "Lid" ), Range( 0f, 1f )] public float LidSlosh { get; set; } = 0.5f;

	/// <summary>
	/// With a lid on, this much of a splash still gets out (1: the lid only slows the sloshing down).
	/// </summary>
	[Property, Group( "Lid" ), Range( 0f, 1f )] public float LidSplash { get; set; } = 0.35f;

	/// <summary>
	/// How hard the coffee sloshes: 0 is still, at 1 it goes over the rim.
	/// </summary>
	public float Slosh { get; private set; }

	public TimeSince SinceSplash { get; private set; } = 100f;

	/// <summary>
	/// Share of the drink the last splash took.
	/// </summary>
	public float LastSplash { get; private set; }

	/// <summary>
	/// The last splash was the whole lot (the sloshing reached the top).
	/// </summary>
	public bool LastSplashWasFull { get; private set; }

	/// <summary>
	/// Carrying a cup that can still spill.
	/// </summary>
	public bool IsActive => _cup.IsValid();

	InternPlayer _player;
	CoffeeCup _cup;
	Angles _lastEye;
	float _turnRate;
	bool _wasAirborne;
	float _fallSpeed;

	/// <summary>
	/// Already spilled for going past <see cref="SpillAt"/>, until it settles under <see cref="CarefulAt"/>.
	/// </summary>
	bool _spilledPast;

	protected override void OnUpdate()
	{
		_player ??= Components.Get<InternPlayer>();

		var controller = _player?.Controller;
		var cup = _player?.HeldCup;

		if ( controller is null || !cup.IsValid() || _player.ActiveStation is not null )
		{
			_cup = null;
			Slosh = 0f;
			return;
		}

		// A cup just taken starts calm, measured from now on.
		if ( cup != _cup )
		{
			_cup = cup;
			Slosh = 0f;
			_spilledPast = false;
			_turnRate = 0f;
			_lastEye = controller.EyeAngles;
			_wasAirborne = controller.IsAirborne;
			return;
		}

		var dt = Time.Delta;
		if ( dt <= 0f ) return;

		var perSecond = 0f;
		var atOnce = 0f;

		// Faster than a walk.
		var speed = controller.Velocity.WithZ( 0f ).Length;
		var runSpeed = MathF.Max( controller.RunSpeed, SafeSpeed + 1f );
		if ( speed > SafeSpeed ) perSecond += (speed - SafeSpeed) / (runSpeed - SafeSpeed) * MoveSlosh;

		// Jumping off and landing again, harder the further it fell.
		var airborne = controller.IsAirborne;
		if ( airborne && !_wasAirborne )
		{
			atOnce += JumpSlosh;
			_fallSpeed = 0f;
		}

		if ( airborne ) _fallSpeed = MathF.Max( _fallSpeed, -controller.Velocity.z );
		if ( !airborne && _wasAirborne ) atOnce += LandingSlosh * _fallSpeed / 100f;
		_wasAirborne = airborne;

		// Turning the camera fast. Mouse input comes in bursts, so the rate is smoothed a little.
		var eye = controller.EyeAngles;
		var yaw = DeltaDegrees( _lastEye.yaw, eye.yaw );
		var pitch = eye.pitch - _lastEye.pitch;
		_lastEye = eye;

		_turnRate = MathX.Lerp( _turnRate, MathF.Sqrt( yaw * yaw + pitch * pitch ) / dt, 1f - MathF.Exp( -12f * dt ) );
		if ( _turnRate > SafeTurnRate ) perSecond += (_turnRate - SafeTurnRate) / SafeTurnRate * TurnSlosh;

		// A fuller cup spills sooner, a lid keeps it calmer.
		var scale = 0.4f + cup.Level;
		if ( cup.HasLid ) scale *= LidSlosh;

		Slosh += (perSecond * dt + atOnce) * scale;
		Slosh = Math.Clamp( Slosh - Settle * dt, 0f, 1f );

		if ( Slosh < CarefulAt ) _spilledPast = false;
		if ( cup.IsSpilledOut ) return;

		if ( Slosh >= 1f ) Splash( cup, 1f, true );
		else if ( Slosh >= SpillAt && !_spilledPast ) Splash( cup, SpillShare, false );
	}

	/// <summary>
	/// It went over the rim: <paramref name="share"/> of the drink is lost (less with a lid) and drops fly off.
	/// </summary>
	void Splash( CoffeeCup cup, float share, bool full )
	{
		_spilledPast = true;

		share *= cup.HasLid ? LidSplash : 1f;
		share = MathF.Min( share, 1f - cup.Spilled );
		if ( share <= 0f ) return;

		cup.Spill( share );
		LastSplash = share;
		LastSplashWasFull = full;
		SinceSplash = 0;

		// With a lid on, the top can be reached again and let out a bit more each time; let it settle first.
		if ( full ) Slosh = MathF.Min( Slosh, SpillAt );

		CoffeeDrop.Splash( cup, _player.Controller.Velocity, share, GameObject );
	}

	/// <summary>
	/// A little shake of the cup in hand that grows with the sloshing.
	/// </summary>
	public Rotation Wobble
	{
		get
		{
			if ( !IsActive ) return Rotation.Identity;

			var amount = 10f * Math.Clamp( Slosh, 0f, 1.2f );
			var t = Time.Now;
			return Rotation.From( amount * MathF.Sin( t * 7.3f ), 0f, amount * MathF.Sin( t * 9.1f + 1f ) );
		}
	}

	static float DeltaDegrees( float from, float to )
	{
		var delta = (to - from) % 360f;
		if ( delta > 180f ) delta -= 360f;
		if ( delta < -180f ) delta += 360f;
		return delta;
	}
}
