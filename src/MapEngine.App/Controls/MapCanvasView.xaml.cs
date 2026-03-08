using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MapEngine.Core.Models;
using MapEngine.Core.Services;

namespace MapEngine.App.Controls;

public partial class MapCanvasView : System.Windows.Controls.UserControl
{
    private readonly Dictionary<string, List<System.Windows.Shapes.Path>> _pathLookup = new(StringComparer.OrdinalIgnoreCase);
    private MapDocument? _document;

    public event EventHandler<string>? RegionSelected;

    public MapCanvasView()
    {
        InitializeComponent();
    }

    public void Load(MapDocument document, MapProject project, string? selectedRegionKey)
    {
        _document = document;
        _pathLookup.Clear();
        MapCanvas.Children.Clear();
        MapCanvas.Width = document.ViewBoxWidth;
        MapCanvas.Height = document.ViewBoxHeight;

        foreach (var region in document.Regions)
        {
            var regionPaths = new List<System.Windows.Shapes.Path>();

            foreach (var geometry in region.Geometries)
            {
                Geometry? parsedGeometry;
                try
                {
                    parsedGeometry = Geometry.Parse(geometry.PathData);
                }
                catch
                {
                    continue;
                }

                var path = new System.Windows.Shapes.Path
                {
                    Data = parsedGeometry,
                    Stretch = Stretch.None,
                    Fill = System.Windows.Media.Brushes.LightGray,
                    Stroke = System.Windows.Media.Brushes.Black,
                    StrokeThickness = 0.2,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = region.Key,
                    ToolTip = region.DisplayName
                };

                path.MouseLeftButtonUp += PathOnMouseLeftButtonUp;
                MapCanvas.Children.Add(path);
                regionPaths.Add(path);
            }

            if (regionPaths.Count > 0)
            {
                _pathLookup[region.Key] = regionPaths;
            }
        }

        ApplyProject(project, selectedRegionKey);
    }

    public void ApplyProject(MapProject project, string? selectedRegionKey)
    {
        RootGrid.Background = CreateBrush(project.BackgroundHex, "#F7F3ED");

        foreach (var pair in _pathLookup)
        {
            var style = project.RegionStyles.TryGetValue(pair.Key, out var customStyle)
                ? customStyle
                : new RegionStyle
                {
                    FillHex = project.DefaultFillHex,
                    StrokeHex = project.DefaultStrokeHex,
                    StrokeThickness = project.DefaultStrokeThickness,
                    Opacity = 1.0
                };

            foreach (var path in pair.Value)
            {
                path.Fill = CreateBrush(style.FillHex, project.DefaultFillHex);
                path.Stroke = CreateBrush(style.StrokeHex, project.DefaultStrokeHex);
                path.StrokeThickness = style.StrokeThickness;
                path.Opacity = Math.Clamp(style.Opacity, 0, 1);
                System.Windows.Controls.Panel.SetZIndex(path, 0);
            }

            if (pair.Key.Equals(selectedRegionKey, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var path in pair.Value)
                {
                    path.Stroke = CreateBrush("#F2A900", "#F2A900");
                    path.StrokeThickness = Math.Max(style.StrokeThickness + 1.4, 1.8);
                    System.Windows.Controls.Panel.SetZIndex(path, 5000);
                }
            }
        }

        RenderLegend(project.Legend);
    }

    public void ExportToPng(string targetPath)
    {
        UpdateLayout();

        var renderWidth = Math.Max(1, (int)Math.Ceiling(ActualWidth * 2));
        var renderHeight = Math.Max(1, (int)Math.Ceiling(ActualHeight * 2));

        var bitmap = new RenderTargetBitmap(renderWidth, renderHeight, 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(this);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(targetPath)) ?? AppContext.BaseDirectory);
        using var stream = File.Create(targetPath);
        encoder.Save(stream);
    }

    private void RenderLegend(LegendDefinition legend)
    {
        LegendStackPanel.Children.Clear();
        LegendBorder.Visibility = legend.IsVisible && legend.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (LegendBorder.Visibility != Visibility.Visible)
        {
            return;
        }

        SetLegendPlacement(legend.Placement);

        LegendStackPanel.Children.Add(
            new TextBlock
            {
                Text = legend.Title,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = CreateBrush("#1F1F1F", "#1F1F1F"),
                Margin = new Thickness(0, 0, 0, 10)
            });

        foreach (var item in legend.Items)
        {
            var row = new DockPanel
            {
                Margin = new Thickness(0, 0, 0, 8),
                LastChildFill = true
            };

            row.Children.Add(
                new Border
                {
                    Width = 18,
                    Height = 18,
                    Margin = new Thickness(0, 2, 10, 0),
                    CornerRadius = new CornerRadius(4),
                    BorderThickness = new Thickness(1),
                    BorderBrush = CreateBrush("#1F1F1F", "#1F1F1F"),
                    Background = CreateBrush(item.ColorHex, "#4F81BD")
                });

            row.Children.Add(
                new TextBlock
                {
                    Text = item.Label,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = CreateBrush("#1F1F1F", "#1F1F1F")
                });

            LegendStackPanel.Children.Add(row);
        }
    }

    private void SetLegendPlacement(LegendPlacement placement)
    {
        LegendBorder.HorizontalAlignment = placement is LegendPlacement.TopLeft or LegendPlacement.BottomLeft
            ? System.Windows.HorizontalAlignment.Left
            : System.Windows.HorizontalAlignment.Right;

        LegendBorder.VerticalAlignment = placement is LegendPlacement.TopLeft or LegendPlacement.TopRight
            ? System.Windows.VerticalAlignment.Top
            : System.Windows.VerticalAlignment.Bottom;
    }

    private void PathOnMouseLeftButtonUp(object sender, MouseButtonEventArgs eventArgs)
    {
        if (sender is System.Windows.Shapes.Path path && path.Tag is string key)
        {
            RegionSelected?.Invoke(this, key);
        }
    }

    private static System.Windows.Media.Brush CreateBrush(string hex, string fallback)
    {
        var converter = new BrushConverter();
        try
        {
            return (System.Windows.Media.Brush)converter.ConvertFromString(ColorScale.NormalizeHex(hex))!;
        }
        catch
        {
            return (System.Windows.Media.Brush)converter.ConvertFromString(ColorScale.NormalizeHex(fallback))!;
        }
    }
}
