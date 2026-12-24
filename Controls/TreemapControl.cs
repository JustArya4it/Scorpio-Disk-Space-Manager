using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using ToolTip = System.Windows.Controls.ToolTip;
using ScorpioDiskSpaceManager.Models;
using ScorpioDiskSpaceManager.Services;

namespace ScorpioDiskSpaceManager.Controls;

public class TreemapControl : FrameworkElement
{
    private readonly VisualCollection _visuals;
    private readonly DrawingVisual _drawingVisual;
    private readonly List<TreemapRect> _rects = new();
    private readonly ToolTip _toolTip;
    private TreemapRect? _hovered;

    private sealed class TreemapRect
    {
        public Rect Bounds { get; init; }
        public FileSystemNode Node { get; init; } = null!;
        public Color BaseColor { get; init; }
    }

    public static readonly DependencyProperty RootNodeProperty =
        DependencyProperty.Register(nameof(RootNode), typeof(FileSystemNode), typeof(TreemapControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutPropertyChanged));

    public static readonly DependencyProperty SelectedNodeProperty =
        DependencyProperty.Register(nameof(SelectedNode), typeof(FileSystemNode), typeof(TreemapControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnLayoutPropertyChanged));

    public static readonly DependencyProperty HighlightedExtensionProperty =
        DependencyProperty.Register(nameof(HighlightedExtension), typeof(string), typeof(TreemapControl),
            new FrameworkPropertyMetadata(null, OnLayoutPropertyChanged));

    public static readonly DependencyProperty ShowFreeAndUnknownProperty =
        DependencyProperty.Register(nameof(ShowFreeAndUnknown), typeof(bool), typeof(TreemapControl),
            new FrameworkPropertyMetadata(true, OnLayoutPropertyChanged));

    public static readonly DependencyProperty FreeBytesProperty =
        DependencyProperty.Register(nameof(FreeBytes), typeof(long), typeof(TreemapControl),
            new FrameworkPropertyMetadata(0L, OnLayoutPropertyChanged));

    public static readonly DependencyProperty UnknownBytesProperty =
        DependencyProperty.Register(nameof(UnknownBytes), typeof(long), typeof(TreemapControl),
            new FrameworkPropertyMetadata(0L, OnLayoutPropertyChanged));

    public FileSystemNode? RootNode
    {
        get => (FileSystemNode?)GetValue(RootNodeProperty);
        set => SetValue(RootNodeProperty, value);
    }

    public FileSystemNode? SelectedNode
    {
        get => (FileSystemNode?)GetValue(SelectedNodeProperty);
        set => SetValue(SelectedNodeProperty, value);
    }

    public string? HighlightedExtension
    {
        get => (string?)GetValue(HighlightedExtensionProperty);
        set => SetValue(HighlightedExtensionProperty, value);
    }

    public bool ShowFreeAndUnknown
    {
        get => (bool)GetValue(ShowFreeAndUnknownProperty);
        set => SetValue(ShowFreeAndUnknownProperty, value);
    }

    public long FreeBytes
    {
        get => (long)GetValue(FreeBytesProperty);
        set => SetValue(FreeBytesProperty, value);
    }

    public long UnknownBytes
    {
        get => (long)GetValue(UnknownBytesProperty);
        set => SetValue(UnknownBytesProperty, value);
    }

    public event Action<FileSystemNode>? NodeClicked;
    public event Action<FileSystemNode>? NodeDoubleClicked;

    public TreemapControl()
    {
        _drawingVisual = new DrawingVisual();
        _visuals = new VisualCollection(this) { _drawingVisual };
        _toolTip = new ToolTip();
        ToolTipService.SetInitialShowDelay(this, 120);
        ToolTipService.SetShowDuration(this, 15000);
        ClipToBounds = true;

        SizeChanged += (_, _) => Redraw();
        MouseMove += OnMouseMove;
        MouseLeave += (_, _) =>
        {
            _hovered = null;
            _toolTip.IsOpen = false;
        };
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseRightButtonDown += OnMouseRightButtonDown;
    }

