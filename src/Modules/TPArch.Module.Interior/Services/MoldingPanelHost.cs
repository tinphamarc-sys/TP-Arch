using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Module.Interior.ViewModels;
using TPArch.Module.Interior.Views;
using TPArch.UI.Feedback;
using TPArch.UI.QuickPanel;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Việc chờ lệnh <c>TPA_CEILING_MOLDING_PICK</c>: lấy biên dạng mới (Code trống) hoặc lấy lại hình cho biên dạng <see cref="Code"/>.</summary>
    internal sealed class MoldingPickRequest
    {
        public string Code { get; set; } = string.Empty;

        /// <summary>Đang sửa chỉ nào lúc bấm ⌖ (0 = đang vẽ) — lưu xong thì áp biên dạng mới cho chỉ đó.</summary>
        public long ReturnHandle { get; set; }

        public Document? ReturnDoc { get; set; }
    }

    /// <summary>
    /// Mini panel chỉ trần (spec interior/ceiling-molding.md) — hai chế độ cùng bố cục (AGENTS mục 32):
    ///  - Vẽ (<see cref="ShowDraw"/>, trong <c>TPA_CEILING_MOLDING</c>): đổi ô → chỉ đang rê đổi theo, nhớ trên máy;
    ///  - Sửa (<see cref="ShowEdit"/>, bấm chọn một chỉ khi không có lệnh): đổi ô = lệnh <c>TPA_CEILING_MOLDING_EDIT</c> (một bước UNDO).
    /// Thư viện biên dạng (thư mục TP Arch\Thư viện\Chỉ trần) đọc / ghi ngay tại đây — không đụng bản vẽ; việc cần bấm trên bản vẽ (⌖, Chèn, Nét trần) gửi lệnh.
    /// </summary>
    internal sealed class MoldingPanelHost : IDisposable
    {
        private const string MoldingIcon = "M2.5,3 H17.5 M3,3 V17.5 M3,3 H11.5 V5 H9.5 C6.5,5.5 5,8 5,11 V12.5 H3";

        private const string SkirtingIcon = "M3,2.5 V17 H17.5 M3,8.5 H5.5 L7,10 V17"; // = Tpa.Icon.Skirting

        private readonly ICommandSender _commands;
        private readonly MoldingTool _tool;
        private readonly MoldingQuickViewModel _viewModel = new MoldingQuickViewModel();
        private QuickPanelWindow? _window;
        private Mode _mode;
        private Action<MoldingPatch>? _drawChanged;
        private List<MoldingProfile>? _library;
        private List<string>? _sets;

        public MoldingPanelHost(ICommandSender commands, MoldingTool tool)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _tool = tool ?? throw new ArgumentNullException(nameof(tool));
            _viewModel.Place = tool.Place;
            _viewModel.Changed += OnChanged;
            _viewModel.Library += OnLibrary;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        private enum Mode
        {
            None,
            Draw,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        public bool IsDrawing => _mode == Mode.Draw;

        /// <summary>Chỉ đang sửa (handle polyline mang dữ liệu) — chỉ đầu tiên khi chọn nhiều.</summary>
        public long Handle { get; private set; }

        /// <summary>Mọi chỉ đang sửa (quét chọn nhiều chỉ → đổi ô áp cho cả nhóm — CT, 21/12).</summary>
        public IReadOnlyList<long> Handles => _handles;

        private List<long> _handles = new List<long>();

        public Document? Owner { get; private set; }

        /// <summary>Thay đổi chờ lệnh sửa lấy ra.</summary>
        public MoldingPatch? Pending { get; set; }

        public MoldingPickRequest? PendingPick { get; set; }

        /// <summary>Mã biên dạng chờ lệnh Chèn ra bản vẽ.</summary>
        public string? PendingInsert { get; set; }

        /// <summary>Thư viện = mẫu tool + mẫu người dùng (đọc lại khi thư viện đổi).</summary>
        public IReadOnlyList<MoldingProfile> Library => _library ??= ReadLibrary();

        /// <summary>Các bộ thư viện (thư mục con).</summary>
        public IReadOnlyList<string> Sets => _sets ??= ReadSets();

        /// <summary>Chỗ của panel (chỉ trần / len).</summary>
        public MoldingTool Tool => _tool;

        private string Icon => _tool.IsFloor ? SkirtingIcon : MoldingIcon;

        private List<string> RecentCodes() => _tool.State.RecentCodes();

        private void Touch(string code) => _tool.State.Touch(code);

        private bool DrawInRoom
        {
            get => _tool.State.DrawInRoom;
            set => _tool.State.DrawInRoom = value;
        }

        /// <summary>Bảng lúc vẽ; <paramref name="changed"/> chạy mỗi khi đổi một ô. Dispose = ẩn.</summary>
        public IDisposable ShowDraw(CeilingMolding molding, string hint, Action<MoldingPatch> changed)
        {
            _mode = Mode.Draw;
            _drawChanged = changed;
            QuickPanelWindow window = Window();
            window.PositionKey = "interior.molding";
            SetDrawHeader(window, molding, hint);
            LoadView(false, molding);
            _viewModel.SetRoomChoice(DrawInRoom);
            if (!window.IsVisible)
            {
                Show(window);
            }

            return new Closer(this, Mode.Draw);
        }

        /// <summary>Cập nhật bảng vẽ (sau khi lật / đổi biên dạng / đổi bước vẽ từ dòng lệnh).</summary>
        public void RefreshDraw(CeilingMolding molding, string hint)
        {
            if (_mode == Mode.Draw && _window != null)
            {
                SetDrawHeader(_window, molding, hint);
                LoadView(false, molding);
                _viewModel.SetRoomChoice(DrawInRoom);
            }
        }

        public void ShowEdit(Document doc, long handle, CeilingMolding molding) => ShowEdit(doc, new[] { (handle, molding) });

        /// <summary>Bảng sửa cho một hoặc nhiều chỉ đang chọn: ô hiện số của chỉ đầu, đổi ô = áp cho mọi chỉ (một bước UNDO).</summary>
        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, CeilingMolding Molding)> items)
        {
            if (items is null || items.Count == 0)
            {
                return;
            }

            long handle = items[0].Handle;
            CeilingMolding molding = items[0].Molding;
            List<long> handles = items.Select(i => i.Handle).Distinct().ToList();
            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible && _handles.SequenceEqual(handles);
            InteriorRuntime.Panel?.Hide();
            InteriorRuntime.FurniturePanel?.Hide();
            (_tool.IsFloor ? InteriorRuntime.MoldingPanel : InteriorRuntime.SkirtingPanel)?.Hide();
            _mode = Mode.Edit;
            Owner = doc;
            Handle = handle;
            _handles = handles;
            QuickPanelWindow window = Window();
            window.PositionKey = "interior.molding";
            if (handles.Count > 1)
            {
                string codes = string.Join(", ", items.Select(i => i.Molding.Profile.Code).Distinct(StringComparer.OrdinalIgnoreCase).Take(3));
                window.SetHeader(_tool.Title + " · " + handles.Count + (_tool.IsFloor ? " len" : " chỉ"), codes, Icon);
            }
            else
            {
                (string title, string sub) = Header(molding);
                string room = molding.InRoom ? doc.ReadOnly(tr => MoldingRoomBinder.RoomLabel(tr, doc.Database, molding)) : MoldingRooms.Caption(molding);
                window.SetHeader(title, room.Length > 0 ? room + " · " + sub : sub, Icon); // phòng trước: dòng phụ hẹp, cuối dòng bị cắt
            }

            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            LoadView(true, molding);
            if (!wasEditing)
            {
                Show(window);
            }
        }

        /// <summary>
        /// Sau lệnh "＋ Từ bản vẽ" (người dùng chốt 21/12): biên dạng mới TỰ LƯU vào "Của tôi" với mã kế tiếp rồi DÙNG NGAY — chỉ đang sửa đổi sang nó, hoặc vẽ tiếp bằng nó; đặt tên ở
        /// ô Tên của khối Thư viện.
        /// </summary>
        public void SavedNew(MoldingProfile profile, MoldingPickRequest request)
        {
            profile.Set = string.Empty;
            if (MoldingLibraryStore.Write(_tool.Folder, profile) is null)
            {
                Toasts.Warning("Không lưu được biên dạng", _tool.Group);
                return;
            }

            _tool.State.Code = profile.Code;
            Touch(profile.Code);
            ReloadLibrary();
            Toasts.Success($"Đã lưu {profile.Code} vào Của tôi · đặt tên ở ô Tên", _tool.Group);
            if (request.ReturnHandle != 0 && request.ReturnDoc != null)
            {
                Owner = request.ReturnDoc;
                Handle = request.ReturnHandle;
                _handles = new List<long> { request.ReturnHandle };
                _mode = Mode.Edit;
                Pending = new MoldingPatch { Profile = profile };
                _commands.Send(_tool.EditCommand);
            }
            else
            {
                _commands.Send(_tool.DrawCommand); // vẽ tiếp bằng biên dạng mới
            }
        }

        public void ReloadLibrary()
        {
            _library = ReadLibrary();
            _sets = ReadSets();
        }

        public void Hide()
        {
            _mode = Mode.None;
            _drawChanged = null;
            Handle = 0;
            _handles.Clear();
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

        private List<MoldingProfile> ReadLibrary()
        {
            try
            {
                return MoldingLibraryStore.All(_tool.Folder, _tool.Place);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                InteriorRuntime.Logger?.Error($"Không đọc được thư viện {_tool.Noun} — chỉ dùng mẫu của tool.", ex);
                return MoldingLibraryRules.Merge(null, _tool.Place);
            }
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
                // Không lấy được cửa sổ chính: bảng vẫn hiện.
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
            window.SetBody(new MoldingQuickPanel(_viewModel));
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
                        // Không bỏ chọn được: người dùng nhấn Esc trên bản vẽ.
                    }
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnChanged(object? sender, MoldingPatch patch)
        {
            if (patch.Profile != null)
            {
                Touch(patch.Profile.Code);
            }

            if (_mode == Mode.Draw)
            {
                if (!patch.Unbind && !patch.Flip && !patch.Delete && sender is MoldingQuickViewModel vm)
                {
                    DrawInRoom = vm.IsRoom;
                }

                _drawChanged?.Invoke(patch);
                QuickPanelWindow.FocusDrawing();
                return;
            }

            if (_mode == Mode.Edit)
            {
                Pending = patch;
                _commands.Send(_tool.EditCommand);
                QuickPanelWindow.FocusDrawing();
            }
        }

        private void OnLibrary(object? sender, MoldingLibraryRequest request)
        {
            try
            {
                Process(request);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                InteriorRuntime.Logger?.Error($"Lỗi thư viện {_tool.Noun}.", ex);
                Toasts.Error($"Không ghi được thư viện {_tool.Noun} — " + ex.Message, _tool.Group);
            }
        }

        private void Process(MoldingLibraryRequest request)
        {
            string folder = _tool.Folder;
            switch (request.Action)
            {
                case MoldingLibraryAction.Bind:
                    if (_mode == Mode.Edit)
                    {
                        _commands.Send(_tool.BindCommand);
                    }
                    else
                    {
                        DrawInRoom = _viewModel.IsRoom;
                    }

                    return;

                case MoldingLibraryAction.Pick:
                case MoldingLibraryAction.Repick:
                    PendingPick = new MoldingPickRequest
                    {
                        Code = request.Action == MoldingLibraryAction.Repick ? request.Code : string.Empty,
                        ReturnHandle = _mode == Mode.Edit ? Handle : 0,
                        ReturnDoc = _mode == Mode.Edit ? Owner : null,
                    };
                    _commands.Send(_tool.PickCommand);
                    return;

                case MoldingLibraryAction.Insert:
                    PendingInsert = request.Code;
                    _commands.Send(_tool.InsertCommand);
                    return;

                case MoldingLibraryAction.OpenFolder:
                    Directory.CreateDirectory(folder);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true });
                    return;

                case MoldingLibraryAction.Favorite:
                    _tool.State.Favorites = MoldingLibraryRules.ToggleFavorite(_tool.State.Favorites, request.Code);
                    break;

                case MoldingLibraryAction.NewSet:
                    if (MoldingLibraryStore.CreateSet(folder, request.Code) is string set)
                    {
                        ReloadLibrary();
                        Reload();
                        _viewModel.ShowSet(set);
                        Toasts.Success($"Đã tạo bộ {set}", _tool.Group);
                    }

                    return;

                case MoldingLibraryAction.Duplicate:
                    if ((Find(request.Code) ?? request.Profile) is MoldingProfile source)
                    {
                        MoldingProfile copy = source.Clone();
                        copy.Code = MoldingLibraryRules.NextCode(Library.Select(p => p.Code), _tool.Place);
                        copy.Name = (string.IsNullOrWhiteSpace(source.Name) ? source.Code : source.Name) + " (bản sao)";
                        copy.Set = string.Empty;
                        MoldingLibraryStore.Write(folder, copy);
                        ReloadLibrary();
                        Toasts.Success($"Đã nhân bản {request.Code} → {copy.Code} trong Của tôi", _tool.Group);
                        UseProfile(copy); // dùng ngay bản sao (sửa được)
                        return;
                    }

                    break;

                case MoldingLibraryAction.Delete:
                    if (MoldingLibraryStore.Delete(folder, request.Code))
                    {
                        _tool.State.Recent = string.Join(";", RecentCodes().Where(c => !string.Equals(c, request.Code, StringComparison.OrdinalIgnoreCase)));
                        _tool.State.Favorites = _tool.State.Favorites.Where(c => !string.Equals(c, request.Code, StringComparison.OrdinalIgnoreCase)).ToList();
                        Toasts.Success($"Đã xóa {request.Code} khỏi thư viện ({_tool.Noun} đã vẽ giữ nguyên)", _tool.Group);
                    }

                    break;

                case MoldingLibraryAction.SaveInfo:
                    if (request.Profile is MoldingProfile edited && MoldingLibraryStore.Write(folder, edited) != null)
                    {
                        Toasts.Success($"Đã lưu {edited.Code}", _tool.Group);
                    }

                    break;
            }

            ReloadLibrary();
            Reload();
        }

        /// <summary>Nạp lại bảng (thư viện / ★ vừa đổi), giữ chỉ đang vẽ / sửa.</summary>
        private void Reload()
        {
            if (_mode == Mode.Draw || _mode == Mode.Edit)
            {
                LoadView(_mode == Mode.Edit, _viewModel.Committed);
            }
        }

        /// <summary>Dùng biên dạng như bấm ô: vẽ → chỉ đang rê đổi theo; sửa → lệnh sửa (một bước UNDO).</summary>
        private void UseProfile(MoldingProfile profile)
        {
            CeilingMolding next = _viewModel.Committed.Clone();
            var patch = new MoldingPatch { Profile = profile };
            patch.ApplyTo(next);
            LoadView(_mode == Mode.Edit, next);
            OnChanged(_viewModel, patch);
        }

        private void LoadView(bool isEdit, CeilingMolding molding) =>
            _viewModel.Load(isEdit, molding, Library, RecentCodes(), _tool.State.Favorites, Sets);

        /// <summary>"Chỉ trần CT1 · Cổ điển" / "PU · 80×60 · Mẫu tool" (demo người dùng duyệt 21/12).</summary>
        private (string Title, string Sub) Header(CeilingMolding molding)
        {
            MoldingProfile? inLibrary = Find(molding.Profile.Code);
            string name = inLibrary?.Name ?? molding.Profile.Name;
            string title = _tool.Title + " " + molding.Profile.Code + (string.IsNullOrWhiteSpace(name) ? string.Empty : " · " + name);
            string material = inLibrary?.Material ?? molding.Profile.Material;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(material))
            {
                parts.Add(material);
            }

            parts.Add($"{molding.Height:0}×{molding.Width:0}");
            parts.Add(inLibrary != null ? MoldingLibraryRules.SetLabel(inLibrary.Set) : "trong bản vẽ");
            return (title, string.Join(" · ", parts));
        }

        /// <summary>Đầu bảng lúc vẽ + dòng phím theo bước vẽ (mặt bằng / góc trần mặt cắt / chỉ nhiều điểm).</summary>
        private void SetDrawHeader(QuickPanelWindow window, CeilingMolding molding, string hint)
        {
            (string title, string sub) = Header(molding);
            window.SetHeader(title, sub, Icon);
            string flip = TPArch.Cad.AutoCAD.Shortcuts.ToolShortcuts.KeyName(TPArch.Core.Shortcuts.ToolActions.Flip); // phím theo bảng Phím tắt (21/12)
            hint ??= string.Empty;
            if (hint.Contains("góc gấp"))
            {
                window.SetHints(new[] { (flip, "Lật góc"), ("C", "Đầu"), ("U", "Lùi"), ("Enter", "Xong") });
            }
            else if (hint.Contains("mặt cắt") || hint.Contains("mặt đứng"))
            {
                window.SetHints(new[] { (flip, "Lật"), ("U", "Lùi"), ("Enter", "Xong") });
            }
            else if (hint.Contains("chọn nét") || hint.Contains("trong phòng"))
            {
                window.SetHints(new[] { ("M", "Mặt bằng"), ("C", "Mặt cắt"), ("Enter", "Xong") });
            }
            else
            {
                window.SetHints(new[] { (flip, "Lật"), ("C", "Mặt cắt"), ("Enter", "Xong") });
            }
        }

        private List<string> ReadSets()
        {
            try
            {
                return MoldingLibraryStore.Sets(_tool.Folder);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new List<string>();
            }
        }

        private MoldingProfile? Find(string code) => MoldingDrawState.Find(Library, code);

        private sealed class Closer : IDisposable
        {
            private readonly MoldingPanelHost _host;
            private readonly Mode _mode;

            public Closer(MoldingPanelHost host, Mode mode)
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
