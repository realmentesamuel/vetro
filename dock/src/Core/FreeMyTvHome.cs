using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Launcher.Core
{
    internal enum HomeAction { None, Apps, Inputs, Settings, Samsung, Launch }

    internal sealed class FreeMyTvHome
    {
        public const int Columns = 6;
        public const string Keyboard = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ";
        public static readonly string[] Tabs = { "Início", "Todos os apps", "Entradas", "Buscar", "Controles", "Samsung Home" };
        private static readonly string[] Accents = { "ÀÁÂÃÄÅàáâãäå", "Çç", "ÈÉÊËèéêë", "ÌÍÎÏìíîï", "Ññ", "ÒÓÔÕÖØòóôõöø", "ÙÚÛÜùúûü", "ÝŸýÿ" };
        private const string BaseLetters = "ACEINOUY";
        public static readonly Box[] TabBoxes = { B(72, 194, 130, 58), B(214, 194, 212, 58), B(438, 194, 155, 58), B(605, 194, 145, 58), B(762, 194, 177, 58), B(951, 194, 212, 58) };
        public static Box Card(int i) => B(72 + i * 600, 336, 576, 360);
        public static Box Tile(int i) => B(72 + i * 300, 807, 276, 150);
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

        public void Reset()
        {
            Searching = false;
            Query = "";
            Row = Favorites.Length == 0 ? 0 : 2;
            Column = First = 0;
        }

        private int Count(int row) => Searching ? row == 1 ? 40 : Results.Length
            : row == 0 ? Tabs.Length : row == 1 ? Picks.Length : Favorites.Length;

        public HomeAction Key(string key, out AppEntry selected)
        {
            selected = null;
            int oldRow = Row;
            switch (key)
            {
                case "Escape": case "XF86Back":
                    if (Searching) { Reset(); Row = 0; Column = 3; }
                    return HomeAction.None;
                case "Left": if (!Searching || Row != 1 || Column % 10 > 0) Column--; break;
                case "Right": if (!Searching || Row != 1 || Column % 10 < 9) Column++; break;
                case "Up":
                    if (Searching && Row == 1) { Column -= 10; break; }
                    if (Row > 0) { Row--; if (!Searching && Row == 1 && Picks.Length == 0) Row--; }
                    if (Searching && oldRow == 2) Column = 30 + Math.Min(Column, 9);
                    break;
                case "Down":
                    if (Searching && Row == 1 && Column < 30) { Column += 10; break; }
                    if (Row < 2) { Row++; if (!Searching && Row == 1 && Picks.Length == 0) Row++; }
                    if (Count(Row) == 0) Row = oldRow;
                    if (Searching && Row == 2) Column %= 10;
                    break;
                case "Return": case "KP_Enter": case "Select":
                    if (Row == 0)
                    {
                        switch (Column)
                        {
                            case 0: if (Favorites.Length > 0) { Row = 2; First = Column = 0; } break;
                            case 1: return HomeAction.Apps;
                            case 2: return HomeAction.Inputs;
                            case 3: Searching = true; Row = 1; First = Column = 0; break;
                            case 4: return HomeAction.Settings;
                            case 5: return HomeAction.Samsung;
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
