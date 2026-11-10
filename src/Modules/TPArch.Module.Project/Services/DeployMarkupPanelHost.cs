using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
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
        private QuickPanelWindow? _window;

        public DeployMarkupPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _viewModel.GotoSheetRequested += OnGotoSheet;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Handle neo các bộ triển khai đang chọn.</summary>
        public IReadOnlyList<long> Anchors { get; private set; } = Array.Empty<long>();

        /// <summary>Loại ký hiệu đang sửa (<see cref="DeployMarkupRules.BoxId"/>…).</summary>
        public string Kind { get; private set; } = string.Empty;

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

        public void ShowEdit(Document doc, DeployMarkupInfo info, IReadOnlyList<long> anchors)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            IsEditing = true;
            Owner = doc;
            Anchors = anchors;
            Kind = info.Kind;
            QuickPanelWindow window = Window();
            window.PositionKey = "deploy.markup";
            window.SetHeader(KindTitle(info.Kind), info.Title, MarkupIcon);
            ShortcutSet shortcuts = ToolShortcuts.Current;
            string gotoAlias = ShortcutRules.AliasOf(shortcuts, ProjectCommandNames.DeploySheetGoto);
            _viewModel.GotoTip = ShortcutRules.Tooltip(shortcuts, ProjectCommandNames.DeploySheetGoto, "Đến bản vẽ");
            window.SetHints(info.Kind == DeployMarkupRules.BoxId
                ? new[] { ("Esc", "Bỏ chọn"), (string.Empty, "Ẩn / hiện ở ký hiệu trích đoạn") }
                : info.Kind == DeployMarkupRules.CalloutId
                    ? new[] { ("Esc", "Bỏ chọn"), (gotoAlias, gotoAlias.Length > 0 ? "Đến bản vẽ" : string.Empty), (string.Empty, "Bấm đúp sửa chữ") }
                        .Where(h => h.Item2.Length > 0).ToArray()
                    : new[] { ("Esc", "Bỏ chọn"), (string.Empty, "MOVE để dời, bấm đúp sửa chữ") });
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
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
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

        /// <summary>Nút "Đến bản vẽ": lệnh riêng chỉ đổi khung nhìn (không bước UNDO); ký hiệu vẫn đang chọn → lệnh lấy vùng chọn, mất thì lấy neo của panel.</summary>
        private void OnGotoSheet(object? sender, EventArgs e)
        {
            if (!IsEditing)
            {
                return;
            }

            _commands.Send(ProjectCommandNames.DeploySheetGoto);
            QuickPanelWindow.FocusDrawing();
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
