using System;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Nút "Lưu block tầng" ở đầu palette (ADR-0022, B3) — hiện khi có tầng đang mở sửa, ở mọi tab. Trạng thái do dịch vụ báo (<c>GroupBlockEditService</c>).
    /// </summary>
    public sealed class GroupEditBarViewModel : ObservableObject
    {
        private readonly Func<string> _read;
        private string _text = string.Empty;

        /// <param name="read">Đọc trạng thái: chữ hiện (trống = không sửa gì).</param>
        /// <param name="subscribe">Đăng ký nhận báo đổi trạng thái.</param>
        public GroupEditBarViewModel(Func<string> read, Action<EventHandler> subscribe, ICommandSender commands)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            if (commands is null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            SaveCommand = new RelayCommand(() => commands.Send(ProjectCommandNames.GroupSave));
            subscribe?.Invoke((sender, args) => Refresh());
            Refresh();
        }

        /// <summary>"Đang sửa MBT1" (vị trí các tầng đang mở).</summary>
        public string Text
        {
            get => _text;
            private set
            {
                if (SetProperty(ref _text, value))
                {
                    OnPropertyChanged(nameof(IsEditing));
                    OnPropertyChanged(nameof(Tip));
                }
            }
        }

        public bool IsEditing => _text.Length > 0;

        /// <summary>Chú thích nút: "Lưu block tầng MBT1".</summary>
        public string Tip => _text.Length == 0 ? string.Empty : "Lưu b" + _text.Substring("Đang sửa b".Length);

        public ICommand SaveCommand { get; }

        public void Refresh()
        {
            try
            {
                Text = _read();
            }
            catch (Exception)
            {
                Text = string.Empty; // thanh chỉ là kênh phụ — lỗi đọc không được làm hỏng palette
            }
        }

        /// <summary>Chữ thanh từ danh sách vị trí đang sửa (MBT1, MBT2…).</summary>
        public static string Describe(System.Collections.Generic.IEnumerable<string> locations)
        {
            string[] list = locations.Where(l => !string.IsNullOrWhiteSpace(l)).Distinct().ToArray();
            return list.Length == 0 ? string.Empty : "Đang sửa block tầng " + string.Join(", ", list);
        }
    }
}
