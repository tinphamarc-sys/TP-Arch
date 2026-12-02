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
    /// Tab "Triển khai" (TK3; workflow v2 08/11): nút chính Triển khai phòng (bấm vào trong phòng → bộ theo mẫu đang chọn); danh sách mẫu chọn MỘT CHẠM — dòng
    /// chọn = mẫu đang dùng (<see cref="RoomDeployPresetSet.DefaultName"/>, ghi ngay vào file mẫu trên máy); xóa mẫu. Nút chỉ gửi lệnh TPA_*; mẫu đọc / ghi qua
    /// <see cref="IRoomDeployPresetStore"/>. Phòng từ polyline / Tường bao bỏ khỏi tab (còn trên ribbon; trong lệnh gõ C để chọn polyline).
    /// </summary>
    public sealed class DeployTabViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private readonly IRoomDeployPresetStore _store;
        private string _message = string.Empty;
        private DeployPresetItem? _active;
        private bool _loading;

        public DeployTabViewModel(ICommandSender commands, IRoomDeployPresetStore store)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            DeployCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.RoomDeploy));
            UpdateCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.ViewUpdate));
            ReloadCommand = new RelayCommand(Reload);
            CeilingStepCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.CeilingStep));
            CeilingCurtainCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.CeilingCurtain));
            CeilingLedCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.CeilingLed));
            CeilingApplyCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.CeilingApply));
            XrefOpenCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.XrefNormalize));
            XrefScopeCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.XrefScope));
            XrefWallsCommand = new RelayCommand(() => _commands.Send(TPArch.Core.Abstractions.TpaCommandNames.XrefWalls));
            XrefDoorsCommand = new RelayCommand(() => _commands.Send(TPArch.Core.Abstractions.TpaCommandNames.XrefDoors));
            XrefSeenCommand = new RelayCommand(() => _commands.Send(TPArch.Core.Abstractions.TpaCommandNames.XrefSeen));
            XrefColumnsCommand = new RelayCommand(() => _commands.Send(TPArch.Core.Abstractions.TpaCommandNames.XrefColumns));
            XrefGridCommand = new RelayCommand(() => _commands.Send(TPArch.Core.Abstractions.TpaCommandNames.XrefGrid));
            XrefDoneCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.XrefNormalizeDone));
            XrefCancelCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.XrefNormalizeCancel));
            XrefUpdateCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.XrefUpdate));
            XrefUiState.Changed += (sender, args) =>
            {
                OnPropertyChanged(nameof(CanUpdateXref));
                OnPropertyChanged(nameof(XrefUpdateText));
            };
            CeilingUiState.Changed += (sender, args) =>
            {
                OnPropertyChanged(nameof(CanApplyCeiling));
                OnPropertyChanged(nameof(CeilingModeText));
                OnPropertyChanged(nameof(IsDrawingCeiling));
            };
            DeleteCommand = new RelayCommand(p => Delete(p as DeployPresetItem));
            Reload();
        }

        public ICommand DeployCommand { get; }

        public ICommand UpdateCommand { get; }

        public ICommand ReloadCommand { get; }

        public ICommand CeilingStepCommand { get; }

        public ICommand CeilingCurtainCommand { get; }

        public ICommand CeilingLedCommand { get; }

        public ICommand CeilingApplyCommand { get; }

        /// <summary>Mặt bằng xref (spec project/xref-normalize.md): mở xref thành tab / tường từ nét / Xong / Hủy.</summary>
        public ICommand XrefOpenCommand { get; }

        /// <summary>Phạm vi chuẩn hóa: khung / đa giác, xóa đối tượng nằm trọn ngoài (02/12).</summary>
        public ICommand XrefScopeCommand { get; }

        public ICommand XrefWallsCommand { get; }

        public ICommand XrefDoorsCommand { get; }

        /// <summary>Nét thấy chuẩn từ nét đối tác (bệ cửa sổ, lan can… — chốt 01/12).</summary>
        public ICommand XrefSeenCommand { get; }

        /// <summary>Cột tool từ hình kín của đối tác (X4).</summary>
        public ICommand XrefColumnsCommand { get; }

        /// <summary>Lưới trục tool từ nét + bóng trục đối tác (X4).</summary>
        public ICommand XrefGridCommand { get; }

        public ICommand XrefDoneCommand { get; }

        public ICommand XrefCancelCommand { get; }

        /// <summary>Ghi sửa cửa làm trên hình triển khai vào file xref (02/12).</summary>
        public ICommand XrefUpdateCommand { get; }

        /// <summary>Có sửa chờ ghi vào xref (nút chỉ sáng khi đó).</summary>
        public bool CanUpdateXref => XrefUiState.Pending > 0;

        public string XrefUpdateText => CanUpdateXref ? $"Cập nhật xref ({XrefUiState.Pending})" : "Cập nhật xref";

        /// <summary>Có nét trần vẽ / sửa chưa cập nhật (nút ✓ chỉ sáng khi đó).</summary>
        public bool CanApplyCeiling => CeilingUiState.Pending;

        public bool IsDrawingCeiling => CeilingUiState.Mode.Length > 0;

        public string CeilingModeText => IsDrawingCeiling ? "Đang vẽ: " + CeilingUiState.Mode + " — dùng lệnh CAD. Bấm lại nút để thôi." : string.Empty;

        public ICommand DeleteCommand { get; }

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

                OnPropertyChanged(nameof(ActiveText));
                Change(set => set.DefaultName = value.Name, reload: false); // dòng đang chọn giữ nguyên, không dựng lại danh sách
            }
        }

        /// <summary>Dòng mờ dưới nút chính: mẫu sẽ áp khi bấm vào trong phòng.</summary>
        public string ActiveText => _active is null || !_active.IsPreset
            ? "Theo thiết lập lần trước."
            : $"Mẫu \"{_active.Name}\"" + (_active.RoomName.Length > 0 ? $" · phòng mới: {_active.RoomName}." : ".");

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
            OnPropertyChanged(nameof(ActiveText));
        }

        private void Delete(DeployPresetItem? item)
        {
            if (item != null && item.IsPreset && Change(set => RoomDeployPresetRules.Delete(set, item.Name)))
            {
                Toasts.Success($"Đã xóa mẫu \"{item.Name}\"");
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
