using Godot;
using System.Collections.Generic;

/// <summary>
/// Copper fermenter with a sight glass: golden beer rises while fermenting,
/// bubbles wobble up and pop at the surface, foam thickens near the end,
/// a pressure gauge tracks progress and steam drifts off the lid.
/// </summary>
public partial class FermenterView : Control
{
    /// <summary>Target fill level, 0-100. The displayed level eases toward it.</summary>
    public float FillPercent { get; set; }
    public bool IsFermenting { get; set; }
    public bool IsReady { get; set; }

    private float _displayFill;
    private float _time;
    private float _bubbleAccum;
    private float _steamAccum;
    private readonly List<Particle> _bubbles = new();
    private readonly List<Particle> _steam = new();

    private class Particle
    {
        public Vector2 Pos;
        public float Radius;
        public float Speed;
        public float WobblePhase;
        public float Life;
        public float MaxLife;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(320, 400);
        Resized += QueueRedraw;
    }

    public void ResetFill()
    {
        FillPercent = 0f;
        _displayFill = 0f;
        _bubbles.Clear();
        _steam.Clear();
        QueueRedraw();
    }

    public void PlayReadyBounce()
    {
        PivotOffset = Size / 2f;
        var tween = CreateTween();
        tween.TweenProperty(this, "scale", new Vector2(1.06f, 1.06f), 0.12f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(this, "scale", Vector2.One, 0.3f)
            .SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        bool animating = false;

        if (!Mathf.IsEqualApprox(_displayFill, FillPercent))
        {
            _displayFill = Mathf.Lerp(_displayFill, FillPercent, Mathf.Min(1f, dt * 6f));
            animating = true;
        }

        var glass = GlassRect();
        float beerTop = glass.End.Y - glass.Size.Y * (_displayFill / 100f);

        // Spawn bubbles at the bottom of the liquid while fermenting.
        if (IsFermenting && _displayFill > 1f)
        {
            _bubbleAccum += dt;
            while (_bubbleAccum > 0.08f)
            {
                _bubbleAccum -= 0.08f;
                _bubbles.Add(new Particle
                {
                    Pos = new Vector2((float)GD.RandRange(glass.Position.X + 8, glass.End.X - 8), glass.End.Y - 6),
                    Radius = (float)GD.RandRange(3, 7),
                    Speed = (float)GD.RandRange(30, 60),
                    WobblePhase = (float)GD.RandRange(0, Mathf.Tau)
                });
            }
            animating = true;
        }

        for (int i = _bubbles.Count - 1; i >= 0; i--)
        {
            var b = _bubbles[i];
            b.Pos.Y -= b.Speed * dt;
            b.Pos.X += Mathf.Sin(_time * 3f + b.WobblePhase) * 12f * dt;
            if (b.Pos.Y <= beerTop + 2f)
                _bubbles.RemoveAt(i);
            else
                animating = true;
        }

        // Steam drifts off the lid while fermenting.
        if (IsFermenting)
        {
            _steamAccum += dt;
            while (_steamAccum > 0.35f)
            {
                _steamAccum -= 0.35f;
                float side = GD.Randf() < 0.5f ? -1f : 1f;
                _steam.Add(new Particle
                {
                    Pos = new Vector2(Size.X / 2f + side * (float)GD.RandRange(45, 75), TankRect().Position.Y - 10),
                    Radius = (float)GD.RandRange(8, 14),
                    Speed = (float)GD.RandRange(15, 25),
                    MaxLife = (float)GD.RandRange(1.2, 2.0),
                    WobblePhase = (float)GD.RandRange(0, Mathf.Tau)
                });
            }
        }

        for (int i = _steam.Count - 1; i >= 0; i--)
        {
            var s = _steam[i];
            s.Life += dt;
            s.Pos.Y -= s.Speed * dt;
            s.Pos.X += Mathf.Sin(_time * 2f + s.WobblePhase) * 10f * dt;
            s.Radius += dt * 6f;
            if (s.Life >= s.MaxLife)
                _steam.RemoveAt(i);
            else
                animating = true;
        }

        if (animating || IsReady)
            QueueRedraw();
    }

    private Rect2 TankRect()
    {
        float w = Mathf.Min(Size.X * 0.62f, 260f);
        float h = Mathf.Min(Size.Y * 0.62f, 300f);
        return new Rect2(new Vector2((Size.X - w) / 2f, Size.Y * 0.16f), new Vector2(w, h));
    }

    private Rect2 GlassRect()
    {
        var tank = TankRect();
        float gw = tank.Size.X * 0.34f;
        float gh = tank.Size.Y * 0.68f;
        return new Rect2(
            new Vector2(tank.Position.X + (tank.Size.X - gw) / 2f, tank.Position.Y + tank.Size.Y * 0.16f),
            new Vector2(gw, gh));
    }

    public override void _Draw()
    {
        var tank = TankRect();
        var glass = GlassRect();

        // Legs.
        DrawRect(new Rect2(tank.Position.X + 24, tank.End.Y - 4, 22, 34), Palette.CopperDark);
        DrawRect(new Rect2(tank.End.X - 46, tank.End.Y - 4, 22, 34), Palette.CopperDark);

        // Tank body and lid.
        DrawStyleBox(UiFactory.Box(Palette.Copper, Palette.CopperDark, 26, 5), tank);
        DrawStyleBox(UiFactory.Box(Palette.CopperLight, Palette.CopperDark, 12, 4),
            new Rect2(tank.Position.X - 8, tank.Position.Y - 18, tank.Size.X + 16, 26));
        DrawRect(new Rect2(tank.Position.X + 14, tank.Position.Y + 20, 10, tank.Size.Y - 60),
            new Color(Palette.CopperLight, 0.55f));

        // Copper hoops wrapped around the tank (the sight glass is drawn over them).
        foreach (float t in new[] { 0.30f, 0.70f })
        {
            float y = tank.Position.Y + tank.Size.Y * t;
            DrawRect(new Rect2(tank.Position.X - 4, y, tank.Size.X + 8, 12), Palette.CopperDark);
            DrawRect(new Rect2(tank.Position.X - 4, y, tank.Size.X + 8, 4), Palette.CopperLight);
        }

        DrawGauge(new Vector2(tank.GetCenter().X, tank.Position.Y - 34));

        // Sight glass: empty background, then beer, then frame and shine.
        DrawStyleBox(UiFactory.Box(Palette.GlassEmpty, Palette.CopperDark, 14, 4), glass);

        float fillH = glass.Size.Y * Mathf.Clamp(_displayFill / 100f, 0f, 1f);
        float beerTopY = glass.End.Y - fillH;
        if (fillH > 2f)
        {
            var beerRect = new Rect2(glass.Position.X + 5, beerTopY + 2, glass.Size.X - 10, fillH - 6);
            DrawRect(beerRect, Palette.Beer);
            DrawRect(new Rect2(beerRect.Position.X, beerRect.Position.Y, beerRect.Size.X, 6), Palette.BeerLight);

            // Foam on top of the liquid, thicker when ready.
            float foamH = IsReady ? 14f : 6f + 6f * (_displayFill / 100f);
            float foamY = Mathf.Max(beerRect.Position.Y - foamH + 2f, glass.Position.Y + 4f);
            DrawRect(new Rect2(beerRect.Position.X, foamY, beerRect.Size.X, beerRect.Position.Y - foamY + 2f), Palette.Foam);
            for (int i = 0; i < 5; i++)
            {
                float fx = beerRect.Position.X + beerRect.Size.X * (i + 0.5f) / 5f;
                DrawCircle(new Vector2(fx, foamY), 5f + 2f * Mathf.Sin(_time * 2f + i), Palette.Foam);
            }
        }

        foreach (var b in _bubbles)
        {
            if (b.Pos.Y < beerTopY + 4f || b.Pos.Y > glass.End.Y - 4f)
                continue;
            DrawCircle(b.Pos, b.Radius, new Color(Palette.BeerLight, 0.9f));
            DrawCircle(b.Pos - new Vector2(b.Radius * 0.3f, b.Radius * 0.3f), b.Radius * 0.35f, new Color(1, 1, 1, 0.8f));
        }

        DrawStyleBox(UiFactory.Box(new Color(0, 0, 0, 0), Palette.CopperDark, 14, 4), glass);
        DrawLine(glass.Position + new Vector2(10, 12), glass.Position + new Vector2(10, glass.Size.Y - 12),
            new Color(1, 1, 1, 0.25f), 4f);

        // Tap attached to the bottom of the tank.
        float tapX = tank.GetCenter().X;
        float tapTop = tank.End.Y - 6;
        DrawRect(new Rect2(tapX - 7, tapTop, 14, 34), Palette.CopperDark);
        DrawRect(new Rect2(tapX - 7, tapTop + 34, 36, 12), Palette.CopperDark);
        DrawCircle(new Vector2(tapX, tapTop + 4), 8f, Palette.Amber);
        DrawCircle(new Vector2(tapX, tapTop + 4), 4f, Palette.CopperDark);

        // A fresh drop drips from the spout when the batch is ready.
        if (IsReady)
        {
            float dripY = tapTop + 54 + 4f * Mathf.Sin(_time * 4f);
            DrawCircle(new Vector2(tapX + 22, dripY), 4f, Palette.Beer);
        }

        // Twinkles when the batch is ready.
        if (IsReady)
        {
            for (int i = 0; i < 3; i++)
            {
                float alpha = 0.45f + 0.45f * Mathf.Sin(_time * 3f + i * 2.1f);
                var pos = new Vector2(
                    tank.Position.X + (i == 1 ? tank.Size.X + 24f : -24f),
                    tank.Position.Y + 30f + i * 70f);
                DrawCircle(pos, 5f, new Color(Palette.Gold, alpha));
                DrawCircle(pos, 2f, new Color(1, 1, 1, alpha));
            }
        }

        foreach (var s in _steam)
        {
            float alpha = 1f - s.Life / s.MaxLife;
            DrawCircle(s.Pos, s.Radius, new Color(1, 1, 1, 0.22f * alpha));
        }
    }

    private void DrawGauge(Vector2 center)
    {
        const float r = 20f;
        DrawCircle(center, r, Palette.Cream);
        DrawArc(center, r, 0, Mathf.Tau, 32, Palette.CopperDark, 3f, true);
        float t = Mathf.Clamp(_displayFill / 100f, 0f, 1f);
        float angle = Mathf.Lerp(-Mathf.Pi * 2f / 3f, Mathf.Pi * 2f / 3f, t) - Mathf.Pi / 2f;
        var tip = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (r - 6f);
        DrawLine(center, tip, Palette.TextBrown, 3f);
        DrawCircle(center, 3.5f, Palette.TextBrown);
    }
}
