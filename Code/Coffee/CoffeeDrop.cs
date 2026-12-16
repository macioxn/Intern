/// <summary>
/// A drop of spilled coffee flying off a cup. It falls (a trace each frame, no physics)
/// and leaves a <see cref="CoffeePuddle"/> where it lands.
/// </summary>
public sealed class CoffeeDrop : Component
{
	public Vector3 Velocity { get; set; }

	/// <summary>
	/// Not hit on the way down, like the player who spilled it.
	/// </summary>
	public GameObject Ignore { get; set; }

	public Color Color { get; set; }

	TimeSince _alive;

	protected override void OnAwake() => _alive = 0;

	protected override void OnUpdate()
	{
		var dt = Time.Delta;
		var from = WorldPosition;

		Velocity += Scene.PhysicsWorld.Gravity * dt;
		var to = from + Velocity * dt;

		var trace = Scene.Trace.Ray( from, to );
		if ( Ignore.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( Ignore );
		var tr = trace.Run();

		if ( tr.Hit )
		{
			if ( tr.Normal.z > 0.5f ) CoffeePuddle.Spawn( Scene, tr.EndPosition, Color );
			GameObject.Destroy();
			return;
		}

		WorldPosition = to;

		if ( _alive > 4f ) GameObject.Destroy();
	}

	/// <summary>
	/// Throw a few drops off the top of the cup, more for a bigger splash. They keep the carrier's speed.
	/// </summary>
	public static void Splash( CoffeeCup cup, Vector3 carrierVelocity, float share, GameObject ignore )
	{
		if ( !cup.IsValid() ) return;

		var scene = cup.Scene;
		var top = cup.WorldPosition + Vector3.Up * (cup.FloorHeight + cup.InnerHeight);
		var count = Math.Clamp( 4 + (int)(share * 30f), 4, 24 );
		var random = Game.Random;

		using ( scene.Push() )
		{
			for ( var i = 0; i < count; i++ )
			{
				var go = CreateBox( "Coffee Drop", new Vector3( 0.01f ), cup.DrinkColor );
				go.WorldPosition = top + new Vector3( random.Float( -1.5f, 1.5f ), random.Float( -1.5f, 1.5f ), 0f );

				var side = Rotation.FromYaw( random.Float( 0f, 360f ) ).Forward;
				var drop = go.Components.Create<CoffeeDrop>();
				drop.Velocity = carrierVelocity * 0.8f + side * random.Float( 15f, 45f ) + Vector3.Up * random.Float( 25f, 70f );
				drop.Ignore = ignore;
				drop.Color = cup.DrinkColor;
			}
		}
	}

	/// <summary>
	/// A tinted dev box, without a collider.
	/// </summary>
	public static GameObject CreateBox( string name, Vector3 scale, Color color )
	{
		var go = new GameObject( true, name );
		go.WorldScale = scale;

		var renderer = go.Components.Create<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.MaterialOverride = Material.Load( "materials/default.vmat" );
		renderer.Tint = color;
		renderer.RenderType = ModelRenderer.ShadowRenderType.Off;

		return go;
	}
}

/// <summary>
/// A small coffee stain where a spilled drop landed. It shrinks away after a while, and only the newest ones stay.
/// </summary>
public sealed class CoffeePuddle : Component
{
	public const int MaxPuddles = 60;

	[Property] public float Lifetime { get; set; } = 45f;

	public TimeSince Age { get; private set; }

	Vector3 _scale;

	protected override void OnAwake() => Age = 0;

	protected override void OnStart() => _scale = LocalScale;

	protected override void OnUpdate()
	{
		var left = Lifetime - Age;

		if ( left <= 0f )
		{
			GameObject.Destroy();
			return;
		}

		if ( left < 3f ) LocalScale = _scale * (left / 3f);
	}

	public static void Spawn( Scene scene, Vector3 point, Color color )
	{
		using ( scene.Push() )
		{
			// Keep the floor from filling up: the oldest go first.
			var puddles = scene.GetAllComponents<CoffeePuddle>().OrderByDescending( x => x.Age.Relative ).ToList();
			for ( var i = 0; i <= puddles.Count - MaxPuddles; i++ ) puddles[i].GameObject.Destroy();

			var random = Game.Random;
			var size = random.Float( 1.4f, 2.8f ) / 50f;

			var go = CoffeeDrop.CreateBox( "Coffee Puddle", new Vector3( size, size * random.Float( 0.7f, 1.3f ), 0.0015f ), color.Darken( 0.25f ) );
			go.WorldPosition = point + Vector3.Up * random.Float( 0.04f, 0.08f );
			go.WorldRotation = Rotation.FromYaw( random.Float( 0f, 360f ) );
			go.Components.Create<CoffeePuddle>();
		}
	}
}
