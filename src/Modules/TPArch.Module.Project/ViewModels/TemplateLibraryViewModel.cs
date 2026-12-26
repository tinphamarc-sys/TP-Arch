using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Module.Project.Commands;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một mẫu dự án trên tab Dự án: bấm thẻ = nạp (bảng tick nhóm), rê chuột hiện icon xuất file / xóa khỏi máy.</summary>
    public sealed class TemplateRow
    {
        internal TemplateRow(StoredTemplate template, ICommand load, ICommand export, ICommand remove)
        {
            Name = template.Name;
            Saved = template.Modified.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            LoadCommand = load;
            ExportCommand = export;
            RemoveCommand = remove;
        }

        public string Name { get; }

        /// <summary>Ngày lưu (chữ mờ dưới tên).</summary>
        public string Saved { get; }

        public string Tip => $"Nạp mẫu \"{Name}\"";

        public ICommand LoadCommand { get; }

        public ICommand ExportCommand { get; }

        public ICommand RemoveCommand { get; }
    }

    /// <summary>
    /// Mẫu dự án trên tab Dự án (V5-1, spec docs/specs/ui/free-drawing.md; 24/12: nút Lưu / Nhập / Mẫu gốc ở bảng Core CommandPlacements, nhóm project.templates): danh sách
    /// mẫu TRÊN MÁY sắp theo tên — bấm thẻ → bảng tick nhóm → nạp (2 click); dòng "Trước lần nạp" = bản tool tự sao lưu gần nhất. Chỉ đọc tên + ngày file (không mở nội dung);
    /// mọi việc đổi bản vẽ đi qua lệnh.
    /// </summary>
    public sealed class TemplateLibraryViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private StoredTemplate? _backup;

        internal TemplateLibraryViewModel(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            RestoreCommand = new RelayCommand(Restore);
            ProjectTemplateLibrary.Changed += Reload;
            Reload();
        }

        public ObservableCollection<TemplateRow> Rows { get; } = new ObservableCollection<TemplateRow>();

        public bool IsEmpty => Rows.Count == 0;

        /// <summary>Có bản tool tự sao lưu trước lần nạp / về gốc gần nhất.</summary>
        public bool HasBackup => _backup != null;

        public string BackupText => _backup is null
            ? string.Empty
            : "Trước lần nạp · " + _backup.Modified.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);

        /// <summary>Tên bản sao lưu (tên dự án / bản vẽ + lúc lưu) — chú thích rê chuột.</summary>
        public string BackupTip => _backup is null ? string.Empty : "Khôi phục: " + _backup.Name;

        /// <summary>Khôi phục thiết lập trước lần nạp / về gốc gần nhất.</summary>
        public ICommand RestoreCommand { get; }

        public void Reload()
        {
            Rows.Clear();
            foreach (StoredTemplate template in ProjectTemplateLibrary.List())
            {
                StoredTemplate item = template;
                Rows.Add(new TemplateRow(item,
                    new RelayCommand(() => Send(new TemplateRequest(item.Name, item.Path), ProjectCommandNames.PackageImport)),
                    new RelayCommand(() => Send(new TemplateRequest(item.Name, item.Path), ProjectCommandNames.PackageExport)),
                    new RelayCommand(() => Remove(item.Name))));
            }

            _backup = ProjectTemplateLibrary.LatestBackup();
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(HasBackup));
            OnPropertyChanged(nameof(BackupText));
            OnPropertyChanged(nameof(BackupTip));
        }

        private void Send(TemplateRequest request, string command)
        {
            ProjectCommands.PendingTemplateRequest = request;
            _commands.Send(command);
        }

        private void Restore()
        {
            if (_backup != null)
            {
                Send(new TemplateRequest(_backup.Name, _backup.Path, backup: true), ProjectCommandNames.PackageImport);
            }
        }

        private void Remove(string name)
        {
            try
            {
                if (ProjectTemplateLibrary.Remove(name))
                {
                    Toasts.Success($"Đã xóa mẫu \"{name}\" (nằm trong Thùng rác Windows)");
                }
                else
                {
                    Reload();
                }
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Toasts.Error("Không xóa được mẫu — " + ex.Message);
            }
        }
    }
}
