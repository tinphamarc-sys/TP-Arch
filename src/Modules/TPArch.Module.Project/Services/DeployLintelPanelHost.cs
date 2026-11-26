using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel lanh tô (R5, spec room-deploy câu 23): bấm chọn lanh tô trên mặt cắt triển khai khi không có lệnh → panel. Đổi ô = lệnh <c>TPA_ROOM_DEPLOY_LINTEL</c> (một bước
    /// UNDO). Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class DeployLintelPanelHost : IDisposable
    {
        private const string LintelIcon = "M3,7 H17 V10 H3 Z M5,10 V16 M15,10 V16";

        private readonly ICommandSender _commands;
        private readonly DeployLintelQuickViewModel _viewModel = new DeployLintelQuickViewModel();
        private readonly List<DeployLintelPatch> _pending = new List<DeployLintelPatch>();
        private QuickPanelWindow? _window;
        private bool _sent;

        public DeployLintelPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        /// <summary>Vừa sửa ở panel: lệnh vẽ lại xóa nét lanh tô đang chọn (tắt lanh tô → không còn nét nào) → giữ panel khi vùng chọn rỗng, tới khi chọn thứ khác / đóng.</summary>
        public bool HoldOnEmpty { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Lấy hết thay đổi đang chờ (lệnh gọi).</summary>
        public List<DeployLintelPatch> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        public void ShowEdit(Document doc, bool enabled, double height, double bearing, string context)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            IsEditing = true;
            HoldOnEmpty = false;
            Owner = doc;
            QuickPanelWindow window = Window();
            window.PositionKey = "deploy.lintel";
            window.SetHeader("Lanh tô", context, LintelIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            _viewModel.Load(enabled, height, bearing);
            if (!wasEditing)
            {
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
        }

        public void Hide()
        {
            if (!IsEditing)
            {
                return;
            }

            IsEditing = false;
            HoldOnEmpty = false;
            Owner = null;
            _sent = false;
            _pending.Clear();
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            IsEditing = false;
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

        private QuickPanelWindow Window()
        {
            if (_window != null)
            {
                return _window;
            }

            var window = new QuickPanelWindow { PanelWidth = 268 };
            window.SetBody(new DeployLintelQuickPanel(_viewModel));
            window.CloseRequested += (sender, args) =>
            {
                try
                {
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<Autodesk.AutoCAD.DatabaseServices.ObjectId>());
                }
                catch (System.Exception)
                {
                    // Không bỏ chọn được.
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnChanged(object? sender, DeployLintelPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            _pending.Add(patch);
            HoldOnEmpty = true;
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.RoomDeployLintel);
            }

            if (patch.Enabled.HasValue)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
