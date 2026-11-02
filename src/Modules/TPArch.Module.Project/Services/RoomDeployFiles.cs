using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Hộp chọn file mẫu triển khai: mở sẵn thư mục dùng lần trước (nhớ <c>deploy.presets.folder</c>) → thư mục bản vẽ; mở file thì chọn sẵn file mới nhất
    /// (AGENTS.md nguyên tắc 13).
    /// </summary>
    internal sealed class RoomDeployFiles : IRoomDeployFiles
    {
        private const string FolderKey = "deploy.presets.folder";

        private const string Filter = "Mẫu triển khai phòng (*.json)|*.json";

        public string? PickImport()
        {
            string folder = StartFolder();
            var dialog = new OpenFileDialog { Title = "Nhập mẫu triển khai", Filter = Filter, InitialDirectory = folder, FileName = Newest(folder) };
            if (dialog.ShowDialog() != true)
            {
                return null;
            }

            Remember(dialog.FileName);
            return dialog.FileName;
        }

        public string? PickExport(string suggestedName)
        {
            var dialog = new SaveFileDialog { Title = "Xuất mẫu triển khai", Filter = Filter, InitialDirectory = StartFolder(), FileName = suggestedName };
            if (dialog.ShowDialog() != true)
            {
                return null;
            }

            Remember(dialog.FileName);
            return dialog.FileName;
        }

        private static void Remember(string path) => ToolState.SetString(FolderKey, Path.GetDirectoryName(path) ?? string.Empty);

        private static string StartFolder()
        {
            string folder = ToolState.GetString(FolderKey);
            if (Directory.Exists(folder))
            {
                return folder;
            }

            try
            {
                string? drawing = AcApp.DocumentManager.MdiActiveDocument?.Name;
                string? directory = string.IsNullOrEmpty(drawing) ? null : Path.GetDirectoryName(drawing);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                {
                    return directory!;
                }
            }
            catch (Exception)
            {
                // Bản vẽ chưa lưu: dùng Tài liệu.
            }

            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private static string Newest(string folder)
        {
            try
            {
                return new DirectoryInfo(folder).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).Select(f => f.Name).FirstOrDefault() ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
