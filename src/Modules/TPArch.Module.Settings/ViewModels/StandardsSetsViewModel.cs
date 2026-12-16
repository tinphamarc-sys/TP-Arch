using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Standards;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>Một bộ tiêu chuẩn trong danh sách Nạp: bấm = dùng bộ; ✎ đổi tên (ô sửa ngay trên dòng); 🗑 xóa (bộ đang dùng không xóa được).</summary>
    public sealed class StandardsSetRow : ObservableObject
    {
        private bool _isEditing;
        private string _editName;

        internal StandardsSetRow(string name, bool isActive, StandardsSetsViewModel owner)
        {
            Name = name;
            IsActive = isActive;
            _editName = name;
            UseCommand = new RelayCommand(() => owner.Use(this));
            RenameCommand = new RelayCommand(() => owner.BeginRename(this));
            CommitRenameCommand = new RelayCommand(() => owner.Rename(this));
            CancelRenameCommand = new RelayCommand(() =>
            {
                EditName = Name;
                IsEditing = false;
            });
            DeleteCommand = new RelayCommand(() => owner.Delete(this), () => !IsActive);
        }

        public string Name { get; }

        /// <summary>Bộ đang dùng (dấu ● trước tên).</summary>
        public bool IsActive { get; }

        public string UseTip => IsActive ? "Bộ đang dùng" : $"Dùng bộ \"{Name}\"";

        public string DeleteTip => IsActive ? "Đang dùng, không xóa" : "Xóa (vào Thùng rác)";

        public bool IsEditing
        {
            get => _isEditing;
            set => SetProperty(ref _isEditing, value);
        }

        public string EditName
        {
            get => _editName;
            set => SetProperty(ref _editName, value ?? string.Empty);
        }

        public ICommand UseCommand { get; }

        public ICommand RenameCommand { get; }

        public ICommand CommitRenameCommand { get; }

        public ICommand CancelRenameCommand { get; }

        public ICommand DeleteCommand { get; }
    }

    /// <summary>
    /// Nút Bộ chuẩn (ngoài cùng đầu tab Tiêu chuẩn — người dùng chốt 17/12: gộp Lưu / Nạp / Gốc vào một nút vì ít dùng) — spec settings/tp-arch-folder.md câu 6: thẻ mở ngay
    /// trên tab gồm Lưu (ghi đè bộ đang dùng, lệnh TPA_SETTINGS_SAVE) · Gốc (tiêu chuẩn gốc vào bản nháp) · danh sách bộ trong <c>TP Arch\Tiêu chuẩn</c> (bấm = lệnh
    /// TPA_SETTINGS_LOAD) · ô "Lưu mới". Đổi tên / xóa là thao tác file. Không thao tác nào ở đây đụng bản vẽ — bản vẽ đổi khi bấm Áp chuẩn.
    /// </summary>
    public sealed class StandardsSetsViewModel : ObservableObject
    {
        private readonly IStandardsSets _sets;
        private readonly ICommandSender _commands;
        private readonly Func<bool> _stageDraft;
        private readonly Func<bool> _isDirty;
        private readonly Action _discard;
        private readonly Action _loadDefaults;
        private bool _isOpen;
        private string _newName = string.Empty;
        private string _error = string.Empty;

        /// <param name="stageDraft">Kiểm hợp lệ + đặt bản nháp của tab chờ lệnh Lưu; false = bản nháp lỗi (tab tự báo).</param>
        /// <param name="isDirty">Tab đang có thay đổi chưa lưu.</param>
        /// <param name="discard">Bỏ bản nháp, nạp lại bộ đang dùng.</param>
        /// <param name="loadDefaults">Tiêu chuẩn gốc của tool vào bản nháp (chưa ghi gì).</param>
        internal StandardsSetsViewModel(IStandardsSets sets, ICommandSender commands, Func<bool> stageDraft, Func<bool> isDirty, Action discard, Action loadDefaults)
        {
            _sets = sets ?? throw new ArgumentNullException(nameof(sets));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _stageDraft = stageDraft ?? throw new ArgumentNullException(nameof(stageDraft));
            _isDirty = isDirty ?? throw new ArgumentNullException(nameof(isDirty));
            _discard = discard ?? throw new ArgumentNullException(nameof(discard));
            _loadDefaults = loadDefaults ?? throw new ArgumentNullException(nameof(loadDefaults));
            ToggleCommand = new RelayCommand(() => IsOpen = !IsOpen);
            SaveAsCommand = new RelayCommand(SaveAs, () => NewName.Trim().Length > 0);
            SaveCommand = new RelayCommand(Save, () => _isDirty() || _sets.ActiveName is null); // chưa có bộ nào → Lưu tạo bộ đầu tiên
            DefaultsCommand = new RelayCommand(() =>
            {
                IsOpen = false;
                _loadDefaults();
            });
        }

        public ObservableCollection<StandardsSetRow> Rows { get; } = new ObservableCollection<StandardsSetRow>();

        public bool IsEmpty => Rows.Count == 0;

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (value && !_isOpen)
                {
                    Reload();
                    NewName = string.Empty;
                    Error = string.Empty;
                }

                SetProperty(ref _isOpen, value);
            }
        }

        /// <summary>Ô "Lưu thành bộ mới".</summary>
        public string NewName
        {
            get => _newName;
            set
            {
                if (SetProperty(ref _newName, value ?? string.Empty))
                {
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>Lỗi đổi tên / xóa (dòng đỏ trong danh sách); rỗng = ẩn.</summary>
        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value ?? string.Empty);
        }

        public ICommand ToggleCommand { get; }

        public ICommand SaveAsCommand { get; }

        /// <summary>Lưu: ghi đè bộ đang dùng bằng bản nháp (bấm được khi có thay đổi chưa lưu).</summary>
        public ICommand SaveCommand { get; }

        /// <summary>Gốc: tiêu chuẩn gốc của tool vào bản nháp.</summary>
        public ICommand DefaultsCommand { get; }

        public string SaveTip => _sets.ActiveName is null ? "Lưu thành bộ \"Tiêu chuẩn chung\"" : $"Ghi đè bộ \"{_sets.ActiveName}\"";

        public void Reload()
        {
            Rows.Clear();
            string? active = _sets.ActiveName;
            foreach (string name in _sets.SetNames())
            {
                Rows.Add(new StandardsSetRow(name, active != null && string.Equals(name, active, StringComparison.OrdinalIgnoreCase), this));
            }

            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(SaveTip));
            RelayCommand.RaiseCanExecuteChanged();
        }

        internal void Use(StandardsSetRow row)
        {
            IsOpen = false;
            bool dirty = _isDirty();
            if (row.IsActive)
            {
                if (dirty)
                {
                    _discard(); // bấm lại bộ đang dùng = bỏ thay đổi chưa lưu (vd. lỡ bấm Gốc)
                    Toasts.Info($"Đã nạp lại bộ \"{row.Name}\" — bỏ thay đổi chưa lưu");
                }

                return;
            }

            if (dirty)
            {
                Toasts.Warning("Đã bỏ thay đổi chưa lưu");
            }

            _sets.PendingLoad = row.Name;
            _commands.Send(SettingsCommandNames.Load);
        }

        /// <summary>✎: mở ô đổi tên của một dòng (dòng khác đang sửa thì đóng lại).</summary>
        internal void BeginRename(StandardsSetRow row)
        {
            foreach (StandardsSetRow other in Rows)
            {
                if (!ReferenceEquals(other, row) && other.IsEditing)
                {
                    other.CancelRenameCommand.Execute(null);
                }
            }

            row.EditName = row.Name;
            row.IsEditing = true;
        }

        internal void Rename(StandardsSetRow row)
        {
            string wanted = row.EditName.Trim();
            if (wanted.Length == 0 || wanted == row.Name)
            {
                row.IsEditing = false;
                row.EditName = row.Name;
                return;
            }

            try
            {
                string renamed = _sets.Rename(row.Name, wanted);
                Error = string.Empty;
                Reload();
                Toasts.Success($"Đã đổi tên bộ thành \"{renamed}\"");
            }
            catch (Exception ex) when (ex is ArgumentException || ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = ex.Message;
            }
        }

        internal void Delete(StandardsSetRow row)
        {
            try
            {
                _sets.Delete(row.Name);
                Error = string.Empty;
                Reload();
                Toasts.Success($"Đã xóa bộ \"{row.Name}\" (nằm trong Thùng rác Windows)");
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = ex.Message;
            }
        }

        private void Save()
        {
            if (!_stageDraft())
            {
                return;
            }

            IsOpen = false;
            _sets.PendingSaveAs = null;
            _sets.ApplyAfterSave = false;
            _commands.Send(SettingsCommandNames.Save);
        }

        private void SaveAs()
        {
            string name = NewName.Trim();
            if (name.Length == 0 || !_stageDraft())
            {
                return;
            }

            IsOpen = false;
            _sets.PendingSaveAs = name;
            _sets.ApplyAfterSave = false;
            _commands.Send(SettingsCommandNames.Save);
        }
    }
}
