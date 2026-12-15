using System;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Nút Ghi xref trên thanh icon dọc, dưới Bộ dữ liệu dự án (người dùng 15/12: "đưa nút Ghi xref ra thành icon dọc dưới nút đối tác, khi có xref cần cập nhật thì sáng cam
    /// lên"): sáng khi có sửa cửa chờ ghi vào xref (<see cref="XrefUiState.Pending"/>), bấm = <c>TPA_XREF_UPDATE</c>. Không gọi AutoCAD — chỉ đọc trạng thái + gửi lệnh.
    /// </summary>
    public sealed class XrefRailViewModel : ObservableObject
    {
        public XrefRailViewModel(ICommandSender commands)
        {
            if (commands is null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            UpdateCommand = new RelayCommand(() => commands.Send(ProjectCommandNames.XrefUpdate));
            XrefUiState.Changed += (sender, args) =>
            {
                OnPropertyChanged(nameof(Lit));
                OnPropertyChanged(nameof(Tip));
            };
        }

        public ICommand UpdateCommand { get; }

        /// <summary>Có sửa chờ ghi vào xref → icon sáng cam.</summary>
        public bool Lit => XrefUiState.Pending > 0;

        public string Tip => Lit ? "Ghi xref — " + XrefUiState.Pending + " cửa chờ ghi, bấm để cập nhật xref" : "Ghi xref — không có gì chờ ghi";
    }
}
