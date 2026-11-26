using System.Globalization;

namespace STM.Helpers;

public static class Money
{
    private static readonly CultureInfo India = new("en-IN");

    public static string Inr(decimal value) => "Rs. " + value.ToString("N0", India);
    public static string Inr(decimal? value) => value.HasValue ? Inr(value.Value) : "-";

    public static string Hours(decimal hours) => hours.ToString("0.#", CultureInfo.InvariantCulture) + " h";
}