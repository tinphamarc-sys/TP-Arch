using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
using TPArch.Module.Interior.ViewModels;
using TPArch.Module.Interior.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Mini panel đồ nội thất (R4b) — Đặt (<see cref="ShowPlace"/>, trong TPA_FURNITURE_PLACE: 5 ô gần đây, danh sách, rộng × sâu, áp tường, xoay / lật → đồ đang rê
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

        /// <summary>Các ô hình đang hiện (thứ tự = phím 1–5; đứng yên trong cả lệnh).</summary>
        public IReadOnlyList<FurnitureChoice> Tiles { get; private set; } = Array.Empty<FurnitureChoice>();

        public IDisposable ShowPlace(IReadOnlyList<FurnitureChoice> choices, FurnitureChoice current, Action<FurnitureQuickPatch> changed)
        {
            _mode = Mode.Place;
            _placeChanged = changed;
            QuickPanelWindow window = Window();
            window.PositionKey = "furniture.place";
            window.SetHints(new[]
            {
                (Key(ToolActions.Rotate), "xoay"), (Key(ToolActions.Flip), "lật"), (Key(ToolActions.Distance), "số trên dim"),
                (Key(ToolActions.Code1) + "–" + Key(ToolActions.Code5), "đổi món"), ("Space", "xong"),
            });
            Tiles = PickTiles(choices, current.Id);
            RefreshPlace(choices, current);
            Show(window);
            return new Closer(this);
        }

        /// <summary>Đồ đang rê đổi (ô hình, danh sách, cỡ, gõ số) → panel theo.</summary>
        public void RefreshPlace(IReadOnlyList<FurnitureChoice> choices, FurnitureChoice current)
        {
            if (_mode == Mode.Place)
            {
                if (Tiles.All(t => t.Id != current.Id))
                {
                    Tiles = PickTiles(choices, current.Id); // món ngoài 5 ô → lên ô đầu
                }

                _viewModel.Load(false, choices, current.Id, current.Width, current.Depth);
                _viewModel.LoadTiles(Tiles, ToolActions.Codes.Select(Key).ToList(), current.Id);
                _window?.SetHeader("Đặt đồ", current.Name, Icon);
            }
        }

        private static List<FurnitureChoice> PickTiles(IReadOnlyList<FurnitureChoice> choices, string currentId)
        {
            List<string> recent = InteriorRuntime.RecentFurniture;
            List<FurnitureChoice> tiles = RecentList.Pick(choices, recent, c => c.Id, 5);
            return tiles.Any(t => t.Id == currentId) ? tiles : RecentList.Pick(choices, RecentList.Touch(recent, currentId), c => c.Id, 5);
        }

        private static string Key(string action) => ToolShortcuts.KeyName(action);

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
            window.SetHints(items.Count == 1 ? new[] { ("Tab", "Số đo tới tường"), ("Esc", "Bỏ chọn") } : new[] { ("Esc", "Bỏ chọn") });
            string id = first.Source + ":" + first.Key;
            if (!wasEditing || Tiles.All(t => t.Id != id))
            {
                Tiles = PickTiles(choices, id);
            }

            _viewModel.Load(true, choices, id, first.Width, first.Depth);
            _viewModel.LoadTiles(Tiles, Array.Empty<string>(), id);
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

            var window = new QuickPanelWindow { PanelWidth = 304 };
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
