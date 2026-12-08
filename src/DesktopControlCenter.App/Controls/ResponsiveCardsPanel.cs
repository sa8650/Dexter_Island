using System.Windows;
using System.Windows.Controls;

namespace DesktopControlCenter.App.Controls;

/// <summary>
/// Arranges children into a fixed number of equal-width columns, wrapping into
/// rows and sizing every child to the available width.
/// </summary>
/// <remarks>
/// This exists because neither <see cref="WrapPanel"/> nor <see cref="UniformGrid"/>
/// can do what a dashboard needs: WrapPanel gives children their desired width, so
/// fixed-width cards overflow a narrow panel, and UniformGrid cannot wrap. This
/// panel measures nothing to a fixed width — a card always fills its share of the
/// row, which is what guarantees "no horizontal overflow" at every size.
///
/// <see cref="Columns"/> is expected to be driven by the responsive breakpoint
/// (1 / 2 / 3), so the same markup gives one, two or three columns.
/// </remarks>
public sealed class ResponsiveCardsPanel : Panel
{
    /// <summary>Identifies the <see cref="Columns"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns),
        typeof(int),
        typeof(ResponsiveCardsPanel),
        new FrameworkPropertyMetadata(3, FrameworkPropertyMetadataOptions.AffectsMeasure),
        value => value is int columns && columns >= 1);

    /// <summary>Number of columns; clamped to at least one.</summary>
    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    /// <summary>Identifies the <see cref="Spacing"/> dependency property.</summary>
    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
        nameof(Spacing),
        typeof(double),
        typeof(ResponsiveCardsPanel),
        new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Gap between columns and rows, in device-independent pixels.</summary>
    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        int columns = Math.Max(1, Columns);
        int count = InternalChildren.Count;
        if (count == 0)
        {
            return new Size(0, 0);
        }

        double totalSpacing = Spacing * (columns - 1);
        double available = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        double childWidth = available > 0
            ? Math.Max(0, (available - totalSpacing) / columns)
            : 0;

        double rowHeight = 0;
        double totalHeight = 0;
        int rows = (int)Math.Ceiling(count / (double)columns);

        for (int index = 0; index < count; index++)
        {
            UIElement child = InternalChildren[index];
            child.Measure(new Size(childWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);

            bool endOfRow = (index + 1) % columns == 0 || index == count - 1;
            if (endOfRow)
            {
                totalHeight += rowHeight;
                rowHeight = 0;
            }
        }

        totalHeight += Spacing * Math.Max(0, rows - 1);
        return new Size(available, totalHeight);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        int columns = Math.Max(1, Columns);
        int count = InternalChildren.Count;
        if (count == 0)
        {
            return finalSize;
        }

        double totalSpacing = Spacing * (columns - 1);
        double childWidth = Math.Max(0, (finalSize.Width - totalSpacing) / columns);

        double y = 0;
        int index = 0;

        while (index < count)
        {
            // Measure the row height from the tallest child so every card in a row
            // shares a baseline and the grid stays visually even.
            double rowHeight = 0;
            int rowEnd = Math.Min(index + columns, count);
            for (int i = index; i < rowEnd; i++)
            {
                rowHeight = Math.Max(rowHeight, InternalChildren[i].DesiredSize.Height);
            }

            for (int column = 0; index < rowEnd; column++, index++)
            {
                double x = column * (childWidth + Spacing);
                InternalChildren[index].Arrange(new Rect(x, y, childWidth, rowHeight));
            }

            y += rowHeight + Spacing;
        }

        return finalSize;
    }
}
