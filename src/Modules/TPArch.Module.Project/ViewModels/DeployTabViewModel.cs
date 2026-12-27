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
    /// <summary>Một thẻ mẫu trên tab: tên mẫu (rỗng = "Lần trước") + tên phòng mới của mẫu; bấm = triển khai phòng theo mẫu đó.</summary>
    public sealed class DeployPresetItem : ObservableObject
    {
        private bool _isActive;

        public DeployPresetItem(string name, string roomName)
        {
            Name = name;
            RoomName = roomName;
        }

        /// <summary>Tên mẫu; rỗng = không dùng mẫu (thiết lập lần trước trên máy).</summary>
        public string Name { get; }

        public bool IsPreset => Name.Length > 0;

        public string Label => IsPreset ? Name : "Lần trước";

        /// <summary>Mã hình (Core ToolPictures): mẫu = dấu trang, lần trước = bộ thường.</summary>
        public string Picture => IsPreset ? "RoomPreset" : "RoomDeploy";

        /// <summary>Tên phòng mới của mẫu (chú thích rê chuột).</summary>
        public string RoomName { get; }

        public string Tip => !IsPreset ? "Triển khai theo thiết lập lần trước"
            : RoomName.Length > 0 && !string.Equals(RoomName, Name, StringComparison.OrdinalIgnoreCase) ? $"Triển khai theo mẫu {Name} · phòng {RoomName}" : $"Triển khai theo mẫu {Name}";

        /// <summary>Mẫu nút Triển khai đang dùng — chấm nhỏ góc thẻ.</summary>
        public bool IsActive
        {
            get => _isActive;
            internal set => SetProperty(ref _isActive, value);
        }
    }

    /// <summary>
    /// Khối "Mẫu phòng" của tab Bản vẽ (TK3; workflow v2 08/11; 24/12 thẻ hình — spec docs/specs/ui/picture-tabs.md): bấm thẻ = nhớ mẫu đó
    /// (<see cref="RoomDeployPresetSet.DefaultName"/>, ghi ngay vào file mẫu trên máy) và chạy Triển khai phòng luôn; rê chuột hiện icon nhân bản / xóa. Nút chỉ gửi lệnh TPA_*;
    /// mẫu đọc / ghi qua <see cref="IRoomDeployPresetStore"/>. Lưu mẫu mới: bảng Thiết lập bộ.
    /// </summary>
    public sealed class DeployTabViewModel : ObservableObject
    {
        private readonly IRoomDeployPresetStore _store;
        private readonly ICommandSender _commands;
        private readonly IRoomDeployFiles? _files;
        private string _message = string.Empty;
        private bool _saving;

        public DeployTabViewModel(IRoomDeployPresetStore store, ICommandSender commands, IRoomDeployFiles? files = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _files = files;
            UseCommand = new RelayCommand(p => Use(p as DeployPresetItem));
            DeleteCommand = new RelayCommand(p => Delete(p as DeployPresetItem));
            DuplicateCommand = new RelayCommand(p => Duplicate(p as DeployPresetItem));
            ImportCommand = new RelayCommand(Import, () => _files != null);
            ExportCommand = new RelayCommand(Export, () => _files != null);
            Reload();
            _store.Saved += (sender, args) =>
            {
                if (!_saving)
                {
                    Reload(); // vừa lưu mẫu ở bảng Thiết lập bộ
                }
            };
        }

        /// <summary>Triển khai phòng theo mẫu (nhớ là mẫu đang dùng).</summary>
        public ICommand UseCommand { get; }

        public ICommand DeleteCommand { get; }

        /// <summary>Nhân bản một mẫu (V6-8: quản lý mẫu chuyển từ bảng Triển khai phòng về đây).</summary>
        public ICommand DuplicateCommand { get; }

        /// <summary>Nhập mẫu từ file .json (thêm vào mẫu trên máy).</summary>
        public ICommand ImportCommand { get; }

        /// <summary>Xuất mọi mẫu ra file .json (gửi đồng nghiệp).</summary>
        public ICommand ExportCommand { get; }

        /// <summary>Thẻ đầu "Lần trước" + các mẫu trên máy; chưa có mẫu nào → trống (nút Triển khai đã là "lần trước").</summary>
        public ObservableCollection<DeployPresetItem> Presets { get; } = new ObservableCollection<DeployPresetItem>();

        public bool IsEmpty => Presets.Count == 0;

        /// <summary>Lỗi đọc / ghi file mẫu.</summary>
        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public void Reload()
        {
            RoomDeployPresetSet set = _store.Load();
            Presets.Clear();
            if (set.Presets.Count > 0)
            {
                Presets.Add(new DeployPresetItem(string.Empty, string.Empty));
                foreach (RoomDeployPreset preset in set.Presets)
                {
                    Presets.Add(new DeployPresetItem(preset.Name, preset.RoomName));
                }

                MarkActive(Presets.FirstOrDefault(p => p.IsPreset && string.Equals(p.Name, set.DefaultName, StringComparison.OrdinalIgnoreCase)) ?? Presets[0]);
            }

            OnPropertyChanged(nameof(IsEmpty));
        }

        private void MarkActive(DeployPresetItem active)
        {
            foreach (DeployPresetItem item in Presets)
            {
                item.IsActive = ReferenceEquals(item, active);
            }
        }

        private void Use(DeployPresetItem? item)
        {
            if (item is null)
            {
                return;
            }

            if (item.IsActive || Change(set => set.DefaultName = item.Name, reload: false))
            {
                MarkActive(item);
                _commands.Send(ProjectCommandNames.RoomDeploy);
            }
        }

        private void Delete(DeployPresetItem? item)
        {
            RoomDeployPreset? removed = null;
            int index = 0;
            bool wasDefault = false;
            if (item != null && item.IsPreset && Change(set =>
                {
                    removed = RoomDeployPresetRules.Find(set, item.Name);
                    index = removed is null ? 0 : set.Presets.IndexOf(removed);
                    wasDefault = string.Equals(set.DefaultName, item.Name, StringComparison.OrdinalIgnoreCase);
                    RoomDeployPresetRules.Delete(set, item.Name);
                }) && removed != null)
            {
                Toasts.Undoable($"Đã xóa mẫu \"{item.Name}\"", () => Change(set => RoomDeployPresetRules.Restore(set, removed, index, wasDefault)));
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
            _saving = true;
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
            finally
            {
                _saving = false;
            }

            if (reload || !ok)
            {
                Reload();
            }

            return ok;
        }
    }
}
