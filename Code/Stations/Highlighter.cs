/// <summary>
/// Tints every model under an object while it's highlighted and puts the colours back afterwards.
/// Objects tagged "no_highlight" keep their colour (like the coffee inside a cup).
/// Added on demand with <see cref="Set"/>.
/// </summary>
public sealed class Highlighter : Component
{
	public static readonly Color HighlightColor = new( 1f, 0.8f, 0.3f );

	readonly Dictionary<ModelRenderer, Color> _baseTints = new();

	public bool IsOn { get; private set; }

	public static void Set( GameObject go, bool on )
	{
		if ( !go.IsValid() ) return;

		var highlighter = go.Components.Get<Highlighter>();
		if ( highlighter is null )
		{
			if ( !on ) return;
			highlighter = go.Components.Create<Highlighter>();
		}

		highlighter.SetOn( on );
	}

	void SetOn( bool on )
	{
		if ( on == IsOn ) return;
		IsOn = on;

		if ( on )
		{
			_baseTints.Clear();

			foreach ( var renderer in GameObject.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
			{
				if ( renderer.GameObject.Tags.Has( "no_highlight" ) ) continue;

				_baseTints[renderer] = renderer.Tint;
				renderer.Tint = Color.Lerp( renderer.Tint, HighlightColor, 0.55f );
			}

			return;
		}

		foreach ( var (renderer, tint) in _baseTints )
		{
			if ( renderer.IsValid() ) renderer.Tint = tint;
		}

		_baseTints.Clear();
	}
}
