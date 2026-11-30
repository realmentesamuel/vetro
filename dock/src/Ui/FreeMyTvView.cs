using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Launcher.Core;
using Launcher.Native;
using static Launcher.Core.FreeMyTvHome;

namespace Launcher.Ui
{
    internal sealed class FreeMyTvView
    {
        private readonly IntPtr _canvas, _clip;
        private readonly string _res;
        private readonly double _scale;
        private readonly int _left, _top;
        private readonly FreeMyTvFeed _feed;
        private readonly FreeMyTvSettings _settings;
        private readonly IntPtr _title, _weather, _clock, _section, _shelf, _hint;
        private readonly Slot[] _tabs = new Slot[Tabs.Length], _cards = new Slot[3], _tiles = new Slot[Columns], _keys = new Slot[40];
        private IntPtr _timer;
        private readonly Efl.TaskCb _refresh;
        private Task<string> _weatherTask;
        private Task<FreeMyTvPick[]> _picksTask;
        private AppEntry[] _requestedApps;
        private DateTime _nextWeather, _nextPicks;
        private string _lastClock;

        private sealed class Slot
        {
            public IntPtr Rim, Plate, Image, Label, Detail;
            public Box Area, ImageBox;
            public string Loaded, LastLabel, LastDetail;
            public AppEntry Entry;
            public bool HasImage, Drawn, Visible, Focus;
        }

        public FreeMyTvHome State { get; } = new FreeMyTvHome();
        public bool Visible { get; private set; }

        public FreeMyTvView(IntPtr win, int width, int height, string res, string cache, FreeMyTvSettings settings)
        {
            _canvas = Efl.evas_object_evas_get(win);
            _scale = Math.Min(width / 1920.0, height / 1080.0);
            _left = (width - Scale(1920)) / 2;
            _top = (height - Scale(1080)) / 2;
            _res = res;
            _settings = settings;
            _feed = new FreeMyTvFeed(settings, cache);
            _refresh = Refresh;
            State.Weather = settings.City.Length == 0 ? "Configure a cidade" : settings.City;

            _clip = Efl.evas_object_rectangle_add(_canvas);
            Efl.evas_object_color_set(_clip, 255, 255, 255, 255);
            Efl.evas_object_resize(_clip, width, height);
            var backdrop = Image();
            Efl.evas_object_image_file_set(backdrop, Path.Combine(res, "free-my-tv-bg.png"), null);
            Place(backdrop, B(0, 0, 1920, 1080));
            Efl.evas_object_show(backdrop);

            _title = Text(60, 0xF3F8FF, true);
            _weather = Text(26, 0xC4D8EF);
            _clock = Text(42, 0xF3F8FF, true);
            _section = Text(34, 0xF3F8FF, true);
            _shelf = Text(34, 0xF3F8FF, true);
            _hint = Text(22, 0xB8CAE2);
            for (int i = 0; i < _tabs.Length; i++) _tabs[i] = Build(TabBoxes[i], 29, 24, default);
            for (int i = 0; i < _cards.Length; i++)
            {
                var box = Card(i);
                _cards[i] = Build(box, 28, 29, B(box.X + 6, box.Y + 6, box.W - 12, 252));
            }
            for (int i = 0; i < _tiles.Length; i++)
            {
                var box = Tile(i);
                _tiles[i] = Build(box, 24, 24, B(box.X + 18, box.Y + 32, 86, 86));
            }
            for (int i = 0; i < _keys.Length; i++) _keys[i] = Build(B(72 + i % 10 * 146, 346 + i / 10 * 83, 132, 70), 19, 25, default);
        }

        public void SetCatalog(AppEntry[] favorites, AppEntry[] apps)
        {
            State.Apps = Array.FindAll(apps, a => !a.IsSystem);
            State.Picks = Array.Empty<FreeMyTvPick>();
            _nextPicks = DateTime.MinValue;
            SetFavorites(favorites);
        }

        public void SetFavorites(AppEntry[] favorites)
        {
            State.Favorites = Array.FindAll(favorites, a => !a.IsSystem);
            State.Reset();
            Render();   // Warm the first six icons before Home maps the window.
        }

        public void Show(bool reset)
        {
            if (reset) State.Reset();
            Visible = true;
            Render();
            Efl.evas_object_show(_clip);
            if (_timer == IntPtr.Zero) _timer = Efl.ecore_timer_add(0.3, _refresh, IntPtr.Zero);
        }

        public void Hide()
        {
            Visible = false;
            Efl.evas_object_hide(_clip);
            if (_timer != IntPtr.Zero) { Efl.ecore_timer_del(_timer); _timer = IntPtr.Zero; }
        }

        private byte Refresh(IntPtr unused)
        {
            try { PollFeeds(); }
            catch (Exception) { /* A feed or artwork failure must never cross back into Ecore. */ }
            double interval = _weatherTask != null || _picksTask != null ? 0.35 : 10.0;
            _timer = Efl.ecore_timer_add(interval, _refresh, IntPtr.Zero);
            return 0;
        }

