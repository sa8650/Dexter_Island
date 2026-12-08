using System.Windows;
using System.Windows.Media;

namespace DesktopControlCenter.App.Controls;

/// <summary>
/// Plots a rolling history of a single 0..1 value as a filled sparkline.
/// </summary>
/// <remarks>
/// The control owns its own history and appends a sample every time
/// <see cref="Value"/> changes. That keeps the graph a pure function of the bound
/// metric: it cannot drift out of step with the number printed next to it, and no
/// view needs code-behind or a timer to feed it.
///
/// Drawing happens in a single <see cref="StreamGeometry"/> so a 90-sample history
/// still costs one visual.
/// </remarks>
public sealed class SparkLine : FrameworkElement
{
    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(SparkLine),
        new FrameworkPropertyMetadata(
            0.0,
            FrameworkPropertyMetadataOptions.AffectsRender,
            OnValueChanged));

    /// <summary>Identifies the <see cref="Stroke"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke),
        typeof(Brush),
        typeof(SparkLine),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="IsFilled"/> dependency property.</summary>
    public static readonly DependencyProperty IsFilledProperty = DependencyProperty.Register(
        nameof(IsFilled),
        typeof(bool),
        typeof(SparkLine),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Capacity"/> dependency property.</summary>
    public static readonly DependencyProperty CapacityProperty = DependencyProperty.Register(
        nameof(Capacity),
        typeof(int),
        typeof(SparkLine),
        new FrameworkPropertyMetadata(
            90,
            FrameworkPropertyMetadataOptions.None,
            null,
            CoerceCapacity));

    private readonly List<double> _samples = new(90);

    /// <summary>Latest value in the 0..1 range; each change appends a sample.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Line colour.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>True to draw a translucent area under the line.</summary>
    public bool IsFilled
    {
        get => (bool)GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }

    /// <summary>How many samples are retained.</summary>
    public int Capacity
    {
        get => (int)GetValue(CapacityProperty);
        set => SetValue(CapacityProperty, value);
    }

    /// <summary>Current history, oldest first. Exposed for tests.</summary>
    public IReadOnlyList<double> Samples => _samples;

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 2 || height <= 2)
        {
            return;
        }

        // Before enough samples exist, a faint baseline reads as "waiting" rather
        // than as a broken or empty control.
        if (_samples.Count < 2)
        {
            drawingContext.DrawLine(
                new Pen(new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)), 1),
                new Point(0, height - 1),
                new Point(width, height - 1));
            return;
        }

        double step = width / (_samples.Count - 1);
        var geometry = new StreamGeometry();

        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(new Point(0, height - (_samples[0] * height)), IsFilled, IsFilled);

            for (int i = 1; i < _samples.Count; i++)
            {
                context.LineTo(
                    new Point(i * step, height - (_samples[i] * height)),
                    isStroked: true,
                    isSmoothJoin: true);
            }

            if (IsFilled)
            {
                context.LineTo(new Point(width, height), isStroked: false, isSmoothJoin: false);
                context.LineTo(new Point(0, height), isStroked: false, isSmoothJoin: false);
            }
        }

        geometry.Freeze();

        if (IsFilled && Stroke is SolidColorBrush solid)
        {
            Color tint = Color.FromArgb(38, solid.Color.R, solid.Color.G, solid.Color.B);
            drawingContext.DrawGeometry(new SolidColorBrush(tint), null, geometry);
        }

        drawingContext.DrawGeometry(null, new Pen(Stroke, 1.5), geometry);
    }

    private static object CoerceCapacity(DependencyObject d, object baseValue) =>
        Coerce(baseValue);

    private static int Coerce(object baseValue) =>
        baseValue is int capacity ? Math.Clamp(capacity, 2, 600) : 90;

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not SparkLine line)
        {
            return;
        }

        double sample = e.NewValue is double value && !double.IsNaN(value)
            ? Math.Clamp(value, 0, 1)
            : 0;

        line._samples.Add(sample);
        while (line._samples.Count > line.Capacity)
        {
            line._samples.RemoveAt(0);
        }
    }
}
