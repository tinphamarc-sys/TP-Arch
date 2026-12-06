using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Module.Components.ViewModels;
using TPArch.Module.Components.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Mini panel cột (R3a) — hai chế độ:
    ///  - Đặt (<see cref="ShowPlace"/>, trong TPA_COLUMN_PLACE): chọn kiểu / xoay 90° → cột đang rê đổi theo.
    ///  - Sửa (<see cref="ShowEdit"/>, bấm chọn cột khi không có lệnh): đổi ô = lệnh TPA_COLUMN_QUICKEDIT cho MỌI cột đang chọn
    ///    (một bước UNDO).
    /// Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>): bảng tường / cửa hiện → bảng cột ẩn và ngược lại.
    /// </summary>
    internal sealed class ColumnQuickPanelHost : IDisposable
    {
        private const string ColumnIcon = "M6,4 H14 V16 H6 Z M6,4 L14,16 M14,4 L6,16";

        private readonly ICommandSender _commands;
        private readonly ColumnQuickViewModel _viewModel = new ColumnQuickViewModel();
        private QuickPanelWindow? _window;
        private Mode _mode;
        private Action<ColumnType>? _typePicked;
        private Action? _rotate;

        public ColumnQuickPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _viewModel.TypesRequested += (sender, args) =>
            {
                // Bảng kiểu mở được cả lúc vẽ (V3: mini panel lúc vẽ và lúc chọn cùng bố cục) — đóng bảng là vẽ tiếp.
                if (_mode == Mode.None)
                {
                    return;
                }

                if (ComponentsRuntime.ColumnTypes != null)
                {
                    ComponentsRuntime.ColumnTypes.PendingSelect = _viewModel.SelectedType?.Id ?? string.Empty;
                }

                TPArch.Cad.AutoCAD.CommandResume.Send(ComponentCommandNames.ColumnTypes, _mode == Mode.Edit ? string.Empty : ComponentCommandNames.ColumnPlace);
            };
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        private enum Mode
        {
            None,
            Place,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        /// <summary>Cột đang sửa (handle) — lệnh sửa nhanh áp cho các cột này.</summary>
        public IReadOnlyList<long> EditingHandles { get; private set; } = Array.Empty<long>();

        /// <summary>Bản vẽ của các cột đang sửa.</summary>
        public Document? Owner { get; private set; }

        private static IReadOnlyList<ColumnType> Types =>
            ComponentsRuntime.ColumnTypes?.Types ?? (IReadOnlyList<ColumnType>)Array.Empty<ColumnType>();

        /// <summary>
        /// Bảng khi đặt cột; <paramref name="typePicked"/> chạy khi chọn kiểu khác, <paramref name="rotate"/> khi bấm ⟲ 90°. Dispose = ẩn.
        /// </summary>
        public IDisposable ShowPlace(ColumnType current, double rotation, string levelText, Action<ColumnType> typePicked, Action rotate)
        {
            _mode = Mode.Place;
            _typePicked = typePicked;
            _rotate = rotate;
            QuickPanelWindow window = Window();
            window.PositionKey = "column.place";
            window.SetHeader("Đặt cột", levelText, ColumnIcon);
            window.SetHints(new[] { ("X", "xoay 90°"), ("T", "mọi giao trục trong khung"), ("Enter", "xong") });
            RefreshPlace(current, rotation);
            Show(window);
            return new Closer(this, Mode.Place);
        }

        /// <summary>Cập nhật bảng đặt theo kiểu / góc đang rê.</summary>
        public void RefreshPlace(ColumnType current, double rotation)
        {
            if (_mode != Mode.Place || current is null)
            {
                return;
            }

            _viewModel.Load(false, Types, current.Id, current.SizeText + " · hút giao trục khi rê gần", ColumnRules.Degrees(rotation), 0, true,
                string.Empty);
        }

        /// <summary>Bảng sửa cho các cột đang chọn (giá trị hiện = cột đầu tiên).</summary>
        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, Column Column)> columns, string levelText)
        {
            if (columns is null || columns.Count == 0)
            {
                Hide();
                return;
            }

            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            Owner = doc;
            EditingHandles = columns.Select(c => c.Handle).ToList();
            Column first = columns[0].Column;
            QuickPanelWindow window = Window();
            window.PositionKey = "column.edit";
            string title = columns.Count > 1 ? $"{columns.Count} cột" : first.Mark.Length > 0 ? "Cột " + first.Mark : "Cột";
            window.SetHeader(title, first.SizeText, ColumnIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            _viewModel.Load(true, Types, first.TypeId, Describe(columns.Select(c => c.Column).ToList()), ColumnRules.Degrees(first.Rotation),
                first.Height, first.HeightByLevel, levelText);
            if (!wasEditing)
            {
                Show(window);
            }
        }

        public void Hide()
        {
            _mode = Mode.None;
            _typePicked = null;
            _rotate = null;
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

        private static string Describe(IReadOnlyList<Column> columns)
        {
            Column first = columns[0];
            string type = ColumnRules.Find(Types, first.TypeId) != null ? string.Empty : " — tiết diện riêng (kiểu đã xóa)";
            double volume = columns.Sum(c => ColumnRules.ConcreteVolume(c));
            string place = columns.Count == 1 && first.Mark.Length > 0 ? " · " + first.Mark : string.Empty;
            return first.SizeText + place + " · BT " + volume.ToString("0.###", CultureInfo.InvariantCulture) + " m³" + type;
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

            var window = new QuickPanelWindow { PanelWidth = 268 };
            window.SetBody(new ColumnQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, ColumnQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                if (patch.Rotate90)
                {
                    _rotate?.Invoke();
                }
                else if (patch.TypeId != null && ColumnRules.Find(Types, patch.TypeId) is ColumnType type)
                {
                    if (ComponentsRuntime.ColumnTypes != null)
                    {
                        ComponentsRuntime.ColumnTypes.CurrentId = type.Id;
                    }

                    _typePicked?.Invoke(type);
                }

                QuickPanelWindow.FocusDrawing();
                return;
            }

            if (_mode == Mode.Edit)
            {
                ComponentsRuntime.PendingColumnPatch = patch;
                _commands.Send(ComponentCommandNames.ColumnQuickEdit);
                QuickPanelWindow.FocusDrawing(); // gõ xong một ô → phím trở lại bản vẽ
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly ColumnQuickPanelHost _host;
            private readonly Mode _mode;

            public Closer(ColumnQuickPanelHost host, Mode mode)
            {
                _host = host;
                _mode = mode;
            }

            public void Dispose()
            {
                if (_host._mode == _mode)
                {
                    _host.Hide();
                }
            }
        }
    }
}
