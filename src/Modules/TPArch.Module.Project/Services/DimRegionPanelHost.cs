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
    /// Mini panel Bộ dim (V8a, spec <c>docs/specs/project/annotate-free.md</c> mục 1; AGENTS.md mục 32): bấm chọn dim của MỘT bộ dim quét chọn khi không có lệnh → panel
    /// (<see cref="DimRegionWatcher"/> gọi). Đổi ô = lệnh <c>TPA_DIM_SET_EDIT</c> (một bước UNDO). Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class DimRegionPanelHost : IDisposable
    {
        private const string DimIcon = "M3,5.5 V14.5 M17,5.5 V14.5 M3,10 H17 M5.5,8 L3,10 L5.5,12 M14.5,8 L17,10 L14.5,12";

        private readonly ICommandSender _commands;
        private readonly DimSetQuickViewModel _viewModel = new DimSetQuickViewModel();
        private readonly List<DimSetPatch> _pending = new List<DimSetPatch>();
        private QuickPanelWindow? _window;
        private bool _sent;

        public DimRegionPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Mã bộ dim đang sửa.</summary>
        public string RegionId { get; private set; } = string.Empty;

        public List<DimSetPatch> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        /// <summary>Panel ở lại khi lựa chọn trống (dim đang chọn vừa bị vẽ lại lúc đổi ô) — tới khi chọn thứ khác / Esc.</summary>
        public bool Keep { get; private set; }

        public void ShowEdit(Document doc, DimSetInfo info, bool keep = false)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            if (!string.Equals(info.RegionId, RegionId, StringComparison.Ordinal))
            {
                _pending.Clear();
            }

            _sent = false; // lệnh trước đã chạy (hoặc bị hủy) — lần đổi ô sau gửi lệnh lại
            IsEditing = true;
            Keep = keep;
            Owner = doc;
            RegionId = info.RegionId;
            QuickPanelWindow window = Window();
            window.PositionKey = "dim.set";
            window.SetHeader("Bộ dim", info.Own ? "đang đứng yên — bấm Cập nhật để theo lại" : "tự theo tường, cửa", DimIcon);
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
            Keep = false;
            Owner = null;
            RegionId = string.Empty;
            _sent = false;
            _pending.Clear();
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            IsEditing = false;
            Keep = false;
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
            window.SetBody(new DimSetQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, DimSetPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            patch.RegionId = RegionId;
            _pending.Add(patch);
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.DimSetEdit);
            }

            QuickPanelWindow.FocusDrawing();
        }
    }
}
