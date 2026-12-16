/// <summary>
/// The ray under the mouse cursor. <see cref="Mouse.Position"/> doesn't always match the size the
/// camera draws at (in the editor's game view it was about 5% off), so the HUD hands over where the
/// cursor is on its own surface, from 0,0 (top left) to 1,1 (bottom right), and the ray is built from that.
/// </summary>
public static class CursorRay
{
	/// <summary>
	/// Cursor position on the screen from 0 to 1, set every frame by the HUD. Null when there's no HUD.
	/// </summary>
	public static Vector2? Normalized { get; set; }

	/// <summary>
	/// The cursor position from 0 to 1, from the HUD when there is one.
	/// </summary>
	public static Vector2 Position
	{
		get
		{
			if ( Normalized is Vector2 n ) return n;

			var size = Screen.Size;
			if ( size.x <= 0f || size.y <= 0f ) return new Vector2( 0.5f, 0.5f );

			var mouse = Mouse.Position;
			return new Vector2( mouse.x / size.x, mouse.y / size.y );
		}
	}

	public static Ray Get( CameraComponent camera )
	{
		var n = Position;
		return camera.ScreenNormalToRay( new Vector3( n.x, n.y, 0f ) );
	}
}
