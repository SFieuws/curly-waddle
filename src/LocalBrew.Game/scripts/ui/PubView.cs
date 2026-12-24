using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// The friend's pub interior, drawn entirely in code after the LB-056 mockup
/// ("Local Brew - Friend's Pub Screen Mockup"): a night window, the friend
/// behind the bar with a name tag, patrons at the bar and at a table, a
/// hanging "Today at the pub" sign, and one physical carton on the counter
/// as the sale interaction.
///
/// This is deliberately NOT a storage view: bottle stock never appears here
/// as an inventory grid. The carton glows (dashed gold pulse + "next click"
/// tooltip) only while a sale is possible; clicking it raises CartonClicked.
/// Stock context lives in the hint strip below the scene (GameController).
/// </summary>
public partial class PubView : Control
{
    /// <summary>Raised when the player clicks the glowing carton.</summary>
    public event Action CartonClicked;

    private string _recipeName = "";
    private int _cartonSize = 6;
    private bool _canSell;
    private int _salesLeft;

    private float _time;
    private readonly List<float> _ghosts = new();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(0, 260);
        Resized += QueueRedraw;
    }

    /// <summary>Update the sale-relevant state; redraws only when something changed.</summary>
    public void SetState(string recipeName, int cartonSize, bool canSell, int salesLeft)
    {
        if (_recipeName == recipeName && _cartonSize == cartonSize &&
            _canSell == canSell && _salesLeft == salesLeft)
            return;

        _recipeName = recipeName;
        _cartonSize = cartonSize;
        _canSell = canSell;
        _salesLeft = salesLeft;
        if (!canSell)
            MouseDefaultCursorShape = CursorShape.Arrow;
        QueueRedraw();
    }

    /// <summary>Play the sold-carton lift-off ghost (call after a successful sale).</summary>
    public void PlaySaleAnimation() => _ghosts.Add(0f);

    /// <summary>Global position of the carton center, for anchoring floating text.</summary>
    public Vector2 CartonGlobalCenter => GetGlobalTransform() * CartonRect.GetCenter();

    // --- Layout (fractions of Size, tuned to the mockup's ~2.3:1 panel) ---

    private float W => Size.X;
    private float H => Size.Y;

    private Rect2 CartonRect => new(0.528f * W, 0.430f * H, 0.058f * W, 0.120f * H);
    private Rect2 CounterTopRect => new(0.200f * W, 0.550f * H, 0.430f * W, 0.045f * H);
    private float FloorY => 0.700f * H;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool animating = false;

        if (_canSell)
        {
            _time += dt; // glow pulse
            animating = true;
        }

        for (int i = _ghosts.Count - 1; i >= 0; i--)
        {
            _ghosts[i] += dt * 1.8f;
            if (_ghosts[i] >= 1f)
                _ghosts.RemoveAt(i);
            animating = true;
        }

        if (animating)
            QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb:
                if (_canSell && CartonRect.Grow(10f).HasPoint(mb.Position))
                {
                    CartonClicked?.Invoke();
                    AcceptEvent();
                }
                break;
            case InputEventMouseMotion mm:
                MouseDefaultCursorShape = _canSell && CartonRect.Grow(10f).HasPoint(mm.Position)
                    ? CursorShape.PointingHand
                    : CursorShape.Arrow;
                break;
        }
    }

    // --- Drawing ---

    public override void _Draw()
    {
        // Panel + wall + wooden floor.
        DrawStyleBox(UiFactory.Box(Palette.Cream, Palette.PanelBorder, 18, 3), new Rect2(Vector2.Zero, Size));
        DrawRect(new Rect2(0, FloorY, W, H - FloorY), Palette.Floor);
        for (float y = FloorY + 0.06f * H; y < H; y += 0.06f * H)
            DrawLine(new Vector2(0, y), new Vector2(W, y), Palette.FloorDark, 2f);
        DrawRect(new Rect2(0, FloorY - 0.015f * H, W, 0.015f * H), Palette.Baseboard);

        DrawRug();
        DrawWindow();
        DrawPicture(new Rect2(0.775f * W, 0.140f * H, 0.075f * W, 0.180f * H), landscape: true);
        DrawPicture(new Rect2(0.885f * W, 0.140f * H, 0.075f * W, 0.180f * H), landscape: false);
        DrawHangingSign();
        DrawSalesBadge();
        DrawPlant(new Vector2(0.085f * W, FloorY + 0.01f * H), 0.13f * H);
        DrawPlant(new Vector2(0.950f * W, FloorY + 0.01f * H), 0.13f * H);

        // Friend behind the bar (counter drawn after, hiding the lower body).
        DrawPerson(new Vector2(0.475f * W, 0.860f * H), 0.600f * H, Palette.ShirtBlue,
            armTarget: CartonRect.Position + new Vector2(-0.01f * W, CartonRect.Size.Y * 0.5f),
            nameTag: "FRIEND");

        DrawCounter();
        DrawCarton(CartonRect, 1f);
        foreach (float t in _ghosts)
        {
            var ghost = CartonRect;
            ghost.Position -= new Vector2(0, 60f * t);
            DrawCarton(ghost, 1f - t);
        }

        // Patron on a stool at the left end of the bar, mug raised.
        const float stoolPatronHeight = 0.340f;
        var stoolFeet = new Vector2(0.150f * W, 0.840f * H);
        float stoolHipY = stoolFeet.Y - stoolPatronHeight * H * 0.55f;
        DrawStool(stoolFeet, stoolHipY);
        var mugHand = new Vector2(0.195f * W, 0.500f * H);
        DrawPerson(stoolFeet, stoolPatronHeight * H, Palette.ShirtOrange,
            armTarget: mugHand, sitting: true);
        DrawMug(new Rect2(mugHand + new Vector2(-0.008f * W, -0.055f * H), new Vector2(0.020f * W, 0.055f * H)));

        // Standing patron pointing at the carton.
        DrawPerson(new Vector2(0.650f * W, 0.860f * H), 0.400f * H, Palette.ShirtGreen,
            armTarget: CartonRect.End + new Vector2(0.015f * W, -CartonRect.Size.Y * 0.5f));

        // Patrons seated at the table (table drawn after, hiding their laps), then mugs.
        DrawPerson(new Vector2(0.760f * W, 0.880f * H), 0.380f * H, Palette.ShirtPurple, sitting: true, drawLegs: false);
        DrawPerson(new Vector2(0.880f * W, 0.880f * H), 0.380f * H, Palette.ShirtBlue, sitting: true, drawLegs: false);
        DrawTable();
        DrawMug(new Rect2(0.800f * W, 0.630f * H, 0.022f * W, 0.055f * H));
        DrawMug(new Rect2(0.855f * W, 0.630f * H, 0.022f * W, 0.055f * H));

        // Sale affordance on top of everything: glow + tooltip.
        if (_canSell)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(_time * 4f);
            DrawDashedRect(CartonRect.Grow(8f + 4f * pulse),
                new Color(Palette.Gold, 0.45f + 0.55f * pulse), 3f, 10f, 6f);
            DrawTooltip();
        }
    }

    private void DrawWindow()
    {
        var frame = new Rect2(0.030f * W, 0.100f * H, 0.170f * W, 0.360f * H);
        DrawStyleBox(UiFactory.Box(Palette.Wood, Palette.WoodDark, 8, 3), frame);
        var inner = frame.Grow(-frame.Size.X * 0.07f);
        DrawRect(inner, Palette.NightSky);

        DrawCircle(inner.Position + new Vector2(inner.Size.X * 0.72f, inner.Size.Y * 0.26f),
            inner.Size.Y * 0.09f, Palette.MoonLight);
        foreach (var (sx, sy) in new[] { (0.18f, 0.18f), (0.38f, 0.34f), (0.52f, 0.14f), (0.88f, 0.50f), (0.25f, 0.52f) })
            DrawCircle(inner.Position + new Vector2(inner.Size.X * sx, inner.Size.Y * sy), 1.8f, Palette.MoonLight);

        DrawHill(inner.Position.X + inner.Size.X * 0.28f, inner.End.Y, inner.Size.X * 0.26f, inner.Size.Y * 0.20f, Palette.HillGreenDark);
        DrawHill(inner.Position.X + inner.Size.X * 0.68f, inner.End.Y, inner.Size.X * 0.30f, inner.Size.Y * 0.26f, Palette.HillGreen);

        DrawRect(new Rect2(inner.GetCenter().X - 2, inner.Position.Y, 4, inner.Size.Y), Palette.Wood);
        DrawRect(new Rect2(inner.Position.X, inner.GetCenter().Y - 2, inner.Size.X, 4), Palette.Wood);
    }

    private void DrawPicture(Rect2 frame, bool landscape)
    {
        DrawStyleBox(UiFactory.Box(Palette.Wood, Palette.WoodDark, 6, 3), frame);
        var inner = frame.Grow(-frame.Size.X * 0.10f);
        DrawRect(inner, Palette.Cream);
        if (landscape)
        {
            DrawCircle(inner.Position + new Vector2(inner.Size.X * 0.70f, inner.Size.Y * 0.30f),
                inner.Size.Y * 0.10f, Palette.Gold);
            DrawHill(inner.Position.X + inner.Size.X * 0.35f, inner.End.Y, inner.Size.X * 0.40f, inner.Size.Y * 0.30f, Palette.HillGreen);
            DrawHill(inner.Position.X + inner.Size.X * 0.80f, inner.End.Y, inner.Size.X * 0.35f, inner.Size.Y * 0.22f, Palette.HillGreenDark);
        }
        else
        {
            DrawMug(new Rect2(inner.Position + inner.Size * 0.25f, inner.Size * 0.5f));
        }
    }

    private void DrawHangingSign()
    {
        var board = new Rect2(0.235f * W, 0.080f * H, 0.205f * W, 0.270f * H);
        foreach (float sx in new[] { 0.15f, 0.85f })
        {
            float x = board.Position.X + board.Size.X * sx;
            DrawLine(new Vector2(x, 0), new Vector2(x, board.Position.Y), Palette.WoodDark, 2f);
        }
        DrawStyleBox(UiFactory.Box(Palette.TextBrown, Palette.WoodDark, 10, 3), board);
        DrawCentered("TODAY AT THE PUB", board, board.Position.Y + board.Size.Y * 0.24f, 14, Palette.Gold, title: true);
        DrawCentered(_recipeName, board, board.Position.Y + board.Size.Y * 0.50f, 26, Palette.Cream, title: true);
        DrawCentered($"Cartons of {_cartonSize}", board, board.Position.Y + board.Size.Y * 0.70f, 18, Palette.Gold, title: true);
        DrawCentered("sell, share, enjoy", board, board.Position.Y + board.Size.Y * 0.90f, 14, Palette.Cream);
    }

    private void DrawSalesBadge()
    {
        var badge = new Rect2(0.610f * W, 0.030f * H, 0.190f * W, 0.080f * H);
        DrawStyleBox(UiFactory.Box(Palette.Cream.Lightened(0.4f), Palette.PanelBorder, 20, 2), badge);
        DrawCircle(badge.Position + new Vector2(badge.Size.Y * 0.5f, badge.Size.Y * 0.5f), badge.Size.Y * 0.16f, Palette.Green);
        DrawString(UiFactory.BodyFont,
            badge.Position + new Vector2(badge.Size.Y * 0.9f, badge.Size.Y * 0.68f),
            $"Today • {_salesLeft} sales left", HorizontalAlignment.Left, -1, 16, Palette.TextBrown);
    }

    private void DrawCounter()
    {
        var front = new Rect2(0.205f * W, 0.595f * H, 0.420f * W, 0.245f * H);
        DrawStyleBox(UiFactory.Box(Palette.Wood, Palette.WoodDark, 6, 3), front);
        for (int i = 1; i < 6; i++)
        {
            float x = front.Position.X + front.Size.X * i / 6f;
            DrawLine(new Vector2(x, front.Position.Y + 4), new Vector2(x, front.End.Y - 4), Palette.WoodDark, 2f);
        }
        DrawStyleBox(UiFactory.Box(Palette.Wood.Lightened(0.15f), Palette.WoodDark, 8, 3), CounterTopRect);

        // Beer taps on the counter.
        foreach (float tx in new[] { 0.270f, 0.330f })
        {
            var basePos = new Vector2(tx * W, CounterTopRect.Position.Y);
            DrawRect(new Rect2(basePos - new Vector2(0.004f * W, 0.075f * H), new Vector2(0.008f * W, 0.075f * H)), Palette.GlassEmpty);
            DrawLine(basePos - new Vector2(0, 0.075f * H), basePos - new Vector2(0, 0.125f * H), Palette.BottleCap, 6f);
            DrawCircle(basePos - new Vector2(0, 0.130f * H), 0.008f * H, Palette.BottleCap);
        }
        DrawString(UiFactory.BodyFont, new Vector2(0.255f * W, 0.680f * H), "BLOND",
            HorizontalAlignment.Left, -1, 14, Palette.Cream);
    }

    private void DrawCarton(Rect2 r, float alpha)
    {
        var box = new Color(Palette.Cardboard, alpha);
        var dark = new Color(Palette.CardboardDark, alpha);
        DrawStyleBox(UiFactory.Box(box, dark, 4, 2), r);
        DrawRect(new Rect2(r.Position, new Vector2(r.Size.X, r.Size.Y * 0.18f)), dark);
        DrawLine(new Vector2(r.GetCenter().X, r.Position.Y),
            new Vector2(r.GetCenter().X, r.Position.Y + r.Size.Y * 0.18f), box, 2f);

        var label = new Rect2(r.Position + new Vector2(r.Size.X * 0.12f, r.Size.Y * 0.30f),
            new Vector2(r.Size.X * 0.76f, r.Size.Y * 0.58f));
        DrawStyleBox(UiFactory.Box(new Color(Palette.Cream, alpha), new Color(0, 0, 0, 0), 3), label);
        DrawCentered($"{_cartonSize}", label, label.Position.Y + label.Size.Y * 0.60f, 20,
            new Color(Palette.TextBrown, alpha), title: true);
        DrawCentered("BOTTLES", label, label.Position.Y + label.Size.Y * 0.97f, 8,
            new Color(Palette.TextBrown, alpha), title: true);
    }

    private void DrawTooltip()
    {
        var tip = new Rect2(0.585f * W, 0.150f * H, 0.175f * W, 0.240f * H);
        var cartonTop = CartonRect.Position + new Vector2(CartonRect.Size.X * 0.5f, 0);
        DrawColoredPolygon(new[]
        {
            new Vector2(tip.Position.X + tip.Size.X * 0.15f, tip.End.Y - 2),
            new Vector2(tip.Position.X + tip.Size.X * 0.32f, tip.End.Y - 2),
            cartonTop + new Vector2(0, -8f)
        }, Palette.TextBrown);
        DrawStyleBox(UiFactory.Box(Palette.TextBrown, Palette.Gold, 10, 2), tip);
        DrawCentered("NEXT CLICK", tip, tip.Position.Y + tip.Size.Y * 0.26f, 13, Palette.Gold, title: true);
        DrawCentered($"Sell carton ({_cartonSize})", tip, tip.Position.Y + tip.Size.Y * 0.55f, 20, Palette.Cream, title: true);
        DrawCentered(_recipeName, tip, tip.Position.Y + tip.Size.Y * 0.75f, 15, Palette.Gold);
        DrawCentered("+ money + reputation", tip, tip.Position.Y + tip.Size.Y * 0.93f, 13, Palette.Cream);
    }

    private void DrawTable()
    {
        var top = new Rect2(0.700f * W, 0.680f * H, 0.230f * W, 0.040f * H);
        foreach (float lx in new[] { 0.72f, 0.90f })
            DrawLine(new Vector2(lx * W, top.End.Y), new Vector2(lx * W, 0.860f * H), Palette.WoodDark, 6f);
        DrawStyleBox(UiFactory.Box(Palette.Wood.Lightened(0.15f), Palette.WoodDark, 8, 3), top);
    }

    private void DrawRug() =>
        DrawEllipse(new Vector2(0.800f * W, 0.880f * H), 0.150f * W, 0.050f * H, Palette.FloorDark);

    private void DrawStool(Vector2 feet, float seatY)
    {
        foreach (float side in new[] { -1f, 1f })
            DrawLine(feet + new Vector2(side * 0.015f * W, 0), new Vector2(feet.X + side * 0.015f * W, seatY), Palette.WoodDark, 5f);
        DrawStyleBox(UiFactory.Box(Palette.Wood.Lightened(0.15f), Palette.WoodDark, 8, 2),
            new Rect2(new Vector2(feet.X - 0.030f * W, seatY - 0.022f * H), new Vector2(0.060f * W, 0.022f * H)));
    }

    private void DrawPlant(Vector2 baseCenter, float height)
    {
        var pot = new Rect2(baseCenter - new Vector2(height * 0.22f, height * 0.30f), new Vector2(height * 0.44f, height * 0.30f));
        DrawStyleBox(UiFactory.Box(Palette.BottleCap, Palette.BottleCap.Darkened(0.2f), 4, 2), pot);
        foreach (var (dx, dy, r) in new[] { (-0.18f, -0.55f, 0.16f), (0.18f, -0.55f, 0.16f), (0f, -0.75f, 0.18f), (-0.10f, -0.85f, 0.12f), (0.10f, -0.85f, 0.12f) })
            DrawEllipse(baseCenter + new Vector2(height * dx, height * dy), height * r, height * r * 1.4f, Palette.Green);
    }

    /// <summary>Simple flat character: head with hair cap, rounded shirt body, legs, optional arm.</summary>
    private void DrawPerson(Vector2 feet, float height, Color shirt, Vector2? armTarget = null,
        string nameTag = null, bool sitting = false, bool drawLegs = true)
    {
        float headR = height * 0.11f;
        var headCenter = feet + new Vector2(0, -height + headR);
        float hipY = feet.Y - height * (sitting ? 0.55f : 0.30f);
        var bodyRect = new Rect2(
            new Vector2(feet.X - height * 0.11f, headCenter.Y + headR * 1.05f),
            new Vector2(height * 0.22f, hipY - (headCenter.Y + headR * 1.05f)));

        // Legs (behind the body).
        if (drawLegs && sitting)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                var hip = new Vector2(feet.X + side * height * 0.05f, hipY);
                var knee = hip + new Vector2(height * 0.14f, 0);
                DrawLine(hip, knee, Palette.GlassEmpty, height * 0.055f);
                DrawLine(knee, new Vector2(knee.X, feet.Y), Palette.GlassEmpty, height * 0.055f);
            }
        }
        else if (drawLegs)
        {
            foreach (float side in new[] { -1f, 1f })
                DrawLine(new Vector2(feet.X + side * height * 0.05f, hipY),
                    new Vector2(feet.X + side * height * 0.05f, feet.Y), Palette.GlassEmpty, height * 0.055f);
        }

        DrawStyleBox(UiFactory.Box(shirt, shirt.Darkened(0.15f), (int)(height * 0.06f), 0), bodyRect);

        // Arm reaching toward a target (hand circle at the end).
        if (armTarget is { } target)
        {
            var shoulder = new Vector2(bodyRect.GetCenter().X, bodyRect.Position.Y + bodyRect.Size.Y * 0.15f);
            DrawLine(shoulder, target, shirt, height * 0.05f);
            DrawCircle(target, height * 0.035f, Palette.Skin);
        }

        // Head: hair cap behind, face circle in front.
        DrawCircle(headCenter + new Vector2(0, -headR * 0.22f), headR * 1.02f, Palette.WoodDark);
        DrawCircle(headCenter + new Vector2(0, headR * 0.12f), headR * 0.92f, Palette.Skin);

        if (nameTag != null)
        {
            var tag = new Rect2(
                new Vector2(bodyRect.GetCenter().X - height * 0.08f, bodyRect.Position.Y + bodyRect.Size.Y * 0.18f),
                new Vector2(height * 0.16f, height * 0.05f));
            DrawStyleBox(UiFactory.Box(Palette.Cream, Palette.PanelBorder, 2, 1), tag);
            DrawCentered(nameTag, tag, tag.Position.Y + tag.Size.Y * 0.88f, 8, Palette.TextBrown, title: true);
        }
    }

    private void DrawMug(Rect2 rect)
    {
        float w = rect.Size.X;
        float h = rect.Size.Y;
        DrawArc(rect.Position + new Vector2(w * 0.85f, h * 0.55f), h * 0.20f,
            -Mathf.Pi / 2f, Mathf.Pi / 2f, 10, Palette.Cream, Mathf.Max(2f, w * 0.14f));
        DrawStyleBox(UiFactory.Box(Palette.Beer, Palette.WoodDark, 3, 1),
            new Rect2(rect.Position + new Vector2(0, h * 0.20f), new Vector2(w * 0.85f, h * 0.80f)));
        DrawCircle(rect.Position + new Vector2(w * 0.42f, h * 0.18f), w * 0.40f, Palette.Foam);
    }

    // --- Small drawing helpers ---

    private void DrawCentered(string text, Rect2 rect, float baselineY, int size, Color color, bool title = false)
    {
        var font = title ? UiFactory.TitleFont : UiFactory.BodyFont;
        if (font == null)
            return;
        DrawString(font, new Vector2(rect.Position.X, baselineY), text,
            HorizontalAlignment.Center, rect.Size.X, size, color);
    }

    private void DrawEllipse(Vector2 center, float rx, float ry, Color color)
    {
        var points = new Vector2[28];
        for (int i = 0; i < points.Length; i++)
        {
            float a = (float)(i * 2.0 * Math.PI / points.Length);
            points[i] = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        DrawColoredPolygon(points, color);
    }

    /// <summary>Filled half-ellipse sitting on a baseline (hills inside windows/pictures).</summary>
    private void DrawHill(float cx, float baselineY, float rx, float ry, Color color)
    {
        var points = new List<Vector2>();
        for (int i = 0; i <= 24; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / 24f;
            points.Add(new Vector2(cx + Mathf.Cos(a) * rx, baselineY + Mathf.Sin(a) * ry));
        }
        DrawColoredPolygon(points.ToArray(), color);
    }

    private void DrawDashedRect(Rect2 rect, Color color, float width, float dash, float gap)
    {
        for (float x = rect.Position.X; x < rect.End.X; x += dash + gap)
        {
            float x2 = Mathf.Min(x + dash, rect.End.X);
            DrawLine(new Vector2(x, rect.Position.Y), new Vector2(x2, rect.Position.Y), color, width);
            DrawLine(new Vector2(x, rect.End.Y), new Vector2(x2, rect.End.Y), color, width);
        }
        for (float y = rect.Position.Y; y < rect.End.Y; y += dash + gap)
        {
            float y2 = Mathf.Min(y + dash, rect.End.Y);
            DrawLine(new Vector2(rect.Position.X, y), new Vector2(rect.Position.X, y2), color, width);
            DrawLine(new Vector2(rect.End.X, y), new Vector2(rect.End.X, y2), color, width);
        }
    }
}
