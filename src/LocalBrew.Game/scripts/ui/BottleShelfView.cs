using Godot;
using System.Collections.Generic;

/// <summary>
/// Wooden shelf with two planks holding up to 12 bottles (one batch).
/// New bottles pop in with a staggered cascade; sold bottles lift off and fade.
/// Stock beyond 12 is summarized as "+N in the cellar".
/// </summary>
public partial class BottleShelfView : Control
{
    private const int Capacity = 12;
    private const int PerPlank = 6;

    private int _stock;
    private readonly List<float> _appear = new();
    private readonly List<float> _delay = new();
    private readonly List<Ghost> _ghosts = new();

    private class Ghost
    {
        public int Index;
        public float T;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(420, 320);
        Resized += QueueRedraw;
        for (int i = 0; i < Capacity; i++)
        {
            _appear.Add(1f);
            _delay.Add(0f);
        }
    }

    /// <summary>Update the displayed stock; animates the difference automatically.</summary>
    public void SetStock(int newStock)
    {
        newStock = Mathf.Max(newStock, 0);
        int oldVisible = Mathf.Min(_stock, Capacity);
        int newVisible = Mathf.Min(newStock, Capacity);

        if (newVisible > oldVisible)
        {
            for (int i = oldVisible; i < newVisible; i++)
            {
                _appear[i] = 0f;
                _delay[i] = (i - oldVisible) * 0.08f;
            }
        }
        else if (newVisible < oldVisible)
        {
            for (int i = newVisible; i < oldVisible; i++)
                _ghosts.Add(new Ghost { Index = i, T = 0f });
        }

        _stock = newStock;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool animating = false;
        int visible = Mathf.Min(_stock, Capacity);

        for (int i = 0; i < visible; i++)
        {
            if (_delay[i] > 0f)
            {
                _delay[i] -= dt;
                animating = true;
                continue;
            }
            if (_appear[i] < 1f)
            {
                _appear[i] = Mathf.Min(1f, _appear[i] + dt * 3.5f);
                animating = true;
            }
        }

        for (int i = _ghosts.Count - 1; i >= 0; i--)
        {
            _ghosts[i].T += dt * 3f;
            if (_ghosts[i].T >= 1f)
                _ghosts.RemoveAt(i);
            animating = true;
        }

        if (animating)
            QueueRedraw();
    }

    private float RowHeight => Size.Y * 0.42f;
    private float PlankHeight => 18f;
    private float ShelfWidth => Size.X * 0.92f;
    private float ShelfLeft => (Size.X - ShelfWidth) / 2f;

    private float PlankTop(int row) => Size.Y * 0.06f + row * RowHeight + RowHeight - PlankHeight;

    private Rect2 PlankRect(int row) =>
        new(new Vector2(ShelfLeft - Size.X * 0.02f, PlankTop(row)), new Vector2(ShelfWidth + Size.X * 0.04f, PlankHeight));

    private Rect2 SlotRect(int index)
    {
        int row = index / PerPlank;
        int col = index % PerPlank;
        float slotW = ShelfWidth / PerPlank;
        float bottleW = Mathf.Min(slotW * 0.62f, 52f);
        float bottleH = RowHeight * 0.62f;
        return new Rect2(
            new Vector2(ShelfLeft + col * slotW + (slotW - bottleW) / 2f, PlankTop(row) - bottleH),
            new Vector2(bottleW, bottleH));
    }

    public override void _Draw()
    {
        for (int row = 0; row < 2; row++)
        {
            var plank = PlankRect(row);
            DrawStyleBox(UiFactory.Box(Palette.Wood, Palette.WoodDark, 6, 3), plank);
            DrawRect(new Rect2(plank.Position.X + 20, plank.End.Y, 14, 16), Palette.WoodDark);
            DrawRect(new Rect2(plank.End.X - 34, plank.End.Y, 14, 16), Palette.WoodDark);
        }

        int visible = Mathf.Min(_stock, Capacity);
        for (int i = 0; i < visible; i++)
        {
            float a = EaseOutBack(Mathf.Clamp(_appear[i], 0f, 1f));
            if (a <= 0.01f)
                continue;
            var r = SlotRect(i);
            var center = r.GetCenter();
            var scaled = new Rect2(center - r.Size * a / 2f, r.Size * a);
            scaled.Position += new Vector2(0, (1f - a) * 20f);
            DrawBottle(scaled, 1f);
        }

        foreach (var ghost in _ghosts)
        {
            var r = SlotRect(ghost.Index);
            r.Position -= new Vector2(0, 60f * ghost.T);
            DrawBottle(r, 1f - ghost.T);
        }

        if (_stock > Capacity && UiFactory.BodyFont != null)
        {
            DrawString(UiFactory.BodyFont, new Vector2(0, Size.Y - 6), $"+{_stock - Capacity} in the cellar",
                HorizontalAlignment.Center, Size.X, 20, Palette.TextBrown);
        }
    }

    private void DrawBottle(Rect2 r, float alpha)
    {
        float w = r.Size.X;
        float h = r.Size.Y;
        float neckW = w * 0.38f;
        float neckH = h * 0.26f;
        float capH = h * 0.08f;
        float bodyH = h - neckH - capH;
        float bodyY = r.Position.Y + neckH + capH;

        var glass = new Color(Palette.BottleGlass, alpha);
        var light = new Color(Palette.BottleLight, alpha);
        var cap = new Color(Palette.BottleCap, alpha);
        var outline = new Color(Palette.WoodDark, alpha);

        // Body, neck, cap.
        DrawStyleBox(UiFactory.Box(glass, outline, 8, 2), new Rect2(r.Position.X, bodyY, w, bodyH));
        DrawRect(new Rect2(r.Position.X + (w - neckW) / 2f, r.Position.Y + capH, neckW, neckH), glass);
        DrawRect(new Rect2(r.Position.X + (w - neckW) / 2f - 2, r.Position.Y, neckW + 4, capH), cap);

        // Glass highlight and label.
        DrawRect(new Rect2(r.Position.X + w * 0.18f, bodyY + 6, w * 0.12f, bodyH - 12), light);
        var labelRect = new Rect2(r.Position.X + w * 0.12f, bodyY + bodyH * 0.35f, w * 0.76f, bodyH * 0.36f);
        DrawStyleBox(UiFactory.Box(new Color(Palette.Cream, alpha), new Color(0, 0, 0, 0), 4), labelRect);
        DrawCircle(labelRect.GetCenter(), Mathf.Min(labelRect.Size.X, labelRect.Size.Y) * 0.22f,
            new Color(Palette.Amber, alpha));
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }
}
