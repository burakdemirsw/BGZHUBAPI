namespace Api.Common;

/// <summary>Loga yazılacak adres parametreleri: token, şifre gibi gizli değerler maskelenir.</summary>
public static class LogQueryString
{
    private const string Mask = "***";

    private static readonly HashSet<string> SecretNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "access_token", "accessToken", "refresh_token", "refreshToken", "token",
        "password", "secret", "key", "api_key", "apiKey", "signature",
    };

    public static string Get(HttpRequest request)
    {
        var query = request.QueryString.Value;
        if (string.IsNullOrEmpty(query))
            return string.Empty;

        var parts = query.TrimStart('?').Split('&');
        for (var i = 0; i < parts.Length; i++)
        {
            var separator = parts[i].IndexOf('=');
            if (separator > 0 && SecretNames.Contains(Uri.UnescapeDataString(parts[i][..separator])))
                parts[i] = $"{parts[i][..separator]}={Mask}";
        }

        return "?" + string.Join('&', parts);
    }
}
