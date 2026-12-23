using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Phần thư viện đồ nằm trên đĩa (không gọi AutoCAD): món dựng sẵn + file .dwg trong <c>TP Arch › Thư viện › Nội thất</c> (kể cả <c>Phòng\Loại\</c>) + <c>thu-vien.json</c> (★, số đo đã lưu vào mẫu,
    /// thứ tự + chỗ đã xếp). Nhớ kết quả đọc đĩa một lúc: bấm chọn đồ liên tiếp không quét thư mục (Google Drive) mỗi lần; dữ liệu / hình trong từng .dwg nhớ ở bộ đệm riêng máy (AGENTS mục 33).
    /// </summary>
    internal static class FurnitureDisk
    {
        private const int KeepMilliseconds = 30000;
        private const int ReadBudget = 400; // mỗi lượt chỉ mở .dwg mới trong ngần này (ms); còn lại đọc ở lượt sau

        private static readonly HashSet<string> Unreadable = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // file hỏng / đang khóa: không thử lại liên tục
        private static readonly List<Step> Steps = new List<Step>();

        private static Shelf? _shelf;
        private static LibraryFileCache<FurnitureModel>? _models;

        /// <summary>Đọc một file .dwg (đường dẫn đầy đủ) — module gán <see cref="FurnitureModelDwg"/>; null = không đọc hình.</summary>
        public static Func<string, FurnitureModel?>? Reader { get; set; }

        public static Action<string, FurnitureModel>? Writer { get; set; }

        public static string Folder => TpaFolder.FurnitureFolder;

        public static FurnitureLibraryState State => Get().State;

        /// <summary>Bỏ bản nhớ — lần hỏi sau đọc lại đĩa (vào lệnh Đặt đồ).</summary>
        public static void Refresh()
        {
            _shelf = null;
            Unreadable.Clear();
        }

        /// <summary>Đường dẫn tương đối của mọi file .dwg trong thư viện (file ở gốc trước).</summary>
        public static IReadOnlyList<string> Files => Get().Files.Select(f => f.Path).ToList();

        /// <summary>Đồ dựng sẵn + file thư viện, đã xếp theo người dùng, số đo đã lưu vào mẫu áp sẵn. Mỗi lần gọi là bản mới (sửa được).</summary>
        public static List<FurnitureChoice> Choices()
        {
            Shelf shelf = Get();
            List<FurnitureChoice> result = shelf.State.Arrange(FurnitureRules.Catalog.Select(FurnitureChoice.Of)
                .Concat(shelf.Files.Select(f => FurnitureLibraryRules.FromFile(f.Path, shelf.Models.TryGetValue(f.Path, out FurnitureModel? model) ? model : null))));
            shelf.State.Apply(result);
            return result;
        }

        /// <summary>Dữ liệu trong một file, đọc ngay nếu chưa đọc (sắp đặt món đó); không đọc được → null.</summary>
        public static FurnitureModel? ModelOf(string file)
        {
            Shelf shelf = Get();
            int at = shelf.Files.FindIndex(f => string.Equals(f.Path, file, StringComparison.OrdinalIgnoreCase));
            if (at < 0)
            {
                return null;
            }

            if (!shelf.Models.ContainsKey(file))
            {
                Read(shelf, shelf.Files[at], out _);
            }

            return shelf.Models.TryGetValue(file, out FurnitureModel? model) ? model : null;
        }

        /// <summary>Mẫu vừa đổi (lưu / về gốc): thay món đó trong danh sách đang dùng, giữ nguyên thứ tự.</summary>
        public static void Reload(IList<FurnitureChoice> choices, string id)
        {
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i].Id == id && Choices().FirstOrDefault(c => c.Id == id) is FurnitureChoice fresh)
                {
                    choices[i] = fresh;
                }
            }
        }

        /// <summary>Sửa thu-vien.json, không thành bước Hoàn tác (★). Không ghi được → báo trong palette, trả false.</summary>
        public static bool Update(Action<FurnitureLibraryState> change) => Try(() => Save(change));

        /// <summary>Việc cuối cùng còn hoàn tác được ("Đã xếp lại TA1"); rỗng = không có.</summary>
        public static string UndoLabel => Steps.Count > 0 ? Steps[Steps.Count - 1].Label : string.Empty;

        /// <summary>
        /// Một việc sửa thư viện, hoàn tác được: đổi thu-vien.json và / hoặc ghi mẫu <paramref name="model"/> ra <paramref name="file"/> (tương đối; file cũ giữ để trả lại).
        /// </summary>
        public static bool Change(string label, Action<FurnitureLibraryState>? change, string? file = null, FurnitureModel? model = null) => Try(() =>
        {
            var step = new Step(label);
            if (file != null && model != null)
            {
                string path = Path.Combine(Folder, file);
                step.File = file;
                step.Old = File.Exists(path) ? File.ReadAllBytes(path) : null;
                (Writer ?? throw new InvalidOperationException("Chưa có bộ ghi mẫu đồ."))(path, model);
                var info = new FileInfo(path);
                Models(Folder).Put(file, info.Length, info.LastWriteTimeUtc.Ticks, model);
                _shelf = null;
            }

            try
            {
                if (change != null)
                {
                    Save(s =>
                    {
                        step.State = s.Copy();
                        change(s);
                    });
                }
            }
            catch (Exception)
            {
                PutBack(step); // không để nửa chừng: file đã ghi mà thứ tự / số đo thì chưa
                throw;
            }

            Steps.Add(step);
        });

        /// <summary>Hoàn tác việc sửa thư viện gần nhất (không đụng bản vẽ, không đụng ★).</summary>
        public static bool Undo()
        {
            if (Steps.Count == 0)
            {
                return false;
            }

            Step step = Steps[Steps.Count - 1];
            Steps.RemoveAt(Steps.Count - 1);
            return Try(() =>
            {
                PutBack(step);
                if (step.State is FurnitureLibraryState before)
                {
                    Save(s =>
                    {
                        List<string> stars = s.Favorites;
                        s.Restore(before);
                        s.Favorites = stars;
                    });
                }
            });
        }

        /// <summary>Đóng panel: thôi mời hoàn tác.</summary>
        public static void ForgetUndo() => Steps.Clear();

        /// <summary>Mở thư mục thư viện trong Explorer (chép .dwg vào là có trong Thư viện).</summary>
        public static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Folder + "\"") { UseShellExecute = true });
                Refresh();
            }
            catch (Exception ex)
            {
                InteriorRuntime.Logger?.Warn("Không mở được thư mục thư viện đồ: " + ex.Message);
                TPArch.UI.Feedback.Toasts.Warning("Không mở được thư mục thư viện");
            }
        }

        private static bool Try(Action work)
        {
            try
            {
                work();
                return true;
            }
            catch (Exception ex)
            {
                InteriorRuntime.Logger?.Warn("Không ghi được thư viện nội thất: " + ex.Message);
                TPArch.UI.Feedback.Toasts.Error("Không ghi được thư viện nội thất");
                return false;
            }
        }

        private static void Save(Action<FurnitureLibraryState> change)
        {
            FurnitureLibraryState state = FurnitureLibraryStore.Update(Folder, change);
            if (_shelf != null && _shelf.Folder == Folder)
            {
                _shelf.State = state;
            }
        }

        private static void PutBack(Step step)
        {
            if (step.File is null)
            {
                return;
            }

            string path = Path.Combine(Folder, step.File);
            if (step.Old is null)
            {
                File.Delete(path);
            }
            else
            {
                File.WriteAllBytes(path, step.Old);
            }

            _shelf = null;
        }

        private static LibraryFileCache<FurnitureModel> Models(string root)
        {
            if (_models is null || !string.Equals(_models.Root, root, StringComparison.OrdinalIgnoreCase))
            {
                _models = LibraryFileCache<FurnitureModel>.Load(CacheFile, root);
            }

            return _models;
        }

        private static string CacheFile => Path.Combine(TpaFolder.LocalFolder, "furniture-library-cache.json");

        private static Shelf Get()
        {
            string root = Folder;
            if (_shelf is null || _shelf.Folder != root || unchecked(Environment.TickCount - _shelf.Tick) >= KeepMilliseconds)
            {
                _shelf = Scan(root);
            }

            if (!_shelf.Complete)
            {
                ReadModels(_shelf);
            }

            return _shelf;
        }

        private static Shelf Scan(string root)
        {
            var files = new List<(string Path, long Size, long Ticks)>();
            try
            {
                if (Directory.Exists(root))
                {
                    string prefix = root.TrimEnd('\\', '/') + "\\";
                    files = new DirectoryInfo(root).GetFiles("*.dwg", SearchOption.AllDirectories)
                        .Select(f => (f.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? f.FullName.Substring(prefix.Length) : f.Name, f.Length, f.LastWriteTimeUtc.Ticks))
                        .OrderBy(f => f.Item1.IndexOf('\\') < 0 ? 0 : 1).ThenBy(f => f.Item1, StringComparer.CurrentCultureIgnoreCase).ToList();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được thư mục: chỉ hiện đồ dựng sẵn.
            }

            return new Shelf(root, files, FurnitureLibraryStore.Read(root));
        }

        /// <summary>Đọc .dwg chưa có trong bộ đệm, có giới hạn thời gian; chưa xong thì lần hỏi sau đọc tiếp.</summary>
        private static void ReadModels(Shelf shelf)
        {
            Stopwatch clock = Stopwatch.StartNew();
            bool changed = false, complete = true;
            foreach ((string Path, long Size, long Ticks) file in shelf.Files.Where(f => !shelf.Models.ContainsKey(f.Path)))
            {
                if (clock.ElapsedMilliseconds > ReadBudget && Models(shelf.Folder).Lookup(file.Path, file.Size, file.Ticks) is null)
                {
                    complete = false;
                    continue;
                }

                Read(shelf, file, out bool opened);
                changed |= opened;
            }

            shelf.Complete = complete;
            if (complete && Models(shelf.Folder).Prune(shelf.Files.Select(f => f.Path)) > 0)
            {
                changed = true;
            }

            if (changed)
            {
                Models(shelf.Folder).Save(CacheFile);
                InteriorRuntime.Logger?.Info($"Thư viện nội thất: đọc .dwg mới {clock.ElapsedMilliseconds} ms{(complete ? string.Empty : ", còn tiếp")}.");
            }
        }

        private static void Read(Shelf shelf, (string Path, long Size, long Ticks) file, out bool opened)
        {
            opened = false;
            LibraryFileCache<FurnitureModel> cache = Models(shelf.Folder);
            if (cache.Lookup(file.Path, file.Size, file.Ticks) is LibraryFileCacheItem<FurnitureModel> known)
            {
                shelf.Models[file.Path] = known.Entry;
                return;
            }

            if (Reader is null || Unreadable.Contains(file.Path))
            {
                shelf.Models[file.Path] = null;
                return;
            }

            try
            {
                FurnitureModel? model = Reader(Path.Combine(shelf.Folder, file.Path));
                cache.Put(file.Path, file.Size, file.Ticks, model);
                shelf.Models[file.Path] = model;
                opened = true;
            }
            catch (Exception ex)
            {
                Unreadable.Add(file.Path);
                shelf.Models[file.Path] = null;
                InteriorRuntime.Logger?.Warn($"Không đọc được {file.Path}: {ex.Message}");
            }
        }

        /// <summary>Một lần đọc đĩa.</summary>
        private sealed class Shelf
        {
            public Shelf(string folder, List<(string Path, long Size, long Ticks)> files, FurnitureLibraryState state)
            {
                Folder = folder;
                Files = files;
                State = state;
            }

            public int Tick { get; } = Environment.TickCount;

            public string Folder { get; }

            public List<(string Path, long Size, long Ticks)> Files { get; }

            public Dictionary<string, FurnitureModel?> Models { get; } = new Dictionary<string, FurnitureModel?>(StringComparer.OrdinalIgnoreCase);

            public FurnitureLibraryState State { get; set; }

            public bool Complete { get; set; }
        }

        /// <summary>Một bước Hoàn tác của thư viện.</summary>
        private sealed class Step
        {
            public Step(string label)
            {
                Label = label;
            }

            public string Label { get; }

            public FurnitureLibraryState? State { get; set; }

            public string? File { get; set; }

            /// <summary>Nội dung file trước khi ghi; null = file mới tạo.</summary>
            public byte[]? Old { get; set; }
        }
    }
}
