using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Shortcuts;
using TPArch.Module.Components.ViewModels;
using TPArch.Module.Components.Views;
using TPArch.UI.QuickPanel;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Bảng nhỏ của dầm, sàn, cột, tường, cửa, hốc, trần vẽ trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md mục 4): lúc vẽ (<see cref="ShowDraw"/> — đổi gì hình rê đổi ngay) và lúc chọn (<see cref="ShowEdit"/> —
    /// đổi gì áp cho mọi món đang chọn bằng TPA_PART_EDIT, một bước UNDO).
    /// </summary>
    internal sealed class SectionPartPanelHost : IDisposable
    {
        private const string WallIcon = "M3,17 V3 H17 V7.5 H7.5 V17 Z M3,9 L7.5,4.5 M3,14 L7.5,9.5 M9.5,7.5 L13,3 M14,7.5 L17,4";
        private const string ColumnIcon = "M5,5 H15 V15 H5 Z M5,10 L10,5 M5,15 L15,5 M10,15 L15,10";
        private const string BeamIcon = "M2.5,4.5 H17.5 V9.5 H2.5 Z M6.5,4.5 L4,9.5 M11,4.5 L8.5,9.5 M15.5,4.5 L13,9.5 M4,9.5 V17 H7.5 V9.5 M12.5,9.5 V17 H16 V9.5";
        private const string SlabIcon = "M2.5,8.5 L10,4.5 L17.5,8.5 L10,12.5 Z M2.5,8.5 V11.5 L10,15.5 L17.5,11.5 V8.5 M10,12.5 V15.5 M6.25,10.5 L13.75,6.5";

        private const string DoorIcon = "M2.5,17.5 H17.5 M5,17.5 V2.5 H15 V17.5 M5,2.5 L10.5,4.5 V15.5 L5,17.5 M9,9.5 V11";
        private const string NicheIcon = "M2,6 H7 V10.5 H13 V6 H18 M2,14 H18 M7,6 H13";
        private const string CeilingIcon = "M2.5,2.5 H17.5 V5 H2.5 Z M2.5,14 H6.5 V9 H13.5 V14 H17.5";

        private readonly ICommandSender _commands;
        private readonly SectionPartViewModel _viewModel = new SectionPartViewModel();
        private QuickPanelWindow? _window;
        private SectionPartPanel? _view;
        private Mode _mode;
        private SectionPart _shown = new SectionPart();
        private bool _mixed;
        private bool _free;
        private bool _mouthLeft;
        private Action<SectionPartPatch>? _drawChanged;

        public SectionPartPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _viewModel.TypesRequested += (sender, args) =>
            {
                if (_mode != Mode.None)
                {
                    // Bảng kiểu mở được cả lúc vẽ — đóng bảng là vẽ tiếp.
                    SectionTypeSource.OpenTable(_shown.Kind, _shown.TypeId, _mode == Mode.Edit ? string.Empty : SectionTypeSource.Command(_shown.Kind));
                }
            };
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        private enum Mode
        {
            None,
            Draw,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        /// <summary>Nét bao của các món đang sửa.</summary>
        public IReadOnlyList<long> Handles { get; private set; } = Array.Empty<long>();

        public Document? Owner { get; private set; }

        /// <summary>Bảng khi vẽ; <paramref name="changed"/> nhận từng thay đổi. Dispose = ẩn.</summary>
        /// <param name="fixedHeight">Cao gõ tay của tường / cột (0 = tự chạm).</param>
        /// <param name="mouthLeft">Cửa, hốc đang rê có miệng / phía mở ở mặt trái tường (mặt đứng: cửa không bị lật).</param>
        public IDisposable ShowDraw(SectionPart part, double fixedHeight, bool mouthLeft, Action<SectionPartPatch> changed)
        {
            _mode = Mode.Draw;
            _drawChanged = changed ?? throw new ArgumentNullException(nameof(changed));
            _mixed = false;
            _free = false;
            Handles = Array.Empty<long>();
            Owner = null;
            QuickPanelWindow window = Window();
            window.PositionKey = "section.draw";
            RefreshDraw(part, fixedHeight, mouthLeft);
            Show(window);
            return new Closer(this);
        }

        public void RefreshDraw(SectionPart part, double fixedHeight, bool mouthLeft)
        {
            if (_mode != Mode.Draw || _window is null)
            {
                return;
            }

            _shown = part.Clone();
            _mouthLeft = mouthLeft;
            string size = Size(part);
            _window.SetHeader(
                (part.IsHole ? "Đặt " : "Vẽ ") + SectionPartNames.InText(SectionPartNames.Of(part)), DrawViews.Name(DrawViewState.Current) + (size.Length > 0 ? " · " + size : string.Empty), Icon(part.Kind));
            _window.SetHints(Hints(part));
            Load(_shown, part.IsBeam ? part.Height : fixedHeight);
        }

        /// <summary>Đang vẽ đúng loại này → đổi kiểu ngay (ô "vẽ ngay" trên tab). Không thì false.</summary>
        public bool UseType(string kind, string typeId)
        {
            if (_mode != Mode.Draw || _shown.Kind != kind)
            {
                return false;
            }

            _drawChanged?.Invoke(new SectionPartPatch { TypeId = typeId });
            return true;
        }

        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, SectionPart Part, bool Free, bool MouthLeft)> parts)
        {
            if (parts is null || parts.Count == 0)
            {
                Hide();
                return;
            }

            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            _drawChanged = null;
            Owner = doc;
            Handles = parts.Select(p => p.Handle).ToList();
            _shown = parts[0].Part.Clone();
            _mixed = parts.Any(p => p.Part.Kind != _shown.Kind);
            _free = parts.Count == 1 && parts[0].Free;
            _mouthLeft = parts[0].MouthLeft;
            QuickPanelWindow window = Window();
            window.PositionKey = "section.edit";
            string name = SectionPartNames.Of(_shown.Kind), size = Size(_shown);
            window.SetHeader(
                parts.Count == 1 ? SectionPartNames.Of(_shown) : _mixed ? parts.Count + " cấu kiện" : parts.Count + " " + SectionPartNames.InText(name),
                _mixed ? string.Empty : !_free ? size : size.Length > 0 ? "hình tự do · " + size : "hình tự do", Icon(_mixed ? string.Empty : _shown.Kind));
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            Load(_shown, _shown.Height);
            if (!wasEditing)
            {
                Show(window);
            }
        }

        public void Hide()
        {
            _mode = Mode.None;
            _drawChanged = null;
            Handles = Array.Empty<long>();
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

        /// <summary>"DM200x400"; cỡ không khớp kiểu nào thì ghi cỡ; mảng tường mặt đứng không thấy bề dày, trần → ghi cao; cửa luôn kèm rộng × cao.</summary>
        private static string Size(SectionPart part)
        {
            string width = part.Width.ToString("0.#", CultureInfo.InvariantCulture), height = part.Height.ToString("0.#", CultureInfo.InvariantCulture);
            return part.IsHole ? (part.Code.Length > 0 ? part.Code + " · " : string.Empty) + width + "×" + height
                : part.IsCeiling || (part.IsWall && !part.IsCut) ? (part.Height > 0 ? "cao " + height : string.Empty)
                : part.Code.Length > 0 ? part.Code
                : part.IsBeam ? width + "×" + height
                : (part.IsColumn ? "rộng " : "dày ") + width;
        }

        private static string Icon(string kind)
        {
            switch (kind)
            {
                case SolidKinds.Column:
                    return ColumnIcon;
                case SolidKinds.Beam:
                    return BeamIcon;
                case SolidKinds.Slab:
                    return SlabIcon;
                case SolidKinds.Wall:
                    return WallIcon;
                case SectionHoleKinds.Opening:
                    return DoorIcon;
                case SectionHoleKinds.Niche:
                    return NicheIcon;
                case SectionCeilingKinds.Ceiling:
                    return CeilingIcon;
                default:
                    return string.Empty;
            }
        }

        private static IEnumerable<(string Key, string Text)> Hints(SectionPart part)
        {
            if (part.IsHole && part.IsCut)
            {
                if (part.IsNiche)
                {
                    yield return (ToolShortcuts.KeyName(ToolActions.Cycle), "Đổi phía");
                }
                else if (SectionHoles.CanPlace(part))
                {
                    yield return (ToolShortcuts.KeyName(ToolActions.Cycle), "Chỗ trong tường");
                }
            }
            else if (part.IsSlab)
            {
                yield return (ToolShortcuts.KeyName(ToolActions.Cycle), "Mặt / đáy");
            }
            else if (part.IsCeiling)
            {
                if (SectionCeilings.CanCove(part.Ceiling))
                {
                    yield return (ToolShortcuts.KeyName(ToolActions.Cycle), "Gờ hắt");
                }
            }
            else if (!part.IsRun)
            {
                yield return (ToolShortcuts.KeyName(ToolActions.Cycle), "Canh mép");
            }

            if (SectionTypeSource.CanTurn(part, true))
            {
                yield return (ToolShortcuts.KeyName(ToolActions.Rotate), SectionPartJig.TurnText(part));
            }

            if (part.IsOpening && SectionHoles.CanFlip(part))
            {
                yield return (ToolShortcuts.KeyName(ToolActions.Swing), part.IsCut ? "Đổi phía mở" : "Lật");
            }

            yield return (ToolShortcuts.KeyName(ToolActions.Distance), "Gõ số");
            yield return ("Enter", "Xong");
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

        /// <summary>Trả phím về bản vẽ — trừ khi người dùng vừa Tab sang ô số kế. Đang gõ dở một số mà bấm icon thì số đó được nhận luôn (ô số mất phím = áp).</summary>
        private void ReturnKeys()
        {
            if (!_viewModel.IsTyping || !(Keyboard.FocusedElement is TextBoxBase))
            {
                QuickPanelWindow.FocusDrawing();
            }
        }

        private void Load(SectionPart part, double height) =>
            _viewModel.Load(part, height, _mode == Mode.Edit, _mixed, _free, _mouthLeft, SectionTypeSource.CanTurn(part, _mode == Mode.Draw), ComponentsRuntime.CurrentSettings().Materials);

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
            _view = new SectionPartPanel(_viewModel, () => (SectionTypeSource.Strip(_shown, _free), _free && _shown.IsCeiling ? string.Empty : _shown.TypeId)); // trần hình tự do: không ô nào đang bật
            window.SetBody(_view);
            window.EscapePressed = () => _view.CancelTyping();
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

        private void OnChanged(object? sender, SectionPartPatch patch)
        {
            if (_mode == Mode.Draw)
            {
                _drawChanged?.Invoke(patch);
                ReturnKeys();
            }
            else if (_mode == Mode.Edit)
            {
                if (!_mixed && !_free && !patch.Delete && !patch.Touch)
                {
                    // Bảng đổi ngay, khỏi chờ lệnh vẽ xong; lệnh xong thì nạp lại số thật.
                    SectionPartEdits.Apply(_shown, patch, SectionTypeSource.Of(_shown.Kind), _mouthLeft);
                    _mouthLeft ^= patch.Flip && _shown.IsHole;
                    Load(_shown, _shown.Height);
                }

                ComponentsRuntime.PendingPartPatches.Add(patch);
                _commands.Send(ComponentCommandNames.PartEdit);
                ReturnKeys();
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly SectionPartPanelHost _host;

            public Closer(SectionPartPanelHost host)
            {
                _host = host;
            }

            public void Dispose()
            {
                if (_host._mode == Mode.Draw)
                {
                    _host.Hide();
                }
            }
        }
    }
}
