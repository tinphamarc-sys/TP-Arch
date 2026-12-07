using System;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Thanh "Đang chuẩn hóa" ở đầu palette, mọi tab (V7, spec docs/specs/project/normalize.md mục 1; AGENTS mục 14 — ngữ cảnh làm việc luôn thấy): hiện khi có phiên chuẩn
    /// hóa (file xref đang mở thành tab) — ✓ Xong (lưu, về file tổng), Dọn ngoài vùng, ✕ Hủy. Block đối tác mở tại chỗ (V7c): chỉ ✓ Xong (đóng lại block) — bỏ thì Ctrl+Z.
    /// Trạng thái do lệnh báo; nút chỉ gửi lệnh.
    /// </summary>
    public sealed class NormalizeBarViewModel : ObservableObject
    {
        private readonly Func<string> _read;
        private readonly Func<bool> _isBlock;
        private string _name = string.Empty;
        private bool _block;

        /// <param name="read">Tên xref / block đang chuẩn hóa (trống = không có phiên).</param>
        /// <param name="isBlock">Phiên là block đối tác mở tại chỗ (không phải tab xref).</param>
        /// <param name="subscribe">Đăng ký nhận báo đổi trạng thái.</param>
        public NormalizeBarViewModel(Func<string> read, Func<bool> isBlock, Action<EventHandler> subscribe, ICommandSender commands)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _isBlock = isBlock ?? throw new ArgumentNullException(nameof(isBlock));
            if (commands is null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            // Block mở tại chỗ: gửi thẳng lệnh của bản vẽ (một bước UNDO); tab xref: lệnh Session (lưu + đóng tab).
            DoneCommand = new RelayCommand(() => commands.Send(_block ? ProjectCommandNames.PartnerBlockDone : ProjectCommandNames.XrefNormalizeDone));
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

        /// <summary>Phiên là block đối tác mở tại chỗ → chỉ nút Xong.</summary>
        public bool IsBlock
        {
            get => _block;
            private set
            {
                if (SetProperty(ref _block, value))
                {
                    OnPropertyChanged(nameof(IsXref));
                    OnPropertyChanged(nameof(DoneTip));
                }
            }
        }

        /// <summary>Phiên là tab xref → hiện thêm Dọn ngoài vùng + Hủy.</summary>
        public bool IsXref => !_block;

        public string DoneTip => (_block ? "Xong · đóng lại block " : "Xong · lưu ") + _name;

        public string CancelTip => "Hủy chuẩn hóa " + _name;

        public string ScopeTip => "Dọn ngoài vùng";

        public ICommand DoneCommand { get; }

        public ICommand CancelCommand { get; }

        public ICommand ScopeCommand { get; }

        public void Refresh()
        {
            try
            {
                string name = _read() ?? string.Empty;
                IsBlock = name.Length > 0 && _isBlock();
                Name = name;
            }
            catch (Exception)
            {
                Name = string.Empty; // thanh chỉ là kênh phụ — lỗi đọc không được làm hỏng palette
            }
        }
    }
}
