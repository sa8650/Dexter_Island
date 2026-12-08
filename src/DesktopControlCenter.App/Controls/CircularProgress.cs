using System.Windows;
using System.Windows.Media;

namespace DesktopControlCenter.App.Controls;

/// <summary>
/// Circular progress ring used by the Pomodoro timer and the metric dials.
/// </summary>
public sealed class CircularProgress : FrameworkElement
{
    /// <summary>Identifies the <see cref="Progress"/> dependency property.</summary>
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress),
        typeof(double),
        typeof(CircularProgress),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Thickness"/> dependency property.</summary>
    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness),
        typeof(double),
        typeof(CircularProgress),
        new FrameworkPropertyMetadata(6.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Track"/> dependency property.</summary>
    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track),
        typeof(Brush),
        typeof(CircularProgress),
        new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Indicator"/> dependency property.</summary>
    public static readonly DependencyProperty IndicatorProperty = DependencyProperty.Register(
        nameof(Indicator),
        typeof(Brush),
        typeof(CircularProgress),
        new FrameworkPropertyMetadata(Brushes.SlateBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Progress from 0 to 1.</summary>
    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    /// <summary>Ring thickness in device-independent pixels.</summary>
    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// <summary>Colour of the unfilled track.</summary>
    public Brush Track
    {
        get => (Brush)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <summary>Colour of the filled arc.</summary>
    public Brush Indicator
    {
        get => (Brush)GetValue(IndicatorProperty);
        set => SetValue(IndicatorProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0)
        {
            return;
        }

        double thickness = Math.Clamp(Thickness, 1, size / 2);
        double radius = (size / 2) - (thickness / 2);
        Point centre = new(ActualWidth / 2, ActualHeight / 2);

        drawingContext.DrawEllipse(null, new Pen(Track, thickness), centre, radius, radius);

        double progress = Math.Clamp(Progress, 0, 1);
        if (progress <= 0.0001)
        {
            return;
        }

        // Start at 12 o'clock and sweep clockwise.
        Point start = new(centre.X, centre.Y - radius);
        double angle = progress * 360.0;
        Point end = new(
            centre.X + (radius * Math.Sin(angle * Math.PI / 180.0)),
            centre.Y - (radius * Math.Cos(angle * Math.PI / 180.0)));

        StreamGeometry arc = new();
        using (StreamGeometryContext context = arc.Open())
        {
            context.BeginFigure(start, false, false);
            context.ArcTo(
                end,
                new Size(radius, radius),
                0,
                angle > 180,
                SweepDirection.Clockwise,
                true,
                false);
        }

        Pen pen = new(Indicator, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };

        drawingContext.DrawGeometry(null, pen, arc);
    }
}