    protected override int VisualChildrenCount => _visuals.Count;
    protected override Visual GetVisualChild(int index) => _visuals[index];

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TreemapControl ctrl)
            ctrl.Redraw();
    }

    public void Redraw()
    {
        _rects.Clear();
        using var dc = _drawingVisual.RenderOpen();

        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 8 || h < 8) return;

        var bgBrush = TryFindResource("TreemapBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(15, 23, 42));
        dc.DrawRectangle(bgBrush, null, new Rect(0, 0, w, h));

        if (RootNode == null) return;

        var items = new List<FileSystemNode>();
        if (RootNode.SizeBytes > 0)
            items.Add(RootNode);

        if (ShowFreeAndUnknown && (FreeBytes > 0 || UnknownBytes > 0))
        {
            if (FreeBytes > 0)
            {
                items.Add(new FileSystemNode
                {
                    Name = "Free Space",
                    FullPath = RootNode.FullPath,
                    Kind = NodeKind.FreeSpace,
                    SizeBytes = FreeBytes
                });
            }
            if (UnknownBytes > 0)
            {
                items.Add(new FileSystemNode
                {
                    Name = "Unknown / Inaccessible Space",
                    FullPath = RootNode.FullPath,
                    Kind = NodeKind.UnknownSpace,
                    SizeBytes = UnknownBytes
                });
            }
        }

        if (items.Count == 0) return;

        var rootRect = new Rect(1, 1, w - 2, h - 2);
        LayoutAndDrawTopLevel(dc, items, rootRect);
    }

    private void LayoutAndDrawTopLevel(DrawingContext dc, List<FileSystemNode> items, Rect bounds)
    {
        var laidOut = Squarify(items, bounds);
        foreach (var (node, rect) in laidOut)
        {
            if (node.Kind == NodeKind.FreeSpace)
            {
                DrawCushionRect(dc, rect, Color.FromRgb(34, 197, 94), node, isSpecial: true);
            }
            else if (node.Kind == NodeKind.UnknownSpace)
            {
                DrawCushionRect(dc, rect, Color.FromRgb(100, 116, 139), node, isSpecial: true);
            }
            else
            {
                DrawNodeRecursive(dc, node, rect, 0);
            }
        }
    }

    private void DrawNodeRecursive(DrawingContext dc, FileSystemNode node, Rect bounds, int depth)
    {
        if (bounds.Width < 2 || bounds.Height < 2 || node.SizeBytes <= 0)
            return;

        if (node.IsDirectory && node.Children.Count > 0 && depth < 6 && bounds.Width > 8 && bounds.Height > 8)
        {
            // Nested border for folder
            var borderPen = new Pen(new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)), 0.7);
            borderPen.Freeze();
            dc.DrawRectangle(null, borderPen, bounds);

            var inner = new Rect(bounds.X + 1.5, bounds.Y + 1.5, bounds.Width - 3, bounds.Height - 3);
            if (inner.Width < 2 || inner.Height < 2) return;

            var validChildren = node.Children.Where(c => c.SizeBytes > 0).ToList();
            if (validChildren.Count == 0) return;

            var laidOut = Squarify(validChildren, inner);
            foreach (var (child, childRect) in laidOut)
            {
                DrawNodeRecursive(dc, child, childRect, depth + 1);
            }
            return;
        }

        // Leaf file (or collapsed small folder)
        var color = node.IsDirectory
            ? Color.FromRgb(71, 85, 105)
            : ExtensionColorPalette.GetColor(node.Extension == "(no ext)" ? "" : node.Extension);

        DrawCushionRect(dc, bounds, color, node, isSpecial: false);
    }

    private void DrawCushionRect(DrawingContext dc, Rect rect, Color baseColor, FileSystemNode node, bool isSpecial)
    {
        bool dim = !string.IsNullOrEmpty(HighlightedExtension) &&
                   !isSpecial &&
                   !string.Equals(node.Extension, HighlightedExtension, StringComparison.OrdinalIgnoreCase);

        if (dim)
        {
            baseColor = Color.FromRgb(
                (byte)(baseColor.R * 0.25 + 30),
                (byte)(baseColor.G * 0.25 + 30),
                (byte)(baseColor.B * 0.25 + 35));
        }

        var light = Color.FromRgb(
            (byte)Math.Min(255, baseColor.R + 48),
            (byte)Math.Min(255, baseColor.G + 48),
            (byte)Math.Min(255, baseColor.B + 48));
        var dark = Color.FromRgb(
            (byte)Math.Max(0, baseColor.R - 55),
            (byte)Math.Max(0, baseColor.G - 55),
            (byte)Math.Max(0, baseColor.B - 55));

        var brush = new LinearGradientBrush(light, dark, new Point(0, 0), new Point(1, 1));
        brush.Freeze();

        bool isSelected = SelectedNode != null && ReferenceEquals(SelectedNode, node);
        var pen = isSelected
            ? new Pen(Brushes.Yellow, 2.0)
            : new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 0.5);
        pen.Freeze();

        dc.DrawRectangle(brush, pen, rect);

        if (isSpecial && rect.Width > 70 && rect.Height > 22)
        {
            var text = new FormattedText(
                $"{node.Name} ({node.SizeDisplay})",
                System.Globalization.CultureInfo.CurrentCulture,
                System.Windows.FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                11,
                Brushes.White,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point(rect.X + 6, rect.Y + 4));
        }

        _rects.Add(new TreemapRect { Bounds = rect, Node = node, BaseColor = baseColor });
    }

    private static List<(FileSystemNode Node, Rect Rect)> Squarify(List<FileSystemNode> nodes, Rect bounds)
    {
        var result = new List<(FileSystemNode, Rect)>(nodes.Count);
        double total = nodes.Sum(n => (double)n.SizeBytes);
        if (total <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            return result;

        var sorted = nodes.OrderByDescending(n => n.SizeBytes).ToList();
        double x = bounds.X, y = bounds.Y, w = bounds.Width, h = bounds.Height;
        int index = 0;

        while (index < sorted.Count && w > 0.5 && h > 0.5)
        {
            bool horizontal = w >= h;
            double shortSide = horizontal ? h : w;
            double rowArea = 0;
            double remainingTotal = 0;
            for (int k = index; k < sorted.Count; k++)
                remainingTotal += sorted[k].SizeBytes;
            if (remainingTotal <= 0) break;

            double scale = (w * h) / remainingTotal;
            int rowStart = index;
            double bestRatio = double.MaxValue;
            int rowEnd = index;

            while (rowEnd < sorted.Count)
            {
                double itemArea = sorted[rowEnd].SizeBytes * scale;
                double testArea = rowArea + itemArea;
                double maxItem = Math.Max(sorted[rowStart].SizeBytes * scale, itemArea);
                double minItem = Math.Max(0.0001, Math.Min(sorted[rowEnd].SizeBytes * scale, itemArea));
                double s2 = shortSide * shortSide;
                double ratio = Math.Max((s2 * maxItem) / (testArea * testArea), (testArea * testArea) / (s2 * minItem));

                if (ratio <= bestRatio || rowEnd == rowStart)
                {
                    bestRatio = ratio;
                    rowArea = testArea;
                    rowEnd++;
                }
                else
                {
                    break;
                }
            }

            double rowThickness = rowArea / shortSide;
            if (horizontal)
            {
                double cy = y;
                for (int k = rowStart; k < rowEnd; k++)
                {
                    double itemH = (sorted[k].SizeBytes * scale) / Math.Max(0.0001, rowThickness);
                    result.Add((sorted[k], new Rect(x, cy, Math.Max(0, rowThickness), Math.Max(0, itemH))));
                    cy += itemH;
                }
                x += rowThickness;
                w -= rowThickness;
            }
            else
            {
                double cx = x;
                for (int k = rowStart; k < rowEnd; k++)
                {
                    double itemW = (sorted[k].SizeBytes * scale) / Math.Max(0.0001, rowThickness);
                    result.Add((sorted[k], new Rect(cx, y, Math.Max(0, itemW), Math.Max(0, rowThickness))));
                    cx += itemW;
                }
                y += rowThickness;
                h -= rowThickness;
            }

            index = rowEnd;
        }

        return result;
    }

    private TreemapRect? HitTestRect(Point pt)
    {
        for (int i = _rects.Count - 1; i >= 0; i--)
        {
            if (_rects[i].Bounds.Contains(pt))
                return _rects[i];
        }
        return null;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var hit = HitTestRect(e.GetPosition(this));
        if (hit == _hovered) return;
        _hovered = hit;

        if (hit == null)
        {
            _toolTip.IsOpen = false;
            return;
        }

        var n = hit.Node;
        _toolTip.Content = n.IsSpecial
            ? $"{n.Name}\nSize: {n.SizeDisplay}"
            : $"{n.FullPath}\nSize: {n.SizeDisplay}\nModified: {n.LastModifiedDisplay}";
        ToolTipService.SetToolTip(this, _toolTip);
        _toolTip.IsOpen = true;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var hit = HitTestRect(e.GetPosition(this));
        if (hit == null || hit.Node.IsSpecial) return;

        SelectedNode = hit.Node;
        NodeClicked?.Invoke(hit.Node);

        if (e.ClickCount == 2 && hit.Node.IsDirectory)
        {
            NodeDoubleClicked?.Invoke(hit.Node);
        }
    }

    private void OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var hit = HitTestRect(e.GetPosition(this));
        if (hit == null || hit.Node.IsSpecial) return;

        SelectedNode = hit.Node;
        NodeClicked?.Invoke(hit.Node);
    }
}
