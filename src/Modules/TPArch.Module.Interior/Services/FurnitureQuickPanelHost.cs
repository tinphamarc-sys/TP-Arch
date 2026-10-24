using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Module.Interior.ViewModels;
using TPArch.Module.Interior.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Mini panel đồ nội thất (R4b) — Đặt (<see cref="ShowPlace"/>, trong TPA_FURNITURE_PLACE: chọn đồ, B × S, áp tường, xoay / lật → đồ đang rê
    /// đổi theo) và Sửa (<see cref="ShowEdit"/>, bấm chọn đồ: TPA_FURNITURE_QUICKEDIT). Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class FurnitureQuickPanelHost : IDisposable
    {
        private const string Icon = "M3,8 H17 V15 H3 Z M3,8 V5 H17 V8 M5,15 V17 M15,15 V17";

        private readonly ICommandSender _commands;
        private readonly FurnitureQuickViewModel _viewModel = new FurnitureQuickViewModel();
        private QuickPanelWindow? _window;
        private Mode _mode;
        private Action<FurnitureQuickPatch>? _placeChanged;

        public FurnitureQuickPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        private enum Mode
        {
            None,
            Place,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        public IReadOnlyList<long> EditingHandles { get; private set; } = Array.Empty<long>();

        public Document? Owner { get; private set; }

        public IDisposable ShowPlace(IReadOnlyList<FurnitureChoice> choices, FurnitureChoice current, bool snap, Action<FurnitureQuickPatch> changed)
        {
            _mode = Mode.Place;
            _placeChanged = changed;
            QuickPanelWindow window = Window();
            window.PositionKey = "furniture.place";
            window.SetHeader("Đặt đồ nội thất", current.Name, Icon);
            window.SetHints(new[] { ("X", "xoay 90°"), ("L", "lật 180°"), ("Enter", "xong") });
            _viewModel.Load(false, choices, current.Id, current.Width, current.Depth, snap, PlaceInfo(current));
            Show(window);
            return new Closer(this);
        }

        /// <summary>Cập nhật dòng thông tin / kích thước khi đồ đang rê đổi.</summary>
        public void RefreshPlace(IReadOnlyList<FurnitureChoice> choices, FurnitureChoice current, bool snap)
        {
            if (_mode == Mode.Place)
            {
                _viewModel.Load(false, choices, current.Id, current.Width, current.Depth, snap, PlaceInfo(current));
                _window?.SetHeader("Đặt đồ nội thất", current.Name, Icon);
            }
        }

        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, Furniture Item)> items, IReadOnlyList<FurnitureChoice> choices)
        {
            if (items is null || items.Count == 0)
            {
                Hide();
                return;
            }

            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            Owner = doc;
            EditingHandles = items.Select(i => i.Handle).ToList();
            Furniture first = items[0].Item;
            QuickPanelWindow window = Window();
            window.PositionKey = "furniture.edit";
            window.SetHeader(items.Count > 1 ? $"{items.Count} đồ" : first.Name, first.SizeText, Icon);
            window.SetHints(new[] { ("Esc", "bỏ chọn"), (string.Empty, "đổi ô = áp ngay") });
            string id = first.Source + ":" + first.Key;
            string info = first.Category + (first.Source == FurnitureSource.Builtin ? string.Empty : " · block (không đổi kích thước)");
            _viewModel.Load(true, choices, id, first.Width, first.Depth, true, info);
            if (!wasEditing)
            {
                Show(window);
            }
        }

        public void Hide()
        {
            _mode = Mode.None;
            _placeChanged = null;
            EditingHandles = Array.Empty<long>();
            Owner = null;
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            _mode = Mode.None;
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

        private static string PlaceInfo(FurnitureChoice c) =>
            c.IsBuiltin ? c.Category + " · " + c.SizeText + " — rê gần tường để áp tường" : c.Category + " — điểm gốc block áp tường, mặt trước hướng +Y";

        private static void Show(QuickPanelWindow window)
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

        private void OnAnyShown(object? sender, EventArgs e)
        {
            if (_window != null && !ReferenceEquals(sender, _window) && _mode != Mode.None)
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

            var window = new QuickPanelWindow { PanelWidth = 290 };
            window.SetBody(new FurnitureQuickPanel(_viewModel));
            window.CloseRequested += (sender, args) =>
            {
                if (_mode == Mode.Edit)
                {
                    try
                    {
                        AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<Autodesk.AutoCAD.DatabaseServices.ObjectId>());
                    }
                    catch (System.Exception)
                    {
                        // Không bỏ chọn được.
                    }
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnChanged(object? sender, FurnitureQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                _placeChanged?.Invoke(patch);
                QuickPanelWindow.FocusDrawing();
                return;
            }

            if (_mode == Mode.Edit)
            {
                InteriorRuntime.PendingFurniturePatch = patch;
                _commands.Send(InteriorCommandNames.FurnitureQuickEdit);
                QuickPanelWindow.FocusDrawing();
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly FurnitureQuickPanelHost _host;

            public Closer(FurnitureQuickPanelHost host)
            {
                _host = host;
            }

            public void Dispose()
            {
                if (_host._mode == Mode.Place)
                {
                    _host.Hide();
                }
            }
        }
    }
}
