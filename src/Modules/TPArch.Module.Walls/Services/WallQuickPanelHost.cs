using System;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Shortcuts;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Mini panel tường (R2b) — MỘT bảng dùng cho hai việc:
    ///  - Vẽ (<see cref="ShowDraw"/>, trong lệnh TPA_WALL_DRAW): đổi ô = đổi thông số vẽ (<see cref="WallsRuntime.Draw"/>), hình xem trước
    ///    cập nhật ngay; phím Tab / Space do lệnh bắt (<see cref="KeyHook"/>).
    ///  - Sửa (<see cref="ShowEdit"/>, bấm chọn tường khi không có lệnh): đổi ô = gửi TPA_WALL_QUICKEDIT (mỗi thay đổi một bước UNDO).
    /// </summary>
    internal sealed class WallQuickPanelHost : IDisposable
    {
        private const string WallIcon = "M3,5 H17 V15 H3 Z M3,10 H17 M10,5 V10 M6.5,10 V15 M13.5,10 V15";

        private readonly ICommandSender _commands;
        private readonly WallQuickViewModel _viewModel = new WallQuickViewModel();
        private QuickPanelWindow? _window;
        private WallQuickPanel? _body;
        private Mode _mode;
        private Action? _drawChanged;
        private IReadOnlyList<Wall> _editing = Array.Empty<Wall>();

        public WallQuickPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown; // bảng nhỏ khác (vd. cột) hiện → ẩn bảng này
            _viewModel.TypesRequested += (sender, args) =>
            {
                if (_mode == Mode.None)
                {
                    return;
                }

                // Bảng kiểu mở ĐÚNG kiểu của tường đang chọn (người dùng 01/12: "minitab tường T100 => bảng kiểu tường nhảy đúng qua loại T100").
                if (WallsRuntime.Types != null)
                {
                    WallsRuntime.Types.PendingSelect = _viewModel.SelectedType?.Id ?? string.Empty;
                }

                // Lúc vẽ cũng mở được (V3: mini panel lúc vẽ và lúc chọn cùng bố cục) — lệnh vẽ dừng, đóng bảng là vẽ tiếp.
                TPArch.Cad.AutoCAD.CommandResume.Send(WallCommandNames.Types, _mode == Mode.Edit ? string.Empty : WallCommandNames.Draw);
            };
        }

        private enum Mode
        {
            None,
            Draw,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        /// <summary>Hiện bảng vẽ tường; <paramref name="onChanged"/> chạy mỗi khi thông số vẽ đổi (để vẽ lại hình xem trước). Dispose = ẩn.</summary>
        public IDisposable ShowDraw(Action onChanged)
        {
            WallsRuntime.DoorPanel?.Hide();
            _mode = Mode.Draw;
            _drawChanged = onChanged;
            QuickPanelWindow window = Window();
            window.PositionKey = "wall.draw";
            window.SetHeader("Vẽ tường", LevelName(), WallIcon);
            window.SetHints(new[]
            {
                (ToolShortcuts.KeyName(ToolActions.Distance), "khoảng cách"), (ToolShortcuts.KeyName(ToolActions.Cycle), "đường vẽ"),
                (string.Empty, "gõ số = dài"), ("Space", "xong"), ("Esc", "hủy"),
            });
            _viewModel.CycleKey = ToolShortcuts.KeyName(ToolActions.Cycle);
            RefreshDraw();
            Show(window);
            return new Closer(this, Mode.Draw);
        }

        /// <summary>Nạp lại ô của bảng vẽ theo <see cref="WallsRuntime.Draw"/> (sau phím Tab / Space).</summary>
        public void RefreshDraw()
        {
            if (_mode != Mode.Draw)
            {
                return;
            }

            WallDrawState draw = WallsRuntime.Draw;
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            double auto = SettingsRules.WallHeight(settings);
            IReadOnlyList<WallType> types = WallsRuntime.Types?.Types ?? (IReadOnlyList<WallType>)Array.Empty<WallType>();
            _viewModel.Load(false, types, settings.Materials, WallsRuntime.Types?.Current?.Id ?? string.Empty, draw.Justification, draw.AxisOffset,
                draw.ManualHeight, draw.ManualHeight ? draw.ManualHeightValue : auto, "theo tầng: " + N(auto), false);
            // Vữa đầu lúc vẽ (01/12): Đầu / Cuối theo chiều vẽ, nhớ lần trước; chỉ khi kiểu đang vẽ có trát mặt đứng.
            WallType? current = WallsRuntime.Types?.Current;
            bool coated = current != null && ((current.Finishes.Left.IsApplied && current.Finishes.Left.Thickness > 0)
                || (current.Finishes.Right.IsApplied && current.Finishes.Right.Thickness > 0));
            _viewModel.LoadEndCoat(coated, "Đầu", "Cuối", draw.StartCoat, draw.EndCoat);
            _viewModel.LoadFill(false, false, 0);
        }

        /// <summary>Đang vẽ tường: đổi kiểu ngay (hàng "vẽ ngay" trên tab). False = không trong lệnh vẽ.</summary>
        public bool UseType(string typeId)
        {
            if (_mode != Mode.Draw)
            {
                return false;
            }

            OnChanged(this, new WallQuickPatch { TypeId = typeId });
            RefreshDraw();
            return true;
        }

        /// <summary>Bấm chọn tường (không lệnh): bảng sửa, giá trị của tường đầu tiên.</summary>
        public void ShowEdit(IReadOnlyList<Wall> walls)
        {
            if (walls is null || walls.Count == 0)
            {
                Hide();
                return;
            }

            WallsRuntime.DoorPanel?.Hide();
            _viewModel.Tips = WallCommandTips.Build();
            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            _editing = walls;
            Wall first = walls[0];
            IReadOnlyList<WallType> types = WallsRuntime.Types?.Types ?? (IReadOnlyList<WallType>)Array.Empty<WallType>();
            WallType? type = WallTypeRules.Find(types, first.TypeId);
            QuickPanelWindow window = Window();
            window.PositionKey = "wall.edit";
            window.SetHeader("Tường", EditSubtitle(walls, type), WallIcon);
            window.SetHints(new[] { ("Tab", "Sửa kích thước"), ("Esc", "Bỏ chọn") });
            _viewModel.Load(true, types, WallsRuntime.Settings.GetCurrent().Materials, first.TypeId, first.Justification, first.AxisOffset, first.IsManualHeight, first.Height,
                first.IsManualHeight ? "đang nhập tay" : "theo tầng của tường", first.NoJoin);
            (string low, string high) = WallEnds.Labels(first);
            _viewModel.LoadEndCoat(WallEnds.HasEndCoat(first), low, high, WallEnds.CoatOn(first, low: true), WallEnds.CoatOn(first, low: false));
            CornerFill? fill = first.CornerFills?.FirstOrDefault();
            _viewModel.LoadFill(fill != null, fill?.Hollow ?? false, fill is null ? 0 : (fill.Shell > 0 ? fill.Shell : first.Thickness));
            if (!wasEditing)
            {
                Show(window);
            }
        }

        /// <summary>Gõ số vào dim tạm trên bản vẽ (R2f) → dời đối tượng đang chọn (lệnh sửa nhanh, một bước UNDO).</summary>
        public void CommitDim(int index, double value)
        {
            if (_mode != Mode.Edit)
            {
                return;
            }

            WallsRuntime.PendingPatch = new WallQuickPatch { DimIndex = index, DimValue = value };
            _commands.Send(WallCommandNames.QuickEdit);
        }

        public void Hide()
        {
            TempDimDisplay.ClearOwn(); // bộ dim của module khác (nét trần) giữ
            _mode = Mode.None;
            _drawChanged = null;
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

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>
        /// Dòng phụ đầu bảng sửa (kiểu C, demo duyệt 15/12: "T230 · dài 4 250"): mã kiểu · dài (một tường) hoặc số tường · tên tường nếu có.
        /// Mã kiểu không nằm ở tên bảng nữa (16/12 — tên "Tường T200" lặp đúng ô Kiểu ngay dưới).
        /// </summary>
        private static string EditSubtitle(IReadOnlyList<Wall> walls, WallType? type)
        {
            var parts = new List<string> { type is null ? "chưa có kiểu" : type.Code };
            Wall first = walls[0];
            if (walls.Count == 1)
            {
                parts.Add("dài " + WallPath.CenterLength(first).ToString("#,0", Thousands));
                if (first.Name.Length > 1)
                {
                    parts.Add(first.Name);
                }
            }
            else
            {
                parts.Add(walls.Count.ToString(CultureInfo.InvariantCulture) + " tường");
            }

            return string.Join(" · ", parts);
        }

        /// <summary>Nghìn cách bằng khoảng trắng như số dim ("4 250").</summary>
        private static readonly NumberFormatInfo Thousands = new NumberFormatInfo { NumberGroupSeparator = " ", NumberGroupSizes = new[] { 3 } };

        private static string LevelName() =>
            WallsRuntime.Settings is LevelAwareSettings levels && levels.CurrentLevelName.Length > 0 ? levels.CurrentLevelName : string.Empty;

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
                // Không lấy được cửa sổ chính: bảng vẫn hiện, chỉ không gắn chủ.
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

            var window = new QuickPanelWindow { PanelWidth = 292 }; // ô 190 px: "Mép phải", số cao + Theo tầng, mã + hình + dày không bị cắt (16/12)
            _body = new WallQuickPanel(_viewModel);
            window.SetBody(_body);
            window.CloseRequested += (sender, args) =>
            {
                if (_mode == Mode.Edit)
                {
                    WallsRuntime.Session.EndEdit();
                    ClearSelection();
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private static void ClearSelection()
        {
            try
            {
                AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<Autodesk.AutoCAD.DatabaseServices.ObjectId>());
            }
            catch (System.Exception)
            {
                // Không bỏ chọn được: người dùng nhấn Esc trên bản vẽ.
            }
        }

        private void OnChanged(object? sender, WallQuickPatch patch)
        {
            if (_mode == Mode.Draw)
            {
                WallDrawState draw = WallsRuntime.Draw;
                if (patch.TypeId != null && WallsRuntime.Types != null)
                {
                    WallsRuntime.Types.CurrentId = patch.TypeId;
                }

                if (patch.Justification != null)
                {
                    draw.Justification = patch.Justification;
                }

                if (patch.AxisOffset.HasValue)
                {
                    draw.AxisOffset = patch.AxisOffset.Value;
                }

                if (patch.ManualHeight.HasValue)
                {
                    draw.ManualHeight = patch.ManualHeight.Value;
                    if (patch.HeightValue.HasValue)
                    {
                        draw.ManualHeightValue = patch.HeightValue.Value;
                    }
                }

                if (patch.Flip)
                {
                    draw.Flip();
                }

                if (patch.EndCoatLow.HasValue)
                {
                    draw.StartCoat = patch.EndCoatLow.Value; // lúc vẽ: ô thứ nhất = đầu đường vẽ, ô thứ hai = cuối
                }

                if (patch.EndCoatHigh.HasValue)
                {
                    draw.EndCoat = patch.EndCoatHigh.Value;
                }

                RefreshDraw();
                QuickPanelWindow.FocusDrawing(); // phím F / Tab trở lại bản vẽ ngay; hình tạm vẽ lại khi con trỏ về bản vẽ
                _drawChanged?.Invoke();
                return;
            }

            if (_mode == Mode.Edit)
            {
                if ((patch.EndCoatLow.HasValue || patch.EndCoatHigh.HasValue) && _editing.Count > 0)
                {
                    WallsRuntime.Draw.RememberEnds(_editing[0], patch.EndCoatLow, patch.EndCoatHigh); // bước trước nhớ cho tường vẽ sau (01/12)
                }

                WallsRuntime.PendingPatch = patch;
                _commands.Send(WallCommandNames.QuickEdit);
                QuickPanelWindow.FocusDrawing(); // gõ xong một ô → phím trở lại bản vẽ
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly WallQuickPanelHost _host;
            private readonly Mode _mode;

            public Closer(WallQuickPanelHost host, Mode mode)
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
