using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Thư viện model cửa của người dùng (spec door-library.md):
    /// <c>%AppData%\TPArch\DoorLibrary\door-library.json</c> + mỗi block tự vẽ một file <c>&lt;tên block&gt;.dwg</c> cùng thư mục.
    /// Dùng chung cho mọi bản vẽ trên máy; chia sẻ bằng Xuất / Nhập (file .json + các .dwg đi kèm).
    /// Không dùng AutoCAD API (đọc / chép block .dwg do <see cref="DoorBlocks"/> làm).
    /// </summary>
    internal sealed class DoorLibraryStore
    {
        public const string FileName = "door-library.json";

        public DoorLibraryStore()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch", "DoorLibrary"))
        {
        }

        public DoorLibraryStore(string folder)
        {
            Folder = folder ?? throw new ArgumentNullException(nameof(folder));
        }

        public string Folder { get; }

        public string LibraryFile => Path.Combine(Folder, FileName);

        /// <summary>Sửa đổi gần nhất được lưu (để bảng "Thông tin cửa" tự nạp lại danh sách).</summary>
        public event EventHandler? Saved;

        /// <summary>File block của một model (có thể chưa tồn tại).</summary>
        public string BlockFile(string blockName) => Path.Combine(Folder, SafeFileName(blockName) + ".dwg");

        /// <summary>Đọc thư viện; chưa có → rỗng. File hỏng → đổi tên thành .bad-*.json, trả rỗng + cảnh báo.</summary>
        public DoorLibrary Load(ICollection<string>? warnings = null)
        {
            if (!File.Exists(LibraryFile))
            {
                return new DoorLibrary();
            }

            try
            {
                return JsonCodec.Deserialize<DoorLibrary>(File.ReadAllText(LibraryFile, Encoding.UTF8));
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException
                || ex is System.Runtime.Serialization.SerializationException)
            {
                string backup = Path.Combine(Folder, $"door-library.bad-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                try
                {
                    File.Move(LibraryFile, backup);
                }
                catch (IOException)
                {
                    // giữ nguyên file hỏng nếu không đổi tên được
                }

                warnings?.Add($"Thư viện cửa bị lỗi, đã cất sang {Path.GetFileName(backup)} và bắt đầu thư viện trống ({ex.Message}).");
                return new DoorLibrary();
            }
        }

        /// <summary>Ghi an toàn (file tạm rồi thay thế).</summary>
        public void Save(DoorLibrary library)
        {
            if (library is null)
            {
                throw new ArgumentNullException(nameof(library));
            }

            Directory.CreateDirectory(Folder);
            string temp = LibraryFile + ".tmp";
            File.WriteAllText(temp, JsonCodec.Serialize(library), new UTF8Encoding(false));
            if (File.Exists(LibraryFile))
            {
                File.Replace(temp, LibraryFile, null);
            }
            else
            {
                File.Move(temp, LibraryFile);
            }

            Saved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Xuất các model chọn ra <paramref name="jsonPath"/> + chép block .dwg đi kèm cùng thư mục. Trả về số block đã chép.</summary>
        public int Export(DoorLibrary library, IEnumerable<string> modelIds, string jsonPath)
        {
            DoorLibrary subset = library.Subset(modelIds);
            string targetFolder = Path.GetDirectoryName(Path.GetFullPath(jsonPath)) ?? Folder;
            Directory.CreateDirectory(targetFolder);
            File.WriteAllText(jsonPath, JsonCodec.Serialize(subset), new UTF8Encoding(false));

            int copied = 0;
            foreach (string block in subset.Models.Where(m => m.Style.HasBlock).Select(m => m.Style.BlockName).Distinct())
            {
                string source = BlockFile(block);
                string target = Path.Combine(targetFolder, Path.GetFileName(source));
                if (File.Exists(source) && !PathsEqual(source, target))
                {
                    File.Copy(source, target, true);
                    copied++;
                }
            }

            return copied;
        }

        /// <summary>
        /// Nhập file .json (xuất từ máy khác) vào thư viện + chép block .dwg nằm cạnh file vào thư mục thư viện.
        /// Trả về số model đã nhập; block thiếu file ghi vào <paramref name="warnings"/>.
        /// </summary>
        public int Import(DoorLibrary library, string jsonPath, ICollection<string> warnings)
        {
            DoorLibrary incoming = JsonCodec.Deserialize<DoorLibrary>(File.ReadAllText(jsonPath, Encoding.UTF8));
            string sourceFolder = Path.GetDirectoryName(Path.GetFullPath(jsonPath)) ?? string.Empty;
            Directory.CreateDirectory(Folder);
            foreach (string block in incoming.Models.Where(m => m.Style.HasBlock).Select(m => m.Style.BlockName).Distinct())
            {
                string source = Path.Combine(sourceFolder, SafeFileName(block) + ".dwg");
                string target = BlockFile(block);
                if (File.Exists(source))
                {
                    if (!PathsEqual(source, target))
                    {
                        File.Copy(source, target, true);
                    }
                }
                else if (!File.Exists(target))
                {
                    warnings.Add($"Thiếu file block {Path.GetFileName(source)} cạnh file nhập — model dùng block này sẽ vẽ theo tham số.");
                }
            }

            return library.Import(incoming);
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

        private static bool PathsEqual(string a, string b) =>
            string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    }
}
