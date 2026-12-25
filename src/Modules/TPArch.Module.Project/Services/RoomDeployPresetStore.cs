using System;
using System.IO;
using System.Text;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>Kho mẫu triển khai phòng / bảng triển khai đọc ghi (TK5) — giả được trong test.</summary>
    public interface IRoomDeployPresetStore
    {
        RoomDeployPresetSet Load();

        void Save(RoomDeployPresetSet set);

        /// <summary>Nhập từ file (gộp, trùng tên thêm hậu tố) — trả số mẫu đã thêm.</summary>
        int Import(RoomDeployPresetSet set, string path);

        void Export(RoomDeployPresetSet set, string path);

        /// <summary>Vừa ghi mẫu (từ tab hoặc từ bảng Thiết lập bộ) — tab dựng lại thẻ, không cần nút Đọc lại.</summary>
        event EventHandler? Saved;
    }

    /// <summary>Thư viện mẫu trên máy: %AppData%\TPArch\RoomDeploy\presets.json (quy tắc 22 — cập nhật tool không xóa).</summary>
    public sealed class FileRoomDeployPresetStore : IRoomDeployPresetStore
    {
        public static readonly FileRoomDeployPresetStore Default = new FileRoomDeployPresetStore();

        public event EventHandler? Saved;

        public static string Folder => TPArch.Core.Persistence.TpaFolder.DeployFolder;

        public static string LibraryFile => Path.Combine(Folder, "presets.json");

        public RoomDeployPresetSet Load()
        {
            try
            {
                return File.Exists(LibraryFile) ? RoomDeployPresetRules.FromJson(File.ReadAllText(LibraryFile, Encoding.UTF8)) : new RoomDeployPresetSet();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ProjectRuntime.Logger?.Error("Không đọc được mẫu triển khai phòng.", ex);
                return new RoomDeployPresetSet();
            }
        }

        public void Save(RoomDeployPresetSet set)
        {
            Directory.CreateDirectory(Folder);
            string temp = LibraryFile + ".tmp";
            File.WriteAllText(temp, RoomDeployPresetRules.ToJson(set), new UTF8Encoding(false));
            if (File.Exists(LibraryFile))
            {
                File.Delete(LibraryFile);
            }

            File.Move(temp, LibraryFile);
            Saved?.Invoke(this, EventArgs.Empty);
        }

        public int Import(RoomDeployPresetSet set, string path)
        {
            RoomDeployPresetSet imported = RoomDeployPresetRules.FromJson(File.ReadAllText(path, Encoding.UTF8));
            int added = RoomDeployPresetRules.Merge(set, imported);
            Save(set);
            return added;
        }

        public void Export(RoomDeployPresetSet set, string path) =>
            File.WriteAllText(path, RoomDeployPresetRules.ToJson(new RoomDeployPresetSet { Presets = set.Presets }), new UTF8Encoding(false));
    }
}
