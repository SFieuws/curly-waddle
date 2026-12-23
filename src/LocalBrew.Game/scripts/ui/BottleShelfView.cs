using Godot;
using System.Collections.Generic;

/// <summary>
/// Wooden shelf: two planks hold up to 12 ready bottles (one batch),
/// a lower plank holds up to 12 conditioning bottles, drawn unlabeled
/// and dimmed until they are ready to sell.
/// New bottles pop in with a staggered cascade; sold or freshly conditioned
/// bottles lift off and fade. Overflow is summarized at the bottom.
/// </summary>
public partial class BottleShelfView : Control
{
    private const int Capacity = 12;             // ready bottles (2 planks x 6)
    private const int PerPlank = 6;
    private const int ConditioningCapacity = 12; // conditioning bottles (bottom plank)
    private const int ConditioningRow = 2;

    private int _stock;
    private int _conditioning;
    private readonly List<float> _appear = new();
    private readonly List<float> _delay = new();
    private readonly List<Ghost> _ghosts = new();
    private readonly List<float> _condAppear = new();
    private readonly List<float> _condDelay = new();
    private readonly List<Ghost> _condGhosts = new();

    private class Ghost
    {
        public int Index;
        public float T;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(420, 360);
        Resized += QueueRedraw;
        for (int i = 0; i < Capacity; i++)
        {
            _appear.Add(1f);
            _delay.Add(0f);
        }
        for (int i = 0; i < ConditioningCapacity; i++)
        {
            _condAppear.Add(1f);
            _condDelay.Add(0f);
        }
    }

    /// <summary>Update ready and conditioning stock; animates the differences automatically.</summary>
    public void SetStock(int ready, int conditioning)
    {
        ready = Mathf.Max(ready, 0);
        conditioning = Mathf.Max(conditioning, 0);

        AnimateDelta(_stock, ready, Capacity, _appear, _delay, _ghosts);
        AnimateDelta(_conditioning, conditioning, ConditioningCapacity, _condAppear, _condDelay, _condGhosts);

        _stock = ready;
        _conditioning = conditioning;
        QueueRedraw();
    }

    private static void AnimateDelta(int oldCount, int newCount, int capacity,
        List<float> appear, List<float> delay, List<Ghost> ghosts)
    {
        int oldVisible = Mathf.Min(oldCount, capacity);
        int newVisible = Mathf.Min(newCount, capacity);

        if (newVisible > oldVisible)
        {
            for (int i = oldVisible; i < newVisible; i++)
            {
                appear[i] = 0f;
                delay[i] = (i - oldVisible) * 0.08f;
            }
        }
        else if (newVisible < oldVisible)
        {
            for (int i = newVisible; i < oldVisible; i++)
                ghosts.Add(new Ghost { Index = i, T = 0f });
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool animating = AdvanceAnimations(Mathf.Min(_stock, Capacity), _appear, _delay, _ghosts, dt);
        animating |= AdvanceAnimations(Mathf.Min(_conditioning, ConditioningCapacity), _condAppear, _condDelay, _condGhosts, dt);

        if (animating)
            QueueRedraw();
    }

    private static bool AdvanceAnimations(int visible, List<float> appear, List<float> delay, List<Ghost> ghosts, float dt)
    {
        bool animating = false;

        for (int i = 0; i < visible; i++)
        {
            if (delay[i] > 0f)
            {
                delay[i] -= dt;
                animating = true;
                continue;
            }
            if (appear[i] < 1f)
            {
                appear[i] = Mathf.Min(1f, appear[i] + dt * 3.5f);
                animating = true;
            }
        }

        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            ghosts[i].T += dt * 3f;
            if (ghosts[i].T >= 1f)
                ghosts.RemoveAt(i);
            animating = true;
        }

        return animating;
    }

    private float RowHeight => Size.Y * 0.27f;
    private float PlankHeight => 18f;
    private float ShelfWidth => Size.X * 0.92f;
    private float ShelfLeft => (Size.X - ShelfWidth) / 2f;

