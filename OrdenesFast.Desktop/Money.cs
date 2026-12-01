using System.Globalization;

namespace OrdenesFast.Desktop;

internal static class Money
{
    public static string Text(decimal amount)=>"$"+amount.ToString("N2",CultureInfo.InvariantCulture);
}
