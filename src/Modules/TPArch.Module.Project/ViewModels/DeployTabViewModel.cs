using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một dòng mẫu trên tab: tên mẫu (rỗng = "Thiết lập lần trước") + tên phòng mới của mẫu.</summary>
    public sealed class DeployPresetItem
    {
        public DeployPresetItem(string name, string roomName)
        {
            Name = name;
            RoomName = roomName;
        }

        /// <summary>Tên mẫu; rỗng = không dùng mẫu (thiết lập lần trước trên máy).</summary>
        public string Name { get; }

        public bool IsPreset => Name.Length > 0;

        public string Label => IsPreset ? Name : "Thiết lập lần trước";

        /// <summary>Chữ mờ bên phải: tên phòng mới của mẫu.</summary>
        public string RoomName { get; }
    }

    /// <summary>
    /// Khối "Mẫu phòng" của tab ghép Triển khai (TK3; workflow v2 08/11; V2 06/12 — nút Triển khai phòng / trần / chuẩn hóa xref chuyển sang bảng Core
    /// CommandPlacements, trạng thái nút báo qua ITpaHost.AddCommandState): danh sách mẫu chọn MỘT CHẠM — dòng chọn = mẫu đang dùng (<see cref="RoomDeployPresetSet.DefaultName"/>, ghi ngay vào file mẫu trên máy); xóa mẫu. Nút chỉ gửi lệnh TPA_*; mẫu đọc / ghi qua
    /// <see cref="IRoomDeployPresetStore"/>. Phòng từ polyline / Tường bao bỏ khỏi tab (còn trên ribbon; trong lệnh gõ C để chọn polyline).
    /// </summary>
    public sealed class DeployTabViewModel : ObservableObject
    {
        private readonly IRoomDeployPresetStore _store;
        private readonly IRoomDeployFiles? _files;
        private string _message = string.Empty;
        private DeployPresetItem? _active;
        private bool _loading;

        public DeployTabViewModel(IRoomDeployPresetStore store, IRoomDeployFiles? files = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _files = files;
            ReloadCommand = new RelayCommand(Reload);
            DeleteCommand = new RelayCommand(p => Delete(p as DeployPresetItem));
            DuplicateCommand = new RelayCommand(p => Duplicate(p as DeployPresetItem));
            ImportCommand = new RelayCommand(Import, () => _files != null);
            ExportCommand = new RelayCommand(Export, () => _files != null);
            Reload();
        }

        public ICommand ReloadCommand { get; }

        public ICommand DeleteCommand { get; }

        /// <summary>Nhân bản một mẫu (V6-8: quản lý mẫu chuyển từ bảng Triển khai phòng về đây).</summary>
        public ICommand DuplicateCommand { get; }

        /// <summary>Nhập mẫu từ file .json (thêm vào mẫu trên máy).</summary>
        public ICommand ImportCommand { get; }

        /// <summary>Xuất mọi mẫu ra file .json (gửi đồng nghiệp).</summary>
        public ICommand ExportCommand { get; }

        /// <summary>Dòng đầu "Thiết lập lần trước" + các mẫu trên máy.</summary>
        public ObservableCollection<DeployPresetItem> Presets { get; } = new ObservableCollection<DeployPresetItem>();

        public bool HasPresets => Presets.Any(p => p.IsPreset);

        /// <summary>Mẫu đang dùng — chọn dòng = đổi mẫu ngay (ghi file mẫu).</summary>
        public DeployPresetItem? ActivePreset
        {
            get => _active;
            set
            {
                if (!SetProperty(ref _active, value) || _loading || value is null)
                {
                    return;
                }

                Change(set => set.DefaultName = value.Name, reload: false); // dòng đang chọn giữ nguyên, không dựng lại danh sách
            }
        }

        /// <summary>Dòng mờ dưới nút chính: mẫu sẽ áp khi bấm vào trong phòng.</summary>
        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public void Reload()
        {
            RoomDeployPresetSet set = _store.Load();
            _loading = true;
            try
            {
                Presets.Clear();
                Presets.Add(new DeployPresetItem(string.Empty, string.Empty));
                foreach (RoomDeployPreset preset in set.Presets)
                {
                    Presets.Add(new DeployPresetItem(preset.Name, preset.RoomName));
                }

                ActivePreset = Presets.FirstOrDefault(p => p.IsPreset && string.Equals(p.Name, set.DefaultName, StringComparison.OrdinalIgnoreCase)) ?? Presets[0];
            }
            finally
            {
                _loading = false;
            }

            OnPropertyChanged(nameof(HasPresets));
        }

        private void Delete(DeployPresetItem? item)
        {
            if (item != null && item.IsPreset && Change(set => RoomDeployPresetRules.Delete(set, item.Name)))
            {
                Toasts.Success($"Đã xóa mẫu \"{item.Name}\"");
            }
        }

        private void Duplicate(DeployPresetItem? item)
        {
            string copied = string.Empty;
            if (item != null && item.IsPreset
                && Change(set => copied = RoomDeployPresetRules.Duplicate(set, item.Name)?.Name ?? string.Empty) && copied.Length > 0)
            {
                Toasts.Success($"Đã nhân bản thành \"{copied}\"");
            }
        }

        private void Import()
        {
            string? path = _files?.PickImport();
            if (path is null)
            {
                return;
            }

            int added = 0;
            if (Change(set => added = _store.Import(set, path)))
            {
                Toasts.Success($"Đã nhập {added} mẫu");
            }
        }

        private void Export()
        {
            string? path = _files?.PickExport("mau-trien-khai-phong.json");
            if (path is null)
            {
                return;
            }

            try
            {
                RoomDeployPresetSet set = _store.Load();
                _store.Export(set, path);
                Message = string.Empty;
                Toasts.Success($"Đã xuất {set.Presets.Count} mẫu");
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Message = "Không xuất được mẫu: " + ex.Message;
                Toasts.Error("Không xuất được mẫu");
            }
        }

        private bool Change(Action<RoomDeployPresetSet> change, bool reload = true)
        {
            bool ok = true;
            try
            {
                RoomDeployPresetSet set = _store.Load();
                change(set);
                _store.Save(set);
                Message = string.Empty;
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Message = "Không lưu được mẫu: " + ex.Message;
                Toasts.Error("Không lưu được mẫu");
                ok = false;
            }

            if (reload || !ok)
            {
                Reload();
            }

            return ok;
        }
    }
}
