using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Launcher.Core
{
    internal enum HomeAction { None, Apps, LiveTv, Inputs, Settings, Samsung, Launch }

    internal sealed class FreeMyTvHome
    {
        public const int Columns = 6;
        public const string Keyboard = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ";
        public static readonly string[] Shortcuts = { "TV ao vivo", "Entradas", "Controles" };
        public static readonly string[] ShortcutIcons = { "live_tv", "hdmi", "settings" };
        public static readonly string[] ShelfLinks = { "Buscar", "Todos os apps", "Samsung Home" };
        private static readonly string[] Accents = { "ÀÁÂÃÄÅàáâãäå", "Çç", "ÈÉÊËèéêë", "ÌÍÎÏìíîï", "Ññ", "ÒÓÔÕÖØòóôõöø", "ÙÚÛÜùúûü", "ÝŸýÿ" };
        private const string BaseLetters = "ACEINOUY";
        public static Box Shortcut(int i) => B(1236 + i * 208, 79, 196, 66);
        public static Box ShelfLink(int i) => B(1202 + i * 218, 988, 210, 46);
        public static Box Card(int i) => B(72 + i * 600, 312, 576, 420);
        public static Box Tile(int i) => B(72 + i * 300, 826, 276, 136);
        public static Box B(int x, int y, int w, int h) => new Box { X = x, Y = y, W = w, H = h };

        public AppEntry[] Favorites = Array.Empty<AppEntry>(), Apps = Array.Empty<AppEntry>();
        public FreeMyTvPick[] Picks = Array.Empty<FreeMyTvPick>();
        public string Weather = "", Query = "";
        public int Row, Column, First;
        public bool Searching;

        private AppEntry[] _resultApps, _results;
        private string _resultQuery;

        public AppEntry[] Results
        {
            get
            {
                if (Query.Length == 0) return Apps;
                if (_resultApps != Apps || _resultQuery != Query)
                {
                    string term = Fold(Query.Trim());
                    _results = Apps.Where(app => Fold(app.Label).Contains(term)).ToArray();
                    _resultQuery = Query;
                    _resultApps = Apps;
                }
                return _results;
            }
        }
        public AppEntry[] RowApps => Searching ? Results : Favorites;
        public bool IsFocused(int row, int column) => Row == row && Column == column;

        public static bool IsTizenTube(AppEntry app) => app.AppId != null &&
            (app.AppId.IndexOf("TizenTube", StringComparison.OrdinalIgnoreCase) >= 0 ||
             app.Label.IndexOf("TizenTube", StringComparison.OrdinalIgnoreCase) >= 0);

        private static bool IsYouTube(AppEntry app) =>
            app.Label.Trim().Equals("YouTube", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(app.AppId, "9Ur5IzDKqV.TizenYouTube", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(app.AppId, "com.samsung.tv.cobalt-yt", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(app.AppId, "111299001912.YouTube", StringComparison.OrdinalIgnoreCase);

        public static AppEntry[] HomeFavorites(AppEntry[] row, AppEntry[] apps)
        {
            var favorites = Array.FindAll(row, app => !app.IsSystem);
            var tube = Array.Find(favorites, IsTizenTube) ?? Array.Find(apps, IsTizenTube);
            if (tube == null) return favorites;

            var result = new List<AppEntry>(favorites.Length + 1);
            bool placed = false;
            foreach (var app in favorites)
            {
                if (IsYouTube(app) || IsTizenTube(app))
                {
                    if (!placed) { result.Add(tube); placed = true; }
                }
                else result.Add(app);
            }
            if (!placed) result.Insert(Math.Min(result.Count, 2), tube);
            else if (result.IndexOf(tube) >= Columns) { result.Remove(tube); result.Insert(2, tube); }
            return result.ToArray();
        }

        public static string Greeting(DateTime localTime)
        {
            int hour = localTime.Hour;
            if (hour < 5 || hour >= 18) return "Boa noite";
            return hour < 12 ? "Bom dia" : "Boa tarde";
        }

        public void Reset()
        {
            Searching = false;
            Query = "";
            Row = Favorites.Length == 0 ? 0 : 2;
            Column = First = 0;
        }

        private int Count(int row)
        {
            if (Searching) return row == 1 ? 40 : Results.Length;
            switch (row)
            {
                case 0: return Shortcuts.Length;
                case 1: return Picks.Length;
                case 2: return Favorites.Length;
                default: return ShelfLinks.Length;
            }
        }

        public HomeAction Key(string key, out AppEntry selected)
        {
            selected = null;
            int oldRow = Row;
            switch (key)
            {
                case "Escape": case "XF86Back":
                    if (Searching) { Reset(); Row = 3; }
                    return HomeAction.None;
                case "Left": if (!Searching || Row != 1 || Column % 10 > 0) Column--; break;
                case "Right": if (!Searching || Row != 1 || Column % 10 < 9) Column++; break;
                case "Up":
                    if (Searching && Row == 1) { Column -= 10; break; }
                    if (!Searching)
                    {
                        while (Row > 0) { Row--; if (Count(Row) > 0) break; }
                    }
                    else if (Row > 1) Row--;
                    if (Searching && oldRow == 2) Column = 30 + Math.Min(Column, 9);
                    break;
                case "Down":
                    if (Searching && Row == 1 && Column < 30) { Column += 10; break; }
                    if (!Searching)
                    {
                        while (Row < 3) { Row++; if (Count(Row) > 0) break; }
                    }
                    else if (Row < 2) Row++;
                    if (Count(Row) == 0) Row = oldRow;
                    if (Searching && Row == 2) Column %= 10;
                    break;
                case "Return": case "KP_Enter": case "Select":
                    if (Row == 0)
                    {
                        switch (Column)
                        {
                            case 0: return HomeAction.LiveTv;
                            case 1: return HomeAction.Inputs;
                            case 2: return HomeAction.Settings;
                        }
                    }
                    else if (Row == 1 && Searching)
                    {
                        if (Column == 39) Query = Query.Length == 0 ? "" : Query.Substring(0, Query.Length - 1);
                        else if (Column < 37 && Query.Length < 24) Query += Keyboard[Column];
                        else if (Column == 37) Query = "";
                        else if (Column == 38 && Results.Length > 0) { Row = 2; Column = 0; }
                        First = 0;
                    }
                    else if (Row == 1 && Column < Picks.Length) selected = Picks[Column].App;
                    else if (Row == 2 && Column < RowApps.Length) selected = RowApps[Column];
                    else if (Row == 3)
                    {
                        if (Column == 1) return HomeAction.Apps;
                        if (Column == 2) return HomeAction.Samsung;
                        Searching = true;
                        Row = 1;
                        First = Column = 0;
                    }
                    if (selected != null) return HomeAction.Launch;
                    break;
            }
            Column = Math.Max(0, Math.Min(Column, Count(Row) - 1));
            if (Row == 2) First = Math.Max(0, Math.Min(Column, Math.Max(First, Column - Columns + 1)));
            return HomeAction.None;
        }

        public static string KeyLabel(int i) => i == 37 ? "Limpar" : i == 38 ? "Ver" : i == 39 ? "⌫"
            : Keyboard[i] == ' ' ? "␣" : Keyboard[i].ToString();

        private static string Fold(string value)
        {
            var result = new StringBuilder();
            // The TV's .NET runtime uses invariant globalization, so bundled ICU normalization is unavailable.
            foreach (char c in value)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                int group = 0;
                if (c < 128) group = Accents.Length;
                else while (group < Accents.Length && Accents[group].IndexOf(c) < 0) group++;
                result.Append(group == Accents.Length ? char.ToUpperInvariant(c) : BaseLetters[group]);
            }
            return result.ToString();
        }
    }
}
