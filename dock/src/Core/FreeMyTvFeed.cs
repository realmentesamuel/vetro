using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Launcher.Core
{
    internal sealed class FreeMyTvSettings
    {
        public bool Enabled = true;
        public string City = "", Country = "BR", Region = "BR", Key = "";

        public static FreeMyTvSettings Read(string path)
        {
            var settings = new FreeMyTvSettings();
            if (!File.Exists(path)) return settings;
            foreach (string line in File.ReadLines(path))
            {
                int split = line.IndexOf('=');
                if (split < 1) continue;
                string value = line.Substring(split + 1).Trim();
                switch (line.Substring(0, split).Trim())
                {
                    case "enabled": settings.Enabled = !value.Equals("false", StringComparison.OrdinalIgnoreCase); break;
                    case "city": if (value.Length <= 100) settings.City = value; break;
                    case "country": if (Regex.IsMatch(value, "^[A-Za-z]{2}$")) settings.Country = value.ToUpperInvariant(); break;
                    case "tmdb_region": if (Regex.IsMatch(value, "^[A-Za-z]{2}$")) settings.Region = value.ToUpperInvariant(); break;
                    case "tmdb_key": if (Regex.IsMatch(value, "^[A-Za-z0-9_.-]{1,512}$")) settings.Key = value; break;
                }
            }
            return settings;
        }
    }

    internal sealed class FreeMyTvPick
    {
        public readonly string Title, Provider, Year, Artwork;
        public readonly AppEntry App;
        public FreeMyTvPick(string title, string provider, string year, string artwork, AppEntry app)
        {
            Title = title; Provider = provider; Year = year; Artwork = artwork; App = app;
        }
    }

    internal sealed class FreeMyTvFeed
    {
        internal const string MovieDiscovery = "https://api.themoviedb.org/3/discover/movie";
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(7), MaxResponseContentBufferSize = 2 * 1024 * 1024 };
        private static readonly (int Id, string Name, string Match)[] Providers =
        {
            (8, "Netflix", "netflix"), (119, "Prime Video", "primevideo|amazonvideo"),
            (337, "Disney+", "disney"), (1899, "HBO Max", "hbomax|^max$"),
            (350, "Apple TV", "appletv"), (531, "Paramount+", "paramount"),
            (307, "Globoplay", "globoplay"), (283, "Crunchyroll", "crunchyroll"),
            (167, "Claro tv+", "clarotv")
        };

        private readonly FreeMyTvSettings _settings;
        private readonly string _cache;

        public FreeMyTvFeed(FreeMyTvSettings settings, string cache)
        {
            _settings = settings;
            _cache = cache;
        }

        public async Task<string> Weather()
        {
            if (_settings.City.Length == 0) return "Configure a cidade";
            try
            {
                string query = Uri.EscapeDataString(_settings.City);
                using var places = await Json("https://geocoding-api.open-meteo.com/v1/search?name=" + query
                    + "&count=1&language=pt&countryCode=" + _settings.Country);
                var place = places.RootElement.GetProperty("results")[0];
                string coordinates = "latitude=" + place.GetProperty("latitude").GetRawText()
                    + "&longitude=" + place.GetProperty("longitude").GetRawText();
                using var forecast = await Json("https://api.open-meteo.com/v1/forecast?" + coordinates + "&current=temperature_2m,weather_code");
                var current = forecast.RootElement.GetProperty("current");
                int code = current.GetProperty("weather_code").GetInt32();
                string condition = code == 0 ? "Céu limpo" : code <= 3 ? "Nuvens" : code <= 48 ? "Névoa"
                    : code >= 95 ? "Trovoadas" : code >= 71 && code <= 77 ? "Neve" : "Chuva";
                return _settings.City + "   ·   " + current.GetProperty("temperature_2m").GetDouble().ToString("0", CultureInfo.InvariantCulture) + " °C   ·   " + condition;
            }
            catch (Exception) { return null; }
        }

        public async Task<FreeMyTvPick[]> Picks(AppEntry[] apps)
        {
            if (_settings.Key.Length == 0) return Array.Empty<FreeMyTvPick>();
            try
            {
                var available = Providers.Select(p => (p.Id, p.Name, App: apps.FirstOrDefault(a => a.AppId != null &&
                    Regex.IsMatch(Regex.Replace(a.Label, "[^A-Za-z0-9]", "").ToLowerInvariant(), p.Match))))
                    .Where(p => p.App != null).ToArray();
                if (available.Length == 0) return Array.Empty<FreeMyTvPick>();

                // Query each represented service once and reuse its results for any other slot from that service.
                var output = new List<FreeMyTvPick>(3);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string apiKey = _settings.Key.Length <= 32 ? "&api_key=" + Uri.EscapeDataString(_settings.Key) : "";
                int services = Math.Min(3, available.Length);
                for (int i = 0; i < services; i++)
                {
                    var service = available[i];
                    int target = i == services - 1 ? 3 : output.Count + 1;
                    string query = "?language=pt-BR&sort_by=popularity.desc&include_adult=false&with_watch_monetization_types=flatrate"
                        + "&watch_region=" + _settings.Region + "&with_watch_providers=" + service.Id;
                    using var list = await Json(MovieDiscovery + query + apiKey,
                        apiKey.Length == 0 ? _settings.Key : null);
                    foreach (var item in list.RootElement.GetProperty("results").EnumerateArray())
                    {
                        string title = item.GetProperty("title").GetString();
                        string image = item.GetProperty("backdrop_path").GetString();
                        if (string.IsNullOrWhiteSpace(title) || image == null || !Regex.IsMatch(image, "^/[A-Za-z0-9]+\\.jpg$", RegexOptions.IgnoreCase)
                            || !seen.Add(title)) continue;
                        string artwork = await Artwork(image);
                        string date = item.TryGetProperty("release_date", out var release) ? release.GetString() : null;
                        string year = DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                            ? at.ToString("yyyy", CultureInfo.InvariantCulture) : "";
                        output.Add(new FreeMyTvPick(title, service.Name, year, artwork, service.App));
                        if (output.Count == target) break;
                    }
                }
                return output.ToArray();
            }
            catch (Exception) { return null; } // Preserve the last successful result and never log request URLs.
        }

        private async Task<string> Artwork(string path)
        {
            try
            {
                Directory.CreateDirectory(_cache);
                string file = Path.Combine(_cache, path.Substring(1));
                if (!File.Exists(file))
                {
                    byte[] bytes = await Http.GetByteArrayAsync("https://image.tmdb.org/t/p/w780" + path);
                    if (bytes.Length < 3 || bytes[0] != 255 || bytes[1] != 216 || bytes[2] != 255) return null;
                    File.WriteAllBytes(file + ".new", bytes);
                    File.Move(file + ".new", file, true);
                }
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
                foreach (var old in new DirectoryInfo(_cache).EnumerateFiles("*.jpg").OrderByDescending(f => f.LastWriteTimeUtc).Skip(12)) old.Delete();
                return file;
            }
            catch (Exception) { return null; }
        }

        private static async Task<JsonDocument> Json(string url, string bearer = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (bearer != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            using var response = await Http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        }
    }
}
