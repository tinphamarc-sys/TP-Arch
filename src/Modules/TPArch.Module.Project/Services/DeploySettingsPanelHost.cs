using System;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Panel "Thiết lập bộ" triển khai phòng (V6-8 — thay bảng Triển khai phòng): lệnh <c>TPA_ROOM_DEPLOY_SETTINGS</c> đọc mô hình, dựng <see cref="RoomDeployDialogViewModel"/>
    /// (cùng logic bảng cũ) rồi gọi <see cref="Show"/>. Đổi ô → ViewModel dựng lại → <see cref="RoomDeployDialogViewModel.Edited"/> → lệnh <c>TPA_ROOM_DEPLOY_APPLY</c> (một bước
    /// UNDO) áp lên bộ. Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>); Esc / bấm ra ngoài đóng.
    /// </summary>
    internal sealed class DeploySettingsPanelHost : IDisposable
    {
        private const string DeployIcon = "M3,3 H17 V17 H3 Z M3,8 H17 M8,8 V17";

        private readonly ICommandSender _commands;
        private QuickPanelWindow? _window;
        private bool _sent;

        public DeploySettingsPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Khung bộ triển khai đang thiết lập (handle).</summary>
        public long Frame { get; private set; }

        /// <summary>ViewModel đang hiện (lệnh áp lấy kết quả từ đây).</summary>
        public RoomDeployDialogViewModel? Model { get; private set; }

        /// <summary>Lệnh áp đã chạy — lần đổi ô sau gửi lại.</summary>
        public void Applied() => _sent = false;

        public void Show(Document doc, RoomDeployDialogViewModel model, long frame, string title)
        {
            if (Model != null)
            {
                Model.Edited -= OnEdited;
            }

            Model = model;
            Owner = doc;
            Frame = frame;
            IsEditing = true;
            _sent = false;
            model.Live = true;
            model.Edited += OnEdited;
            QuickPanelWindow window = Window();
            window.PositionKey = "deploy.settings";
            window.SetHeader("Thiết lập bộ", title, DeployIcon);
            window.SetHints(new[] { ("Enter", "Áp ô"), ("Esc", "Đóng") });
            window.SetBody(new DeploySettingsQuickPanel(model));
            (int x, int y) = QuickPanelWindow.CursorPosition();
            IntPtr owner = IntPtr.Zero;
            try
            {
                owner = AcApp.MainWindow.Handle;
            }
            catch (System.Exception)
            {
                // Không lấy được cửa sổ chính.
            }

            window.ShowNear(owner, x, y);
        }

        public void Hide()
        {
            if (!IsEditing)
            {
                return;
            }

            IsEditing = false;
            if (Model != null)
            {
                Model.Edited -= OnEdited;
                Model.Live = false;
            }

            Model = null;
            Owner = null;
            Frame = 0;
            _sent = false;
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            Hide();
            try
            {
                _window?.Close();
            }
            catch (InvalidOperationException)
            {
                // Đang đóng.
            }

            _window = null;
        }

        private void OnAnyShown(object? sender, EventArgs e)
        {
            if (_window != null && !ReferenceEquals(sender, _window) && IsEditing)
            {
                Hide();
            }
        }

        private void OnEdited(object? sender, EventArgs e)
        {
            if (!IsEditing || _sent)
            {
                return;
            }

            _sent = true;
            _commands.Send(ProjectCommandNames.RoomDeployApply);
        }

        private QuickPanelWindow Window()
        {
            if (_window != null)
            {
                return _window;
            }

            var window = new QuickPanelWindow { PanelWidth = 360 };
            window.CloseRequested += (sender, args) =>
            {
                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }
    }
}
