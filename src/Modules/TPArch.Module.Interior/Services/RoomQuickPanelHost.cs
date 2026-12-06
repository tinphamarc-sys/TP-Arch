using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using TPArch.Module.Interior.ViewModels;
using TPArch.Module.Interior.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Mini panel phòng (R4a) — Đặt (<see cref="ShowPlace"/>, trong TPA_ROOM_PLACE: tên + hoàn thiện cho phòng mới) và Sửa
    /// (<see cref="ShowEdit"/>, bấm tag: TPA_ROOM_QUICKEDIT cho mọi phòng đang chọn, biên phòng sáng lên). Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class RoomQuickPanelHost : IDisposable
    {
        private const string RoomIcon = "M3,4 H17 V16 H3 Z M10,4 V9 M3,11 H8 M7,16 A3,3 0 0 1 10,13";

        private readonly ICommandSender _commands;
        private readonly RoomQuickViewModel _viewModel = new RoomQuickViewModel();
        private QuickPanelWindow? _window;
        private Mode _mode;

        public RoomQuickPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _viewModel.UpdateRequested += (sender, args) => _commands.Send(InteriorCommandNames.RoomUpdate);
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

        public IDisposable ShowPlace(string levelText)
        {
            _mode = Mode.Place;
            RoomDefaults d = InteriorRuntime.Defaults;
            QuickPanelWindow window = Window();
            window.PositionKey = "room.place";
            window.SetHeader("Đặt phòng", levelText, RoomIcon);
            window.SetHints(new[] { ("Bấm", "trong phòng = đặt tag"), ("Enter", "xong") });
            _viewModel.Load(false, d.Name, string.Empty, d.FloorFinish, d.WallFinish, d.CeilingFinish, 0, 0, "Biên = mặt trong tường (thông thủy).");
            Show(window);
            return new Closer(this);
        }

        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, Room Room)> rooms)
        {
            if (rooms is null || rooms.Count == 0)
            {
                Hide();
                return;
            }

            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            Owner = doc;
            EditingHandles = rooms.Select(r => r.Handle).ToList();
            Room first = rooms[0].Room;
            QuickPanelWindow window = Window();
            window.PositionKey = "room.edit";
            window.SetHeader(rooms.Count > 1 ? $"{rooms.Count} phòng" : (first.Number.Length > 0 ? first.Number + " · " : string.Empty) + first.Name,
                RoomRules.TagLines(first)[2], RoomIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            double area = rooms.Sum(r => RoomRules.Area(r.Room));
            double perimeter = rooms.Sum(r => RoomRules.Perimeter(r.Room));
            List<Wall> walls = ReadWalls(doc);
            double wall = rooms.Sum(r => RoomRules.WallArea(r.Room, walls));
            string info = $"S = {N(area)} m² · chu vi {N(perimeter)} m · tường {N(wall)} m²";
            _viewModel.Load(true, first.Name, first.Number, first.FloorFinish, first.WallFinish, first.CeilingFinish, first.FloorOffset,
                first.CeilingHeight, info, !first.TagHideName, !first.TagHideArea, !first.TagHideLevel, RoomRules.TagLines(first)[2]);
            RoomHighlight.Show(rooms.Select(r => r.Room));
            if (!wasEditing)
            {
                Show(window);
            }
        }

        /// <summary>Tường của bản vẽ (để trừ cửa khỏi diện tích tường phòng); lỗi → rỗng (không trừ).</summary>
        private static List<Wall> ReadWalls(Document doc)
        {
            try
            {
                using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    List<Wall> walls = RoomRenderer.AllWalls(tr, doc.Database);
                    tr.Commit();
                    return walls;
                }
            }
            catch (System.Exception)
            {
                return new List<Wall>();
            }
        }

        public void Hide()
        {
            RoomHighlight.Clear();
            _mode = Mode.None;
            EditingHandles = Array.Empty<long>();
            Owner = null;
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            RoomHighlight.Clear();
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

        private static string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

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

            var window = new QuickPanelWindow { PanelWidth = 280 };
            window.SetBody(new RoomQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, RoomQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                RoomDefaults d = InteriorRuntime.Defaults;
                d.Name = patch.Name?.Trim() is string name && name.Length > 0 ? name : d.Name;
                d.FloorFinish = patch.FloorFinish ?? d.FloorFinish;
                d.WallFinish = patch.WallFinish ?? d.WallFinish;
                d.CeilingFinish = patch.CeilingFinish ?? d.CeilingFinish;
                return;
            }

            if (_mode == Mode.Edit)
            {
                InteriorRuntime.PendingPatch = patch;
                _commands.Send(InteriorCommandNames.RoomQuickEdit);
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly RoomQuickPanelHost _host;

            public Closer(RoomQuickPanelHost host)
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
