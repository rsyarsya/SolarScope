using System.Diagnostics;
using System.Net;
using SolarScope;
using System.Windows.Forms;
using Screen = SolarScope.Screen;

internal static class Program
{
    private static int checks;
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        Console.WriteLine("PASS " + message); checks++;
    }
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        AppSettingsVerification.Run(Check);
        if (args.Contains("--map"))
        {
            MapLocationVerification.Run();
            return;
        }
        bool live = args.Contains("--nasa-live");
        var handler = new NasaHandler();
        using var httpClient = live ? new HttpClient() : new HttpClient(handler);
        var history = new TestSimulationRepository();
        using var controller = new AppController(httpClient, history);
        Exception? failure = null;
        controller.MainForm!.BeginInvoke(() =>
        {
            try { VerifyDesktop(controller, handler, history, live); }
            catch (Exception error)
            {
                failure = error;
                controller.MainForm?.Close();
            }
        });
        Application.Run(controller);
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        Console.WriteLine($"TOTAL {checks} checks passed.");
    }

    private static void VerifyDesktop(AppController controller, NasaHandler handler, TestSimulationRepository history, bool live)
    {
        var window = controller.MainForm!;
        var handle = window.Handle;
        var host = window.Controls.Find("pageHost", false).Single();
        var rail = window.Controls.Find("navigationRail", false).Single();
        window.ClientSize = new System.Drawing.Size(1024, 700);
        var bounds = window.Bounds;
        controller.Session.Draft = new("Draft tetap", "Yogyakarta", 3);
        for(int cycle=0; cycle<3; cycle++)
        {
            foreach(var screen in new[]{Screen.Input,Screen.History,Screen.Comparison,Screen.Guide,Screen.Home})
            {
                var previous = controller.ActivePage!;
                controller.Navigate(screen);
                Application.DoEvents();
                Check(previous.IsDisposed && controller.ActivePage.Parent == host && host.Controls.Count == 1
                    && rail.Parent == window && rail.Visible && window.Controls.Count == 2
                    && controller.MainForm == window && window.Handle == handle
                    && window.Bounds == bounds && Application.OpenForms.Cast<Form>().Count(form => form.TopLevel) == 1,
                    $"Cycle {cycle+1}, {screen}: page changes inside the same window");
            }
        }
        Check(controller.Session.Draft.Name == "Draft tetap", "Draft survives repeated navigation");
        controller.Navigate(Screen.Comparison);
        Check(controller.ActivePage.Controls.Find("btnCreateComparisonSource", true).Single().Visible
            && controller.ActivePage.Controls.Find("btnOpenHistory", true).Single().Visible
            && !controller.ActivePage.Controls.Find("dgvComparison", true).Single().Visible,
            "Comparison without a source offers simulation and history instead of sample data");
        controller.Navigate(Screen.Input);
        var inputForm = controller.ActivePage!;
        var name = (TextBox)inputForm.Controls.Find("tbNamaSimulasi",true).Single();
        var location = (TextBox)inputForm.Controls.Find("tbLokasi",true).Single();
        var latitude = (TextBox)inputForm.Controls.Find("tbLatitude",true).Single();
        var longitude = (TextBox)inputForm.Controls.Find("tbLongitude",true).Single();
        var capacity = (TextBox)inputForm.Controls.Find("nudKapasitas",true).Single();
        var preview = (Button)inputForm.Controls.Find("btnLihatHasil",true).Single();
        var pickLocation = (Button)inputForm.Controls.Find("btnPickLocation", true).Single();
        window.Size = new System.Drawing.Size(window.LogicalToDeviceUnits(960), window.LogicalToDeviceUnits(680));
        Application.DoEvents();
        var pickerBounds = pickLocation.RectangleToScreen(pickLocation.ClientRectangle);
        var locationBounds = location.RectangleToScreen(location.ClientRectangle);
        Check(pickLocation.Height <= window.LogicalToDeviceUnits(44)
            && pickerBounds.Left > locationBounds.Right
            && pickerBounds.Left - locationBounds.Right <= window.LogicalToDeviceUnits(30)
            && pickerBounds.Top <= locationBounds.Top
            && pickerBounds.Bottom >= locationBounds.Bottom,
            "The secondary map button is compact and aligned with the location field");
        window.Bounds = bounds;
        foreach (var culture in new[] { "id-ID", "en-US" })
        {
            var originalCulture = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new(culture);
                foreach (var text in new[] { "2.5", "2,5", "0,01", "10000" })
                {
                    capacity.Text = text;
                    Check(controller.Session.Draft.Capacity == decimal.Parse(text.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture),
                        $"Capacity {text} retains its value in {culture}");
                }
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = originalCulture; }
        }
        name.Text = "Uji kapasitas"; location.Text = "Yogyakarta";
        latitude.Text = "-7,7956"; longitude.Text = "110,3695";
        foreach (var text in new[] { "", "0", "-1", "10001", "2,555", "1,000.50" })
        {
            capacity.Text = text;
            preview.PerformClick();
            Check(controller.ActivePage == inputForm && capacity.Text == text
                && inputForm.Controls.Find("errorKapasitas", true).Single().Text.Length > 0 && handler.RequestCount == 0,
                $"Invalid capacity '{text}' stays editable without calling NASA");
        }
        capacity.Text = "2.5";
        inputForm.ValidateChildren();
        Check(controller.Session.Draft.Capacity == 2.5m, "Decimal point capacity retains its value");
        name.Text="  "; preview.PerformClick();
        Check(controller.ActivePage == inputForm && inputForm.Controls.Find("errorNama",true).Single().Text.Length>0, "Whitespace name is rejected inline");
        name.Text="Draft tetap"; location.Text=""; preview.PerformClick();
        Check(controller.ActivePage == inputForm && inputForm.Controls.Find("errorLokasi",true).Single().Text.Length>0, "Empty location is rejected inline");
        location.Text="Yogyakarta"; latitude.Text="-91"; longitude.Text="110.3695"; preview.PerformClick();
        Check(controller.ActivePage == inputForm && inputForm.Controls.Find("errorKoordinat",true).Single().Text.Contains("lintang") && handler.RequestCount == 0,
            "Out-of-range coordinates are rejected before requesting data");
        latitude.Text="-7,7956"; capacity.Text="0"; preview.PerformClick();
        Check(controller.ActivePage == inputForm && inputForm.Controls.Find("errorKapasitas",true).Single().Text.Length>0, "Zero capacity is rejected inline");
        capacity.Text="2";
        if (!live)
        {
            preview.PerformClick();
            Check(!preview.Enabled && !latitude.Enabled && inputForm.Controls.Find("notice", true).Single().Text.Contains("Mengambil"), "Form shows loading and prevents duplicate submission");
            preview.PerformClick();
            Check(handler.RequestCount == 1, "Only one request is sent while loading");
            handler.Complete(HttpStatusCode.ServiceUnavailable);
            WaitFor(() => preview.Enabled);
            Check(controller.ActivePage == inputForm && inputForm.Controls.Find("notice", true).Single().Text.Contains("503"),
                "HTTP failure stays on input and enables retry");
        }
        preview.PerformClick();
        if (!live) handler.Complete(HttpStatusCode.OK);
        WaitFor(() => controller.ActivePage is HasilForm { Visible: true } && inputForm.IsDisposed);
        Check(controller.ActivePage is HasilForm, "Calculated result opens");
        var first = controller.Session.CurrentResult!;
        var results = controller.ActivePage!;
        var grid = (DataGridView)results.Controls.Find("dgvBulanan",true).Single();
        Check(grid.Rows.Count == 12 && grid.ReadOnly, "Result UI displays twelve read-only rows");
        var originalSize = window.Size;
        window.Size = new System.Drawing.Size(window.LogicalToDeviceUnits(960), window.LogicalToDeviceUnits(680));
        Application.DoEvents();
        var save = (Button)results.Controls.Find("btnSave", true).Single();
        Check(grid.DisplayedRowCount(false) == 12
            && window.RectangleToScreen(window.ClientRectangle).Contains(save.RectangleToScreen(save.ClientRectangle)),
            "Compact result fits all months and the save action");
        window.Size = originalSize;
        var firstTotal = first.Estimate.Summary!.TotalAnnualEnergyKwh;
        Check(live ? firstTotal > 0 : firstTotal == 2737.5, "Result uses calculated energy from NASA readings");
        Check(results.Controls.Find("lblTotalValue", true).Single().Text == firstTotal.ToString("N2", DisplayFormat.Culture)
            && results.Controls.Find("lblTotalUnit", true).Single().Text == "kWh",
            "Result shows the calculated total to two decimal places");
        int requestsBeforeComparison = handler.RequestCount;
        ((Button)results.Controls.Find("btnCompareCapacities", true).Single()).PerformClick();
        Check(controller.ActivePage is PerbandinganForm, "New result opens the comparison page");
        var fromNewResult = VerifyComparison(controller.ActivePage, firstTotal);
        Check(handler.RequestCount == requestsBeforeComparison && history.SaveRequests == 0,
            "Comparing an open result reuses its data without network or persistence calls");
        ((Button)controller.ActivePage.Controls.Find("btnBackToResult", true).Single()).PerformClick();
        Check(controller.ActivePage is HasilForm && ReferenceEquals(controller.Session.CurrentResult, first),
            "Comparison returns to the unsaved source result");
        results = controller.ActivePage;
        save = (Button)results.Controls.Find("btnSave", true).Single();
        var saveStatus = (Label)results.Controls.Find("lblStatus", true).Single();
        var failedSave = history.PauseNextSave();
        save.PerformClick();
        save.PerformClick();
        Check(history.SaveRequests == 1 && !save.Enabled && !rail.Enabled && saveStatus.Text.Contains("Menyimpan"),
            "Pending save shows progress and prevents a second request");
        failedSave.SetResult(false);
        WaitFor(() => save.Enabled);
        Check(first.Estimate.SimulationId == 0 && history.Count == 0 && saveStatus.Text.Contains("Simulasi belum tersimpan") && saveStatus.Text.Contains(TestSimulationRepository.Error),
            "Failed save leaves the result unsaved and allows retry");
        save.PerformClick();
        WaitFor(() => save.Text == "Tersimpan");
        Check(!save.Enabled && history.Count == 1 && first.Estimate.SimulationId > 0, "Successful save records the database ID");
        ((Button)results.Controls.Find("btnEdit",true).Single()).PerformClick();
        Check(controller.ActivePage is Form1, "Result back returns to Input");
        inputForm = controller.ActivePage!;
        Check(inputForm.Controls.Find("tbLatitude", true).Single().Text == "-7,7956", "Coordinates survive returning to the input form");
        ((TextBox)inputForm.Controls.Find("nudKapasitas", true).Single()).Text = "2.00";
        ((Button)inputForm.Controls.Find("btnLihatHasil", true).Single()).PerformClick();
        Check(controller.ActivePage is HasilForm && ReferenceEquals(controller.Session.CurrentResult, first)
            && !controller.ActivePage.Controls.Find("btnSave", true).Single().Enabled,
            "Unchanged input reopens the saved result without allowing a duplicate insert");
        controller.Navigate(Screen.Input);
        inputForm = controller.ActivePage!;
        ((TextBox)inputForm.Controls.Find("nudKapasitas", true).Single()).Text = "invalid";
        controller.Navigate(Screen.Guide);
        controller.Navigate(Screen.Input);
        inputForm = controller.ActivePage;
        Check(inputForm.Controls.Find("nudKapasitas", true).Single().Text == "invalid",
            "Invalid capacity text survives navigation");
        ((TextBox)inputForm.Controls.Find("nudKapasitas", true).Single()).Text = "4";
        int requestsBeforeRecalculation = handler.RequestCount;
        ((Button)inputForm.Controls.Find("btnLihatHasil", true).Single()).PerformClick();
        WaitFor(() => controller.ActivePage is HasilForm { Visible: true } && inputForm.IsDisposed);
        Check(live || handler.RequestCount == requestsBeforeRecalculation,
            "Recalculating the same coordinates reuses cached NASA readings");
        var second = controller.Session.CurrentResult!;
        Check(!ReferenceEquals(second, first) && Math.Abs(second.Estimate.Summary!.TotalAnnualEnergyKwh - 2 * firstTotal) <= 0.120001,
            "Doubling capacity approximately doubles the estimate");
        history.FailNextList = true;
        controller.Navigate(Screen.Home);
        WaitFor(() => controller.ActivePage.Controls.Find("lblRecentStatus", true).Single().Text.Contains("Buat simulasi baru"));
        Check(controller.ActivePage.Controls.Find("btnCreate", true).Single().Enabled,
            "Home database failure still offers a new simulation");
        controller.Navigate(Screen.Home);
        var recent = (DataGridView)controller.ActivePage.Controls.Find("recentGrid", true).Single();
        WaitFor(() => recent.Rows.Count == 1);
        Check(recent.Rows[0].Cells[0].Value as string == first.Estimate.ScenarioName, "Home loads the saved simulation from the repository");

        history.FailNextList = true;
        controller.Navigate(Screen.History);
        var historyPage = controller.ActivePage;
        var historyGrid = (DataGridView)historyPage.Controls.Find("dgvHistory", true).Single();
        var historyStatus = (Label)historyPage.Controls.Find("lblStatus", true).Single();
        var refresh = (Button)historyPage.Controls.Find("btnRefresh", true).Single();
        var open = (Button)historyPage.Controls.Find("btnOpen", true).Single();
        WaitFor(() => historyStatus.Text.Contains("Muat ulang"));
        Check(!historyGrid.Visible && !open.Enabled && refresh.Enabled, "Failed history load shows an error and offers retry");
        refresh.PerformClick();
        WaitFor(() => open.Enabled);
        Check(historyGrid.Rows.Count == 1 && historyGrid.Rows[0].Cells[2].Value as string == "2,00",
            "History loads the stored row and its original input after retry");

        history.FailNextOpen = true;
        open.PerformClick();
        Check(controller.ActivePage == historyPage && historyStatus.Text == TestSimulationRepository.Error && open.Enabled,
            "Failed detail load stays on History and allows retry");
        open.PerformClick();
        WaitFor(() => controller.ActivePage is HasilForm);
        var savedGrid = (DataGridView)controller.ActivePage.Controls.Find("dgvBulanan", true).Single();
        Check(savedGrid.Rows.Count == 12
            && savedGrid.Rows.Cast<DataGridViewRow>().Select(row => row.Cells[1].Value as string).SequenceEqual(
                first.Estimate.Summary.MonthlyProductions.Select(month => month.EstimatedEnergyKwh.ToString("N2", DisplayFormat.Culture)))
            && controller.ActivePage.Controls.Find("lblTotalValue", true).Single().Text == firstTotal.ToString("N2", DisplayFormat.Culture),
            "Opening persisted detail reconstructs the monthly rows and annual total");
        Check(!controller.ActivePage!.Controls.Find("btnEdit",true).Single().Visible, "Saved detail hides edit action");
        ((Button)controller.ActivePage.Controls.Find("btnKembali",true).Single()).PerformClick();
        Check(controller.ActivePage is RiwayatForm, "Saved detail back returns to History");
        open = (Button)controller.ActivePage.Controls.Find("btnOpen", true).Single();
        WaitFor(() => open.Enabled);
        open.PerformClick();
        WaitFor(() => controller.ActivePage is HasilForm);
        requestsBeforeComparison = handler.RequestCount;
        ((Button)controller.ActivePage.Controls.Find("btnCompareCapacities", true).Single()).PerformClick();
        var fromHistory = VerifyComparison(controller.ActivePage, firstTotal);
        Check(fromHistory.SequenceEqual(fromNewResult) && handler.RequestCount == requestsBeforeComparison && history.SaveRequests == 2,
            "Reopened history yields identical comparison values without a new request or write");
        ((Button)controller.ActivePage.Controls.Find("btnBackToResult", true).Single()).PerformClick();
        Check(controller.ActivePage is HasilForm
            && controller.ActivePage.Controls.Find("btnKembali", true).Single().Visible
            && !controller.ActivePage.Controls.Find("btnSave", true).Single().Visible,
            "Comparison returns to history detail with the original actions");
        controller.Navigate(Screen.History);
        var delete = (Button)controller.ActivePage.Controls.Find("btnDelete", true).Single();
        WaitFor(() => delete.Enabled);
        RespondToDelete("btnCancel");
        Check(history.Count == 1 && history.DeleteRequests == 0, "Cancel keeps the selected history entry");
        history.FailNextDelete = true;
        RespondToDelete("btnConfirmDelete");
        Check(history.Count == 1 && delete.Enabled && controller.ActivePage.Controls.Find("lblStatus", true).Single().Text == TestSimulationRepository.Error,
            "Failed deletion keeps the row and allows retry");
        RespondToDelete("btnConfirmDelete");
        WaitFor(() => history.Count == 0 && !delete.Enabled);
        Check(history.Count == 0 && ((DataGridView)controller.ActivePage.Controls.Find("dgvHistory", true).Single()).Rows.Count == 0,
            "Successful deletion removes the row and disables row actions");
        controller.Navigate(Screen.Comparison);
        Check(controller.ActivePage.Controls.Find("lblComparisonDetails", true).Single().Text.Contains("Kapasitas acuan 4 kWp"),
            "Deleting the viewed source falls back to the still-available simulation");
        controller.Navigate(Screen.Home);
        Application.DoEvents();
        Check(!controller.ActivePage.Controls.Find("recentGrid", true).Single().Visible,
            "Home no longer shows the deleted simulation");
        window.Close();
        Application.DoEvents();
        Check(Application.OpenForms.Count == 0, "Closing active form leaves no hidden windows");

        void RespondToDelete(string button)
        {
            window.BeginInvoke(() =>
            {
                var dialog = Application.OpenForms.Cast<Form>().Single(form => form.Text == "Hapus simulasi?");
                ((Button)dialog.Controls.Find(button, true).Single()).PerformClick();
            });
            delete.PerformClick();
        }
    }

    private static string[] VerifyComparison(Form comparison, double firstTotal)
    {
        var grid = (DataGridView)comparison.Controls.Find("dgvComparison", true).Single();
        var first = (TextBox)comparison.Controls.Find("tbAlternativeCapacity", true).Single();
        var second = (TextBox)comparison.Controls.Find("tbAdditionalCapacity", true).Single();
        var compare = (Button)comparison.Controls.Find("btnCompare", true).Single();
        var error = (Label)comparison.Controls.Find("lblValidation", true).Single();
        compare.PerformClick();
        Check(error.Visible && !grid.Visible, "Comparison requires an alternative capacity");
        first.Text = "2";
        compare.PerformClick();
        Check(error.Visible && error.Text.Contains("berbeda") && !grid.Visible, "Comparison rejects the original capacity as an alternative");
        first.Text = "4,00";
        compare.PerformClick();
        Check(grid.Visible && grid.Rows.Count == 12 && grid.Columns.Count == 3
            && comparison.Controls.Find("lblComparisonTotal0", true).Single().Text == firstTotal.ToString("N2", DisplayFormat.Culture),
            "Two-way comparison shows the original result and all twelve months");
        var annual = comparison.Controls.Find("lblComparisonTotal0", true).Single();
        Check(annual.RectangleToScreen(annual.ClientRectangle).Bottom < grid.RectangleToScreen(grid.ClientRectangle).Top,
            "The annual estimates appear before monthly detail");
        var values = grid.Rows.Cast<DataGridViewRow>().SelectMany(row => row.Cells.Cast<DataGridViewCell>())
            .Select(cell => cell.Value?.ToString() ?? "").ToArray();
        second.Text = "5.5";
        Check(!grid.Visible && grid.Rows.Count == 0, "Editing a capacity clears the previous comparison");
        compare.PerformClick();
        Check(grid.Visible && grid.Rows.Count == 12 && grid.Columns.Count == 4
            && grid.Columns[3].HeaderText == "5,5 kWp", "A third capacity accepts a decimal point and retains input order");
        second.Text = "10000";
        compare.PerformClick();
        var total = comparison.Controls.Find("lblComparisonTotal2", true).Single();
        Check(grid.Rows.Count == 12 && grid.Columns[3].HeaderText == "10000 kWp"
            && total.Visible && total.Text.Length > 8 && total.AccessibleName!.Contains("10000 kWp"),
            "The annual summary associates a large total with its capacity and keeps all months");

        var window = comparison.TopLevelControl as Form ?? throw new InvalidOperationException("Comparison is not hosted in a window.");
        var originalSize = window.Size;
        window.Size = window.MinimumSize;
        Application.DoEvents();
        var viewport = comparison.Controls.OfType<Panel>().Single();
        Check(!viewport.HorizontalScroll.Visible && viewport.VerticalScroll.Visible
            && grid.DisplayedRowCount(false) == 12,
            "The compact comparison can scroll vertically to all monthly rows without horizontal scrolling");
        window.Size = originalSize;
        viewport.AutoScrollPosition = System.Drawing.Point.Empty;
        return values;
    }

    private static void WaitFor(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition() && elapsed.Elapsed < TimeSpan.FromSeconds(18))
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        if (!condition()) throw new TimeoutException("The desktop did not reach the expected state.");
    }

    private sealed class NasaHandler : HttpMessageHandler
    {
        private TaskCompletionSource<HttpResponseMessage> pending = null!;
        internal int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return pending.Task.WaitAsync(cancellationToken);
        }

        internal void Complete(HttpStatusCode status)
        {
            const string data = """
                {
                  "properties": { "parameter": { "ALLSKY_SFC_SW_DWN": {
                    "JAN": 5, "FEB": 5, "MAR": 5, "APR": 5, "MAY": 5, "JUN": 5,
                    "JUL": 5, "AUG": 5, "SEP": 5, "OCT": 5, "NOV": 5, "DEC": 5
                  } } },
                  "parameters": { "ALLSKY_SFC_SW_DWN": { "units": "kW-hr/m^2/day" } }
                }
                """;
            pending.SetResult(new HttpResponseMessage(status) { Content = new StringContent(data) });
        }
    }
}
