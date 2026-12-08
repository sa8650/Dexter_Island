using System.Windows;
using System.Windows.Media;

namespace DesktopControlCenter.App.Controls;

/// <summary>
/// Lightweight CPU history graph.
/// </summary>
/// <remarks>
/// Drawn directly with <see cref="DrawingContext"/> from a reusable
/// <see cref="StreamGeometry"/> instead of building hundreds of WPF shapes, so the
/// graph can refresh every couple of seconds without allocation churn.
/// </remarks>
public sealed class SparkLine : FrameworkElement
{
    /// <summary>Identifies the <see cref="Values"/> dependency property.</summary>
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values),
        typeof(IReadOnlyList<double>),
        typeof(SparkLine),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnValuesChanged));

    /// <summary>Identifies the <see cref="Stroke"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke),
        typeof(Brush),
        typeof(SparkLine),
        new FrameworkPropertyMetadata(Brushes.MediumSlateBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill),
        typeof(Brush),
        typeof(SparkLine),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly StreamGeometry _geometry = new();
    private int _count;

    /// <summary>Creates the control.</summary>
    public SparkLine() => SnapsToDevicePixels = true;

    /// <summary>Samples to plot, oldest first, each in the range 0..100.</summary>
    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    /// <summary>Line colour.</summary>
    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Optional area fill. When null the graph is a plain line.</summary>
    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        if (_count < 2 || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        Pen pen = new(Stroke, 1.6)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };

        drawingContext.DrawGeometry(Fill, pen, _geometry);
    }

    private static void OnValuesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SparkLine line)
        {
            line.Rebuild();
        }
    }

    /// <inheritdoc />
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        Rebuild();
    }

    private void Rebuild()
    {
        IReadOnlyList<double>? values = Values;
        _count = values?.Count ?? 0;

        if (_count < 2 || ActualWidth <= 0 || ActualHeight <= 1)
        {
            InvalidateVisual();
            return;
        }

        double width = ActualWidth;
        double height = Math.Max(2, ActualHeight - 2);
        double step = width / (_count - 1);

        using (StreamGeometryContext context = _geometry.Open())
        {
            double firstY = height - (Math.Clamp(values![0], 0, 100) / 100.0 * height) + 1;
            context.BeginFigure(new Point(0, firstY), Fill is not null, Fill is not null);

            for (int i = 1; i < _count; i++)
            {
                double x = i * step;
                double y = height - (Math.Clamp(values[i], 0, 100) / 100.0 * height) + 1;
                context.LineTo(new Point(x, y), true, false);
            }

            if (Fill is not null)
            {
                context.LineTo(new Point(width, ActualHeight), false, false);
                context.LineTo(new Point(0, ActualHeight), false, false);
            }
        }

        InvalidateVisual();
    }
}
