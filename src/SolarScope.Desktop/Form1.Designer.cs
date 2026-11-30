using static SolarScope.DesktopLayout;

namespace SolarScope;

partial class Form1
{
    private TextBox tbNamaSimulasi = null!;
    private TextBox tbLokasi = null!;
    private TextBox tbLatitude = null!;
    private TextBox tbLongitude = null!;
    private TextBox nudKapasitas = null!;
    private Label errorNama = null!;
    private Label errorLokasi = null!;
    private Label errorKoordinat = null!;
    private Label errorLongitude = null!;
    private Label errorKapasitas = null!;
    private Label notice = null!;
    private Button btnLihatHasil = null!;
    private Button btnPickLocation = null!;

    private void InitializeComponent()
    {
        tbNamaSimulasi = Input("tbNamaSimulasi", "Mis. Atap rumah");
        tbLokasi = Input("tbLokasi", "Mis. Yogyakarta");
        tbLatitude = Input("tbLatitude", "Mis. −7,7956");
        tbLongitude = Input("tbLongitude", "Mis. 110,3695");
        nudKapasitas = Input("nudKapasitas", "Mis. 2,5");
        errorNama = FieldError("errorNama");
        errorLokasi = FieldError("errorLokasi");
        errorKoordinat = FieldError("errorKoordinat");
        errorLongitude = FieldError("errorLongitude");
        errorKapasitas = FieldError("errorKapasitas");
        notice = Note("");
        notice.Name = "notice";
        notice.Padding = new Padding(12, 8, 12, 8);
        notice.Dock = DockStyle.Top;
        notice.Visible = false;
        notice.AccessibleRole = AccessibleRole.Alert;
        btnLihatHasil = Button("btnLihatHasil", "Hitung estimasi", primary: true);
        btnPickLocation = Button("btnPickLocation", "Pilih di peta");
        var location = Field("Nama lo&kasi", tbLokasi, errorLokasi, action: btnPickLocation);
        var coordinates = Stack(4,
            Across(Field("&Lintang", tbLatitude, errorKoordinat), Field("&Bujur", tbLongitude, errorLongitude), balance: true),
            Note("Gunakan derajat desimal. Tanda minus berarti selatan atau barat."));
        var capacity = Field("&Kapasitas sistem", nudKapasitas, errorKapasitas, "kWp");
        capacity.MaximumSize = new Size(228, 0);
        var form = Stack(14, Field("&Nama simulasi", tbNamaSimulasi, errorNama),
            location, coordinates,
            Stack(4, capacity, Note("Daya puncak panel surya.")),
            Rule(), notice, btnLihatHasil);
        Page(this, "Simulasi", Stack(12, Title("Simulasi"), Card(form, 672)));
        AcceptButton = btnLihatHasil;

    }
}
