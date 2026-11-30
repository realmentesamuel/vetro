using System.Linq;
using Launcher.Core;

namespace Launcher.Tests
{
    internal static class FreeMyTvTests
    {
        public static void Run()
        {
            T.Run("Free My TV: Home without feeds, horizontal paging and app launch", () =>
            {
                var model = new FreeMyTvHome { Favorites = Enumerable.Range(0, 9).Select(i => App("App " + i)).ToArray() };
                model.Reset();
                T.Eq(model.Row, 2, "favorites ready without network results");
                for (int i = 0; i < 7; i++) model.Key("Right", out _);
                T.Eq(model.First, 2, "six visible apps include the focused item");
                T.Eq(model.Key("Return", out AppEntry entry), HomeAction.Launch, "OK opens app");
                T.Eq(entry, model.Favorites[7], "visible app is the launched entry");
                model.Key("Up", out _);
                T.Eq(model.Row, 0, "skip an empty recommendations row");
                model.Column = 0;
                T.Eq(model.Key("Return", out _), HomeAction.LiveTv, "TV icon uses the live TV input");
                model.Column = 1;
                T.Eq(model.Key("Return", out _), HomeAction.Inputs, "reuse Vetro sources");
                model.Key("Down", out _);
                model.Key("Down", out _);
                T.Eq(model.Key("Return", out _), HomeAction.Apps, "reuse Vetro catalog and favorites editor");
                model.Key("Right", out _);
                T.Eq(model.Key("Return", out _), HomeAction.Samsung, "keep the original Home accessible");
            });

            T.Run("Free My TV: remote search, accents and returning from the keyboard", () =>
            {
                var model = new FreeMyTvHome { Apps = new[] { App("Áudio"), App("Vídeo") } };
                model.Reset();
                model.Key("Down", out _);
                model.Key("Return", out _);
                T.True(model.Searching, "search page opens");
                model.Key("Return", out _);
                T.Eq(model.Query, "A", "OK types the highlighted character");
                T.Eq(model.Results.Single().Label, "Áudio", "ignore diacritics in app names");
                for (int i = 0; i < 4; i++) model.Key("Down", out _);
                T.Eq(model.Key("Return", out AppEntry entry), HomeAction.Launch, "search result is actionable");
                T.Eq(entry.Label, "Áudio", "same entry as catalog");
                model.Key("XF86Back", out _);
                T.True(!model.Searching && model.IsFocused(3, 0), "Back returns to the Search button");
            });

            T.Run("Free My TV: YouTube Home tile prefers the installed TizenTube app", () =>
            {
                var tube = new AppEntry("tizentube", "TizenTube", "fake.TizenTube", null);
                var stock = new AppEntry("youtube", "YouTube", "9Ur5IzDKqV.TizenYouTube", null);
                var kids = new AppEntry("youtubekids", "YouTube Kids", "fixture.YouTubeKids", null);
                var row = new[] { App("Netflix"), stock, kids };
                T.True(FreeMyTvHome.HomeFavorites(row, row).SequenceEqual(row), "original row when TizenTube is absent");
                var favorites = FreeMyTvHome.HomeFavorites(row, new[] { stock, tube, kids });
                T.True(favorites.SequenceEqual(new[] { row[0], tube, kids }), "own tile replaces stock YouTube and leaves YouTube Kids");
                T.Eq(FreeMyTvHome.HomeFavorites(new[] { row[0], kids }, new[] { tube })[2], tube, "pin it even when the original tile is absent");
                var model = new FreeMyTvHome { Favorites = favorites };
                model.Reset();
                model.Key("Right", out _);
                T.Eq(model.Key("Return", out AppEntry entry), HomeAction.Launch, "YouTube-branded tile launches an app");
                T.Eq(entry.AppId, tube.AppId, "launch ID is TizenTube's");
            });

            T.Run("Free My TV: local greeting changes at 05:00, noon and 18:00", () =>
            {
                var midnight = new System.DateTime(2026, 11, 30);
                T.Eq(FreeMyTvHome.Greeting(midnight.AddHours(4).AddMinutes(59)), "Boa noite", "before 05:00");
                T.Eq(FreeMyTvHome.Greeting(midnight.AddHours(5)), "Bom dia", "at 05:00");
                T.Eq(FreeMyTvHome.Greeting(midnight.AddHours(12)), "Boa tarde", "at noon");
                T.Eq(FreeMyTvHome.Greeting(midnight.AddHours(18)), "Boa noite", "at 18:00");
                T.True(FreeMyTvFeed.MovieDiscovery.EndsWith("/discover/movie"), "recommendations use the film endpoint");
            });

            T.Run("Free My TV: only the four corners of rectangular artwork are masked", () =>
            {
                var pixels = Enumerable.Repeat(0xffffffffU, 16 * 8).ToArray();
                IconPrep.RoundCorners(pixels, 16, 8, 3);
                T.True(pixels[0] < 0xffffffffU && pixels[127] == pixels[0], "opposite corner masks match");
                T.Eq(pixels[8], 0xffffffffU, "top center remains crisp");
                T.Eq(pixels[64], 0xffffffffU, "left center remains crisp");
            });
        }

        private static AppEntry App(string label) => new AppEntry("fixture", label, "app.fixture", null);
    }
}
