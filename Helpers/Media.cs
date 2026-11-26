using Microsoft.AspNetCore.Mvc;

namespace STM.Helpers;

public static class Media
{
    public static string Image(IUrlHelper url, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return url.Content("~/images/placeholder.svg");
        if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return path;
        return url.Content("~" + (path.StartsWith('/') ? path : "/" + path));
    }
}