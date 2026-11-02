using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một mẫu trên tab: tên + là mẫu cho phòng mới.</summary>
    public sealed class DeployPresetItem
    {
        public DeployPresetItem(string name, bool isDefault)
        {
            Name = name;
            IsDefault = isDefault;
        }

        public string Name { get; }

        public bool IsDefault { get; }
    }

    /// <summary>
    /// Tab "Triển khai" (TK3): nút chính Triển khai phòng; icon Phòng từ polyline / Tường bao / Cập nhật; danh sách mẫu triển khai trên máy (TK5 — đặt mặc định,
    /// xóa). Nút chỉ gửi lệnh TPA_*; mẫu đọc / ghi file cá nhân qua <see cref="IRoomDeployPresetStore"/>.
    /// </summary>
    public sealed class DeployTabViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private readonly IRoomDeployPresetStore _store;
        private string _message = string.Empty;

        public DeployTabViewModel(ICommandSender commands, IRoomDeployPresetStore store)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            DeployCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.RoomDeploy));
            RoomFromPolylineCommand = new RelayCommand(() => _commands.Send(TpaCommandNames.RoomFromPolyline));
            WallAroundCommand = new RelayCommand(() => _commands.Send(TpaCommandNames.WallAround));
            UpdateCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.ViewUpdate));
            ReloadCommand = new RelayCommand(Reload);
            DefaultCommand = new RelayCommand(p => ToggleDefault(p as DeployPresetItem));
            DeleteCommand = new RelayCommand(p => Delete(p as DeployPresetItem));
            Reload();
        }

        public ICommand DeployCommand { get; }

        public ICommand RoomFromPolylineCommand { get; }

        public ICommand WallAroundCommand { get; }

        public ICommand UpdateCommand { get; }

        public ICommand ReloadCommand { get; }

        public ICommand DefaultCommand { get; }

        public ICommand DeleteCommand { get; }

        public ObservableCollection<DeployPresetItem> Presets { get; } = new ObservableCollection<DeployPresetItem>();

        public bool HasPresets => Presets.Count > 0;

        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public void Reload()
        {
            RoomDeployPresetSet set = _store.Load();
            Presets.Clear();
            foreach (RoomDeployPreset preset in set.Presets)
            {
                Presets.Add(new DeployPresetItem(preset.Name, string.Equals(preset.Name, set.DefaultName, StringComparison.OrdinalIgnoreCase)));
            }

            OnPropertyChanged(nameof(HasPresets));
        }

        private void ToggleDefault(DeployPresetItem? item)
        {
            if (item is null)
            {
                return;
            }

            Change(set => set.DefaultName = item.IsDefault ? string.Empty : item.Name);
        }

        private void Delete(DeployPresetItem? item)
        {
            if (item != null)
            {
                Change(set => RoomDeployPresetRules.Delete(set, item.Name));
            }
        }

        private void Change(Action<RoomDeployPresetSet> change)
        {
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
            }

            Reload();
        }
    }
}
