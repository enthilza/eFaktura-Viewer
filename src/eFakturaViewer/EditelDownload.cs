using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace eFakturaViewer;

internal static class EditelDownload
{
    static readonly Uri Page = new("https://www.editelgroup.com/sk/infocentrum/technicka-podpora/");
    static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.All
    }) { Timeout = TimeSpan.FromSeconds(30) };

    static bool Trusted(Uri uri) => uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        uri.IdnHost is "www.editelgroup.com" or "editelgroup.com";

    internal static (Uri Link, Version Version) Find(string html)
    {
        // Kotva #c19301 sluzi prehliadacu na posun stranky. Subor vyhladame
        // podla nazvu aj po zmene poradia sekcii, 1.10 musi byt novsia nez 1.9.
        var links = new Dictionary<Uri, Version>();
        const string pattern = """<a\s[^<>]*?\bhref\s*=\s*["']([^"'<>]+)["']""";
        foreach (Match m in Regex.Matches(html, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
        {
            if (!Uri.TryCreate(Page, WebUtility.HtmlDecode(m.Groups[1].Value), out var uri) || !Trusted(uri)) continue;
            var file = Regex.Match(uri.AbsolutePath, @"/PEPPOL-BIS3\.0_SK_FMCG_version_v(\d+\.\d+(?:\.\d+)?)\.xlsx\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (file.Success && Version.TryParse(file.Groups[1].Value, out var version)) links[uri] = version;
        }
        if (links.Count == 0) throw new InvalidDataException();
        var latest = links.Values.Max()!;
        return (links.Single(x => x.Value == latest).Key, latest);
    }

    static async Task<byte[]> Get(Uri address, int limit, CancellationToken token)
    {
        return await UpdateTransport.Retry(async ct =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var url = address;
            for (int i = 0; i < 4; i++)
            {
                if (!Trusted(url)) throw new InvalidDataException();
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.UserAgent.ParseAdd("eFakturaViewer/" + typeof(App).Assembly.GetName().Version!.ToString(3));
                request.Headers.CacheControl = new() { NoCache = true };
                using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (response.StatusCode is (HttpStatusCode.Moved or HttpStatusCode.Redirect or HttpStatusCode.RedirectMethod
                    or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect) && response.Headers.Location is { } location)
                {
                    url = new Uri(url, location);
                    continue;
                }
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
                await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
                try { return await ReadLimited(stream, limit, timeout.Token); }
                catch (IOException e) { throw new HttpRequestException("Prerušené sťahovanie.", e); }
            }
            throw new InvalidDataException();
        }, token);
    }

    static async Task<byte[]> ReadLimited(Stream stream, int limit, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[32768];
        int read;
        while ((read = await stream.ReadAsync(chunk, token)) != 0)
        {
            if (buffer.Length + read > limit) throw new InvalidDataException();
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    internal static async Task<EditelMap> Check(string? file, CancellationToken token)
    {
        if (file != null)
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 32768, true);
            return EditelWorkbook.Read(await ReadLimited(stream, EditelWorkbook.MaxBytes, token), token);
        }
        string html = Encoding.UTF8.GetString(await Get(Page, 2 * 1024 * 1024, token));
        var (link, version) = Find(html);
        var map = EditelWorkbook.Read(await Get(link, EditelWorkbook.MaxBytes, token), token);
        if (map.Version != version) throw new InvalidDataException();
        return map;
    }
}
