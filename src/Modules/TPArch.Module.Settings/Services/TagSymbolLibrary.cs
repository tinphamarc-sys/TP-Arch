using System;
using System.IO;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Thư viện ký hiệu tag cá nhân (theo người dùng Windows, dùng cho mọi dự án — tags-v2 T4):
    /// <c>%AppData%\TPArch\Symbols\tag-symbols.json</c> (cùng thư mục ký hiệu cos).
    /// Chỉ đọc / ghi file — không gọi AutoCAD (ViewModel dùng trực tiếp được).
    /// </summary>
    public sealed class TagSymbolLibrary
    {
        public TagSymbolLibrary()
        {
        }

        public TagSymbolLibrary(string folder)
        {
            _folder = folder;
        }

        private readonly string? _folder;

        /// <summary>Thư mục thư viện: <c>TP ArchThư việnKý hiệu</c> (ADR-0031 — theo thư mục TP Arch đang dùng, đổi thư mục là đổi theo); test truyền thư mục riêng.</summary>
        public string Folder => _folder ?? TPArch.Core.Persistence.TpaFolder.SymbolsFolder;

        public string LibraryFile => Path.Combine(Folder, SymbolFiles.TagLibraryFile);

        public TagSymbolLibraryData Load()
        {
            try
            {
                return File.Exists(LibraryFile)
                    ? JsonCodec.Deserialize<TagSymbolLibraryData>(File.ReadAllText(LibraryFile, Encoding.UTF8))
                    : new TagSymbolLibraryData();
            }
            catch (Exception)
            {
                return new TagSymbolLibraryData();
            }
        }

        /// <summary>Thêm / thay (cùng tên) một ký hiệu.</summary>
        public void Add(TagSymbol symbol)
        {
            TagSymbolLibraryData data = Load();
            TagSymbol copy = symbol.Clone().Normalize();
            data.Items.RemoveAll(i => string.Equals(i.Name, copy.Name, StringComparison.OrdinalIgnoreCase));
            data.Items.Add(copy);
            Save(data);
        }

        /// <summary>Xóa khỏi thư viện cá nhân (bản vẽ đã dùng ký hiệu này vẫn giữ nguyên).</summary>
        public bool Remove(string name)
        {
            TagSymbolLibraryData data = Load();
            if (data.Items.RemoveAll(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)) == 0)
            {
                return false;
            }

            Save(data);
            return true;
        }

        private void Save(TagSymbolLibraryData data)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(LibraryFile, JsonCodec.Serialize(data), new UTF8Encoding(false));
        }
    }
}
