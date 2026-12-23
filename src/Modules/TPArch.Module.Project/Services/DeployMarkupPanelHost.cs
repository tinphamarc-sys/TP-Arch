using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Project;
using TPArch.Core.Shortcuts;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel ký hiệu mặt bằng gốc (workflow v2 V4): bấm chọn nét đứt / ký hiệu hướng nhìn / ký hiệu trích đoạn của bộ triển khai khi không có lệnh → bảng tương ứng.
    /// Đổi ô = lệnh <c>TPA_ROOM_DEPLOY_MARKUP</c> (một bước UNDO). Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class DeployMarkupPanelHost : IDisposable
    {
        private const string MarkupIcon = "M10,2 L18,10 L10,18 L2,10 Z M10,6 A4,4 0 1 1 9.99,6";

        private readonly ICommandSender _commands;
        private readonly DeployMarkupQuickViewModel _viewModel = new DeployMarkupQuickViewModel();
        private readonly SpreadControl<DeployMarkupPatch> _spread;
        private QuickPanelWindow? _window;

        /// <summary>Phím "Đến / về bản vẽ" (mặc định Tab) — chỉ gắn khi panel trích đoạn đang mở.</summary>
        private readonly CalloutTabHook _tabHook;

        /// <summary>Đang ở khung bản vẽ (lần bấm sau = về ký hiệu + nét đứt).</summary>
        private bool _atSheet;

        /// <summary>Đã gửi lệnh đến / về bản vẽ, chưa chạy xong — Tab / nút bấm thêm bị bỏ qua (giữ chiều đúng với khung nhìn).</summary>
        private bool _gotoPending;

        public DeployMarkupPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _tabHook = new CalloutTabHook(ToggleSheet, CanHandleKey);
            _viewModel.Changed += OnChanged;
            _spread = new SpreadControl<DeployMarkupPatch>(_viewModel.Spread, patches =>
            {
                DeployMarkupPatch patch = DeployMarkupPatch.Merge(patches);
                patch.Spread = true;
                OnChanged(this, patch);
            });
            _viewModel.GotoSheetRequested += OnGotoSheet;
            _viewModel.SettingsRequested += (sender, args) =>
            {
                if (IsEditing && Anchors.Count > 0)
                {
                    SettingsTarget = Anchors[0];
                    _commands.Send(ProjectCommandNames.RoomDeploySettings);
                }
            };
            _viewModel.AddOpeningRequested += (sender, args) =>
            {
                if (IsEditing)
                {
                    _commands.Send(ProjectCommandNames.PartnerOpeningAdd);
                }
            };
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Khung bộ cho lệnh TPA_ROOM_DEPLOY_SETTINGS vừa gửi từ nút "Thiết lập bộ" (lệnh lấy một lần — <see cref="TakeSettingsTarget"/>).</summary>
        private long SettingsTarget { get; set; }

        /// <summary>Lấy (và xóa) khung bộ cần mở thiết lập; 0 = lệnh gõ tay.</summary>
        public long TakeSettingsTarget()
        {
            long target = SettingsTarget;
            SettingsTarget = 0;
            return target;
        }

        /// <summary>Handle neo các bộ triển khai đang chọn.</summary>
        public IReadOnlyList<long> Anchors { get; private set; } = Array.Empty<long>();

        /// <summary>Panel mở từ ký hiệu hướng nhìn trên mặt bằng trích đoạn (Tab dùng chính ký hiệu đó).</summary>
        public bool InDrawing { get; private set; }

        /// <summary>Loại ký hiệu đang sửa (<see cref="DeployMarkupRules.BoxId"/>…).</summary>
        public string Kind { get; private set; } = string.Empty;

        /// <summary>Nút "Áp cho N … khác" (lệnh sửa ghi thay đổi + đặt chữ).</summary>
        public SpreadControl<DeployMarkupPatch> Spread => _spread;

        /// <summary>Khóa ký hiệu đang sửa (không theo handle của nét — vẽ lại đổi handle).</summary>
        public string MarkKey => Kind + "/" + (InDrawing ? "plan" : "base") + "/" + string.Join(",", Anchors);

        /// <summary>Thay đổi chờ lệnh TPA_ROOM_DEPLOY_MARKUP lấy ra — HÀNG ĐỢI: gõ số rồi bấm ô khác ngay không mất số vừa gõ.</summary>
        private readonly List<DeployMarkupPatch> _pending = new List<DeployMarkupPatch>();

        /// <summary>Đã gửi lệnh, chưa chạy (thay đổi sau chỉ xếp hàng).</summary>
        private bool _sent;

        /// <summary>Lấy hết thay đổi đang chờ (lệnh gọi).</summary>
        public List<DeployMarkupPatch> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        /// <summary>Lệnh TPA_DEPLOY_SHEET_GOTO hỏi chiều lúc chạy: true = về ký hiệu trích đoạn + nét đứt (đang ở bản vẽ), false = đến khung bản vẽ.</summary>
        public bool TakeGotoBack(Document doc) => _atSheet && IsEditing && ReferenceEquals(Owner, doc);

        /// <summary>
        /// Lệnh báo xong (luôn gọi, kể cả hủy / lỗi): <paramref name="atSheet"/> = khung nhìn giờ ở bản vẽ (true) / ở ký hiệu (false) / không đổi (null). Chiều lần bấm sau +
        /// dòng nhắc đổi theo — chỉ khi zoom thật.
        /// </summary>
        public void GotoDone(Document doc, bool? atSheet)
        {
            _gotoPending = false;
            if (atSheet is bool value && IsEditing && ReferenceEquals(Owner, doc))
            {
                _atSheet = value;
                if (_window != null)
                {
                    UpdateGotoHints(_window);
                }
            }
        }

        /// <summary>Tab đến vùng vẽ của đúng bản vẽ có panel đang hiện (không phải Properties / palette / bản vẽ khác).</summary>
        private bool CanHandleKey(IntPtr hwnd)
        {
            Document? active = AcApp.DocumentManager.MdiActiveDocument;
            if (!IsEditing || _window?.IsVisible != true || active is null || !ReferenceEquals(active, Owner))
            {
                return false;
            }

            IntPtr view = active.Window.Handle;
            return hwnd == view || IsChild(view, hwnd);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsChild(IntPtr parent, IntPtr window);

        public void ShowEdit(Document doc, DeployMarkupInfo info, IReadOnlyList<long> anchors)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            if (!wasEditing || !ReferenceEquals(Owner, doc) || info.Kind != Kind || !anchors.SequenceEqual(Anchors) || info.InDrawing != InDrawing)
            {
                _atSheet = false; // ký hiệu khác → lần bấm đầu là đến bản vẽ
                _gotoPending = false;
            }

            IsEditing = true;
            Owner = doc;
            Anchors = anchors;
            InDrawing = info.InDrawing;
            Kind = info.Kind;
            _spread.Follow(doc, MarkKey);
            QuickPanelWindow window = Window();
            window.PositionKey = "deploy.markup";
            window.SetHeader(KindTitle(info.Kind), info.Title, MarkupIcon);
            UpdateGotoHints(window);
            if (info.Kind == DeployMarkupRules.CalloutId || info.Kind == DeployMarkupRules.ElevId)
            {
                _tabHook.Attach();
            }
            else
            {
                _tabHook.Detach();
            }

            WatchCursor(info.Kind == DeployMarkupRules.ElevId ? doc : null); // hướng nhìn: Tab = mặt cắt của ô dưới con trỏ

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
            Owner = null;
            Anchors = Array.Empty<long>();
            _sent = false;
            _atSheet = false;
            _gotoPending = false;
            _tabHook.Detach();
            WatchCursor(null);
            _spread.Clear();
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            _tabHook.Dispose();
            _spread.Dispose();
            WatchCursor(null);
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

        private static string KindTitle(string kind) => kind == DeployMarkupRules.ElevId ? "Ký hiệu hướng nhìn"
            : kind == DeployMarkupRules.CalloutId ? "Ký hiệu trích đoạn" : "Nét đứt bao phòng";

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
            window.SetBody(new DeployMarkupQuickPanel(_viewModel));
            window.SetHeaderActions(new DeployMarkupHeaderActions(_viewModel)); // ⚙ phần "Nét" (V4b) — chỉ hiện khi đang sửa nét đứt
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

        private void OnGotoSheet(object? sender, EventArgs e) => ToggleSheet();

        /// <summary>
        /// Nút "Đến bản vẽ" / phím Tab (người dùng chốt 10/11): trích đoạn — lần đầu zoom tới khung bản vẽ; hướng nhìn — zoom tới mặt cắt của ô dưới con trỏ (A / B / C / D); lần sau
        /// về ký hiệu + nét đứt, cứ thế đổi qua lại. Lệnh riêng chỉ đổi khung nhìn; ký hiệu vẫn đang chọn (lệnh lấy vùng chọn, mất thì lấy neo của panel).
        /// </summary>
        private void ToggleSheet()
        {
            if (!IsEditing || (Kind != DeployMarkupRules.CalloutId && Kind != DeployMarkupRules.ElevId) || _gotoPending || _window?.IsVisible != true)
            {
                return;
            }

            _gotoPending = true; // chiều do lệnh quyết lúc chạy (TakeGotoBack), đổi sau khi zoom xong (GotoDone)
            _gotoCursor = _cursor;
            _commands.Send(ProjectCommandNames.DeploySheetGoto);
            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Chú thích nút + dòng nhắc theo chiều bấm tiếp theo ("Tab Đến bản vẽ" / "Tab Về trích đoạn" / "Tab Mặt cắt dưới con trỏ").</summary>
        private void UpdateGotoHints(QuickPanelWindow window)
        {
            string key = ToolShortcuts.KeyName(ToolActions.SheetToggle);
            string next = _atSheet ? (Kind == DeployMarkupRules.ElevId ? "Về ký hiệu" : "Về trích đoạn") : "Đến bản vẽ";
            _viewModel.GotoTip = key.Length > 0 ? next + " · " + key : next;
            window.SetHints(Kind == DeployMarkupRules.BoxId
                ? new[] { ("Esc", "Bỏ chọn"), (string.Empty, "Ẩn / hiện ở ký hiệu trích đoạn") }
                : Kind == DeployMarkupRules.CalloutId
                    ? new[] { ("Esc", "Bỏ chọn"), (key, next), (string.Empty, "Bấm đúp sửa chữ") }
                    : new[] { ("Esc", "Bỏ chọn"), (key, _atSheet ? "Về ký hiệu" : "Mặt cắt ở ô dưới chuột") });
        }

        // ---------- Con trỏ (hướng nhìn: Tab = mặt cắt của ô dưới con trỏ) ----------

        private Editor? _watched;

        /// <summary>Điểm con trỏ gần nhất trên bản vẽ (WCS).</summary>
        private Vector2? _cursor;

        /// <summary>Điểm con trỏ lúc bấm Tab (lệnh lấy ra).</summary>
        private Vector2? _gotoCursor;

        /// <summary>Điểm con trỏ lúc bấm Tab — lệnh đến mặt cắt dùng để chọn ô.</summary>
        public Vector2? GotoCursor(Document doc) => IsEditing && ReferenceEquals(Owner, doc) ? _gotoCursor : null;

        /// <summary>Theo dõi con trỏ (PointMonitor — chỉ đọc điểm) trên bản vẽ <paramref name="doc"/>; null = thôi theo dõi.</summary>
        private void WatchCursor(Document? doc)
        {
            Editor? editor = doc?.Editor;
            if (ReferenceEquals(editor, _watched))
            {
                return;
            }

            if (_watched != null)
            {
                try
                {
                    _watched.PointMonitor -= OnPointMonitor;
                }
                catch (System.Exception)
                {
                    // Bản vẽ đã đóng.
                }
            }

            _watched = editor;
            _cursor = null;
            if (editor != null)
            {
                editor.PointMonitor += OnPointMonitor;
            }
        }

        private void OnPointMonitor(object sender, PointMonitorEventArgs e)
        {
            Autodesk.AutoCAD.Geometry.Point3d p = e.Context.RawPoint;
            _cursor = new Vector2(p.X, p.Y);
        }

        private void OnChanged(object? sender, DeployMarkupPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            patch.Anchors = Anchors.ToList(); // bộ đang chọn lúc đổi ô (vùng chọn có thể đổi trước khi lệnh chạy)
            _pending.Add(patch);
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.RoomDeployMarkup);
            }

            if (!patch.Typed)
            {
                QuickPanelWindow.FocusDrawing(); // ô số rời sang ô khác: không kéo focus về bản vẽ
            }
        }
    }
}