    private float PlankTop(int row) => Size.Y * 0.05f + row * RowHeight + RowHeight - PlankHeight;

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

    private Rect2 ConditioningSlotRect(int index)
    {
        float slotW = ShelfWidth / ConditioningCapacity;
        float bottleW = Mathf.Min(slotW * 0.55f, 30f);
        float bottleH = RowHeight * 0.52f;
        return new Rect2(
            new Vector2(ShelfLeft + index * slotW + (slotW - bottleW) / 2f, PlankTop(ConditioningRow) - bottleH),
            new Vector2(bottleW, bottleH));
    }

    public override void _Draw()
    {
        for (int row = 0; row < 3; row++)
        {
            var plank = PlankRect(row);
            DrawStyleBox(UiFactory.Box(Palette.Wood, Palette.WoodDark, 6, 3), plank);
            DrawRect(new Rect2(plank.Position.X + 20, plank.End.Y, 14, 16), Palette.WoodDark);
            DrawRect(new Rect2(plank.End.X - 34, plank.End.Y, 14, 16), Palette.WoodDark);
        }

        // Ready bottles, with labels.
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
            DrawBottle(scaled, 1f, labeled: true);
        }

        foreach (var ghost in _ghosts)
        {
            var r = SlotRect(ghost.Index);
            r.Position -= new Vector2(0, 60f * ghost.T);
            DrawBottle(r, 1f - ghost.T, labeled: true);
        }

        // Conditioning bottles on the bottom plank: unlabeled and dimmed.
        int condVisible = Mathf.Min(_conditioning, ConditioningCapacity);
        for (int i = 0; i < condVisible; i++)
        {
            float a = EaseOutBack(Mathf.Clamp(_condAppear[i], 0f, 1f));
            if (a <= 0.01f)
                continue;
            var r = ConditioningSlotRect(i);
            var center = r.GetCenter();
            var scaled = new Rect2(center - r.Size * a / 2f, r.Size * a);
            scaled.Position += new Vector2(0, (1f - a) * 20f);
            DrawBottle(scaled, 0.7f, labeled: false);
        }

        foreach (var ghost in _condGhosts)
        {
            var r = ConditioningSlotRect(ghost.Index);
            r.Position -= new Vector2(0, 60f * ghost.T);
            DrawBottle(r, (1f - ghost.T) * 0.7f, labeled: false);
        }

        // Overflow summary.
        if (UiFactory.BodyFont != null)
        {
            var parts = new List<string>();
            if (_stock > Capacity)
                parts.Add($"+{_stock - Capacity} in the cellar");
            if (_conditioning > ConditioningCapacity)
                parts.Add($"+{_conditioning - ConditioningCapacity} conditioning");
            if (parts.Count > 0)
            {
                DrawString(UiFactory.BodyFont, new Vector2(0, Size.Y - 6), string.Join("   ", parts),
                    HorizontalAlignment.Center, Size.X, 20, Palette.TextBrown);
            }
        }
    }

    private void DrawBottle(Rect2 r, float alpha, bool labeled)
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

        // Glass highlight.
        DrawRect(new Rect2(r.Position.X + w * 0.18f, bodyY + 6, w * 0.12f, bodyH - 12), light);

        // Label only once the bottle is conditioned and ready to sell.
        if (labeled)
        {
            var labelRect = new Rect2(r.Position.X + w * 0.12f, bodyY + bodyH * 0.35f, w * 0.76f, bodyH * 0.36f);
            DrawStyleBox(UiFactory.Box(new Color(Palette.Cream, alpha), new Color(0, 0, 0, 0), 4), labelRect);
            DrawCircle(labelRect.GetCenter(), Mathf.Min(labelRect.Size.X, labelRect.Size.Y) * 0.22f,
                new Color(Palette.Amber, alpha));
        }
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }
}
