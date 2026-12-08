using Godot;
using System.Collections.Generic;

// The button half of a hint: a pill naming the binding, wide enough for a key name like "Escape",
// with the PlayStation face shapes and d-pad arrows drawn rather than typed, as PromptBadge does. A
// hold is marked by a square outline around it, filling clockwise as the hold runs.
public partial class HintChip : PanelContainer
{
    public const float Height = 36f;

    private const int FontSize = 18;
    private const float TextPadding = 12f;
    private const float OutlineWidth = 3f;
    private const float OutlineGap = 3f;

    private static readonly Color _backgroundColor = new Color(0f, 0f, 0f, 0.85f);
    private static readonly Color _outlineEmpty = new Color(1f, 1f, 1f, 0.35f);
    private static readonly Color _outlineFilled = new Color(1f, 0.85f, 0.4f);

    private string _holdAction;
    private float _shownProgress = -1f;

    public static HintChip Create(Hint hint)
    {
        ButtonGlyph.Shape shape = InputPromptHelper.GetGlyph(hint.Action);
        bool drawn = shape != ButtonGlyph.Shape.None;

        HintChip chip = new HintChip
        {
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(Height, Height)
        };
        chip._holdAction = hint.Hold ? hint.Action : null;

        StyleBoxFlat style = HudCircle.BuildCircularStyle(_backgroundColor);
        style.ContentMarginLeft = drawn ? 0f : TextPadding;
        style.ContentMarginRight = drawn ? 0f : TextPadding;
        chip.AddThemeStyleboxOverride("panel", style);

        if (drawn)
        {
            chip.AddChild(new ButtonGlyph
            {
                Current = shape,
                MouseFilter = MouseFilterEnum.Ignore,
                CustomMinimumSize = new Vector2(Height, Height)
            });
            return chip;
        }

        Label label = new Label
        {
            Text = TextFor(hint),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", FontSize);
        label.AddThemeColorOverride("font_color", Colors.White);
        chip.AddChild(label);
        return chip;
    }

    private static string TextFor(Hint hint)
    {
        string binding = InputPromptHelper.GetPrompt(hint.Action);
        return InputDevice.UsingController || hint.MouseText == null ? binding : hint.MouseText.Replace("{0}", binding);
    }

    public override void _Process(double delta)
    {
        if (_holdAction == null)
        {
            return;
        }

        float progress = HoldProgress.Of(_holdAction);

        if (progress != _shownProgress)
        {
            _shownProgress = progress;
            QueueRedraw();
        }
    }

    // Just outside the chip, so the pill itself stays as every other chip draws it.
    public override void _Draw()
    {
        if (_holdAction == null)
        {
            return;
        }

        Vector2[] perimeter = PerimeterFromTop(new Rect2(Vector2.Zero, Size).Grow(OutlineGap));
        DrawPolyline(perimeter, _outlineEmpty, OutlineWidth);

        if (_shownProgress > 0f)
        {
            DrawPolyline(Portion(perimeter, _shownProgress), _outlineFilled, OutlineWidth);
        }
    }

    // Clockwise from the middle of the top edge, back to it.
    private static Vector2[] PerimeterFromTop(Rect2 rect)
    {
        Vector2 topMiddle = new Vector2(rect.Position.X + rect.Size.X / 2f, rect.Position.Y);

        return new[]
        {
            topMiddle,
            rect.Position + new Vector2(rect.Size.X, 0f),
            rect.End,
            rect.Position + new Vector2(0f, rect.Size.Y),
            rect.Position,
            topMiddle
        };
    }

    // The first fraction of a polyline's length, as its own polyline.
    private static Vector2[] Portion(Vector2[] line, float fraction)
    {
        float total = 0f;

        for (int i = 1; i < line.Length; i++)
        {
            total += line[i - 1].DistanceTo(line[i]);
        }

        float remaining = total * fraction;
        List<Vector2> portion = new() { line[0] };

        for (int i = 1; i < line.Length && remaining > 0f; i++)
        {
            float length = line[i - 1].DistanceTo(line[i]);

            if (remaining >= length)
            {
                portion.Add(line[i]);
                remaining -= length;
            }
            else
            {
                portion.Add(line[i - 1].Lerp(line[i], remaining / length));
                remaining = 0f;
            }
        }

        return portion.ToArray();
    }
}
