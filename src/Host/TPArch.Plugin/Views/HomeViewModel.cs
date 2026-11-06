using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Plugin.Infrastructure;
using TPArch.Plugin.Updates;
using TPArch.UI.Controls;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;

namespace TPArch.Plugin.Views
{
    /// <summary>Dữ liệu cho tab "Trợ giúp" của palette.</summary>
    public sealed class HomeViewModel : ObservableObject
    {
        internal HomeViewModel(TpaHost host)
        {
            Version = "Phiên bản " + host.Version;
            Modules = host.DescribeModules().ToList();
            Failures = host.ModuleFailures.ToList();
            LogDirectory = SerilogLogger.LogDirectory;
            Updates = UpdateService.Instance;
            WhatsNew = Updates?.InstalledNotes ?? string.Empty;
            ResetHintsCommand = new RelayCommand(() =>
            {
                HintBar.ResetAll();
                Toasts.Success("Đã hiện lại các gợi ý");
            });
        }

        /// <summary>Hiện lại mọi gợi ý lần đầu đã tắt (Quy chuẩn UI v2 — F1).</summary>
        public ICommand ResetHintsCommand { get; }

        /// <summary>Kiểm tra bản mới (TPA_UPDATE). Null khi dịch vụ chưa khởi động.</summary>
        public UpdateService? Updates { get; }

        public ICommand? CheckUpdateCommand => Updates?.OpenCommand;

        /// <summary>Ghi chú "có gì mới" của bản đang dùng (sau lần cập nhật gần nhất); rỗng thì ẩn.</summary>
        public string WhatsNew { get; }

        public bool HasWhatsNew => WhatsNew.Length > 0;

        public string Version { get; }

        public IReadOnlyList<string> Modules { get; }

        public IReadOnlyList<string> Failures { get; }

        public bool HasFailures => Failures.Count > 0;

        public string LogDirectory { get; }
    }
}