        private void PollFeeds()
        {
            var now = DateTime.UtcNow;
            if (_weatherTask == null && now >= _nextWeather)
            {
                _weatherTask = Task.Run(_feed.Weather);
                _nextWeather = now.AddMinutes(20);
            }
            if (_picksTask == null && now >= _nextPicks)
            {
                var apps = State.Apps;
                _requestedApps = apps;
                _picksTask = Task.Run(() => _feed.Picks(apps));
                _nextPicks = now.AddHours(2);
            }
            bool changed = false;
            if (_weatherTask != null && _weatherTask.IsCompleted)
            {
                string result = _weatherTask.Status == TaskStatus.RanToCompletion ? _weatherTask.Result : null;
                if (result == null) _nextWeather = now.AddMinutes(2);
                else { State.Weather = result; changed = true; }
                _weatherTask = null;
            }
            if (_picksTask != null && _picksTask.IsCompleted)
            {
                var result = _picksTask.Status == TaskStatus.RanToCompletion ? _picksTask.Result : null;
                if (_requestedApps != State.Apps) _nextPicks = now;
                else if (result == null) _nextPicks = now.AddMinutes(2);
                else { State.Picks = result; changed = true; }
                _picksTask = null;
            }
            if (changed) Render();
            else Clock();
        }

        public void Render()
        {
            Label(_title, State.Searching ? "Buscar apps" : "Free My TV", B(72, 72, 900, 80));
            Label(_weather, State.Weather, B(1078, 84, 530, 56), true);
            Clock();
            Label(_section, State.Searching ? (State.Query.Length == 0 ? "Digite o nome de um app" : State.Query) : "Para assistir", B(72, 271, 1700, 57));
            var apps = State.RowApps;
            Label(_shelf, State.Searching ? (apps.Length == 0 ? "Nenhum app encontrado" : "Resultados") : "Favoritos", B(72, 737, 1700, 60));
            Label(_hint, State.Searching ? "Voltar   ·   Início" : "Segure OK para editar os favoritos", B(72, 985, 1760, 48));

            for (int i = 0; i < _tabs.Length; i++)
                Set(_tabs[i], Tabs[i], null, !State.Searching && State.IsFocused(0, i), !State.Searching);
            for (int i = 0; i < _keys.Length; i++)
                Set(_keys[i], KeyLabel(i), null, State.Searching && State.IsFocused(1, i), State.Searching);
            for (int i = 0; i < _cards.Length; i++)
            {
                var pick = i < State.Picks.Length ? State.Picks[i] : null;
                string placeholder = i > 0 ? "" : _settings.Key.Length == 0 ? "Configure a chave TMDB" : "Aguardando recomendações";
                Set(_cards[i], pick?.Title ?? placeholder, pick?.Provider, State.IsFocused(1, i), !State.Searching);
                SetArtwork(_cards[i], pick?.Artwork);
            }
            for (int i = 0; i < _tiles.Length; i++)
            {
                int index = i + State.First;
                var app = index < apps.Length ? apps[index] : null;
                Set(_tiles[i], app?.Label ?? "", null, State.IsFocused(2, index), app != null);
                SetIcon(_tiles[i], app);
            }
        }

        private void Clock()
        {
            string time = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (_lastClock == time) return;
            _lastClock = time;
            Label(_clock, time, B(1630, 70, 218, 75), true);
        }

        private Slot Build(Box area, int radius, int font, Box imageBox)
        {
            var slot = new Slot { Area = area, ImageBox = imageBox };
            slot.Rim = Slice("pill_rim", Design.RimSlice, radius + 2);
            slot.Plate = Slice("pill_bg", Design.SheetSlice, radius);
            Place(slot.Rim, area);
            Place(slot.Plate, B(area.X + 2, area.Y + 2, area.W - 4, area.H - 4));
            if (imageBox.W != 0) { slot.Image = Image(); Place(slot.Image, imageBox); }
            slot.Label = Text(font, 0xF3F8FF, true);
            slot.Detail = Text(22, 0xBED4ED);
            return slot;
        }

        private void Set(Slot slot, string label, string detail, bool focus, bool visible)
        {
            if (slot.Drawn && slot.LastLabel == label && slot.LastDetail == detail && slot.Focus == focus && slot.Visible == visible) return;
            slot.Drawn = true;
            slot.LastLabel = label;
            slot.LastDetail = detail;
            slot.Focus = focus;
            slot.Visible = visible;
            var box = slot.Area;
            Tone(slot.Rim, focus ? 0xD2EEFF : 0x8DACC6, focus ? 255 : 148);
            Tone(slot.Plate, focus ? 0xA2D6FF : 0xACC5F2, 255);
            Box text = slot.Image == IntPtr.Zero ? B(box.X + 15, box.Y, box.W - 28, box.H)
                : box.H > 200 ? B(box.X + 20, box.Y + 266, box.W - 40, 41)
                : B(box.X + 115, box.Y, box.W - 126, box.H);
            Label(slot.Label, label, text);
            Label(slot.Detail, detail ?? "", B(box.X + 20, box.Y + box.H - 52, box.W - 40, 40));
            VisibleObject(slot.Rim, visible); VisibleObject(slot.Plate, visible);
            VisibleObject(slot.Label, visible); VisibleObject(slot.Detail, visible && detail != null);
            if (slot.Image != IntPtr.Zero) VisibleObject(slot.Image, visible && slot.HasImage);
        }

