using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel Ký hiệu cửa (V8b, spec <c>docs/specs/project/annotate-free.md</c> mục 2b; AGENTS mục 32): bấm chọn ký hiệu cửa khi không có lệnh → panel (bộ theo dõi
    /// <see cref="DimRegionWatcher"/> gọi <see cref="Evaluate"/> lúc lựa chọn đổi). Đổi ô = lệnh <c>TPA_DOOR_TAG_EDIT</c> (một bước UNDO).
    /// </summary>
    internal sealed class DoorTagPanelHost : ISelectionPanel, IDisposable
    {
        private const string TagIcon = "M10,3.5 A6.5,6.5 0 1 1 9.99,3.5 Z M4.2,8.5 H15.8 M4.2,11.5 H15.8";

        private readonly ICommandSender _commands;
        private readonly DoorTagQuickViewModel _viewModel = new DoorTagQuickViewModel();
        private readonly List<DoorTagPatch> _pending = new List<DoorTagPatch>();
        private readonly SpreadControl<DoorTagPatch> _spread;
        private QuickPanelWindow? _window;
        private bool _sent;

        public DoorTagPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _spread = new SpreadControl<DoorTagPatch>(_viewModel.Spread, patches =>
            {
                foreach (DoorTagPatch patch in patches)
                {
                    patch.Spread = true;
                    OnChanged(this, patch);
                }
            });
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        public string EditCommand => ProjectCommandNames.DoorTagEdit;

        public bool OpensAfter(string command) => false;

        public List<long> Handles { get; private set; } = new List<long>();

        /// <summary>Nút "Áp cho N ký hiệu cửa khác" (lệnh sửa ghi thay đổi + đặt chữ).</summary>
        public SpreadControl<DoorTagPatch> Spread => _spread;

        /// <summary>Khóa các ký hiệu đang chọn.</summary>
        public string Key => string.Join(",", Handles);

        public List<DoorTagPatch> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        /// <summary>Lựa chọn chỉ gồm ký hiệu cửa → panel; khác → ẩn. CHỈ ĐỌC (OpenCloseTransaction — mục 20).</summary>
        public void Evaluate(Document doc)
        {
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null && selection.Value.Count <= 500
                ? selection.Value.GetObjectIds()
                : Array.Empty<ObjectId>();
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            DoorTagInfo? info = ids.Length == 0 || !ids.All(id => id.ObjectClass.IsDerivedFrom(referenceClass)) ? null : doc.ReadOnly(tr => Read(tr, doc.Database, ids));
            if (info != null)
            {
                ShowEdit(doc, info);
            }
            else if (IsEditing && ReferenceEquals(Owner, doc))
            {
                Hide();
            }
        }

        /// <summary>Thông tin panel của các ký hiệu <paramref name="ids"/>; có thứ khác ký hiệu cửa → null.</summary>
        public static DoorTagInfo? Read(Transaction tr, Database db, IEnumerable<ObjectId> ids)
        {
            var info = new DoorTagInfo();
            DoorTagLink? first = null;
            BlockReference? firstReference = null;
            foreach (ObjectId id in ids)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || !DoorTagService.IsTag(reference)
                    || !(DoorTagService.Link(tr, reference) is DoorTagLink link))
                {
                    return null;
                }

                info.Handles.Add(reference.Handle.Value);
                if (first is null)
                {
                    first = link;
                    firstReference = reference;
                }
            }

            if (first is null || firstReference is null)
            {
                return null;
            }

            info.Look = DoorTagRules.Effective(first, DoorTagService.ReadLook(tr, db));
            info.Scale = Math.Abs(firstReference.ScaleFactors.X) > 1e-9 ? Math.Abs(firstReference.ScaleFactors.X) : DoorTagRules.ScaleOf(info.Look);
            info.Code = TPArch.Cad.AutoCAD.Interop.ToolBlocks.LiveAttributes(tr, firstReference).FirstOrDefault(a => a.Tag == DoorTagRules.TagCode)?.TextString ?? string.Empty;
            return info;
        }

        public void ShowEdit(Document doc, DoorTagInfo info)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            if (!info.Handles.SequenceEqual(Handles))
            {
                _pending.Clear();
            }

            _sent = false;
            IsEditing = true;
            Owner = doc;
            Handles = info.Handles.ToList();
            _spread.Follow(doc, Key);
            QuickPanelWindow window = Window();
            window.PositionKey = "door.tag";
            string subtitle = info.Handles.Count > 1 ? $"{info.Handles.Count} ký hiệu" : info.Code;
            window.SetHeader("Ký hiệu cửa", subtitle, TagIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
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
            Handles = new List<long>();
            _sent = false;
            _pending.Clear();
            _spread.Clear();
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            _spread.Dispose();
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
            window.SetBody(new DoorTagQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, DoorTagPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            patch.Handles = Handles.ToList();
            _pending.Add(patch);
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.DoorTagEdit);
            }

            QuickPanelWindow.FocusDrawing();
        }
    }
}
