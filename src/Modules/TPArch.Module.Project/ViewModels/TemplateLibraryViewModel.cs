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
    /// <summary>Một template dự án trên tab Dự án: bấm dòng = nạp (bảng tick nhóm), icon xuất file / xóa khỏi máy.</summary>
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

        public string Tip => $"Nạp template \"{Name}\"";

        public ICommand LoadCommand { get; }

        public ICommand ExportCommand { get; }

        public ICommand RemoveCommand { get; }
    }

    /// <summary>
    /// Template dự án trên tab Dự án (V5-1, spec docs/specs/ui/free-drawing.md): danh sách template TRÊN MÁY sắp theo tên — bấm tên → bảng tick nhóm → nạp (2 click); Lưu =
    /// thiết lập của bản vẽ đang mở thành template; Nhập = thêm file .tpaproj từ máy khác; Gốc = thiết lập gốc của tool; dòng "Trước lần nạp" = bản tool tự sao lưu gần nhất.
    /// Chỉ đọc tên + ngày file (không mở nội dung); mọi việc đổi bản vẽ đi qua lệnh.
    /// </summary>
    public sealed class TemplateLibraryViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private StoredTemplate? _backup;
        private TemplateRow? _selected;

        internal TemplateLibraryViewModel(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            SaveCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.TemplateSave));
            ImportCommand = new RelayCommand(() => Send(null, ProjectCommandNames.PackageImport));
            ResetCommand = new RelayCommand(() => Send(null, ProjectCommandNames.ResetDefaults));
            RestoreCommand = new RelayCommand(Restore);
            ExportSelectedCommand = new RelayCommand(() => _selected?.ExportCommand.Execute(null), () => _selected != null);
            RemoveSelectedCommand = new RelayCommand(() => _selected?.RemoveCommand.Execute(null), () => _selected != null);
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

        /// <summary>Lưu thiết lập của bản vẽ đang mở thành template trên máy.</summary>
        public ICommand SaveCommand { get; }

        /// <summary>Thêm file .tpaproj (máy khác gửi) vào danh sách rồi nạp.</summary>
        public ICommand ImportCommand { get; }

        /// <summary>Thiết lập gốc của tool (cùng bảng tick nhóm).</summary>
        public ICommand ResetCommand { get; }

        /// <summary>Khôi phục thiết lập trước lần nạp / về gốc gần nhất.</summary>
        public ICommand RestoreCommand { get; }

        /// <summary>Template đang chọn (kiểu C 15/12: bấm thẻ = chọn, vạch cam; nút Nạp trên thẻ / ô Xuất, Xóa dùng thẻ đang chọn).</summary>
        public TemplateRow? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>Xuất template đang chọn ra file .tpaproj.</summary>
        public ICommand ExportSelectedCommand { get; }

        /// <summary>Xóa template đang chọn khỏi máy.</summary>
        public ICommand RemoveSelectedCommand { get; }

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

            Selected = null;
            _backup = ProjectTemplateLibrary.LatestBackup();
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(HasBackup));
            OnPropertyChanged(nameof(BackupText));
            OnPropertyChanged(nameof(BackupTip));
        }

        private void Send(TemplateRequest? request, string command)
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
                    Toasts.Success($"Đã xóa template \"{name}\" (nằm trong Thùng rác Windows)");
                }
                else
                {
                    Reload();
                }
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Toasts.Error("Không xóa được template — " + ex.Message);
            }
        }
    }
}
