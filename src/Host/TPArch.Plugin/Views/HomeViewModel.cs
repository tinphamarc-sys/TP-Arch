using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using TPArch.Plugin.Infrastructure;
using TPArch.Plugin.Updates;
using TPArch.UI.Feedback;
using TPArch.UI.State;
using TPArch.UI.Mvvm;

namespace TPArch.Plugin.Views
{
    /// <summary>
    /// Tab "Thiết lập" (bánh răng ở đáy thanh icon — trước 16/12 là "Trợ giúp"): khối THƯ MỤC TP ARCH (spec docs/specs/settings/tp-arch-folder.md, ADR-0031) + khối PHIÊN BẢN
    /// (phiên bản, cập nhật, có gì mới, module, nhật ký). Chỉ đọc / ghi file — bản vẽ đổi qua lệnh TPA_SETTINGS_SYNC.
    /// </summary>
    public sealed class HomeViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private string? _pendingFolder;
        private string _folderSummary = string.Empty;

        internal HomeViewModel(TpaHost host)
        {
            _commands = host.Commands;
            Version = "Phiên bản " + host.Version;
            Modules = host.DescribeModules().ToList();
            Failures = host.ModuleFailures.ToList();
            LogDirectory = SerilogLogger.LogDirectory;
            Updates = UpdateService.Instance;
            WhatsNew = Updates?.InstalledNotes ?? string.Empty;
            ResetHintsCommand = new RelayCommand(() =>
            {
                Hints.ResetAll();
                Toasts.Success("Đã hiện lại các gợi ý");
            });
            OpenFolderCommand = new RelayCommand(OpenFolder, () => FolderAvailable);
            CopyCommand = new RelayCommand(() => UsePending(copy: true));
            NoCopyCommand = new RelayCommand(() => UsePending(copy: false));
            CancelCommand = new RelayCommand(() => PendingFolder = null);
            TpaFolder.Changed += RefreshFolder;
            RefreshFolder();
        }

        // ------------------------------------------------------------------ thư mục TP Arch

        /// <summary>Thư mục TP Arch đang dùng (ô chỉ đọc — đổi bằng nút 📁 để đi qua bước kiểm / hỏi chép).</summary>
        public string FolderPath => TpaFolder.Root;

        /// <summary>Mở được thư mục (ổ Google Drive chưa chạy / USB rút → false: dòng đỏ, dùng tiêu chuẩn gốc).</summary>
        public bool FolderAvailable => TpaFolder.IsAvailable;

        public bool FolderMissing => !FolderAvailable;

        /// <summary>Một dòng mờ: số mẫu / bộ trong từng nhánh.</summary>
        public string FolderSummary
        {
            get => _folderSummary;
            private set => SetProperty(ref _folderSummary, value);
        }

        /// <summary>Thư mục vừa chọn chưa có dữ liệu TP Arch — chờ người dùng chọn Chép / Không chép / Hủy.</summary>
        public string? PendingFolder
        {
            get => _pendingFolder;
            private set
            {
                if (SetProperty(ref _pendingFolder, value))
                {
                    OnPropertyChanged(nameof(AskCopy));
                    OnPropertyChanged(nameof(AskText));
                }
            }
        }

        public bool AskCopy => _pendingFolder != null;

        public string AskText => _pendingFolder is null
            ? string.Empty
            : (TpaFolder.IsEmpty(_pendingFolder) ? "Thư mục trống" : "Thư mục chưa có dữ liệu TP Arch") + " — chép dữ liệu hiện tại sang?";

        public ICommand OpenFolderCommand { get; }

        public ICommand CopyCommand { get; }

        public ICommand NoCopyCommand { get; }

        public ICommand CancelCommand { get; }

        /// <summary>Nút 📁 (View hỏi thư mục rồi gọi): đã có dữ liệu TP Arch → dùng luôn; chưa → dòng hỏi chép dữ liệu hiện tại sang.</summary>
        public void ChooseFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return;
            }

            if (string.Equals(folder.TrimEnd('\\'), FolderPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                PendingFolder = null;
                return;
            }

            if (TpaFolder.HasData(folder))
            {
                Use(folder, copy: false);
            }
            else
            {
                PendingFolder = folder;
            }
        }

        private void UsePending(bool copy)
        {
            string? folder = _pendingFolder;
            PendingFolder = null;
            if (folder != null)
            {
                Use(folder, copy);
            }
        }

        private void Use(string folder, bool copy)
        {
            try
            {
                TpaFolder.SetRoot(folder, copy); // kho dữ liệu nạp lại qua TpaFolder.Changed
                Toasts.Success("Đang dùng thư mục " + TpaFolder.Root);
                _commands.Send(TpaCommandNames.SettingsSync); // bản vẽ đang mở theo bộ tiêu chuẩn của thư mục mới
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                Toasts.Error("Không dùng được thư mục này — " + ex.Message);
            }
        }

        private void OpenFolder()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + FolderPath + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Toasts.Error("Không mở được thư mục — " + ex.Message);
            }
        }

        private void RefreshFolder()
        {
            OnPropertyChanged(nameof(FolderPath));
            OnPropertyChanged(nameof(FolderAvailable));
            OnPropertyChanged(nameof(FolderMissing));
            RelayCommand.RaiseCanExecuteChanged();
            if (!FolderAvailable)
            {
                FolderSummary = string.Empty;
                return;
            }

            var parts = new List<string>();
            Add(parts, "Cửa", TpaFolder.CountFiles(TpaFolder.DoorsFolder, "*" + DoorFolderLibrary.Extension, recursive: true), " mẫu");
            Add(parts, "Tiêu chuẩn", TpaFolder.CountFiles(TpaFolder.StandardsFolder, "*.json", recursive: false), " bộ");
            Add(parts, "Lưới", TpaFolder.CountFiles(TpaFolder.GridsFolder, "*", recursive: false), string.Empty);
            Add(parts, "Cao độ", TpaFolder.CountFiles(TpaFolder.LevelsFolder, "*", recursive: false), string.Empty);
            Add(parts, "Dự án", TpaFolder.CountFiles(TpaFolder.ProjectsFolder, "*.tpaproj", recursive: false), string.Empty);
            Add(parts, "Ký hiệu", TpaFolder.CountFiles(TpaFolder.SymbolsFolder, "*", recursive: true), string.Empty);
            FolderSummary = parts.Count > 0 ? string.Join(" · ", parts) : "Chưa có thư viện nào";
        }

        private static void Add(List<string> parts, string label, int count, string unit)
        {
            if (count > 0)
            {
                parts.Add(label + " " + count + unit);
            }
        }

        // ------------------------------------------------------------------ phiên bản

        /// <summary>Hiện lại mọi gợi ý lần đầu đã tắt (Quy chuẩn UI v2 — F1).</summary>
        public ICommand ResetHintsCommand { get; }

        /// <summary>Kiểm tra bản mới (TPA_UPDATE). Null khi dịch vụ chưa khởi động.</summary>
        public UpdateService? Updates { get; }

        public ICommand? CheckUpdateCommand => Updates?.OpenCommand;

        /// <summary>Ghi chú "có gì mới" của bản đang dùng (sau lần cập nhật gần nhất); rỗng thì ẩn.</summary>
        public string WhatsNew { get; }

        public bool HasWhatsNew => WhatsNew.Length > 0;

        public string Version { get; }

        public IReadOnlyList<string> Modules { get; }

        public IReadOnlyList<string> Failures { get; }

        public bool HasFailures => Failures.Count > 0;

        public string LogDirectory { get; }
    }
}
