using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>Một template dự án trên máy (hoặc bản sao lưu): tên = tên file, đường dẫn, lúc lưu.</summary>
    public sealed class StoredTemplate
    {
        public StoredTemplate(string name, string path, DateTime modified)
        {
            Name = name;
            Path = path;
            Modified = modified;
        }

        public string Name { get; }

        public string Path { get; }

        public DateTime Modified { get; }
    }

    /// <summary>
    /// Template dự án trên máy (V5-1, spec docs/specs/ui/free-drawing.md): mỗi template một file <c>%AppData%\TPArch\Templates\&lt;tên&gt;.tpaproj</c> — bản vẽ nào cũng thấy,
    /// cập nhật tool không xóa (AGENTS mục 22). Chỉ đọc / ghi file, không gọi AutoCAD (tab dùng trực tiếp được). Liệt kê chỉ đọc TÊN + ngày file, không mở nội dung (mục 33).
    /// </summary>
    internal static class ProjectTemplateLibrary
    {
        /// <summary>Danh sách template trên máy vừa đổi (lưu / nhập / xóa / có bản sao lưu mới) — tab Dự án nghe để nạp lại.</summary>
        public static event Action? Changed;

        public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch");

        public static string Folder => Path.Combine(Root, ProjectTemplates.Folder);

        public static string BackupFolder => Path.Combine(Root, ProjectPackages.BackupFolder);

        /// <summary>Template trên máy, sắp theo tên.</summary>
        public static List<StoredTemplate> List() =>
            Files(Folder).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>Bản sao lưu mới nhất (tool tự lưu trước mỗi lần nạp / về gốc) — dòng "Trước lần nạp" trên tab; chưa có → null.</summary>
        public static StoredTemplate? LatestBackup() => Files(BackupFolder).OrderByDescending(t => t.Modified).FirstOrDefault();

        public static StoredTemplate? Find(string? name) =>
            List().FirstOrDefault(t => string.Equals(t.Name, (name ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Lưu template theo tên (trùng tên = thay — bản cũ vào Thùng rác Windows, lỡ tay còn lấy lại được). Trả về đường dẫn file.</summary>
        public static string Save(string name, ProjectPackage package)
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, ProjectTemplates.FileName(name));
            string temp = path + ".tmp";
            File.WriteAllText(temp, ProjectPackages.Serialize(package), new UTF8Encoding(false)); // ghi xong bản mới rồi mới bỏ bản cũ
            if (File.Exists(path) && !Recycle(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
            Changed?.Invoke();
            return path;
        }

        /// <summary>Chép một file .tpaproj từ ngoài vào danh sách — trùng tên template đang có → "Tên (2)", không ghi đè.</summary>
        public static StoredTemplate Import(string sourcePath)
        {
            Directory.CreateDirectory(Folder);
            string name = ProjectTemplates.UniqueName(Path.GetFileNameWithoutExtension(sourcePath), List().Select(t => t.Name));
            string path = Path.Combine(Folder, ProjectTemplates.FileName(name));
            File.Copy(sourcePath, path, overwrite: false);
            File.SetLastWriteTime(path, DateTime.Now);
            Changed?.Invoke();
            return new StoredTemplate(name, path, DateTime.Now);
        }

        /// <summary>Xóa template khỏi máy — file vào Thùng rác Windows (lỡ tay còn lấy lại được); bản vẽ đã nạp không đổi. Không có → false.</summary>
        public static bool Remove(string name)
        {
            StoredTemplate? template = Find(name);
            if (template is null)
            {
                return false;
            }

            if (!Recycle(template.Path))
            {
                File.Delete(template.Path);
            }

            Changed?.Invoke();
            return true;
        }

        private const int FoDelete = 3;

        private const ushort FofSilentUndo = 0x0004 | 0x0010 | 0x0040 | 0x0400; // FOF_SILENT | FOF_NOCONFIRMATION | FOF_ALLOWUNDO | FOF_NOERRORUI

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileOperation
        {
            public IntPtr Window;
            public int Function;
            public string From;
            public string? To;
            public ushort Flags;
            public bool Aborted;
            public IntPtr NameMappings;
            public string? ProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref FileOperation operation);

        /// <summary>Đưa file vào Thùng rác; không được (ổ không có thùng rác…) → false để bên gọi xóa thẳng.</summary>
        private static bool Recycle(string path)
        {
            try
            {
                var operation = new FileOperation { Function = FoDelete, From = path + "\0\0", Flags = FofSilentUndo };
                return SHFileOperation(ref operation) == 0 && !File.Exists(path);
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
            {
                return false;
            }
        }

        /// <summary>Đọc file template / hồ sơ / bản sao lưu; không phải file TP-Arch → <see cref="InvalidDataException"/> (lời báo tiếng Việt).</summary>
        public static ProjectPackage Read(string path) => ProjectPackages.Deserialize(File.ReadAllText(path, Encoding.UTF8));

        public static void Write(string path, ProjectPackage package)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, ProjectPackages.Serialize(package), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
        }

        /// <summary>Báo danh sách đổi (sau khi tool tự sao lưu).</summary>
        public static void RaiseChanged() => Changed?.Invoke();

        private static IEnumerable<StoredTemplate> Files(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return Enumerable.Empty<StoredTemplate>();
            }

            try
            {
                return Directory.GetFiles(folder, "*" + ProjectPackages.Extension)
                    .Select(f => new StoredTemplate(Path.GetFileNameWithoutExtension(f), f, File.GetLastWriteTime(f)))
                    .ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ProjectRuntime.Logger?.Error("Không liệt kê được template dự án.", ex);
                return Enumerable.Empty<StoredTemplate>();
            }
        }
    }
}
