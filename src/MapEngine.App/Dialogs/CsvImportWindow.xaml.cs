using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using MapEngine.Core.Models;
using MapEngine.Core.Services;

namespace MapEngine.App.Dialogs;

public partial class CsvImportWindow : Window
{
    private readonly string _csvPath;

    public CsvImportRequest? ImportRequest { get; private set; }

    public CsvImportWindow(string csvPath, IReadOnlyList<string> headers)
    {
        InitializeComponent();

        _csvPath = csvPath;
        CsvPathTextBlock.Text = csvPath;

        ModeComboBox.ItemsSource = Enum.GetValues<CsvImportMode>();
        ModeComboBox.SelectedItem = CsvImportMode.DirectColor;

        RegionColumnComboBox.ItemsSource = headers;
        ColorColumnComboBox.ItemsSource = headers;
        ValueColumnComboBox.ItemsSource = headers;

        var optionalHeaders = new List<string> { string.Empty };
        optionalHeaders.AddRange(headers);
        LegendColumnComboBox.ItemsSource = optionalHeaders;

        RegionColumnComboBox.SelectedItem = headers.FirstOrDefault(header =>
            header.Contains("country", StringComparison.OrdinalIgnoreCase) ||
            header.Contains("region", StringComparison.OrdinalIgnoreCase) ||
            header.Contains("name", StringComparison.OrdinalIgnoreCase) ||
            header.Contains("code", StringComparison.OrdinalIgnoreCase));

        ColorColumnComboBox.SelectedItem = headers.FirstOrDefault(header =>
            header.Contains("color", StringComparison.OrdinalIgnoreCase));

        ValueColumnComboBox.SelectedItem = headers.FirstOrDefault(header =>
            header.Contains("value", StringComparison.OrdinalIgnoreCase) ||
            header.Contains("population", StringComparison.OrdinalIgnoreCase) ||
            header.Contains("score", StringComparison.OrdinalIgnoreCase) ||
            header.Contains("count", StringComparison.OrdinalIgnoreCase));

        LegendColumnComboBox.SelectedItem = optionalHeaders.FirstOrDefault(header =>
            !string.IsNullOrWhiteSpace(header) &&
            (header.Contains("legend", StringComparison.OrdinalIgnoreCase) ||
             header.Contains("category", StringComparison.OrdinalIgnoreCase) ||
             header.Contains("status", StringComparison.OrdinalIgnoreCase)));
    }

    private void ModeComboBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        var mode = (CsvImportMode?)ModeComboBox.SelectedItem ?? CsvImportMode.DirectColor;
        DirectColorPanel.Visibility = mode == CsvImportMode.DirectColor ? Visibility.Visible : Visibility.Collapsed;
        GradientPanel.Visibility = mode == CsvImportMode.NumericGradient ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ImportButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (RegionColumnComboBox.SelectedItem is not string regionColumn || string.IsNullOrWhiteSpace(regionColumn))
        {
            System.Windows.MessageBox.Show(this, "Choose a region column before importing.", "CSV Import", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var mode = (CsvImportMode?)ModeComboBox.SelectedItem ?? CsvImportMode.DirectColor;
        if (mode == CsvImportMode.DirectColor &&
            (ColorColumnComboBox.SelectedItem is not string colorColumn || string.IsNullOrWhiteSpace(colorColumn)))
        {
            System.Windows.MessageBox.Show(this, "Choose a color column for direct color imports.", "CSV Import", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (mode == CsvImportMode.NumericGradient &&
            (ValueColumnComboBox.SelectedItem is not string valueColumn || string.IsNullOrWhiteSpace(valueColumn)))
        {
            System.Windows.MessageBox.Show(this, "Choose a numeric value column for gradient imports.", "CSV Import", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (mode == CsvImportMode.NumericGradient)
        {
            try
            {
                ColorScale.NormalizeHex(MinimumColorTextBox.Text.Trim());
                ColorScale.NormalizeHex(MaximumColorTextBox.Text.Trim());
            }
            catch
            {
                System.Windows.MessageBox.Show(this, "Minimum and maximum colors must be valid hex colors such as #336699.", "CSV Import", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        if (!int.TryParse(GeneratedStepsTextBox.Text, out var steps) || steps < 2 || steps > 9)
        {
            System.Windows.MessageBox.Show(this, "Legend steps must be a whole number between 2 and 9.", "CSV Import", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ImportRequest = new CsvImportRequest
        {
            CsvPath = _csvPath,
            RegionColumn = regionColumn,
            Mode = mode,
            ColorColumn = ColorColumnComboBox.SelectedItem as string,
            ValueColumn = ValueColumnComboBox.SelectedItem as string,
            LegendLabelColumn = string.IsNullOrWhiteSpace(LegendColumnComboBox.SelectedItem as string) ? null : LegendColumnComboBox.SelectedItem as string,
            MinimumColorHex = MinimumColorTextBox.Text.Trim(),
            MaximumColorHex = MaximumColorTextBox.Text.Trim(),
            GeneratedLegendSteps = steps,
            ReplaceLegend = ReplaceLegendCheckBox.IsChecked != false
        };

        DialogResult = true;
        Close();
    }

    private void CancelButton_OnClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
