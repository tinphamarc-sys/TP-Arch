using System;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Grids;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel trục (G3, spec grid-v2 mục Giao diện 4): bấm chọn một lưới trục khi không có lệnh → bảng của TRỤC gần chỗ bấm nhất. Đổi ô = lệnh
    /// <c>TPA_GRID_AXIS_EDIT</c> (một bước UNDO, mọi lưới cập nhật). Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class GridAxisPanelHost : IDisposable
    {
        private const string AxisIcon = "M10,2 V18 M4,4 A2,2 0 1 1 4,4.01 M10,2 A2,2 0 1 1 10,2.01";

        private readonly ICommandSender _commands;
        private readonly GridAxisQuickViewModel _viewModel = new GridAxisQuickViewModel();
        private QuickPanelWindow? _window;

        public GridAxisPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        /// <summary>Trục đang sửa (mã trong lưới chung).</summary>
        public string? AxisId { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Thay đổi chờ lệnh TPA_GRID_AXIS_EDIT lấy ra.</summary>
        public GridAxisPatch? Pending { get; set; }

        public void ShowEdit(Document doc, GridAxisInfo info)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            IsEditing = true;
            Owner = doc;
            AxisId = info.Id;
            QuickPanelWindow window = Window();
            window.PositionKey = "grid.axis";
            window.SetHeader("Trục " + info.Name, "lưới chung — mọi lưới cập nhật", AxisIcon);
            window.SetHints(new[] { ("Esc", "bỏ chọn"), (string.Empty, "Kéo grip để dời / kéo dài") });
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
            IsEditing = false;
            AxisId = null;
            Owner = null;
            GridSelectionWatcher.HideGuides(); // nét đứt gióng của trục đang sửa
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
            window.SetBody(new GridAxisQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, GridAxisPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            Pending = patch;
            _commands.Send(ProjectCommandNames.GridAxisEdit);
            QuickPanelWindow.FocusDrawing();
        }
    }
}
