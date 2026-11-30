using System.Globalization;

namespace SolarScope;

internal static class CapacityInput
{
    internal const string ErrorMessage = "Masukkan kapasitas antara 0,01 dan 10.000 kWp, maksimal dua angka desimal. Gunakan koma atau titik sebagai pemisah desimal.";

    internal static bool TryParse(string text, out decimal value) =>
        decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value)
        && value >= 0.01m && value <= 10000m
        && decimal.Round(value, 2) == value;
}
