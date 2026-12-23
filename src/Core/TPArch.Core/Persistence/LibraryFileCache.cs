using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Bộ nhớ đệm đọc một thư mục thư viện .dwg (cùng cách với <see cref="Walls.DoorLibraryCache"/>): đường dẫn tương đối + cỡ + giờ sửa → dữ liệu đã đọc. Chỉ mở .dwg mới / đổi;
    /// gốc khác → bỏ hết. Nằm riêng từng máy (<see cref="TpaFolder.LocalFolder"/>), mất cũng không sao.
    /// </summary>
    [DataContract]
    public sealed class LibraryFileCache<T>
        where T : class
    {
        [DataMember(Name = "root", Order = 1)]
        public string Root { get; set; } = string.Empty;

        [DataMember(Name = "files", Order = 2)]
        public List<LibraryFileCacheItem<T>> Files { get; set; } = new List<LibraryFileCacheItem<T>>();

        public LibraryFileCacheItem<T>? Lookup(string path, long size, long ticks) =>
            Files.FirstOrDefault(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase) && f.Size == size && f.Ticks == ticks);

        /// <param name="entry">null = file đọc được nhưng không có gì dùng được — nhớ luôn để không mở lại.</param>
        public void Put(string path, long size, long ticks, T? entry)
        {
            Files.RemoveAll(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase));
            Files.Add(new LibraryFileCacheItem<T> { Path = path, Size = size, Ticks = ticks, Entry = entry });
        }

        /// <summary>Bỏ mục của file không còn; trả số mục đã bỏ.</summary>
        public int Prune(IEnumerable<string> existing)
        {
            var keep = new HashSet<string>(existing ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            return Files.RemoveAll(f => !keep.Contains(f.Path));
        }

        /// <summary>Đọc file đệm; hỏng / gốc khác → bản trống cho gốc này.</summary>
        public static LibraryFileCache<T> Load(string file, string root)
        {
            try
            {
                if (File.Exists(file) && JsonCodec.Deserialize<LibraryFileCache<T>>(File.ReadAllText(file, Encoding.UTF8)) is LibraryFileCache<T> cache
                    && string.Equals(cache.Root, root, StringComparison.OrdinalIgnoreCase))
                {
                    return cache;
                }
            }
            catch (Exception)
            {
                // Đệm hỏng: đọc lại các .dwg.
            }

            return new LibraryFileCache<T> { Root = root ?? string.Empty };
        }

        public void Save(string file)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file) ?? string.Empty);
                File.WriteAllText(file, JsonCodec.Serialize(this), new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không ghi được đệm: lần sau đọc lại .dwg.
            }
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Root ??= string.Empty;
            Files = (Files ?? new List<LibraryFileCacheItem<T>>()).Where(f => f != null && !string.IsNullOrEmpty(f.Path)).ToList();
        }
    }

    [DataContract]
    public sealed class LibraryFileCacheItem<T>
        where T : class
    {
        [DataMember(Name = "path", Order = 1)]
        public string Path { get; set; } = string.Empty;

        [DataMember(Name = "size", Order = 2)]
        public long Size { get; set; }

        [DataMember(Name = "ticks", Order = 3)]
        public long Ticks { get; set; }

        [DataMember(Name = "entry", Order = 4, EmitDefaultValue = false)]
        public T? Entry { get; set; }
    }
}
