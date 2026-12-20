#nullable enable
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Forma
{
    // Пользовательские названия остаются в документе. Пути образованы только номерами слотов.
    public sealed class StudioShelf
    {
        public const int Slots = 12;
        private const int MaxBytes = StudioLook.MaxBytes;
        private readonly string _folder;
        private readonly StudioLook?[] _items = new StudioLook?[Slots];
        private readonly Texture2D?[] _icons = new Texture2D?[Slots];
        public string Notice { get; private set; } = "";

        public StudioShelf(string folder)
        {
            _folder = folder;
            for (int i = 0; i < Slots; i++)
            {
                if (!File.Exists(PathFor(i))) continue;
                try
                {
                    if ((File.GetAttributes(PathFor(i)) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException();
                    using var file = File.OpenRead(PathFor(i));
                    if (file.Length < 2 || file.Length > MaxBytes) throw new InvalidDataException();
                    using var reader = new BinaryReader(file);
                    var json = new UTF8Encoding(false, true).GetString(reader.ReadBytes((int)file.Length));
                    var look = JsonUtility.FromJson<StudioLook>(json)?.Snapshot();
                    if (look == null || !PortraitIcon.Valid(look.thumbnail)) throw new InvalidDataException();
                    _items[i] = look;
                }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
                    ex is UnauthorizedAccessException || ex is InvalidDataException)
                {
                    Notice = "Нельзя открыть ячейку " + (i + 1);
                }
            }
        }

        private string PathFor(int slot) => Path.Combine(_folder, "look-" + (slot + 1).ToString("D2") + ".json");
        // Панель читает данные многократно за кадр. За пределы библиотеки выдаём независимые копии.
        internal StudioLook? Peek(int slot) => (uint)slot < Slots ? _items[slot] : null;
        public StudioLook? Get(int slot) => Peek(slot)?.Snapshot();
        public bool Occupied(int slot) => (uint)slot < Slots && (_items[slot] != null || File.Exists(PathFor(slot)));

        public Texture2D? Icon(int slot)
        {
            var look = Peek(slot);
            if (look == null || look.thumbnail.Length == 0) return null;
            return _icons[slot] ??= PortraitIcon.Decode(look.thumbnail);
        }

        public bool Save(int slot, StudioLook look, bool replace = false)
        {
            if ((uint)slot >= Slots || look?.Snapshot() is not StudioLook snapshot || !PortraitIcon.Valid(snapshot.thumbnail))
            {
                Notice = "Неверные данные облика или ячейки";
                return false;
            }
            if (Occupied(slot) && !replace) { Notice = "Ячейка занята"; return false; }
            var path = PathFor(slot);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(snapshot));
                if (json.Length > MaxBytes) throw new InvalidDataException();
                Directory.CreateDirectory(_folder);
                if ((File.GetAttributes(_folder) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(json, 0, json.Length);
                    stream.Flush(true);
                }
                if (replace && File.Exists(path))
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
                    File.Replace(temp, path, null);
                }
                else File.Move(temp, path);
                _items[slot] = snapshot;
                if (_icons[slot] != null) UnityEngine.Object.Destroy(_icons[slot]);
                _icons[slot] = null;
                Notice = "Сохранено в ячейке " + (slot + 1);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
                ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                Notice = "Не удалось записать облик";
                return false;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public void Release()
        {
            foreach (var t in _icons) if (t != null) UnityEngine.Object.Destroy(t);
            Array.Clear(_icons, 0, Slots);
        }
    }

    internal static class PortraitIcon
    {
        private const int Size = 96;
        private const int Bytes = Size * Size * 3;

        public static bool Valid(string data)
        {
            if (data.Length == 0) return true;
            if (data.Length != Bytes * 4 / 3) return false;
            try { return Convert.FromBase64String(data).Length == Bytes; }
            catch (FormatException) { return false; }
        }

        public static Texture2D Decode(string data)
        {
            var result = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            result.LoadRawTextureData(Convert.FromBase64String(data));
            result.Apply(false, true);
            return result;
        }

        public static string Capture(Camera camera, StudioAvatar avatar)
        {
            Vector3 center = camera.WorldToScreenPoint(avatar.Head.position +
                avatar.Root.rotation * new Vector3(0, .051f, .059f));
            int width = Mathf.RoundToInt(Screen.width - FacePanel.Width * FacePanel.Scale);
            int size = Mathf.Clamp(Mathf.RoundToInt(.154f * camera.pixelHeight / camera.orthographicSize),
                1, Mathf.Min(Screen.height, width));
            int x = Mathf.Clamp(Mathf.RoundToInt(center.x - size / 2f), 0, width - size);
            int y = Mathf.Clamp(Mathf.RoundToInt(center.y - size / 2f), 0, Screen.height - size);
            var grab = new Texture2D(size, size, TextureFormat.RGB24, false);
            try
            {
                grab.ReadPixels(new Rect(x, y, size, size), 0, 0, false);
                var pixels = new byte[Bytes];
                for (int row = 0; row < Size; row++)
                    for (int col = 0; col < Size; col++)
                    {
                        Color32 color = grab.GetPixelBilinear((col + .5f) / Size, (row + .5f) / Size);
                        int k = (row * Size + col) * 3;
                        pixels[k] = color.r;
                        pixels[k + 1] = color.g;
                        pixels[k + 2] = color.b;
                    }
                return Convert.ToBase64String(pixels);
            }
            finally { UnityEngine.Object.Destroy(grab); }
        }
    }
}
