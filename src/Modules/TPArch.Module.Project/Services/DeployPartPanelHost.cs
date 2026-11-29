using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel cấu kiện trên mặt cắt triển khai (spec deploy-components C1c): bấm sàn / trần / lớp sàn / tường nền đối tác khi không có lệnh → panel đúng loại. Đổi ô = lệnh
    /// <c>TPA_ROOM_DEPLOY_PART</c> (một bước UNDO). Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class DeployPartPanelHost : IDisposable
    {
        private const string PartIcon = "M3,6 H17 V9 H3 Z M3,13 H17 V15 H3 Z M6,9 V13 M14,9 V13";

        private readonly ICommandSender _commands;
        private readonly DeployPartQuickViewModel _viewModel = new DeployPartQuickViewModel();
        private readonly List<(string RoomId, string DeployId, string View, DeployPartPatch Patch)> _pending = new List<(string, string, string, DeployPartPatch)>();
        private QuickPanelWindow? _window;
        private bool _sent;

        public DeployPartPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        /// <summary>Vừa sửa: lệnh vẽ lại xóa nét đang chọn → giữ panel qua MỘT lần vùng chọn rỗng.</summary>
        public bool HoldOnEmpty { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Loại cấu kiện đang sửa (<see cref="DeployParts"/>).</summary>
        public string Kind { get; private set; } = string.Empty;

        public string RoomId { get; private set; } = string.Empty;

        /// <summary>Mã bộ triển khai của hình được bấm (ẩn / hiện ty treo là thiết lập của bộ).</summary>
        public string DeployId { get; private set; } = string.Empty;

        /// <summary>Hình được bấm (ẩn / hiện ty treo, len, phào là riêng hình).</summary>
        public string View { get; private set; } = string.Empty;

        public void ReleaseHold() => HoldOnEmpty = false;

        /// <summary>Lấy hết thay đổi đang chờ, mỗi thay đổi kèm phòng / bộ lúc sửa.</summary>
        public List<(string RoomId, string DeployId, string View, DeployPartPatch Patch)> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        public void ShowEdit(Document doc, string deployId, string view, DeployPartInfo info)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            IsEditing = true;
            HoldOnEmpty = false;
            Owner = doc;
            Kind = info.Kind;
            RoomId = info.RoomId;
            DeployId = deployId;
            View = view ?? string.Empty;
            QuickPanelWindow window = Window();
            window.PositionKey = "deploy.part";
            window.SetHeader(DeployParts.Title(info.Kind), info.Title, PartIcon);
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

        /// <summary>Nạp lại số trên panel đang mở (sau lệnh áp) — giữ nguyên chỗ.</summary>
        public void Refresh(DeployPartInfo info)
        {
            if (IsEditing && info.Kind == Kind)
            {
                _viewModel.Load(info);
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
            window.SetBody(new DeployPartQuickPanel(_viewModel));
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

        /// <summary>Áp một thay đổi như gõ trên panel (dim ảo khe rèm — gõ số = rộng khe, 29/11).</summary>
        public void Apply(DeployPartPatch patch) => OnChanged(this, patch);

        private void OnChanged(object? sender, DeployPartPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            _pending.Add((RoomId, DeployId, View, patch));
            HoldOnEmpty = true;
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.RoomDeployPart);
            }

            if (patch.CeilingType != null || patch.HideHangers != null || patch.HideSkirting != null || patch.HideCornice != null || patch.WallTypeId != null)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
