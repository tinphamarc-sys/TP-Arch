using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Thư viện cửa TP_Doors (spec walls/door-folder-library.md): thư mục người dùng chọn (mặc định <c>Documents\TP_Doors</c>, nhớ trên máy) gồm 4 phần
    /// <c>1 Mat bang / 2 Mat dung / 3 Mat cat / 4 Bo cua</c> → nhóm (thư mục con) → mỗi mẫu một file .dwg (<see cref="DoorLibraryDwg"/>). Đọc thư mục nhờ bộ nhớ đệm
    /// <c>%AppData%\TPArch\door-library-cache.json</c> — chỉ mở .dwg mới / đổi. Giữ API cũ (<see cref="Load"/> / <see cref="Save"/> = các Bộ cửa) cho mọi chỗ đang dùng
    /// thư viện model (Thay cửa, Cập nhật cửa, Tạo model từ nét vẽ, gắn block). Lần đầu tự chuyển thư viện cũ <c>%AppData%\TPArch\DoorLibrary</c> vào <c>4 Bo cua</c>.
    /// </summary>
    internal sealed class DoorLibraryStore
    {
        public const string RootKey = "walls.doorLibrary.root";
        private const string MigratedKey = "walls.doorLibrary.migrated";
        private const string LegacyFileName = "door-library.json";
        private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(3);

        private readonly string _legacyFolder;
        private readonly string _cacheFile;
        private DoorLibraryScan? _scan;
        private DateTime _scanAt;
        private DoorLibraryCache? _cache;
        private string? _root;

        public DoorLibraryStore()
        {
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch");
            _legacyFolder = Path.Combine(appData, "DoorLibrary");
            _cacheFile = Path.Combine(appData, "door-library-cache.json");
        }

        /// <summary>Sửa đổi gần nhất được lưu (bảng / panel tự nạp lại danh sách).</summary>
        public event EventHandler? Saved;

        public static string DefaultRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), DoorFolderLibrary.RootName);

        /// <summary>Thư mục TP_Doors đang dùng (nhớ trên máy — ToolState <c>walls.doorLibrary.root</c>).</summary>
        public string Root => _root ??= RootFromState();

        /// <summary>Giữ tên cũ cho chỗ đang dùng.</summary>
        public string Folder => Root;

        /// <summary>File block tự vẽ kiểu cũ của model (<c>TP_Doors\_Block</c>).</summary>
        public string BlockFile(string blockName) => Path.Combine(Root, DoorFolderLibrary.BlockFolder, SafeFileName(blockName) + ".dwg");

        /// <summary>Đổi thư mục thư viện (vd. thư mục Google Drive) — tạo 4 phần + 3 nhóm nếu thư mục mới chưa có.</summary>
        public void SetRoot(string root)
        {
            string full = Path.GetFullPath(root);
            ToolState.SetString(RootKey, full);
            _root = full;
            Invalidate();
            EnsureStructure(full);
            Saved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Đọc lại thư mục ở lần hỏi sau (file đổi bên ngoài / vừa ghi).</summary>
        public void Invalidate() => _scan = null;

        /// <summary>
        /// Danh sách mẫu + nhóm của cả 4 phần. Kết quả giữ 3 giây (lệnh gọi nhiều lần không quét lại); <paramref name="force"/> = quét ngay.
        /// File đọc lỗi (hỏng / đang khóa) → bỏ qua + cảnh báo, lần sau đọc lại.
        /// </summary>
        public DoorLibraryScan Scan(ICollection<string>? warnings = null, bool force = false)
        {
            if (!force && _scan != null && DateTime.UtcNow - _scanAt < Fresh && string.Equals(_scan.Root, Root, StringComparison.OrdinalIgnoreCase))
            {
                return _scan;
            }

            string root = Root;
            EnsureReady(root, warnings);
            DoorLibraryCache cache = LoadCache().For(root);
            bool changed = false;
            var scan = new DoorLibraryScan(root);
            var seen = new List<string>();
            foreach (string section in DoorLibrarySection.All)
            {
                string sectionPath = DoorFolderLibrary.SectionPath(root, section);
                var groups = new List<string>();
                scan.Groups[section] = groups;
                if (!Directory.Exists(sectionPath))
                {
                    continue;
                }

                var folders = new List<(string Group, string Path)> { (string.Empty, sectionPath) };
                foreach (string dir in SafeDirectories(sectionPath))
                {
                    string name = Path.GetFileName(dir);
                    if (name.StartsWith("_", StringComparison.Ordinal) || name.StartsWith(".", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    groups.Add(name);
                    folders.Add((name, dir));
                }

                groups.Sort(GroupOrder);
                foreach ((string group, string folder) in folders)
                {
                    foreach (string file in SafeFiles(folder))
                    {
                        string relative = Relative(root, file);
                        DoorLibraryRecord? entry;
                        try
                        {
                            var info = new FileInfo(file); // file có thể vừa bị xóa / đổi tên (Google Drive đồng bộ) → bỏ qua
                            long length = info.Length;
                            long ticks = info.LastWriteTimeUtc.Ticks;
                            DoorLibraryCacheItem? hit = cache.Lookup(relative, length, ticks);
                            if (hit != null)
                            {
                                entry = hit.Entry;
                            }
                            else
                            {
                                entry = DoorLibraryDwg.Read(file);
                                cache.Put(relative, length, ticks, entry);
                                changed = true;
                            }
                        }
                        catch (Exception ex) when (IsFileError(ex))
                        {
                            warnings?.Add($"Thư viện cửa: không đọc được {relative} ({ex.Message}).");
                            continue;
                        }

                        seen.Add(relative);
                        scan.Items.Add(new DoorLibraryItem(section, group, Path.GetFileNameWithoutExtension(file), file, entry));
                    }
                }
            }

            changed |= cache.Prune(seen) > 0;
            if (changed || !ReferenceEquals(cache, _cache))
            {
                SaveCache(cache);
            }

            _cache = cache;
            _scan = scan;
            _scanAt = DateTime.UtcNow;
            return scan;
        }

        /// <summary>
        /// Các Bộ cửa dưới dạng thư viện model (API cũ). Tên model = tên file. Dùng kết quả quét đã có (mọi tuổi) — gọi trong đồng bộ sau lệnh / vẽ lại không quét lại
        /// thư mục (mục 33); chỉ lần đầu trong phiên mới quét (bộ nhớ đệm trên đĩa → hầu như không mở .dwg).
        /// </summary>
        public DoorLibrary Load(ICollection<string>? warnings = null)
        {
            var library = new DoorLibrary();
            DoorLibraryScan scan = _scan != null && string.Equals(_scan.Root, Root, StringComparison.OrdinalIgnoreCase) ? _scan : Scan(warnings);
            foreach (DoorLibraryItem item in scan.Items.Where(i => i.Section == DoorLibrarySection.Set && i.Entry?.Model != null))
            {
                DoorModel model = item.Entry!.Model!.Clone();
                model.Id = item.Entry.Id;
                model.Name = item.Name;
                library.Models.Add(model);
            }

            return library;
        }

        /// <summary>
        /// Ghi thư viện model (API cũ): model đổi → ghi lại file của nó (đổi tên → đổi tên file), model mới → nhóm theo loại cửa trong <c>4 Bo cua</c>,
        /// model không còn → xóa file. Lỗi từng file (khóa, Drive mất mạng) → bỏ qua file đó + cảnh báo, các file khác vẫn ghi.
        /// </summary>
        public void Save(DoorLibrary library, ICollection<string>? warnings = null)
        {
            if (library is null)
            {
                throw new ArgumentNullException(nameof(library));
            }

            DoorLibraryScan scan = Scan(force: true);
            List<DoorLibraryItem> sets = scan.Items.Where(i => i.Section == DoorLibrarySection.Set && i.Entry != null).ToList();
            var keep = new HashSet<string>(library.Models.Select(m => m.Id), StringComparer.Ordinal);
            foreach (DoorModel model in library.Models)
            {
                try
                {
                    DoorLibraryItem? item = sets.FirstOrDefault(i => i.Entry!.Id == model.Id);
                    DoorLibraryRecord entry = DoorLibraryRecord.ForSet(model);
                    if (item is null)
                    {
                        string group = DoorFolderLibrary.DefaultGroup(DoorSymbol.IsValid(model.Symbol) ? model.Symbol : DoorSymbol.Guess(model.DoorTypeId));
                        Write(DoorLibrarySection.Set, group, model.Name, entry, scan);
                        continue;
                    }

                    entry.Modified = item.Entry!.Modified;
                    if (!string.Equals(item.Name, model.Name, StringComparison.Ordinal))
                    {
                        item = Rename(item, model.Name);
                    }

                    if (JsonCodec.Serialize(Stripped(entry)) != JsonCodec.Serialize(Stripped(item.Entry!)))
                    {
                        Update(item, entry);
                    }
                }
                catch (Exception ex) when (IsFileError(ex))
                {
                    warnings?.Add($"Thư viện cửa: không ghi được \"{model.Name}\" ({ex.Message}).");
                }
            }

            foreach (DoorLibraryItem gone in sets.Where(i => !keep.Contains(i.Entry!.Id)))
            {
                try
                {
                    DeleteFile(gone.Path);
                }
                catch (Exception ex) when (IsFileError(ex))
                {
                    warnings?.Add($"Thư viện cửa: không xóa được {gone.Name} ({ex.Message}).");
                }
            }

            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
        }

        // ------------------------------------------------------------------ thao tác của cửa sổ Thư viện

        /// <summary>Thêm mẫu mới vào nhóm (tên trùng → "Tên (2)"). Trả về mục đã ghi.</summary>
        public DoorLibraryItem Add(string section, string group, string name, DoorLibraryRecord entry)
        {
            DoorLibraryItem item = Write(section, group, name, entry, Scan(force: true));
            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
            return item;
        }

        /// <summary>Ghi lại dữ liệu của một mẫu (cùng file).</summary>
        public DoorLibraryItem Update(DoorLibraryItem item, DoorLibraryRecord entry)
        {
            DoorLibraryRecord copy = entry.Clone();
            copy.Id = item.Entry?.Id ?? copy.Id;
            if (copy.Model != null)
            {
                copy.Model.Id = copy.Id;
                copy.Model.Name = item.Name;
            }

            copy.Name = item.Name;
            copy.Modified = DateTime.Now.ToString("s");
            DoorLibraryDwg.Write(item.Path, copy);
            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
            return new DoorLibraryItem(item.Section, item.Group, item.Name, item.Path, copy);
        }

        /// <summary>Đổi tên (= đổi tên file; trùng → "Tên (2)").</summary>
        public DoorLibraryItem Rename(DoorLibraryItem item, string name)
        {
            string folder = Path.GetDirectoryName(item.Path) ?? Root;
            string unique = DoorFolderLibrary.UniqueName(name, NamesIn(folder, except: item.Path));
            string target = Path.Combine(folder, unique + DoorFolderLibrary.Extension);
            if (!string.Equals(target, item.Path, StringComparison.Ordinal))
            {
                MoveFile(item.Path, target);
            }

            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
            return new DoorLibraryItem(item.Section, item.Group, unique, target, item.Entry);
        }

        /// <summary>Chuyển mẫu sang nhóm khác của cùng phần.</summary>
        public DoorLibraryItem Move(DoorLibraryItem item, string group)
        {
            string folder = DoorFolderLibrary.GroupPath(Root, item.Section, group);
            Directory.CreateDirectory(folder);
            string unique = DoorFolderLibrary.UniqueName(item.Name, NamesIn(folder, except: item.Path));
            string target = Path.Combine(folder, unique + DoorFolderLibrary.Extension);
            if (!string.Equals(target, item.Path, StringComparison.OrdinalIgnoreCase))
            {
                MoveFile(item.Path, target);
            }

            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
            return new DoorLibraryItem(item.Section, group, unique, target, item.Entry);
        }

        /// <summary>Nhân bản (id mới, tên "Tên (2)" cùng nhóm).</summary>
        public DoorLibraryItem Duplicate(DoorLibraryItem item)
        {
            if (item.Entry is null)
            {
                string folder = Path.GetDirectoryName(item.Path) ?? Root;
                string target = Path.Combine(folder, DoorFolderLibrary.UniqueName(item.Name, NamesIn(folder)) + DoorFolderLibrary.Extension);
                File.Copy(item.Path, target);
                Invalidate();
                return new DoorLibraryItem(item.Section, item.Group, Path.GetFileNameWithoutExtension(target), target, null);
            }

            return Add(item.Section, item.Group, item.Name, item.Entry.Clone(newId: true));
        }

        public void Delete(DoorLibraryItem item)
        {
            DeleteFile(item.Path);
            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Thêm nhóm (thư mục con) — trả về tên thật (bỏ ký tự cấm, trùng → "(2)").</summary>
        public string AddGroup(string section, string name)
        {
            string sectionPath = DoorFolderLibrary.SectionPath(Root, section);
            Directory.CreateDirectory(sectionPath);
            string unique = DoorFolderLibrary.UniqueName(DoorFolderLibrary.SafeName(name, "Nhóm mới"), SafeDirectories(sectionPath).Select(Path.GetFileName)!);
            Directory.CreateDirectory(Path.Combine(sectionPath, unique));
            Invalidate();
            return unique;
        }

        public string RenameGroup(string section, string group, string name)
        {
            string sectionPath = DoorFolderLibrary.SectionPath(Root, section);
            string source = Path.Combine(sectionPath, group);
            string unique = DoorFolderLibrary.UniqueName(DoorFolderLibrary.SafeName(name, group),
                SafeDirectories(sectionPath).Select(Path.GetFileName).Where(n => !string.Equals(n, group, StringComparison.OrdinalIgnoreCase))!);
            string target = Path.Combine(sectionPath, unique);
            if (!string.Equals(source, target, StringComparison.Ordinal))
            {
                if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
                {
                    string step = source + "~" + Guid.NewGuid().ToString("N").Substring(0, 4); // chỉ đổi hoa / thường: Windows cần bước trung gian
                    Directory.Move(source, step);
                    source = step;
                }

                Directory.Move(source, target);
            }

            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
            return unique;
        }

        /// <summary>Xóa nhóm cùng mọi mẫu trong nhóm.</summary>
        public void DeleteGroup(string section, string group)
        {
            string path = Path.Combine(DoorFolderLibrary.SectionPath(Root, section), group);
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }

            Invalidate();
            Saved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Tên block dùng làm tên file / tên block AutoCAD: chỉ chữ, số, gạch dưới, gạch ngang.</summary>
        public static string SafeFileName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? string.Empty)
            {
                sb.Append(char.IsLetterOrDigit(c) && c < 128 ? c : (c == '-' ? '-' : '_'));
            }

            return sb.Length == 0 ? "block" : sb.ToString();
        }

        // ------------------------------------------------------------------ nội bộ

        private DoorLibraryItem Write(string section, string group, string name, DoorLibraryRecord entry, DoorLibraryScan scan)
        {
            string folder = DoorFolderLibrary.GroupPath(Root, section, group);
            Directory.CreateDirectory(folder);
            string unique = DoorFolderLibrary.UniqueName(name, NamesIn(folder));
            string path = Path.Combine(folder, unique + DoorFolderLibrary.Extension);
            DoorLibraryRecord copy = entry.Clone();
            copy.Kind = section;
            copy.Name = unique;
            copy.Modified = DateTime.Now.ToString("s");
            if (copy.Model != null)
            {
                copy.Model.Id = copy.Id;
                copy.Model.Name = unique;
            }

            DoorLibraryDwg.Write(path, copy);
            var item = new DoorLibraryItem(section, group, unique, path, copy);
            scan.Items.Add(item);
            return item;
        }

        /// <summary>So nội dung bỏ qua tên / giờ sửa (tên lấy theo file).</summary>
        private static DoorLibraryRecord Stripped(DoorLibraryRecord entry)
        {
            DoorLibraryRecord copy = entry.Clone();
            copy.Name = string.Empty;
            copy.Modified = null;
            if (copy.Model != null)
            {
                copy.Model.Name = string.Empty;
            }

            return copy;
        }

        private string RootFromState()
        {
            string saved = ToolState.GetString(RootKey);
            return saved.Length > 0 ? saved : DefaultRoot;
        }

        /// <summary>Lần đầu: tạo 4 phần + 3 nhóm mặc định; chuyển thư viện cũ (một lần trên máy). Thư mục phần đã có thì không tạo lại nhóm (người dùng đã xóa).</summary>
        private void EnsureReady(string root, ICollection<string>? warnings)
        {
            try
            {
                EnsureStructure(root);
                if (!ToolState.GetFlag(MigratedKey, false) && MigrateLegacy(root, warnings))
                {
                    ToolState.SetFlag(MigratedKey, true); // có model chưa chuyển được (file khóa, Drive mất mạng) → lần sau thử lại
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                warnings?.Add($"Thư viện cửa: không tạo được thư mục {root} ({ex.Message}).");
            }
        }

        private static void EnsureStructure(string root)
        {
            foreach (string section in DoorLibrarySection.All)
            {
                string path = DoorFolderLibrary.SectionPath(root, section);
                if (Directory.Exists(path))
                {
                    continue;
                }

                foreach (string group in DoorFolderLibrary.DefaultGroups)
                {
                    Directory.CreateDirectory(Path.Combine(path, group));
                }
            }
        }

        /// <returns>false = còn model chưa chuyển được (thử lại lần sau).</returns>
        private bool MigrateLegacy(string root, ICollection<string>? warnings)
        {
            string legacy = Path.Combine(_legacyFolder, LegacyFileName);
            if (!File.Exists(legacy))
            {
                return true;
            }

            DoorLibrary old;
            try
            {
                old = JsonCodec.Deserialize<DoorLibrary>(File.ReadAllText(legacy, Encoding.UTF8));
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException
                || ex is System.Runtime.Serialization.SerializationException)
            {
                warnings?.Add($"Thư viện cửa cũ lỗi, không chuyển được ({ex.Message}) — file cũ giữ nguyên ở {_legacyFolder}.");
                return true; // file cũ hỏng: thử lại cũng vậy
            }

            int moved = 0;
            bool ok = true;
            foreach (DoorLibraryMigration item in DoorFolderLibrary.Migrate(old, DoorSymbol.Guess))
            {
                string path = DoorFolderLibrary.ItemPath(root, DoorLibrarySection.Set, item.Group, item.Name);
                if (File.Exists(path))
                {
                    continue;
                }

                try
                {
                    item.Entry.Modified = DateTime.Now.ToString("s");
                    DoorLibraryDwg.Write(path, item.Entry);
                    moved++;
                }
                catch (Exception ex) when (IsFileError(ex))
                {
                    warnings?.Add($"Thư viện cửa: không chuyển được \"{item.Name}\" ({ex.Message}).");
                    ok = false;
                }
            }

            string blocks = Path.Combine(root, DoorFolderLibrary.BlockFolder);
            foreach (string file in SafeFiles(_legacyFolder))
            {
                string target = Path.Combine(blocks, Path.GetFileName(file));
                if (!File.Exists(target))
                {
                    Directory.CreateDirectory(blocks);
                    File.Copy(file, target);
                }
            }

            if (moved > 0)
            {
                warnings?.Add($"Thư viện cửa: đã chuyển {moved} model cũ vào {Path.Combine(root, DoorLibrarySection.Folder(DoorLibrarySection.Set))} (file cũ giữ nguyên).");
            }

            return ok;
        }

        private DoorLibraryCache LoadCache()
        {
            if (_cache != null)
            {
                return _cache;
            }

            try
            {
                return _cache = File.Exists(_cacheFile)
                    ? JsonCodec.Deserialize<DoorLibraryCache>(File.ReadAllText(_cacheFile, Encoding.UTF8))
                    : new DoorLibraryCache();
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException
                || ex is System.Runtime.Serialization.SerializationException)
            {
                return _cache = new DoorLibraryCache(); // bộ nhớ đệm hỏng: đọc lại các .dwg
            }
        }

        private void SaveCache(DoorLibraryCache cache)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_cacheFile)!);
                File.WriteAllText(_cacheFile, JsonCodec.Serialize(cache), new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // không ghi được bộ nhớ đệm: lần sau đọc lại .dwg
            }
        }

        private static IEnumerable<string> NamesIn(string folder, string? except = null) =>
            SafeFiles(folder).Where(f => except is null || !string.Equals(f, except, StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileNameWithoutExtension)!;

        private static IEnumerable<string> SafeDirectories(string path)
        {
            try
            {
                return Directory.Exists(path) ? Directory.GetDirectories(path) : new string[0];
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new string[0];
            }
        }

        private static IEnumerable<string> SafeFiles(string path)
        {
            try
            {
                return Directory.Exists(path)
                    ? Directory.GetFiles(path, "*" + DoorFolderLibrary.Extension).Where(f => f.EndsWith(DoorFolderLibrary.Extension, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToArray()
                    : new string[0];
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new string[0];
            }
        }

        /// <summary>Nhóm mặc định trước (theo thứ tự tạo sẵn), nhóm người dùng sau theo ABC.</summary>
        private static int GroupOrder(string a, string b)
        {
            int ia = IndexOf(a);
            int ib = IndexOf(b);
            return ia != ib ? ia.CompareTo(ib) : string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
        }

        private static int IndexOf(string group)
        {
            for (int i = 0; i < DoorFolderLibrary.DefaultGroups.Count; i++)
            {
                if (string.Equals(DoorFolderLibrary.DefaultGroups[i], group, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return DoorFolderLibrary.DefaultGroups.Count;
        }

        private static string Relative(string root, string file)
        {
            string prefix = root.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? file.Substring(prefix.Length) : file;
        }

        private static void MoveFile(string source, string target)
        {
            if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
            {
                string step = source + "~" + Guid.NewGuid().ToString("N").Substring(0, 4); // chỉ đổi hoa / thường
                File.Move(source, step);
                source = step;
            }

            File.Move(source, target);
        }

        private static void DeleteFile(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static bool IsFileError(Exception ex) =>
            ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException
            || ex is System.Runtime.Serialization.SerializationException || ex is Autodesk.AutoCAD.Runtime.Exception;
    }

    /// <summary>Một file mẫu trong thư viện TP_Doors. <see cref="Entry"/> null = file .dwg không có dữ liệu TP-Arch (chưa chuẩn hóa).</summary>
    internal sealed class DoorLibraryItem
    {
        public DoorLibraryItem(string section, string group, string name, string path, DoorLibraryRecord? entry)
        {
            Section = section;
            Group = group;
            Name = name;
            Path = path;
            Entry = entry;
        }

        public string Section { get; }

        public string Group { get; }

        /// <summary>Tên hiển thị = tên file.</summary>
        public string Name { get; }

        public string Path { get; }

        public DoorLibraryRecord? Entry { get; }
    }

    /// <summary>Kết quả đọc thư mục: mọi mẫu + nhóm (kể cả nhóm trống) của từng phần.</summary>
    internal sealed class DoorLibraryScan
    {
        public DoorLibraryScan(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public List<DoorLibraryItem> Items { get; } = new List<DoorLibraryItem>();

        public Dictionary<string, List<string>> Groups { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);
    }
}
