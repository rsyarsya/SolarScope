using System.Globalization;
using static SolarScope.DesktopLayout;
using SolarScope.Core.Models;
using SystemParameter = SolarScope.Core.Models.SystemParameter;

namespace SolarScope;
public partial class Form1 : Form
{
    private AppController? controller;
    private CancellationTokenSource? calculation;
    public Form1() { InitializeComponent(); }
    public Form1(AppController controller) : this()
    {
        this.controller = controller;
        tbNamaSimulasi.AccessibleName = "Nama simulasi";
        tbLokasi.AccessibleName = "Lokasi";
        nudKapasitas.AccessibleName = "Kapasitas sistem dalam kWp";
        var draft = controller.Session.Draft;
        tbNamaSimulasi.Text = draft.Name;
        tbLokasi.Text = draft.Location;
        tbLatitude.Text = draft.Latitude;
        tbLongitude.Text = draft.Longitude;
        nudKapasitas.Text = draft.CapacityText ?? draft.Capacity.ToString(DisplayFormat.Culture);
        tbNamaSimulasi.TextChanged += (_, _) => { CaptureDraft(); errorNama.Text = ""; };
        tbLokasi.TextChanged += (_, _) => { CaptureDraft(); errorLokasi.Text = ""; };
        tbLatitude.TextChanged += (_, _) => { CaptureDraft(); errorKoordinat.Text = ""; };
        tbLongitude.TextChanged += (_, _) => { CaptureDraft(); errorLongitude.Text = ""; };
        nudKapasitas.TextChanged += (_, _) => { CaptureDraft(); errorKapasitas.Text = ""; };
        btnPickLocation.Click += (_, _) => PickLocation();
        btnLihatHasil.Click += async (_, _) => await CalculateAsync();
        FormClosed += (_, _) => calculation?.Cancel();
        Disposed += (_, _) => calculation?.Cancel();
        AcceptButton = btnLihatHasil;
    }

    private void PickLocation()
    {
        if (controller is null || calculation is not null) return;
        var key = AppSettings.Current.GeoapifyApiKey;
        if (key is null)
        {
            ShowNotice($"Peta belum dikonfigurasi. Isi lokasi secara manual atau isi GeoapifyApiKey di {AppSettings.FileName} ({AppSettings.GeoapifyEnvironmentVariable}).", error: true);
            return;
        }

        bool hasLatitude = TryCoordinate(tbLatitude.Text, 90, out double latitude);
        bool hasLongitude = TryCoordinate(tbLongitude.Text, 180, out double longitude);
        var initial = hasLatitude && hasLongitude ? new MapPoint(latitude, longitude) : (MapPoint?)null;
        using var picker = new MapLocationDialog(controller.MapHttpClient, key, initial);
        if (picker.ShowDialog(controller.MainForm) != DialogResult.OK || picker.Selection is not { } selection) return;

        tbLatitude.Text = FormatCoordinate(selection.Point.Latitude);
        tbLongitude.Text = FormatCoordinate(selection.Point.Longitude);
        bool unchanged = initial is { } previous && previous.Rounded() == selection.Point;
        tbLokasi.Text = selection.Region ?? (unchanged ? tbLokasi.Text : "");
        errorLokasi.Text = errorKoordinat.Text = errorLongitude.Text = "";
        btnLihatHasil.Text = "Hitung estimasi";
        if (selection.Region is null && string.IsNullOrWhiteSpace(tbLokasi.Text))
        {
            ShowNotice("Nama wilayah belum ditemukan. Isi nama lokasi secara manual.");
            tbLokasi.Focus();
        }
        else
        {
            ShowNotice("");
            nudKapasitas.Focus();
        }
    }

