using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using TPArch.Cad.AutoCAD;
using TPArch.Module.Settings.ViewModels;
using TPArch.UI.Hatching;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Mở bảng "Chọn mẫu hatch" (ảnh xem trước) làm hộp thoại con của cửa sổ AutoCAD. Nút Thêm thư viện (02/11): chọn file .pat (mở ở thư mục lần trước, chọn sẵn
    /// file mới nhất — nguyên tắc giao diện 13) → <see cref="HatchPatternCatalog.ImportLibrary"/> → bảng hiện thêm mẫu.
    /// </summary>
    internal sealed class AcadHatchPicker : IHatchPicker
    {
        private const string FolderKey = "hatch.importFolder";

        public string? Pick(string current)
        {
            var window = new HatchPickerWindow(HatchPreviewCache.Patterns, current, Import);
            bool? result = AcApp.ShowModalWindow(window);
            return result == true ? window.SelectedName : null;
        }

        public bool IsAvailable(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern) || string.Equals(pattern.Trim(), "SOLID", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var patterns = HatchPreviewCache.Patterns;
            return patterns.Count == 0 || patterns.Any(p => string.Equals(p.Name, pattern.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static HatchImportResult? Import()
        {
            string folder = ToolState.GetString(FolderKey);
            if (!Directory.Exists(folder))
            {
                folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }

            var dialog = new OpenFileDialog
            {
                Title = "Thêm thư viện hatch",
                Filter = "Mẫu hatch (*.pat)|*.pat",
                Multiselect = true,
                InitialDirectory = folder,
                FileName = Newest(folder),
            };
            if (dialog.ShowDialog() != true || dialog.FileNames.Length == 0)
            {
                return null;
            }

            ToolState.SetString(FolderKey, Path.GetDirectoryName(dialog.FileNames[0]) ?? folder);
            int added = HatchPatternCatalog.ImportLibrary(dialog.FileNames, out string message);
            HatchPreviewCache.Reset();
            return new HatchImportResult(HatchPreviewCache.Patterns, added, message);
        }

        private static string Newest(string folder)
        {
            try
            {
                return new DirectoryInfo(folder).GetFiles("*.pat").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.Name ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
