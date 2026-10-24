using System;
using System.IO;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Thư viện ký hiệu tag cá nhân (theo người dùng Windows, dùng cho mọi dự án — tags-v2 T4):
    /// <c>%AppData%\TPArch\Symbols\tag-symbols.json</c>; block công ty ghi <c>&lt;block&gt;.dwg</c> cùng thư mục (chung với ký hiệu cos).
    /// Chỉ đọc / ghi file — không gọi AutoCAD (ViewModel dùng trực tiếp được).
    /// </summary>
    public sealed class TagSymbolLibrary
    {
        public TagSymbolLibrary()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch", "Symbols"))
        {
        }

        public TagSymbolLibrary(string folder)
        {
            Folder = folder;
        }

        public string Folder { get; }

        public string LibraryFile => Path.Combine(Folder, SymbolFiles.TagLibraryFile);

        public string BlockFile(string blockName) => Path.Combine(Folder, SymbolFiles.SafeFileName(blockName) + ".dwg");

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

        /// <summary>Xóa khỏi thư viện (file .dwg của block giữ lại — ký hiệu cos / bản vẽ khác có thể dùng).</summary>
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
