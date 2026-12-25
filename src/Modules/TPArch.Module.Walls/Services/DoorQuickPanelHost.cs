using System;
using TPArch.Core.Shortcuts;
using System.Collections.Generic;
using TPArch.Core.Abstractions;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Mini panel cửa (R2c) — hai chế độ:
    ///  - Đặt (<see cref="ShowPlace"/>, trong TPA_OPENING_ADD): chọn kiểu → cửa đang rê đổi theo ngay.
    ///  - Sửa (<see cref="ShowEdit"/>, bấm lên cửa khi không có lệnh): đổi kiểu / lật / xóa = lệnh TPA_OPENING_QUICKEDIT (một bước UNDO);
    ///    Dời = TPA_OPENING_EDIT cho đúng cửa đó.
    /// </summary>
    internal sealed class DoorQuickPanelHost : IDisposable
    {
        private const string DoorIcon = "M3,16 H7 M13,16 H17 M7,16 V6 M7,6 A10,10 0 0 1 17,16";

        private readonly ICommandSender _commands;
        private readonly DoorQuickViewModel _viewModel = new DoorQuickViewModel();
        private QuickPanelWindow? _window;
        private DoorPanel? _body;
        private Mode _mode;
        private Action<DoorType>? _typePicked;

        // Phần riêng lúc ĐẶT (spec door-free-place): hàng ô mã gần đây trên ô Kiểu + ô thiết lập dưới.
        private readonly DoorPlaceViewModel _place = new DoorPlaceViewModel();
        private System.Windows.FrameworkElement? _placeTiles;
        private System.Windows.FrameworkElement? _placeOptions;
        private List<DoorType> _tiles = new List<DoorType>();
        private Action? _optionsChanged;

        public DoorQuickPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _place.TilePicked += (sender, id) =>
            {
                if (_mode == Mode.Place)
                {
                    OnChanged(this, new DoorQuickPatch { TypeId = id }); // cùng đường với ô Kiểu
                    QuickPanelWindow.FocusDrawing();
                }
            };
            _place.OptionsChanged += (sender, args) =>
            {
                if (_mode == Mode.Place)
                {
                    _optionsChanged?.Invoke();
                }
            };
            _viewModel.Library = new DoorLibraryService(WallsRuntime.Library); // nút Bộ cửa + Lưu: thư viện TP_Doors (spec walls/door-folder-library.md câu 9)
            QuickPanelWindow.AnyShown += OnAnyShown; // bảng nhỏ khác (vd. cột) hiện → ẩn bảng này
            _viewModel.TypesRequested += (sender, args) =>
            {
                // Bảng kiểu cửa mở đúng kiểu của cửa đang chọn (như bảng kiểu tường — người dùng 01/12).
                if (_mode == Mode.None)
                {
                    return;
                }

                if (WallsRuntime.DoorTypes != null)
                {
                    WallsRuntime.DoorTypes.PendingSelect = _viewModel.SelectedType?.Id ?? string.Empty;
                }

                // Lúc đặt cửa cũng mở được (V3) — lệnh đặt dừng, đóng bảng là đặt tiếp.
                TPArch.Cad.AutoCAD.CommandResume.Send(WallCommandNames.DoorTypes, _mode == Mode.Edit ? string.Empty : WallCommandNames.OpeningAdd);
            };
            _viewModel.LibraryPicked += (sender, id) =>
            {
                if (_mode == Mode.Edit)
                {
                    WallsRuntime.PendingDoorSample = new DoorSampleRequest { LibraryModelId = id };
                    _commands.Send(WallCommandNames.OpeningSample);
                }
            };
            _viewModel.SaveRequested += (sender, args) => SaveToLibrary();
            _viewModel.CommandRequested += (sender, command) =>
            {
                if (_mode == Mode.None)
                {
                    return;
                }

                // Lúc đặt cửa: lệnh đặt dừng, đóng bảng là đặt tiếp (V3); lúc sửa: chỉ mở bảng / lệnh.
                TPArch.Cad.AutoCAD.CommandResume.Send(command, _mode == Mode.Edit ? string.Empty : WallCommandNames.OpeningAdd);
            };
            _viewModel.SampleRequested += (sender, request) =>
            {
                if (_mode != Mode.Edit)
                {
                    return;
                }

                WallsRuntime.PendingDoorSample = request;
                QuickPanelWindow.FocusDrawing(); // con trỏ về bản vẽ để quét nét mẫu ngay
                _commands.Send(WallCommandNames.OpeningSample);
            };
            _viewModel.DragRequested += (sender, view) =>
            {
                // Nhấn giữ ô mẫu kéo ra bản vẽ (14/12): lệnh đặt cửa — cửa cùng mã theo con trỏ, bấm chỗ đặt.
                if (_mode != Mode.Edit)
                {
                    return;
                }

                TPArch.Cad.AutoCAD.Walls.DoorDrags.TakeXref(); // yêu cầu kéo cửa xref cũ chưa chạy (lệnh bị hủy trước khi tới) không được giành lượt này
                WallsRuntime.PendingDoorDrag = view;
                QuickPanelWindow.FocusDrawing();
                _commands.Send(WallCommandNames.DoorDrag);
            };
            _viewModel.MoveRequested += (sender, args) =>
            {
                WallEditSession session = WallsRuntime.Session;
                if (session.OpeningNested)
                {
                    TPArch.UI.Feedback.Toasts.Info("Cửa nằm trong block — mở block để dời", "door.panel"); // lệnh dời rê trên tường của không gian đang vẽ
                    return;
                }

                if (session.IsEditingOpening && !session.OpeningFree && session.OpeningId != null)
                {
                    WallsRuntime.PendingDoorMove = (session.OpeningWallHandle, session.OpeningId);
                    _commands.Send(WallCommandNames.OpeningEdit);
                }
            };
        }

        private enum Mode
        {
            None,
            Place,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        private static IReadOnlyList<DoorType> Types => WallsRuntime.DoorTypes?.Types ?? (IReadOnlyList<DoorType>)Array.Empty<DoorType>();

        /// <summary>Kiểu cửa của hàng ô "gần đây" đang hiện (theo thứ tự ô — phím 1–5).</summary>
        public IReadOnlyList<DoorType> Tiles => _tiles;

        /// <summary>
        /// Bảng khi đặt cửa; <paramref name="typePicked"/> chạy khi người dùng chọn kiểu khác (ô Kiểu / ô mã gần đây); <paramref name="optionsChanged"/> khi đổi Bước / Hút giữa /
        /// Bản lề sát nách / Cách nách. Dispose = ẩn.
        /// </summary>
        public IDisposable ShowPlace(OpeningTemplate current, Action<DoorType> typePicked, Action? optionsChanged = null)
        {
            WallsRuntime.Panel?.Hide();
            _mode = Mode.Place;
            _typePicked = typePicked;
            _optionsChanged = optionsChanged;
            QuickPanelWindow window = Window();
            window.PositionKey = "door.place";
            window.SubtitleEditable = false;
            window.SetHeader("Đặt cửa", string.Empty, DoorIcon);
            window.SetHints(new[]
            {
                (Key(ToolActions.Flip), "lật"), (Key(ToolActions.Swing), "vào / ra"), (Key(ToolActions.Distance), "số trên dim"),
                (Key(ToolActions.Edges), "hai mép"), (Key(ToolActions.Rotate), "xoay"), (Key(ToolActions.Code1) + "–" + Key(ToolActions.Code5), "đổi mã"), ("Space", "xong"),
            });
            SetPlaceParts(true);
            _place.Refresh();
            _tiles = WallsRuntime.RecentDoorTypes(); // thứ tự ô đứng yên trong cả lệnh (phím 1–5 không đổi nghĩa giữa chừng)
            LoadTiles(current.TypeId);
            RefreshPlace(current);
            Show(window);
            return new Closer(this, Mode.Place);
        }

        /// <summary>Cập nhật ô kiểu + dòng thông tin theo thông số đang rê (sau khi đổi kiểu / gõ T).</summary>
        public void RefreshPlace(OpeningTemplate current)
        {
            if (_mode != Mode.Place || current is null)
            {
                return;
            }

            _viewModel.Load(false, Types, current.TypeId);

            // Kiểu chưa có trong hàng ô (chọn ở ô Kiểu) → đưa lên ô đầu; đã có → chỉ tô sáng (không xáo thứ tự ô).
            if (current.TypeId.Length > 0 && !_tiles.Exists(t => t.Id == current.TypeId))
            {
                var keys = new List<string> { current.TypeId };
                keys.AddRange(_tiles.ConvertAll(t => t.Id));
                _tiles = TPArch.Core.Settings.RecentList.Pick(Types, keys, t => t.Id, 5);
                LoadTiles(current.TypeId);
            }
            else
            {
                _place.Select(current.TypeId);
            }
        }

        /// <summary>Đang đặt cửa: đổi mã ngay (hàng "vẽ ngay" trên tab). False = không trong lệnh đặt.</summary>
        public bool UseType(string typeId)
        {
            if (_mode != Mode.Place)
            {
                return false;
            }

            OnChanged(this, new DoorQuickPatch { TypeId = typeId });
            return true;
        }

        /// <summary>Đọc lại ô thiết lập lúc đặt (vd. sau khi bấm G trong lệnh).</summary>
        public void RefreshOptions()
        {
            if (_mode == Mode.Place)
            {
                _place.Refresh();
            }
        }

        private void LoadTiles(string selectedId)
        {
            var keys = new List<string>();
            foreach (string action in ToolActions.Codes)
            {
                keys.Add(Key(action));
            }

            _place.LoadTiles(_tiles, keys, selectedId, WallsRuntime.Settings.GetCurrent());
        }

        private void SetPlaceParts(bool visible)
        {
            System.Windows.Visibility v = visible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            if (_placeTiles != null)
            {
                _placeTiles.Visibility = v;
            }

            if (_placeOptions != null)
            {
                _placeOptions.Visibility = v;
            }
        }

        /// <param name="wall">Tường chứa cửa — có trát thì hiện ô "Vữa má cửa"; null = không biết (ẩn ô).</param>
        public void ShowEdit(WallOpening opening, Wall? wall = null)
        {
            if (opening is null)
            {
                Hide();
                return;
            }

            WallsRuntime.Panel?.Hide();
            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            QuickPanelWindow window = Window();
            SetPlaceParts(false);
            window.PositionKey = "door.edit";
            DoorType? kind = DoorTypeRules.Find(Types, opening.TypeId);
            string code = kind?.Code ?? opening.Name; // mã đúng của cửa đang chọn, chữ cam (30/11)
            window.SetHeader("Cửa", code.Length > 0 ? code : $"{opening.Width:0}×{opening.Height:0}", DoorIcon, accent: code.Length > 0);
            window.SubtitleEditable = true; // bấm mã → đổi tên (như cửa xref ở file tổng): Đồng bộ = mã của kiểu, Riêng = mã cửa này
            window.SetHints(new[] { ("Tab", "Sửa kích thước"), ("Esc", "Bỏ chọn") });
            bool coated = wall != null && new WallLayout(wall, useJoins: false).EndCoat > 0;
            _viewModel.Load(true, Types, opening.TypeId, opening, coated);
            _viewModel.Build.Load(ReadBuild(code)); // ô ▸ Cấu tạo: theo mã cửa (10/12)
            _editing = opening;
            if (!wasEditing)
            {
                Show(window);
            }
        }

        /// <summary>Cấu tạo đã ghi của mã (chỉ đọc NOD, ngoài lệnh: OpenCloseTransaction — AGENTS mục 20); không đọc được → trống.</summary>
        private static string ReadBuild(string code)
        {
            Autodesk.AutoCAD.ApplicationServices.Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || string.IsNullOrWhiteSpace(code))
            {
                return string.Empty;
            }

            try
            {
                return TPArch.Cad.AutoCAD.DatabaseExtensions.ReadOnly(doc, tr => DoorBuildRules.Get(TPArch.Cad.AutoCAD.Walls.DoorBuildStore.Read(tr, doc.Database), code));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>Gõ số vào dim tạm trên bản vẽ (R2f) → dời đối tượng đang chọn (lệnh sửa nhanh, một bước UNDO).</summary>
        public void CommitDim(int index, double value)
        {
            if (_mode != Mode.Edit)
            {
                return;
            }

            WallsRuntime.PendingDoorPatch = DoorQuickPatch.Queue(WallsRuntime.PendingDoorPatch, new DoorQuickPatch { DimIndex = index, DimValue = value });
            _commands.Send(WallCommandNames.OpeningQuickEdit);
        }

        /// <summary>Cửa đang sửa (để lưu thư viện): mã, cỡ, cửa sổ hay không.</summary>
        private WallOpening? _editing;

        private void SaveToLibrary()
        {
            if (_mode != Mode.Edit || !(_editing is WallOpening opening))
            {
                return;
            }

            try
            {
                DoorType? type = DoorTypeRules.Find(Types, opening.TypeId);
                string name = _viewModel.SaveName.Length > 0 ? _viewModel.SaveName : ((type?.Code ?? opening.Name) + $" {opening.Width:0}×{opening.Height:0}").Trim();
                string saved = new DoorLibraryService(WallsRuntime.Library).Save(name, _viewModel.SaveGroup, _viewModel.CurrentStyle, opening.Width, opening.Height,
                    opening.SillHeight, TPArch.Core.Components.LintelRules.IsWindowLike(opening));
                TPArch.UI.Feedback.Toasts.Success("Đã lưu bộ cửa: " + saved, "door.sample");
            }
            catch (System.Exception ex) // nút panel chạy ngoài lệnh: lỗi nào cũng không được làm sập AutoCAD
            {
                TPArch.UI.Feedback.Toasts.Error("Chưa lưu được thư viện cửa: " + ex.Message, "door.sample");
            }
        }

        public void Hide()
        {
            TempDimDisplay.ClearOwn(); // bộ dim của module khác (nét trần) giữ
            _mode = Mode.None;
            _typePicked = null;
            _optionsChanged = null;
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

            var window = new QuickPanelWindow { PanelWidth = 292 }; // đủ chỗ 3 ô mẫu cửa + nút xoay / lật (30/11)
            _body = new DoorPanel(_viewModel); // panel cửa dùng chung với cửa xref ở file tổng (11/12)
            _placeTiles = new Views.DoorPlaceTiles(_place);
            _placeOptions = new Views.DoorPlaceOptions(_place);
            var stack = new System.Windows.Controls.StackPanel();
            stack.Children.Add(_placeTiles);
            stack.Children.Add(_body);
            stack.Children.Add(_placeOptions);
            window.SetBody(stack);
            window.SubtitleEdited += (sender, text) =>
            {
                if (_mode == Mode.Edit)
                {
                    OnChanged(this, new DoorQuickPatch { Code = text });
                }
            };
            window.CloseRequested += (sender, args) =>
            {
                if (_mode == Mode.Edit)
                {
                    WallsRuntime.Session.EndOpeningEdit();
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

        private void OnChanged(object? sender, DoorQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                DoorType? type = DoorTypeRules.Find(Types, patch.TypeId);
                if (type != null)
                {
                    if (WallsRuntime.DoorTypes != null)
                    {
                        WallsRuntime.DoorTypes.CurrentId = type.Id;
                    }

                    _typePicked?.Invoke(type);
                }

                return;
            }

            if (_mode == Mode.Edit)
            {
                WallsRuntime.PendingDoorPatch = DoorQuickPatch.Queue(WallsRuntime.PendingDoorPatch, patch);
                _commands.Send(WallCommandNames.OpeningQuickEdit);
                QuickPanelWindow.FocusDrawing(); // gõ xong một ô → phím trở lại bản vẽ
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly DoorQuickPanelHost _host;
            private readonly Mode _mode;

            public Closer(DoorQuickPanelHost host, Mode mode)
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

        private static string Key(string action) => TPArch.Cad.AutoCAD.Shortcuts.ToolShortcuts.KeyName(action);
    }
}
