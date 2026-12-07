using System;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Thanh "Đang chuẩn hóa" ở đầu palette, mọi tab (V7, spec docs/specs/project/normalize.md mục 1; AGENTS mục 14 — ngữ cảnh làm việc luôn thấy): hiện khi có phiên chuẩn
    /// hóa (file xref đang mở thành tab) — ✓ Xong (lưu, về file tổng), Dọn ngoài vùng, ✕ Hủy. Trạng thái do lệnh báo; nút chỉ gửi lệnh.
    /// </summary>
    public sealed class NormalizeBarViewModel : ObservableObject
    {
        private readonly Func<string> _read;
        private string _name = string.Empty;

        /// <param name="read">Tên xref / block đang chuẩn hóa (trống = không có phiên).</param>
        /// <param name="subscribe">Đăng ký nhận báo đổi trạng thái.</param>
        public NormalizeBarViewModel(Func<string> read, Action<EventHandler> subscribe, ICommandSender commands)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            if (commands is null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            DoneCommand = new RelayCommand(() => commands.Send(ProjectCommandNames.XrefNormalizeDone));
            CancelCommand = new RelayCommand(() => commands.Send(ProjectCommandNames.XrefNormalizeCancel));
            ScopeCommand = new RelayCommand(() => commands.Send(ProjectCommandNames.XrefScope));
            subscribe?.Invoke((sender, args) => Refresh());
            Refresh();
        }

        /// <summary>Tên xref đang chuẩn hóa.</summary>
        public string Name
        {
            get => _name;
            private set
            {
                if (SetProperty(ref _name, value))
                {
                    OnPropertyChanged(nameof(IsActive));
                    OnPropertyChanged(nameof(DoneTip));
                    OnPropertyChanged(nameof(CancelTip));
                }
            }
        }

        public bool IsActive => _name.Length > 0;

        public string DoneTip => "Xong · lưu " + _name;

        public string CancelTip => "Hủy chuẩn hóa " + _name;

        public string ScopeTip => "Dọn ngoài vùng";

        public ICommand DoneCommand { get; }

        public ICommand CancelCommand { get; }

        public ICommand ScopeCommand { get; }

        public void Refresh()
        {
            try
            {
                Name = _read() ?? string.Empty;
            }
            catch (Exception)
            {
                Name = string.Empty; // thanh chỉ là kênh phụ — lỗi đọc không được làm hỏng palette
            }
        }
    }
}
