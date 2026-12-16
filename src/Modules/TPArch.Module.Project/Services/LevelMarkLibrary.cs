using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Thư viện ký hiệu cos cá nhân (theo người dùng Windows): <c>%AppData%\TPArch\Symbols\level-marks.json</c> + mỗi ký hiệu một
    /// file <c>&lt;block&gt;.dwg</c> cùng thư mục. Chỉ đọc / ghi file — không gọi AutoCAD (tab dùng trực tiếp được).
    /// </summary>
    internal sealed class LevelMarkLibrary
    {
        public const string FileName = "level-marks.json";

        public LevelMarkLibrary()
        {
        }

        public LevelMarkLibrary(string folder)
        {
            _folder = folder;
        }

        private readonly string? _folder;

        /// <summary>Thư mục thư viện: <c>TP ArchThư việnKý hiệu</c> (ADR-0031 — theo thư mục TP Arch đang dùng, đổi thư mục là đổi theo); test truyền thư mục riêng.</summary>
        public string Folder => _folder ?? TPArch.Core.Persistence.TpaFolder.SymbolsFolder;

        public string LibraryFile => Path.Combine(Folder, FileName);

        /// <summary>Thư viện vừa ghi (thêm / xóa ký hiệu).</summary>
        public event EventHandler? Saved;

        public string BlockFile(string blockName) => Path.Combine(Folder, SafeFileName(blockName) + ".dwg");

        public LevelMarkLibraryData Load()
        {
            try
            {
                return File.Exists(LibraryFile)
                    ? JsonCodec.Deserialize<LevelMarkLibraryData>(File.ReadAllText(LibraryFile, Encoding.UTF8))
                    : new LevelMarkLibraryData();
            }
            catch (Exception)
            {
                return new LevelMarkLibraryData();
            }
        }

        public void Add(LevelMarkSymbol symbol)
        {
            LevelMarkLibraryData data = Load();
            data.Items.RemoveAll(i => string.Equals(i.Block, symbol.Block, StringComparison.OrdinalIgnoreCase));
            data.Items.Add(symbol);
            Save(data);
        }

        /// <summary>Xóa khỏi thư viện (cả file .dwg). Bản vẽ đã dùng vẫn giữ block bên trong.</summary>
        public void Remove(string block)
        {
            LevelMarkLibraryData data = Load();
            if (data.Items.RemoveAll(i => string.Equals(i.Block, block, StringComparison.OrdinalIgnoreCase)) == 0)
            {
                return;
            }

            Save(data);
            try
            {
                File.Delete(BlockFile(block));
            }
            catch (IOException)
            {
                // File đang mở: để lại, không ảnh hưởng thư viện.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public static string SafeFileName(string name) => SymbolFiles.SafeFileName(name);

        private void Save(LevelMarkLibraryData data)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(LibraryFile, JsonCodec.Serialize(data), new UTF8Encoding(false));
            Saved?.Invoke(this, EventArgs.Empty);
        }
    }
}
