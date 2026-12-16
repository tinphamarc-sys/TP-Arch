using System;
using System.IO;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Thư viện mẫu ký hiệu mặt bằng gốc tự vẽ (workflow v2 V4 — hướng nhìn, trích đoạn; người dùng chốt 08/11: thư viện trên máy + chép vào bản vẽ):
    /// <c>%AppData%\TPArch\Symbols\deploy-symbols.json</c> + mỗi mẫu một file <c>&lt;block&gt;.dwg</c> cùng thư mục với thư viện ký hiệu cos. Chỉ đọc / ghi file.
    /// Cập nhật tool không xóa thư mục này.
    /// </summary>
    internal sealed class DeploySymbolLibrary
    {
        public const string FileName = "deploy-symbols.json";

        public DeploySymbolLibrary()
        {
        }

        public DeploySymbolLibrary(string folder)
        {
            _folder = folder;
        }

        private readonly string? _folder;

        /// <summary>Thư mục thư viện: <c>TP ArchThư việnKý hiệu</c> (ADR-0031 — theo thư mục TP Arch đang dùng, đổi thư mục là đổi theo); test truyền thư mục riêng.</summary>
        public string Folder => _folder ?? TPArch.Core.Persistence.TpaFolder.SymbolsFolder;

        public string LibraryFile => Path.Combine(Folder, FileName);

        public string BlockFile(string blockName) => Path.Combine(Folder, LevelMarkLibrary.SafeFileName(blockName) + ".dwg");

        public DeploySymbolLibraryData Load()
        {
            try
            {
                return File.Exists(LibraryFile)
                    ? JsonCodec.Deserialize<DeploySymbolLibraryData>(File.ReadAllText(LibraryFile, Encoding.UTF8))
                    : new DeploySymbolLibraryData();
            }
            catch (Exception)
            {
                return new DeploySymbolLibraryData();
            }
        }

        public void Add(DeploySymbolItem item)
        {
            DeploySymbolLibraryData data = Load();
            if (data.Items.Count == 0 && File.Exists(LibraryFile) && new FileInfo(LibraryFile).Length > 10)
            {
                File.Copy(LibraryFile, LibraryFile + ".bak", true); // đọc lỗi (file hỏng) → giữ bản cũ, không ghi đè mất mẫu
            }

            DeploySymbolRules.Upsert(data, item);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(LibraryFile, JsonCodec.Serialize(data), new UTF8Encoding(false));
        }
    }
}
