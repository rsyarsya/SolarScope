using System.Globalization;
using SolarScope.Core.Models;
using SolarScope.Core.Services;
using static SolarScope.DesktopLayout;

namespace SolarScope;

public partial class PerbandinganForm : Form
{
    public PerbandinganForm() => InitializeComponent();

    public PerbandinganForm(AppController controller, Simulation? source) : this()
    {
        if (source is null)
        {
            sourceCard.Visible = btnBackToResult.Visible = false;
            btnCreate.Click += (_, _) => controller.Navigate(Screen.Input);
            btnHistory.Click += (_, _) => controller.Navigate(Screen.History);
            return;
        }

        empty.Visible = false;
        btnBackToResult.Click += (_, _) => controller.ReturnToComparisonSource(source);
        var location = string.IsNullOrWhiteSpace(source.Location.LocationName)
            ? $"{Form1.FormatCoordinate(source.Location.Latitude)} / {Form1.FormatCoordinate(source.Location.Longitude)}"
            : source.Location.LocationName;
        sourceName.Text = source.ScenarioName;
        var ratio = (source.SystemParameter.PerformanceRatio * 100).ToString("0.##", DisplayFormat.Culture);
        sourceDetails.Text = $"{location}\nKapasitas acuan {FormatCapacity(source.SystemParameter.SystemCapacityKwp)}. Faktor kinerja sistem {ratio}%.\nSumber radiasi NASA POWER";
        alternative.TextChanged += (_, _) => ResetTable();
        additional.TextChanged += (_, _) => ResetTable();
        btnCompare.Click += (_, _) => Compare(controller.Simulations, source);
    }

    private void ResetTable()
    {
        dgvComparison.Columns.Clear();
        dgvComparison.Visible = totals.Visible = monthlyCaption.Visible = lblValidation.Visible = false;
        foreach (var control in totals.Controls.Cast<Control>().ToArray()) control.Dispose();
        totals.ColumnStyles.Clear();
    }

    private void Compare(SimulationManager simulations, Simulation source)
    {
        ResetTable();
        if (!TryCapacity(alternative.Text, out decimal first))
        {
            ShowError("Masukkan kapasitas alternatif. Kapasitas harus antara 0,01 dan 10.000 kWp, maksimal dua angka desimal.");
            alternative.Focus();
            return;
        }

        var values = new List<decimal> { first };
        if (!string.IsNullOrWhiteSpace(additional.Text))
        {
            if (!TryCapacity(additional.Text, out decimal second))
            {
                ShowError("Masukkan kapasitas tambahan dalam kWp atau kosongkan kolom tersebut.");
                additional.Focus();
                return;
            }
            values.Add(second);
        }

        var comparison = simulations.CompareCapacities(source, values);
        if (!comparison.IsSuccess)
        {
            ShowError(comparison.ErrorMessage!);
            return;
        }

        Bind(comparison.Data!);
    }

    private void ShowError(string message)
    {
        lblValidation.Text = message;
        lblValidation.Visible = true;
    }

    private void Bind(IReadOnlyList<CapacityEstimate> estimates)
    {
        Column(dgvComparison, "month", "Bulan");
        totals.ColumnCount = estimates.Count;
        for (int i = 0; i < totals.ColumnCount; i++)
            totals.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / totals.ColumnCount));

        var caption = DesktopLayout.Text("Total tahunan (kWh)", 10, true, DarkGreen);
        caption.Margin = new Padding(12, 8, 12, 0);
        totals.Controls.Add(caption, 0, 0);
        totals.SetColumnSpan(caption, estimates.Count);
        for (int i = 0; i < estimates.Count; i++)
        {
            var estimate = estimates[i];
            var heading = FormatCapacity(estimate.CapacityKwp);
            if (i == 0) heading += " (acuan)";
            Column(dgvComparison, $"scenario{i}", heading, numeric: true);
            var value = DesktopLayout.Text(FormatEnergy(estimate.Summary.TotalAnnualEnergyKwh), 14, true, SolarTheme.Green,
                $"lblComparisonTotal{i}");
            value.AccessibleName = $"Total tahunan {heading}: {value.Text} kWh";
            var scenario = Stack(0, Note(heading), value);
            scenario.Dock = DockStyle.Fill;
            scenario.Margin = new Padding(12, 4, 12, 8);
            totals.Controls.Add(scenario, i, 1);
        }

        for (int month = 0; month < 12; month++)
        {
            var cells = new List<object> { estimates[0].Summary.MonthlyProductions[month].MonthName };
            cells.AddRange(estimates.Select(estimate => (object)FormatEnergy(
                estimate.Summary.MonthlyProductions[month].EstimatedEnergyKwh)));
            dgvComparison.Rows.Add(cells.ToArray());
        }
        SizeGrid(dgvComparison);
        dgvComparison.AccessibleName = "Perbandingan estimasi energi bulanan (kWh)";
        dgvComparison.Visible = totals.Visible = monthlyCaption.Visible = true;
    }

    private static bool TryCapacity(string text, out decimal value) =>
        SolarScope.CapacityInput.TryParse(text, out value);

    private static string FormatCapacity(double value) => $"{value.ToString("0.##", DisplayFormat.Culture)} kWp";
    private static string FormatEnergy(double value) => value.ToString("N2", DisplayFormat.Culture);
}
