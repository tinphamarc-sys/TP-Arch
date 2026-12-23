using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Phần thư viện đồ nằm trên đĩa (không gọi AutoCAD): món dựng sẵn + file .dwg trong <c>TP Arch › Thư viện › Nội thất</c> (kể cả <c>Phòng\Loại\</c>) + <c>thu-vien.json</c> (★, số đo đã lưu vào mẫu).
    /// Nhớ kết quả đọc đĩa một lúc: bấm chọn đồ liên tiếp không quét thư mục (Google Drive) mỗi lần — AGENTS mục 33.
    /// </summary>
    internal static class FurnitureDisk
    {
        private const int KeepMilliseconds = 30000;

        private static (int Tick, string Folder, List<string> Files, FurnitureLibraryState State)? _cache;

        public static string Folder => TpaFolder.FurnitureFolder;

        public static FurnitureLibraryState State => Get().State;

        /// <summary>Bỏ bản nhớ — lần hỏi sau đọc lại đĩa (vào lệnh Đặt đồ).</summary>
        public static void Refresh() => _cache = null;

        /// <summary>Đường dẫn tương đối của mọi file .dwg trong thư viện (file ở gốc trước).</summary>
        public static IReadOnlyList<string> Files => Get().Files;

        /// <summary>Đồ dựng sẵn + file thư viện, số đo đã lưu vào mẫu áp sẵn. Mỗi lần gọi là bản mới (sửa được).</summary>
        public static List<FurnitureChoice> Choices()
        {
            List<FurnitureChoice> result = FurnitureRules.Catalog.Select(FurnitureChoice.Of).Concat(Files.Select(FurnitureLibraryRules.FromFile)).ToList();
            State.Apply(result);
            return result;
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

        /// <summary>Sửa thu-vien.json. Không ghi được → báo trong palette, trả false.</summary>
        public static bool Update(Action<FurnitureLibraryState> change)
        {
            try
            {
                FurnitureLibraryState state = FurnitureLibraryStore.Update(Folder, change);
                if (_cache is (int tick, string folder, List<string> files, FurnitureLibraryState _))
                {
                    _cache = (tick, folder, files, state);
                }

                return true;
            }
            catch (Exception ex)
            {
                InteriorRuntime.Logger?.Warn("Không ghi được thu-vien.json: " + ex.Message);
                TPArch.UI.Feedback.Toasts.Error("Không ghi được thư viện nội thất");
                return false;
            }
        }

        /// <summary>Mở thư mục thư viện trong Explorer (chép .dwg vào là có trong Thư viện).</summary>
        public static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + Folder + "\"") { UseShellExecute = true });
                Refresh();
            }
            catch (Exception ex)
            {
                InteriorRuntime.Logger?.Warn("Không mở được thư mục thư viện đồ: " + ex.Message);
                TPArch.UI.Feedback.Toasts.Warning("Không mở được thư mục thư viện");
            }
        }

        private static (List<string> Files, FurnitureLibraryState State) Get()
        {
            string root = Folder;
            if (_cache is (int tick, string folder, List<string> known, FurnitureLibraryState saved) && folder == root && unchecked(Environment.TickCount - tick) < KeepMilliseconds)
            {
                return (known, saved);
            }

            var files = new List<string>();
            try
            {
                if (Directory.Exists(root))
                {
                    string prefix = root.TrimEnd('\\', '/') + "\\";
                    files = Directory.GetFiles(root, "*.dwg", SearchOption.AllDirectories)
                        .Select(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? f.Substring(prefix.Length) : Path.GetFileName(f))
                        .OrderBy(f => f.IndexOf('\\') < 0 ? 0 : 1).ThenBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được thư mục: chỉ hiện đồ dựng sẵn.
            }

            FurnitureLibraryState state = FurnitureLibraryStore.Read(root);
            _cache = (Environment.TickCount, root, files, state);
            return (files, state);
        }
    }
}
