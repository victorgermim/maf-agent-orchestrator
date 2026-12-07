using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Ports.Contracts;

namespace MafOrchestrator.Server.Adapters.Outbound.Tools;

public static partial class HttpTemplateHelper
{
    [GeneratedRegex(@"\{\{([a-zA-Z0-9_.-]+)\}\}")]
    private static partial Regex PlaceholderRegex();

    public static HttpMethod ToHttpMethod(HttpToolMethod method) => method switch
    {
        HttpToolMethod.POST => HttpMethod.Post,
        HttpToolMethod.PUT => HttpMethod.Put,
        HttpToolMethod.PATCH => HttpMethod.Patch,
        HttpToolMethod.DELETE => HttpMethod.Delete,
        _ => HttpMethod.Get
    };

    public static string SubstituteText(
        string template,
        IReadOnlyDictionary<string, object?> vars,
        bool urlEncodeValues)
        => PlaceholderRegex().Replace(template, match =>
        {
            var key = match.Groups[1].Value;
            if (!vars.TryGetValue(key, out var raw) || raw is null) return string.Empty;
            var str = Convert.ToString(raw, CultureInfo.InvariantCulture) ?? string.Empty;
            return urlEncodeValues ? Uri.EscapeDataString(str) : str;
        });

    public static string SubstituteJsonBody(
        string template,
        IReadOnlyDictionary<string, object?> vars)
        => PlaceholderRegex().Replace(template, match =>
        {
            var key = match.Groups[1].Value;
            if (!vars.TryGetValue(key, out var raw) || raw is null) return string.Empty;
            if (raw is string s) return JsonEncodedText.Encode(s).ToString();
            return raw is bool b
                ? (b ? "true" : "false")
                : Convert.ToString(raw, CultureInfo.InvariantCulture) ?? string.Empty;
        });

    public static void ApplyAuthHeadersAndQuery(
        HttpRequestMessage request,
        UriBuilder uriBuilder,
        ToolAuthType authType,
        AuthConfigPayload? auth)
    {
        if (authType == ToolAuthType.None || auth is null) return;

        if (authType == ToolAuthType.ApiKeyQuery && !string.IsNullOrWhiteSpace(auth.ApiKeyValue))
        {
            var qName = string.IsNullOrWhiteSpace(auth.ApiKeyName) ? "api_key" : auth.ApiKeyName.Trim();
            var sep = string.IsNullOrWhiteSpace(uriBuilder.Query) ? "" : "&";
            uriBuilder.Query = $"{uriBuilder.Query.TrimStart('?')}{sep}{Uri.EscapeDataString(qName)}={Uri.EscapeDataString(auth.ApiKeyValue.Trim())}";
            return;
        }

        foreach (var kv in BuildAuthHeaders(authType, auth))
        {
            request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
        }
    }

    public static Dictionary<string, string> BuildAuthHeaders(ToolAuthType authType, AuthConfigPayload? auth)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (authType == ToolAuthType.None || auth is null) return headers;

        switch (authType)
        {
            case ToolAuthType.Bearer when !string.IsNullOrWhiteSpace(auth.BearerToken):
                headers["Authorization"] = $"Bearer {auth.BearerToken.Trim()}";
                break;
            case ToolAuthType.ApiKeyHeader when !string.IsNullOrWhiteSpace(auth.ApiKeyValue):
                headers[string.IsNullOrWhiteSpace(auth.ApiKeyName) ? "X-API-Key" : auth.ApiKeyName.Trim()] = auth.ApiKeyValue.Trim();
                break;
            case ToolAuthType.Basic when !string.IsNullOrWhiteSpace(auth.Username):
                var cred = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{auth.Username}:{auth.Password ?? string.Empty}"));
                headers["Authorization"] = $"Basic {cred}";
                break;
            case ToolAuthType.CustomHeaders when auth.CustomHeaders is { Count: > 0 }:
                foreach (var h in auth.CustomHeaders.Where(c => !string.IsNullOrWhiteSpace(c.Key)))
                {
                    headers[h.Key.Trim()] = h.Value;
                }
                break;
        }

        return headers;
    }

    public static Uri ApplyQueryAuth(Uri uri, ToolAuthType authType, AuthConfigPayload? auth)
    {
        if (authType != ToolAuthType.ApiKeyQuery || auth is null || string.IsNullOrWhiteSpace(auth.ApiKeyValue))
        {
            return uri;
        }

        var ub = new UriBuilder(uri);
        var qName = string.IsNullOrWhiteSpace(auth.ApiKeyName) ? "api_key" : auth.ApiKeyName.Trim();
        var sep = string.IsNullOrWhiteSpace(ub.Query) ? "" : "&";
        ub.Query = $"{ub.Query.TrimStart('?')}{sep}{Uri.EscapeDataString(qName)}={Uri.EscapeDataString(auth.ApiKeyValue.Trim())}";
        return ub.Uri;
    }

    public static async Task EnsureTargetAllowedAsync(Uri uri, bool allowPrivateNetworkTargets, CancellationToken ct)
    {
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Only http:// and https:// targets are permitted.");

        if (allowPrivateNetworkTargets) return;

        if (uri.IsLoopback || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Private/loopback network targets are disabled by security policy.");

        if (IPAddress.TryParse(uri.Host, out var ip))
        {
            if (IsPrivateOrReserved(ip))
                throw new InvalidOperationException("Private/loopback IP targets are disabled by security policy.");
            return;
        }

        var addresses = await Dns.GetHostAddressesAsync(uri.Host, ct);
        if (addresses.Any(IsPrivateOrReserved))
            throw new InvalidOperationException($"Host '{uri.Host}' resolves to a private or reserved network address.");
    }

    private static bool IsPrivateOrReserved(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
            return true;

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return true;
            return (ip.GetAddressBytes()[0] & 0xfe) == 0xfc;
        }

        var b = ip.GetAddressBytes();
        return b[0] switch
        {
            0 or 10 or 127 => true,
            169 when b[1] == 254 => true,
            172 when b[1] is >= 16 and <= 31 => true,
            192 when b[1] == 168 => true,
            100 when b[1] is >= 64 and <= 127 => true,
            _ => false
        };
    }
}
