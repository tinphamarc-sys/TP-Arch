using System;
using System.IO;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Thư viện mẫu nội dung ghi chú vật liệu trên máy (người dùng chốt 25/11 "Máy + theo loại"): %AppData%\TPArch\RoomDeploy\notes.json — dùng chung mọi bản vẽ, cập nhật tool
    /// không xóa (AGENTS.md mục 22). Chưa có file → bộ mẫu ban đầu.
    /// </summary>
    internal static class NotePresetStore
    {
        public static string LibraryFile => Path.Combine(FileRoomDeployPresetStore.Folder, "notes.json");

        public static NotePresetLibrary Load()
        {
            try
            {
                return File.Exists(LibraryFile)
                    ? JsonCodec.Deserialize<NotePresetLibrary>(File.ReadAllText(LibraryFile, Encoding.UTF8)) ?? NotePresetLibrary.Defaults()
                    : NotePresetLibrary.Defaults();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Runtime.Serialization.SerializationException)
            {
                ProjectRuntime.Logger?.Error("Không đọc được mẫu ghi chú vật liệu.", ex);
                return NotePresetLibrary.Defaults();
            }
        }

        public static void Save(NotePresetLibrary library)
        {
            try
            {
                Directory.CreateDirectory(FileRoomDeployPresetStore.Folder);
                string temp = LibraryFile + ".tmp";
                File.WriteAllText(temp, JsonCodec.Serialize(library), new UTF8Encoding(false));
                if (File.Exists(LibraryFile))
                {
                    File.Delete(LibraryFile);
                }

                File.Move(temp, LibraryFile);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ProjectRuntime.Logger?.Error("Không ghi được mẫu ghi chú vật liệu.", ex);
            }
        }
    }
}