        private void SetIcon(Slot slot, AppEntry app)
        {
            if (ReferenceEquals(app, slot.Entry)) return;
            slot.Entry = app;
            slot.HasImage = false;
            if (app != null)
            {
                if (app.IconPath != null)
                    slot.HasImage = Dock.PutRegistryIcon(slot.Image, app.IconPath, 96, false, out _, out _) != null;
                if (!slot.HasImage)
                {
                    Efl.evas_object_image_file_set(slot.Image, Path.Combine(_res, "icons", app.Slug + ".png"), null);
                    slot.HasImage = Efl.evas_object_image_load_error_get(slot.Image) == Efl.EvasLoadErrorNone;
                }
            }
            VisibleObject(slot.Image, slot.HasImage);
        }

        private void SetArtwork(Slot slot, string file)
        {
            if (slot.Loaded == file) return;
            slot.Loaded = file;
            slot.HasImage = file != null && RoundArtwork(slot.Image, file, 564, 252, 20);
            VisibleObject(slot.Image, slot.HasImage && !State.Searching);
        }

        private static bool RoundArtwork(IntPtr img, string file, int width, int height, int radius)
        {
            Efl.evas_object_image_file_set(img, file, null);
            if (Efl.evas_object_image_load_error_get(img) != Efl.EvasLoadErrorNone) return false;
            Efl.evas_object_image_size_get(img, out int w, out int h);
            if (w < 8 || h < 8 || w > 780 || h > 780) return false;
            var data = Efl.evas_object_image_data_get(img, false);
            if (data == IntPtr.Zero) return false;
            var pixels = Dock.ReadPixels(data, Efl.evas_object_image_stride_get(img), w, h);
            int cw = Math.Min(w, h * width / height), ch = Math.Min(h, w * height / width);
            var cropped = IconPrep.Scale(IconPrep.Crop(pixels, w, (w - cw) / 2, (h - ch) / 2, cw, ch), cw, ch, width, height);
            IconPrep.RoundCorners(cropped, width, height, radius);
            Efl.evas_object_image_alpha_set(img, true);
            Efl.evas_object_image_size_set(img, width, height);
            var target = Efl.evas_object_image_data_get(img, true);
            if (target == IntPtr.Zero) return false;
            Dock.WritePixels(target, Efl.evas_object_image_stride_get(img), cropped, width, height);
            Efl.evas_object_image_data_set(img, target);
            Efl.evas_object_image_data_update_add(img, 0, 0, width, height);
            return true;
        }

        private IntPtr Image()
        {
            var image = Efl.evas_object_image_add(_canvas);
            Efl.evas_object_image_filled_set(image, true);
            Efl.evas_object_image_smooth_scale_set(image, true);
            Efl.evas_object_clip_set(image, _clip);
            return image;
        }

        private IntPtr Slice(string name, int border, int radius)
        {
            var image = Image();
            Efl.evas_object_image_file_set(image, Path.Combine(_res, name + ".png"), null);
            Efl.evas_object_image_border_set(image, border, border, border, border);
            Efl.evas_object_image_border_scale_set(image, Scale(radius) / (double)border);
            return image;
        }

        private IntPtr Text(int size, int color, bool bold = false)
        {
            var text = Efl.evas_object_text_add(_canvas);
            Efl.evas_object_text_font_set(text, bold ? "SamsungOneUI 600" : "SamsungOneUI 500", Scale(size));
            Efl.evas_object_text_ellipsis_set(text, 1.0);
            Efl.evas_object_clip_set(text, _clip);
            Tone(text, color, 255);
            Efl.evas_object_show(text);
            return text;
        }

        private void Label(IntPtr text, string value, Box box, bool right = false)
        {
            Efl.evas_object_text_text_set(text, value);
            int h = Efl.evas_object_text_vert_advance_get(text);
            int width = Scale(box.W);
            int x = _left + Scale(box.X);
            if (right) x += Math.Max(0, width - Efl.evas_object_text_horiz_advance_get(text));
            Efl.evas_object_move(text, x, _top + Scale(box.Y) + (Scale(box.H) - h) / 2);
            Efl.evas_object_resize(text, width, h);
        }

        private int Scale(int px) => (int)Math.Round(_scale * px);
        private void Place(IntPtr obj, Box box)
        {
            Efl.evas_object_move(obj, _left + Scale(box.X), _top + Scale(box.Y));
            Efl.evas_object_resize(obj, Scale(box.W), Scale(box.H));
        }
        private static void VisibleObject(IntPtr obj, bool visible)
        {
            if (visible) Efl.evas_object_show(obj); else Efl.evas_object_hide(obj);
        }
        private static void Tone(IntPtr obj, int rgb, int alpha) => Efl.evas_object_color_set(obj,
            ((rgb >> 16) & 255) * alpha / 255, ((rgb >> 8) & 255) * alpha / 255, (rgb & 255) * alpha / 255, alpha);
    }
}
