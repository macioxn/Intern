/// <summary>
/// A stock of one supply at a station, like the stack of cups or the sugar in the jar.
/// Dispensers and the milk jug use it up. Walking up with a matching crate and pressing E fills it again.
/// </summary>
public sealed class SupplyContainer : Component, Component.IPressable
{
	[Property] public SupplyType Type { get; set; }

	[Property] public int Capacity { get; set; } = 10;

	[Property] public int Amount { get; set; } = 10;

	/// <summary>
	/// Optional box that shrinks downwards as the stock runs out (a cup stack, the sugar in a jar).
	/// </summary>
	[Property] public GameObject FillVisual { get; set; }

	/// <summary>
	/// Optional pieces shown one by one as the stock goes up, the rest hidden (cups in a stack, sugar cubes in a bowl).
	/// Only changes the look; works next to or instead of <see cref="FillVisual"/>.
	/// </summary>
	[Property] public List<GameObject> FillItems { get; set; }

	public bool IsEmpty => Amount <= 0;
	public bool IsFull => Amount >= Capacity;

	Vector3 _visualScale;
	Vector3 _visualPosition;
	bool _visualReady;

	protected override void OnStart()
	{
		if ( FillVisual.IsValid() )
		{
			_visualScale = FillVisual.LocalScale;
			_visualPosition = FillVisual.LocalPosition;
			_visualReady = true;
		}

		UpdateVisual();
	}

	public bool TryTake( int count = 1 )
	{
		if ( Amount < count ) return false;

		Amount -= count;
		UpdateVisual();
		return true;
	}

	public void Refill()
	{
		Amount = Capacity;
		UpdateVisual();
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		return !IsFull && InternPlayer.From( e.Source )?.Carrying == Type;
	}

	bool IPressable.Press( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		if ( player is null || player.Carrying != Type ) return false;

		player.StopCarrying();
		Refill();
		return true;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( $"Refill {SupplyInfo.Name( Type )}", "inventory_2", "" );

	void UpdateVisual()
	{
		UpdateFillItems();

		if ( !_visualReady || !FillVisual.IsValid() ) return;

		var fraction = Capacity > 0 ? Math.Clamp( (float)Amount / Capacity, 0f, 1f ) : 0f;
		FillVisual.Enabled = fraction > 0f;

		// Dev box models are 50 units tall, keep the bottom where it was.
		var fullHeight = 50f * _visualScale.z;
		FillVisual.LocalScale = _visualScale.WithZ( _visualScale.z * fraction );
		FillVisual.LocalPosition = _visualPosition.WithZ( _visualPosition.z - fullHeight * (1f - fraction) * 0.5f );
	}

	void UpdateFillItems()
	{
		if ( FillItems is null || FillItems.Count == 0 ) return;

		var fraction = Capacity > 0 ? Math.Clamp( (float)Amount / Capacity, 0f, 1f ) : 0f;
		var shown = Amount <= 0 ? 0 : Math.Max( 1, (int)MathF.Round( fraction * FillItems.Count ) );

		for ( var i = 0; i < FillItems.Count; i++ )
		{
			if ( FillItems[i].IsValid() ) FillItems[i].Enabled = i < shown;
		}
	}
}
