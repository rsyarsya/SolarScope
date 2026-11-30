using static SolarScope.DesktopLayout;

namespace SolarScope;

partial class HasilForm
{
    private Label lblIdentitas = null!;
    private Label lblLokasiKapasitas = null!;
    private Label lblTotalValue = null!;
    private Label lblTertinggiValue = null!;
    private Label lblTerendahValue = null!;
    private Label lblStatus = null!;
    private DataGridView dgvBulanan = null!;
    private Button btnSave = null!;
    private Button btnEdit = null!;
    private Button btnKembali = null!;
    private Button btnCompareCapacities = null!;

    private void InitializeComponent()
    {
        lblIdentitas = DesktopLayout.Text("", 11, true);
        lblIdentitas.Dock = DockStyle.Top;
        lblIdentitas.AutoSize = false;
        lblIdentitas.AutoEllipsis = true;
        lblIdentitas.Height = 20;
        lblLokasiKapasitas = Note("");
        lblLokasiKapasitas.Dock = DockStyle.Top;
        lblTotalValue = DesktopLayout.Text("", 33, true, SolarTheme.Green, "lblTotalValue");
        lblTertinggiValue = DesktopLayout.Text("", 10.5f, true);
        lblTerendahValue = DesktopLayout.Text("", 10.5f, true);
        lblStatus = Note("");
        lblStatus.Name = "lblStatus";
        var source = DesktopLayout.Text("Sumber radiasi NASA POWER", 9.5f, true, SolarTheme.MutedInk);
        var annual = new RoundedPanel
        {
            Fill = SolarTheme.Cream, Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(20, 8, 20, 8)
        };
        var unit = DesktopLayout.Text("kWh", 14, true, DarkGreen, "lblTotalUnit");
        var value = Actions(lblTotalValue, unit);
        unit.Anchor = AnchorStyles.Bottom;
        unit.Margin = new Padding(6, 0, 0, 7);
        annual.Controls.Add(Stack(2, DesktopLayout.Text("Estimasi energi tahunan", 10, true, DarkGreen), value));
        annual.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 4, BackColor = SolarTheme.Yellow });
        var stats = Across(
            Card(Across(Note("Bulan tertinggi"), lblTertinggiValue), padding: 8),
            Card(Across(Note("Bulan terendah"), lblTerendahValue), padding: 8), balance: true);
        dgvBulanan = Grid("dgvBulanan", 24);
        btnSave = Button("btnSave", "Simpan", primary: true);
        btnEdit = Button("btnEdit", "Ubah input");
        btnKembali = Button("btnKembali", "Kembali ke riwayat");
        btnCompareCapacities = Button("btnCompareCapacities", "Bandingkan kapasitas");
        lblStatus.Dock = DockStyle.Top;
        var footer = Stack(4, Across(source, Actions(btnKembali, btnCompareCapacities, btnEdit, btnSave)), lblStatus);
        Page(this, "Hasil", Stack(7, Stack(3, Title("Hasil"), lblIdentitas, lblLokasiKapasitas), annual, stats, dgvBulanan, footer));
    }
}
