using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Thư mục TP Arch đang dùng (spec docs/specs/settings/tp-arch-folder.md, ADR-0031) — MỌI kho dữ liệu người dùng (thiết lập, thư viện, mẫu, bộ tiêu chuẩn) lấy đường dẫn ở đây.
    /// Trên máy chỉ còn <c>%AppData%\TPArch\root.txt</c> (đường dẫn thư mục). Lần đầu: <c>Documents\TP Arch</c>, tạo cây + chép dữ liệu cũ (không ghi đè, không xóa nguồn).
    /// Chỉ đọc / ghi file, không gọi AutoCAD. Lỗi đĩa không ném ra ngoài (trừ <see cref="SetRoot"/>).
    /// </summary>
    public static class TpaFolder
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static string? _root;
        private static string? _localOverride = DevHome("AppData");
        private static string? _documentsOverride = DevHome("Documents");

        /// <summary>AutoCAD do "người máy thử" mở (tools/robot, ADR-0034) đặt biến TPARCH_DEV_HOME: mọi thiết lập, thư viện nằm trong thư mục giả, không đụng dữ liệu thật. Bình thường không có biến → null.</summary>
        private static string? DevHome(string part)
        {
            string? home = Environment.GetEnvironmentVariable("TPARCH_DEV_HOME");
            return string.IsNullOrWhiteSpace(home) ? null : Path.Combine(home!, part);
        }

        /// <summary>Đang chạy trong AutoCAD thử của người máy → không ghi vào hồ sơ AutoCAD thật (acad.pgp, Support Path).</summary>
        public static bool IsDevHome { get; } = DevHome(string.Empty) != null;

        /// <summary>Thư mục TP Arch vừa đổi (người dùng chọn thư mục khác) — kho dữ liệu đọc lại, giao diện nạp lại.</summary>
        public static event Action? Changed;

        /// <summary><c>%AppData%\TPArch</c>: chỗ cũ của dữ liệu (trước 16/12) — nay chỉ còn file trỏ thư mục, bộ nhớ đệm riêng máy.</summary>
        public static string LocalFolder =>
            _localOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch");

        public static string PointerFile => Path.Combine(LocalFolder, "root.txt");

        /// <summary>Thư mục mặc định lần đầu: <c>Documents\TP Arch</c>.</summary>
        public static string DefaultRoot =>
            Path.Combine(_documentsOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), TpaFolderLayout.DefaultName);

        /// <summary>Thư mục TP Arch đang dùng (đọc file trỏ lần đầu; chưa có → tạo mặc định + chép dữ liệu cũ).</summary>
        public static string Root
        {
            get
            {
                lock (Gate)
                {
                    return _root ??= Resolve();
                }
            }
        }

        /// <summary>Thư mục đang dùng mở được (ổ Google Drive chưa chạy / USB rút → false).</summary>
        public static bool IsAvailable
        {
            get
            {
                try
                {
                    return Directory.Exists(Root);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>Đường dẫn trong thư mục TP Arch; thư mục con tìm theo tên đã chuẩn hóa Unicode (thư mục tạo trên máy khác vẫn nhận). Không tạo gì.</summary>
        public static string Sub(params string[] parts)
        {
            string root = Root;
            string key = string.Join("\u0001", parts ?? Array.Empty<string>());
            lock (Gate)
            {
                if (Resolved.TryGetValue(key, out string? cached))
                {
                    return cached;
                }
            }

            string current = root;
            foreach (string part in parts ?? Array.Empty<string>())
            {
                current = Child(current, part);
            }

            lock (Gate)
            {
                if (string.Equals(root, _root, StringComparison.OrdinalIgnoreCase))
                {
                    Resolved[key] = current;
                }
            }

            return current;
        }

        public static string DoorsFolder => Sub(TpaFolderLayout.Library, TpaFolderLayout.Doors);

        public static string SymbolsFolder => Sub(TpaFolderLayout.Library, TpaFolderLayout.Symbols);

        public static string FurnitureFolder => Sub(TpaFolderLayout.Library, TpaFolderLayout.Furniture);

        public static string HatchFolder => Sub(TpaFolderLayout.Library, TpaFolderLayout.Hatch);

        /// <summary>Mẫu dim hút từ bản vẽ (mục KIỂU DIM của ⚙ Tiêu chuẩn): một file JSON một mẫu.</summary>
        public static string DimFolder => Sub(TpaFolderLayout.Library, TpaFolderLayout.Dim);

        /// <summary>Biên dạng chỉ trần của người dùng (spec interior/ceiling-molding.md).</summary>
        public static string MoldingsFolder => Sub(TpaFolderLayout.Library, TpaFolderLayout.Moldings);

        /// <summary>Biên dạng len chân tường của người dùng (spec interior/skirting.md câu 4).</summary>
        public static string SkirtingsFolder => Sub(TpaFolderLayout.Library, TpaFolderLayout.Skirtings);

        public static string StandardsFolder => Sub(TpaFolderLayout.Standards);

        public static string GridsFolder => Sub(TpaFolderLayout.Templates, TpaFolderLayout.Grids);

        public static string LevelsFolder => Sub(TpaFolderLayout.Templates, TpaFolderLayout.Levels);

        public static string ProjectsFolder => Sub(TpaFolderLayout.Templates, TpaFolderLayout.Projects);

        public static string BackupsFolder => Sub(TpaFolderLayout.Templates, TpaFolderLayout.Projects, TpaFolderLayout.Backups);

        public static string DeployFolder => Sub(TpaFolderLayout.Templates, TpaFolderLayout.Deploy);

        public static string SettingsFolder => Sub(TpaFolderLayout.Settings);

        /// <summary>File thiết lập cá nhân trong <c>Thiết lập\</c> (state.json, ui.json, shortcuts.json…).</summary>
        public static string SettingsFile(string name) => System.IO.Path.Combine(SettingsFolder, name);

        /// <summary>Đường dẫn trên đĩa của một file trong hồ sơ dự án (<c>Symbols/…</c>, <c>Furniture/…</c>, <c>RoomDeploy/…</c>); không thuộc thư mục nào → null.</summary>
        public static string? PackageFile(string? relativePath)
        {
            KeyValuePair<string[], string>? target = TpaFolderLayout.PackageTarget(relativePath);
            if (target is null)
            {
                return null;
            }

            string folder = Sub(target.Value.Key);
            return System.IO.Path.Combine(folder, target.Value.Value.Replace('/', System.IO.Path.DirectorySeparatorChar));
        }

        /// <summary>Mọi file thư viện đưa được vào hồ sơ dự án: (đường dẫn trong hồ sơ, đường dẫn trên đĩa).</summary>
        public static IEnumerable<KeyValuePair<string, string>> PackageFiles()
        {
            foreach (KeyValuePair<string, string[]> folder in TpaFolderLayout.PackageFolders)
            {
                string disk = Sub(folder.Value);
                string[] files;
                try
                {
                    files = Directory.Exists(disk) ? Directory.GetFiles(disk, "*", SearchOption.AllDirectories) : Array.Empty<string>();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (string file in files)
                {
                    string rest = file.Substring(disk.Length).TrimStart('\\', '/').Replace('\\', '/');
                    yield return new KeyValuePair<string, string>(folder.Key + "/" + rest, file);
                }
            }
        }

        public static string MarkerPath => System.IO.Path.Combine(Root, TpaFolderLayout.MarkerFile);

        /// <summary>Nội dung <c>tparch.json</c> (bộ tiêu chuẩn đang dùng…); không đọc được → mặc định.</summary>
        public static TpaFolderInfo ReadInfo()
        {
            try
            {
                return TpaFolderInfo.Parse(File.Exists(MarkerPath) ? File.ReadAllText(MarkerPath, Encoding.UTF8) : null);
            }
            catch (Exception)
            {
                return new TpaFolderInfo();
            }
        }

        /// <summary>Ghi <c>tparch.json</c>. Lỗi đĩa → false.</summary>
        public static bool WriteInfo(TpaFolderInfo info)
        {
            try
            {
                Directory.CreateDirectory(Root);
                WriteText(MarkerPath, (info ?? new TpaFolderInfo()).Serialize());
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Thư mục <paramref name="folder"/> đã có dữ liệu TP Arch (dấu nhận / một nhánh đã biết).</summary>
        public static bool HasData(string folder)
        {
            try
            {
                return Directory.Exists(folder)
                    && TpaFolderLayout.HasData(Directory.EnumerateFileSystemEntries(folder).Select(e => System.IO.Path.GetFileName(e)));
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Số file khớp <paramref name="pattern"/> trong <paramref name="folder"/> (dòng tóm tắt tab Thiết lập). Thư mục chưa có / lỗi → 0.</summary>
        public static int CountFiles(string folder, string pattern, bool recursive)
        {
            try
            {
                return Directory.Exists(folder)
                    ? Directory.EnumerateFiles(folder, pattern, recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Count()
                    : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>Thư mục trống (không file, không thư mục con) hoặc chưa có.</summary>
        public static bool IsEmpty(string folder)
        {
            try
            {
                return !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any();
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Đổi thư mục TP Arch (tab Thiết lập). <paramref name="copyCurrent"/> = chép dữ liệu của thư mục đang dùng sang (không ghi đè file đã có ở đích).
        /// Tạo cây thư mục + dấu nhận nếu thiếu, ghi file trỏ, báo <see cref="Changed"/>. Lỗi đĩa ném ra để giao diện báo.
        /// </summary>
        public static void SetRoot(string folder, bool copyCurrent)
        {
            string target = System.IO.Path.GetFullPath(folder ?? throw new ArgumentNullException(nameof(folder)));
            string current = Root;
            if (copyCurrent && !string.Equals(target.TrimEnd('\\'), current.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                Copy(TpaFolderLayout.MovePlan(current), target);
            }

            EnsureStructure(target);
            Directory.CreateDirectory(LocalFolder);
            WriteText(PointerFile, target);
            lock (Gate)
            {
                _root = target;
                Resolved.Clear();
            }

            Changed?.Invoke();
        }

        /// <summary>Tạo các thư mục của cây + dấu nhận (nếu thiếu). Thư mục con đã có với tên khác dạng Unicode → dùng cái đã có.</summary>
        public static void EnsureStructure(string root)
        {
            Directory.CreateDirectory(root);
            foreach (string[] parts in TpaFolderLayout.Folders)
            {
                string current = root;
                foreach (string part in parts)
                {
                    current = Child(current, part);
                }

                Directory.CreateDirectory(current);
            }

            string marker = System.IO.Path.Combine(root, TpaFolderLayout.MarkerFile);
            if (!File.Exists(marker))
            {
                WriteText(marker, new TpaFolderInfo().Serialize());
            }
        }

        /// <summary>
        /// Chép theo kế hoạch vào <paramref name="root"/>: file / cây thư mục; file đã có ở đích GIỮ (không ghi đè); nguồn không có → bỏ qua. Trả về số file đã chép.
        /// </summary>
        public static int Copy(IEnumerable<CopyStep> plan, string root)
        {
            int copied = 0;
            foreach (CopyStep step in plan ?? Enumerable.Empty<CopyStep>())
            {
                string target = root;
                foreach (string part in step.Target)
                {
                    target = Child(target, part);
                }

                try
                {
                    if (step.IsFolder)
                    {
                        copied += CopyTree(step.Source, target);
                    }
                    else if (File.Exists(step.Source) && !File.Exists(target))
                    {
                        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
                        File.Copy(step.Source, target, false);
                        copied++;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // một nhánh lỗi (file đang khóa…) không chặn phần còn lại
                }
            }

            return copied;
        }

        /// <summary>Đọc lại file trỏ ở lần hỏi sau (test / sau khi máy khác đổi).</summary>
        public static void Reset()
        {
            lock (Gate)
            {
                _root = null;
                Resolved.Clear();
            }
        }

        /// <summary>Chỉ cho test: thay <c>%AppData%\TPArch</c> và Documents bằng thư mục tạm (null = trả lại).</summary>
        public static void UseFolders(string? localFolder, string? documents)
        {
            lock (Gate)
            {
                _localOverride = localFolder;
                _documentsOverride = documents;
                _root = null;
                Resolved.Clear();
            }
        }

        /// <summary>Thư mục thư viện cửa trước 16/12 (người dùng chọn — khóa <c>walls.doorLibrary.root</c> trong state.json cũ — hoặc <c>Documents\TP_Doors</c>).</summary>
        public static string? LegacyDoorRoot()
        {
            try
            {
                string state = System.IO.Path.Combine(LocalFolder, "state.json");
                string chosen = File.Exists(state)
                    ? UserState.Deserialize(File.ReadAllText(state, Encoding.UTF8)).GetString("walls.doorLibrary.root")
                    : string.Empty;
                if (chosen.Length > 0 && Directory.Exists(chosen))
                {
                    return chosen;
                }

                string documents = System.IO.Path.Combine(
                    _documentsOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TP_Doors");
                return Directory.Exists(documents) ? documents : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Resolve()
        {
            try
            {
                if (File.Exists(PointerFile))
                {
                    string pointed = File.ReadAllText(PointerFile, Encoding.UTF8).Trim();
                    if (pointed.Length > 0)
                    {
                        return pointed; // không mở được (ổ mạng chưa chạy) vẫn giữ — không tự tạo chỗ khác
                    }
                }
            }
            catch (Exception)
            {
                // đọc file trỏ lỗi → coi như lần đầu
            }

            string root = DefaultRoot;
            try
            {
                bool fresh = !HasData(root);
                EnsureStructure(root);
                if (fresh)
                {
                    Copy(TpaFolderLayout.LegacyPlan(LocalFolder, LegacyDoorRoot()), root);
                }

                Directory.CreateDirectory(LocalFolder);
                WriteText(PointerFile, root);
            }
            catch (Exception)
            {
                // không tạo được (quyền) → vẫn trả đường dẫn; kho đọc rỗng, IsAvailable = false
            }

            return root;
        }

        private static int CopyTree(string source, string target)
        {
            if (!Directory.Exists(source))
            {
                return 0;
            }

            int copied = 0;
            Directory.CreateDirectory(target);
            foreach (string file in Directory.GetFiles(source))
            {
                string to = System.IO.Path.Combine(target, System.IO.Path.GetFileName(file));
                if (File.Exists(to))
                {
                    continue;
                }

                try
                {
                    File.Copy(file, to, false);
                    copied++;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // file đang khóa → bỏ qua file đó
                }
            }

            foreach (string folder in Directory.GetDirectories(source))
            {
                copied += CopyTree(folder, Child(target, System.IO.Path.GetFileName(folder)));
            }

            return copied;
        }

        /// <summary>Thư mục con <paramref name="name"/> của <paramref name="parent"/>: đã có (kể cả khác dạng Unicode / hoa thường) → tên đã có; chưa → tên chuẩn.</summary>
        private static string Child(string parent, string name)
        {
            string exact = System.IO.Path.Combine(parent, name);
            try
            {
                if (Directory.Exists(exact) || File.Exists(exact) || !Directory.Exists(parent))
                {
                    return exact;
                }

                string? other = Directory.EnumerateFileSystemEntries(parent)
                    .FirstOrDefault(e => TpaFolderLayout.SameName(System.IO.Path.GetFileName(e), name));
                return other ?? exact;
            }
            catch (Exception)
            {
                return exact;
            }
        }

        private static void WriteText(string path, string text)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
        }
    }
}
