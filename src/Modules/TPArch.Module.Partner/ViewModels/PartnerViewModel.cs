using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Interop;
using TPArch.Module.Partner.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Partner.ViewModels
{
    /// <summary>Một dòng nhật ký trên tab.</summary>
    public sealed class LogRowViewModel
    {
        public LogRowViewModel(ChangeLogEntry entry)
        {
            Entry = entry;
        }

        public ChangeLogEntry Entry { get; }

        public string Head => $"{Entry.At.Replace('T', ' ').TrimEnd('Z')} · {Entry.File} · {ApplyStatuses.DisplayName(Entry.Result)}";

        public string Summary => Entry.Summary + (string.IsNullOrEmpty(Entry.Message) ? string.Empty : " — " + Entry.Message);
    }

    /// <summary>Tab "Đối tác" (spec interop): tóm tắt lần quét, nhật ký; nút quét / bảng thay đổi / nhận nuôi lấy từ bảng Core CommandPlacements (nhóm partner.*).</summary>
    public sealed class PartnerViewModel : ObservableObject
    {
        private const int LogCount = 15;

        private readonly IPartnerState _state;
        private readonly ICommandSender _commands;
        private string _summary = string.Empty;

        public PartnerViewModel(IPartnerState state, ICommandSender commands)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            ScanCommand = new RelayCommand(() => _commands.Send(PartnerCommandNames.Scan));
            RefreshCommand = new RelayCommand(Reload);
            _state.Changed += (sender, args) => Reload();
            Reload();
        }

        /// <summary>Nút của ô trống (chưa có nhật ký).</summary>
        public ICommand ScanCommand { get; }

        public ICommand RefreshCommand { get; }

        public ObservableCollection<LogRowViewModel> Log { get; } = new ObservableCollection<LogRowViewModel>();

        public string Summary
        {
            get => _summary;
            private set => SetProperty(ref _summary, value);
        }

        public bool HasLog => Log.Count > 0;

        public bool NoLog => Log.Count == 0;

        public string Hint => "Gửi file cho đối tác (không cần TP-Arch) → họ sửa bằng AutoCAD thường → nhận lại file → bấm Quét, chọn file đó. "
            + "Tool so với lúc gửi và với file bạn đang mở, liệt kê từng thay đổi để áp từng mục hoặc áp hết. Chỗ hai bên cùng sửa → cảnh báo, không áp. "
            + "Đã mở thẳng file đối tác gửi lại → bấm \"Quét file đang mở\" TRƯỚC khi lưu.";

        public void Reload()
        {
            Summary = _state.ScanSummary;
            Log.Clear();
            foreach (ChangeLogEntry entry in _state.RecentLog(LogCount))
            {
                Log.Add(new LogRowViewModel(entry));
            }

            OnPropertyChanged(nameof(HasLog));
            OnPropertyChanged(nameof(NoLog));
            RelayCommand.RaiseCanExecuteChanged();
        }
    }
}
