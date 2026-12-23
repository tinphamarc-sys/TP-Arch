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
    /// Mini panel ký hiệu cao độ (25/11, spec room-deploy câu 22 — chặng C1: cos trên mặt cắt phòng): bấm chọn MỘT ký hiệu cos khi không có lệnh → panel. Đổi ô = lệnh
    /// <c>TPA_ROOM_DEPLOY_LEVEL</c> (một bước UNDO). Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class DeployLevelPanelHost : IDisposable
    {
        private const string LevelIcon = "M10,15 L6.5,9 H13.5 Z M3,9 H17 M10,4 V7";

        private readonly ICommandSender _commands;
        private readonly DeployLevelQuickViewModel _viewModel = new DeployLevelQuickViewModel();
        private readonly List<DeployLevelPatch> _pending = new List<DeployLevelPatch>();
        private readonly SpreadControl<DeployLevelPatch> _spread;
        private QuickPanelWindow? _window;
        private bool _sent;
        private string _key = string.Empty;

        public DeployLevelPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _spread = new SpreadControl<DeployLevelPatch>(_viewModel.Spread, patches =>
            {
                foreach (DeployLevelPatch patch in patches)
                {
                    patch.Spread = true;
                    OnChanged(this, patch);
                }
            });
            _viewModel.FocusDrawingRequested += (sender, args) => QuickPanelWindow.FocusDrawing();
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        public long Anchor { get; private set; }

        public string View { get; private set; } = string.Empty;

        public string Kind { get; private set; } = string.Empty;

        public double Elevation { get; private set; }

        /// <summary>Nút "Áp cho N … khác" (lệnh sửa ghi thay đổi + đặt chữ).</summary>
        public SpreadControl<DeployLevelPatch> Spread => _spread;

        /// <summary>Khóa ký hiệu đang sửa (không theo handle — vẽ lại đổi handle).</summary>
        public string MarkKey => Anchor + "/" + View + "/" + Kind;

        /// <summary>Lấy hết thay đổi đang chờ (lệnh gọi).</summary>
        public List<DeployLevelPatch> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        public void ShowEdit(Document doc, DeployLevelInfo info, long anchor)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            string key = anchor + "/" + info.View + "/" + info.Kind;
            if (!string.Equals(key, _key, StringComparison.Ordinal))
            {
                _pending.Clear(); // ký hiệu khác → bỏ thay đổi chưa áp của ký hiệu cũ
                _sent = false;
                _key = key;
            }

            IsEditing = true;
            Owner = doc;
            Anchor = anchor;
            View = info.View;
            Kind = info.Kind;
            Elevation = info.Elevation;
            _spread.Follow(doc, MarkKey);
            QuickPanelWindow window = Window();
            window.PositionKey = "deploy.level";
            window.SetHeader("Ký hiệu cao độ", info.Title, LevelIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            _viewModel.Load(info);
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
            Owner = null;
            Anchor = 0;
            _sent = false;
            _pending.Clear();
            _key = string.Empty;
            _spread.Clear();
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            _spread.Dispose();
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
            window.SetBody(new DeployLevelQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, DeployLevelPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            patch.Anchor = Anchor;
            patch.View = View;
            patch.Kind = Kind;
            patch.Elevation = Elevation;
            _pending.Add(patch);
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.RoomDeployLevel);
            }

            if (!patch.Typed)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