    internal static string FormatCoordinate(double value) => value.ToString("0.######", DisplayFormat.Culture);
    private void CaptureDraft()
    {
        if (controller != null)
        {
            CapacityInput.TryParse(nudKapasitas.Text, out var capacity);
            controller.Session.Draft = new(tbNamaSimulasi.Text, tbLokasi.Text, capacity,
                tbLatitude.Text, tbLongitude.Text, nudKapasitas.Text);
        }
    }
    private async Task CalculateAsync()
    {
        if (controller is null || calculation is not null) return;
        ShowNotice("");
        btnLihatHasil.Text = "Hitung estimasi";
        errorNama.Text = string.IsNullOrWhiteSpace(tbNamaSimulasi.Text) ? "Nama simulasi wajib diisi." : "";
        errorLokasi.Text = string.IsNullOrWhiteSpace(tbLokasi.Text) ? "Lokasi wajib diisi." : "";
        errorKapasitas.Text = CapacityInput.TryParse(nudKapasitas.Text, out _) ? "" : CapacityInput.ErrorMessage;
        bool validLatitude = TryCoordinate(tbLatitude.Text, 90, out double latitude);
        bool validLongitude = TryCoordinate(tbLongitude.Text, 180, out double longitude);
        errorKoordinat.Text = validLatitude ? "" : "Masukkan lintang antara −90 dan 90.";
        errorLongitude.Text = validLongitude ? "" : "Masukkan bujur antara −180 dan 180.";
        if (errorNama.Text.Length > 0) { tbNamaSimulasi.Focus(); return; }
        if (errorLokasi.Text.Length > 0) { tbLokasi.Focus(); return; }
        if (!validLatitude) { tbLatitude.Focus(); return; }
        if (!validLongitude) { tbLongitude.Focus(); return; }
        if (errorKapasitas.Text.Length > 0) { nudKapasitas.Focus(); return; }
        CaptureDraft();
        var draft = controller.Session.Draft with { Name = tbNamaSimulasi.Text.Trim(), Location = tbLokasi.Text.Trim() };
        if (controller.Session.CurrentResult is { } previous && previous.Input is { } previousInput
            && previousInput with { CapacityText = null } == draft with { CapacityText = null })
        {
            controller.ShowResult(previous, Screen.Input);
            return;
        }
        using var request = new CancellationTokenSource();
        calculation = request;
        SetCalculating(true);
        SimulationResult? result = null;
        try
        {
            var estimate = await controller.Simulations.CalculateAsync(draft.Name,
                new Location { LocationName = draft.Location, Latitude = latitude, Longitude = longitude },
                new SystemParameter { SystemCapacityKwp = (double)draft.Capacity }, request.Token);
            if (request.IsCancellationRequested || IsDisposed) return;
            if (estimate.IsSuccess)
                result = controller.Session.SetResult(draft, estimate.Data!);
            else
                ShowNotice(estimate.ErrorMessage ?? "Data NASA POWER gagal dimuat. Coba lagi.", error: true);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally
        {
            calculation = null;
            if (!IsDisposed) SetCalculating(false);
        }

        if (result is not null) controller.ShowResult(result, Screen.Input);
    }

    private void SetCalculating(bool busy)
    {
        btnLihatHasil.Enabled = btnPickLocation.Enabled = tbNamaSimulasi.Enabled = tbLokasi.Enabled =
            tbLatitude.Enabled = tbLongitude.Enabled = nudKapasitas.Enabled = !busy;
        btnLihatHasil.Text = busy ? "Menghitung…" : notice.ForeColor == Error ? "Coba lagi" : "Hitung estimasi";
        if (busy) ShowNotice("Mengambil data radiasi dari NASA POWER…");
    }

    private void ShowNotice(string message, bool error = false)
    {
        notice.ForeColor = error ? Error : DarkGreen;
        notice.BackColor = error ? ErrorSurface : Soft;
        notice.Text = message;
        notice.Visible = message.Length > 0;
    }

    private static TextBox Input(string name, string placeholder) => new()
    {
        Name = name, PlaceholderText = placeholder, BorderStyle = BorderStyle.None,
        Font = DesktopLayout.Font(11), Dock = DockStyle.Fill
    };

    private static Label FieldError(string name) => new()
    {
        Name = name, AutoSize = true, ForeColor = Error, Font = DesktopLayout.Font(9.5f),
        Visible = false, AccessibleRole = AccessibleRole.Alert
    };

    private static Control Field(string title, Control editor, Label error, string? unit = null, Button? action = null)
    {
        var caption = DesktopLayout.Text(title, 10.5f, true);
        editor.AccessibleName = title.Replace("&", "") + (unit is null ? "" : $" ({unit})");
        var border = new RoundedPanel
        {
            Height = 38, Dock = DockStyle.Top, Outline = ControlBorder, Padding = new Padding(12, 8, 12, 6)
        };
        border.Controls.Add(editor);
        if (unit is not null)
        {
            var units = Note(unit);
            units.Dock = DockStyle.Right;
            border.Controls.Add(units);
        }
        void RefreshBorder()
        {
            border.Outline = error.Text.Length > 0 ? Error : editor.ContainsFocus ? SolarTheme.Green : ControlBorder;
            border.OutlineWidth = error.Text.Length > 0 || editor.ContainsFocus ? 2 : 1;
            border.Invalidate();
        }
        editor.GotFocus += (_, _) => RefreshBorder();
        editor.LostFocus += (_, _) => RefreshBorder();
        editor.EnabledChanged += (_, _) =>
        {
            border.Fill = editor.Enabled ? Color.White : Disabled;
            editor.BackColor = border.Fill;
            border.Invalidate();
        };
        error.TextChanged += (_, _) =>
        {
            error.Visible = error.Text.Length > 0;
            RefreshBorder();
        };
        if (action is null) return Stack(4, caption, border, error);

        var row = Across(border, action);
        border.Dock = DockStyle.Top;
        action.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        action.Margin = new Padding(12, 0, 0, 0);
        return Stack(4, caption, row, error);
    }

    private static bool TryCoordinate(string text, int limit, out double value) =>
        (double.TryParse(text, NumberStyles.Float, DisplayFormat.Culture, out value)
            || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        && double.IsFinite(value) && value >= -limit && value <= limit;
}
