using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>Đường cắt, hình đang chọn đọc ra cho bảng nhỏ "Khung nhìn".</summary>
    internal sealed class ViewPanelState
    {
        public ViewPanelState(IEnumerable<long> handles, ViewPanelInfo info, long other, bool onFrame)
        {
            Handles = handles.ToList();
            Info = info;
            Other = other;
            OnFrame = onFrame;
        }

        public List<long> Handles { get; }

        public ViewPanelInfo Info { get; }

        /// <summary>Handle nửa kia của cặp đang chọn: nút "Đến hình", "Đến đường cắt"; 0 = không có, hoặc chọn nhiều cặp.</summary>
        public long Other { get; }

        /// <summary>Đang chọn hình, không phải ký hiệu trên mặt bằng.</summary>
        public bool OnFrame { get; }
    }

    /// <summary>
    /// Bảng nhỏ "Khung nhìn" (spec docs/specs/project/view-panel.md, AGENTS mục 32): bấm đường cắt, mặt cắt, mặt đứng, vùng trích, trích đoạn khi không có lệnh → hiện
    /// (<see cref="DimRegionWatcher"/> gọi <see cref="Evaluate"/>). Mỗi ô đổi = lệnh <c>TPA_VIEW_EDIT</c>, một bước Ctrl+Z; bấm liền tay thì dồn vào một lệnh.
    /// </summary>
    internal sealed class ViewPanelHost : ISelectionPanel, IDisposable
    {
        private const string SectionIcon = "M2.5,16.5 H17.5 M2.5,3.5 H17.5 M2.5,6.5 H17.5 M7.5,6.5 V16.5 M12.5,6.5 V16.5 M7.5,11.5 L12.5,6.5 M7.5,16.5 L12.5,11.5";
        private const string ElevationIcon = "M2.5,16.5 H17.5 M4,16.5 V8 L10,3.5 L16,8 V16.5 M6.5,9.5 H9 V12 H6.5 Z M11.5,16.5 V9.5 H14 V16.5";
        private const string DetailIcon = "M13,8.5 A4.5,4.5 0 1 1 4,8.5 A4.5,4.5 0 1 1 13,8.5 Z M11.7,11.7 L16.5,16.5 M12.5,16.5 H16.5 V12.5";

        private static readonly string[] DrawCommands = { ProjectCommandNames.SectionView, ProjectCommandNames.ElevationView, ProjectCommandNames.Callout };

        private readonly ICommandSender _commands;
        private readonly ViewQuickViewModel _viewModel = new ViewQuickViewModel();
        private readonly List<(ViewFramePatch Patch, bool Spread)> _pending = new List<(ViewFramePatch Patch, bool Spread)>();
        private QuickPanelWindow? _window;
        private ViewQuickPanel? _view;
        private bool _sent, _delete;

        public ViewPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += (sender, patch) => Send(patch, spread: false);
            _viewModel.DeleteRequested += (sender, args) =>
            {
                _delete = true;
                Send(null, spread: false);
            };
            _viewModel.GotoRequested += (sender, args) => _commands.Send(ProjectCommandNames.ViewGoto);
            _viewModel.DrawRequested += (sender, args) =>
            {
                _window?.Hide(); // không che chỗ người dùng sắp bấm; lệnh xong thì hiện lại theo hình mới
                _commands.Send(ProjectCommandNames.ViewDraw);
                QuickPanelWindow.FocusDrawing();
            };
            Spread = new SpreadControl<ViewFramePatch>(_viewModel.Spread, patches =>
            {
                if (ViewFramePatch.Shared(patches) is ViewFramePatch shared)
                {
                    Send(shared, spread: true);
                }
            });
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        public string EditCommand => ProjectCommandNames.ViewEdit;

        public bool OpensAfter(string command) => DrawCommands.Contains(command, StringComparer.OrdinalIgnoreCase);

        public List<long> Handles { get; private set; } = new List<long>();

        /// <summary>Nút "Áp cho N mặt cắt khác".</summary>
        public SpreadControl<ViewFramePatch> Spread { get; }

        /// <summary>Khóa các đối tượng đang chọn.</summary>
        public string Key => string.Join(",", Handles);

        /// <summary>Lệnh sửa lấy việc đang chờ của bản vẽ này.</summary>
        public List<(ViewFramePatch Patch, bool Spread)> TakePending(Document doc, out bool delete)
        {
            List<(ViewFramePatch Patch, bool Spread)> patches = ReferenceEquals(Owner, doc) ? _pending.ToList() : new List<(ViewFramePatch Patch, bool Spread)>();
            delete = _delete && ReferenceEquals(Owner, doc);
            Forget();
            return patches;
        }

        /// <summary>Lựa chọn chỉ gồm đường cắt, hình cùng họ → bảng; khác → ẩn. Chỉ đọc (AGENTS mục 20).</summary>
        public void Evaluate(Document doc)
        {
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null && selection.Value.Count <= 500 ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
            ViewPanelState? state = ids.Length == 0 ? null : doc.ReadOnly(tr => Read(tr, doc.Database, ids));
            if (state != null)
            {
                Show(doc, state);
            }
            else if (IsEditing && ReferenceEquals(Owner, doc))
            {
                Hide();
            }
        }

        /// <summary>Đọc các cặp ứng với <paramref name="ids"/>; có thứ khác đường cắt, mặt cắt, trích đoạn, hoặc lẫn hai họ → null.</summary>
        public static ViewPanelState? Read(Transaction tr, Database db, IReadOnlyCollection<ObjectId> ids)
        {
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            if (!(ProjectRuntime.Service is ProjectService service)
                || ids.Any(id => id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass) || ViewFrameSync.KindOf(tr, tr.GetObject(id, OpenMode.ForRead)) is null))
            {
                return null;
            }

            ProjectModel project = service.GetCurrent();
            var renderer = new ViewRenderer(tr, db, ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings(), project);
            var set = new ViewFrameSet(tr, db, renderer, ViewReader.FrameIds(tr, db, renderer.CutBlockMap).Concat(ids), new List<string>()); // tìm theo tên khối, không quét cả bản vẽ
            List<long> handles = ids.Select(id => id.Handle.Value).ToList();
            List<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> pairs = set.Pairs(handles);
            bool plans = pairs.Count == 1 && pairs[0].Frame?.Section != null;
            if (!(ViewPanelInfo.Of(pairs.Select(p => Pick(tr, renderer, p.Symbol, p.Frame)).ToList(), renderer.DefaultScale, plans ? PlanScanStore.Names(tr, db, project) : null) is ViewPanelInfo info))
            {
                return null;
            }

            bool onFrame = pairs.Any(p => p.Frame != null && handles.Contains(p.Frame.Handle));
            ViewFrameItem? other = pairs.Count > 1 ? null : onFrame ? pairs[0].Symbol : pairs[0].Frame;
            return new ViewPanelState(handles, info, other?.Handle ?? 0, onFrame);
        }

        private static ViewPick Pick(Transaction tr, ViewRenderer renderer, ViewFrameItem? symbol, ViewFrameItem? frame)
        {
            if (symbol?.Cut is SectionCut cut)
            {
                renderer.ReadCustomCut(symbol.Reference, cut); // khối động của công ty: dài, hướng nhìn theo tham số đang kéo
            }

            var pick = new ViewPick { Cut = symbol?.Cut, Callout = symbol?.Callout, Section = frame?.Section, Detail = frame?.Detail };
            if (symbol != null)
            {
                pick.At = symbol.After;
            }

            if (frame?.Section is SectionView view && view.Title.Length == 0 && !view.Texts.ContainsKey(SymbolAttributeTags.Title))
            {
                pick.Automatic = ToolBlocks.LiveAttributes(tr, frame.Reference).FirstOrDefault(a => a.Tag == SymbolAttributeTags.Title)?.TextString ?? string.Empty; // tên theo trục đang ghi dưới hình: khỏi dò lại lưới
            }

            return pick;
        }

        public void Show(Document doc, ViewPanelState state)
        {
            bool shown = IsEditing && _window?.IsVisible == true;
            if (!state.Handles.SequenceEqual(Handles) || !ReferenceEquals(Owner, doc))
            {
                Forget();
            }

            IsEditing = true;
            Owner = doc;
            Handles = state.Handles;
            Spread.Follow(doc, Key);
            ViewPanelInfo info = state.Info;
            _viewModel.Load(info, state.Other != 0, state.OnFrame);
            QuickPanelWindow window = Window();
            window.SetHeader(info.Heading, info.Scale is double scale ? DoorTagRules.ScaleText(scale) : info.HasFrame ? "nhiều tỷ lệ" : "chưa có hình",
                info.IsDetail ? DetailIcon : info.IsElevation ? ElevationIcon : SectionIcon);
            if (shown)
            {
                return;
            }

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

        public void Hide()
        {
            if (!IsEditing)
            {
                return;
            }

            IsEditing = false;
            Owner = null;
            Handles = new List<long>();
            Forget();
            Spread.Clear();
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            Spread.Dispose();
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

        private void Forget()
        {
            _pending.Clear();
            _delete = _sent = false;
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

            _view = new ViewQuickPanel(_viewModel);
            var window = new QuickPanelWindow { PanelWidth = 290, PositionKey = "view" };
            window.SetBody(_view);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            window.EscapePressed = () => _view.CancelTyping(); // đang gõ dở: Esc trả chữ cũ, bảng ở lại
            window.CloseRequested += (sender, args) =>
            {
                try
                {
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<ObjectId>());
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

        private void Send(ViewFramePatch? patch, bool spread)
        {
            if (!IsEditing)
            {
                return;
            }

            if (patch != null)
            {
                _pending.Add((patch, spread));
            }

            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.ViewEdit);
            }

            if (!_viewModel.IsTyping || !(Keyboard.FocusedElement is TextBoxBase))
            {
                QuickPanelWindow.FocusDrawing(); // vừa Tab sang ô kế thì để người dùng gõ tiếp
            }
        }
    }
}
