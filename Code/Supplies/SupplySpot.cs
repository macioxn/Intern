/// <summary>
/// One place for a crate on the small supply rack by the intern's desk (coffee, milk, sugar, cups, lids, paper).
/// E takes the crate into our hands, E (or G) with a crate in hand puts it here. The child "Crate" shows what stands here:
/// its "Box" takes the supply's colour and its "Label" the supply's name. A trigger box over the spot is what the crosshair finds.
/// </summary>
public sealed class SupplySpot : Component, Component.IPressable
{
	/// <summary>
	/// A crate stands here.
	/// </summary>
	[Property] public bool HasCrate { get; set; }

	/// <summary>
	/// What's in the crate standing here.
	/// </summary>
	[Property] public SupplyType Type { get; set; }

	protected override void OnStart() => UpdateLook();

	/// <summary>
	/// Show the crate (or nothing) the way <see cref="HasCrate"/> and <see cref="Type"/> say.
	/// </summary>
	public void UpdateLook()
	{
		var crate = GameObject.Children.FirstOrDefault( x => x.Name == "Crate" );
		if ( crate is null ) return;

		crate.Enabled = HasCrate;
		if ( !HasCrate ) return;

		foreach ( var renderer in crate.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( renderer.GameObject.Name == "Box" ) renderer.Tint = SupplyInfo.CrateColor( Type );
		}

		foreach ( var text in crate.Components.GetAll<TextRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			text.Text = SupplyInfo.Name( Type );
			text.Color = SupplyInfo.LabelColor( Type );
		}
	}

	bool IPressable.CanPress( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		if ( player is null || player.ActiveStation is not null ) return false;

		return HasCrate ? !player.HandsFull : player.Carrying is not null;
	}

	bool IPressable.Press( IPressable.Event e )
	{
		var player = InternPlayer.From( e.Source );
		return HasCrate ? TakeCrate( player ) : PutCrate( player );
	}

	/// <summary>
	/// The crate standing here into <paramref name="player"/>'s hands.
	/// </summary>
	public bool TakeCrate( InternPlayer player )
	{
		if ( !HasCrate || player is null || player.HandsFull ) return false;

		player.StartCarrying( Type );
		HasCrate = false;
		UpdateLook();
		return true;
	}

	/// <summary>
	/// The crate in <paramref name="player"/>'s hands onto this empty spot.
	/// </summary>
	public bool PutCrate( InternPlayer player )
	{
		if ( HasCrate || player?.Carrying is not SupplyType type ) return false;

		player.StopCarrying();
		Type = type;
		HasCrate = true;
		UpdateLook();
		return true;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( HasCrate ) return new IPressable.Tooltip( $"Take {SupplyInfo.Name( Type )}", "inventory_2", "" );

		var carrying = InternPlayer.From( e.Source )?.Carrying;
		return new IPressable.Tooltip( carrying is SupplyType type ? $"Put {SupplyInfo.Name( type )} Here" : "Put Crate Here", "inventory_2", "" );
	}

	protected override void DrawGizmos()
	{
		Gizmo.Draw.Color = (HasCrate ? SupplyInfo.CrateColor( Type ) : Color.White).WithAlpha( 0.6f );
		Gizmo.Draw.LineBBox( BBox.FromPositionAndSize( Vector3.Up * 4.5f, new Vector3( 12f, 12f, 9f ) ) );
	}
}
