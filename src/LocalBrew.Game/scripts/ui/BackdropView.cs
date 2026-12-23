using Godot;

/// <summary>
/// Warm plaster wall with a soft vertical gradient, a wooden floor and a baseboard.
/// </summary>
public partial class BackdropView : Control
{
    private const float FloorHeight = 110f;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        float wallHeight = Size.Y - FloorHeight;

        // Wall: vertical gradient in horizontal strips.
        const int strips = 64;
        for (int i = 0; i < strips; i++)
        {
            float t = i / (float)(strips - 1);
            var color = Palette.WallTop.Lerp(Palette.WallBottom, t);
            DrawRect(new Rect2(0, i * wallHeight / strips, Size.X, wallHeight / strips + 1), color);
        }

        // Baseboard.
        DrawRect(new Rect2(0, wallHeight - 14, Size.X, 14), Palette.Baseboard);

        // Floor.
        DrawRect(new Rect2(0, wallHeight, Size.X, FloorHeight), Palette.Floor);
        DrawRect(new Rect2(0, wallHeight, Size.X, 6), Palette.FloorDark);
        for (float x = 85; x < Size.X; x += 170)
            DrawLine(new Vector2(x, wallHeight + 6), new Vector2(x, Size.Y), Palette.FloorDark, 3f);
    }
}
