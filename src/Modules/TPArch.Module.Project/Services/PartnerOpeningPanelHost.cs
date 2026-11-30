using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel cửa nền đối tác (đợt 2b): bấm chọn một cửa (nét nguồn "opening", mã <see cref="PartnerRooms.OpeningIdPrefix"/>…) trên hình triển khai khi không có lệnh → panel.
    /// Đổi ô = lệnh <c>TPA_PARTNER_OPENING</c> (một bước UNDO). Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class PartnerOpeningPanelHost : IDisposable
    {
        private const string DoorIcon = "M5,17 V3 H15 V17 M3,17 H17 M12,10 V11";

        private readonly ICommandSender _commands;
        private readonly PartnerOpeningQuickViewModel _viewModel = new PartnerOpeningQuickViewModel();
        private readonly List<(string Key, string Block, PartnerOpeningPatch Patch)> _pending = new List<(string, string, PartnerOpeningPatch)>();
        private QuickPanelWindow? _window;
        private bool _sent;

        public PartnerOpeningPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _viewModel.SampleRequested += OnSampleRequested;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        /// <summary>Vừa sửa: lệnh vẽ lại xóa nét cửa đang chọn → giữ panel khi vùng chọn rỗng.</summary>
        public bool HoldOnEmpty { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Đã giữ panel qua một lần vùng chọn rỗng sau lệnh → lần chọn sau xét bình thường.</summary>
        public void ReleaseHold() => HoldOnEmpty = false;

        /// <summary>Khóa vị trí ô cửa đang sửa.</summary>
        public string Key { get; private set; } = string.Empty;

        /// <summary>Mẫu block (hoặc "tay:n") của ô cửa đang sửa.</summary>
        public string Block { get; private set; } = string.Empty;

        /// <summary>Lấy hết thay đổi đang chờ, mỗi thay đổi kèm ô cửa lúc sửa (bấm sang cửa khác trước khi lệnh chạy không áp nhầm).</summary>
        public List<(string Key, string Block, PartnerOpeningPatch Patch)> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        /// <summary>Ô mẫu vừa bấm (spec walls/door-views.md) — lệnh <c>TPA_DOOR_SAMPLE</c> lấy một lần.</summary>
        private (string Key, string Block, string View)? _sampleRequest;

        public (string Key, string Block, string View)? TakeSampleRequest()
        {
            (string Key, string Block, string View)? request = _sampleRequest;
            _sampleRequest = null;
            return request;
        }

        /// <summary>Bề rộng ô cửa đang sửa (mã theo cỡ D1 / D2 — 30/11); 0 = không rõ.</summary>
        public double Width { get; private set; }

        public void ShowEdit(Document doc, string key, string block, PartnerOpeningState state, double width = 0)
        {
            Width = width;
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            IsEditing = true;
            HoldOnEmpty = false;
            Owner = doc;
            Key = key;
            Block = block;
            QuickPanelWindow window = Window();
            window.PositionKey = "partner.opening";
            window.SetHeader("Cửa", state.Manual ? "Ô cửa tự thêm" : $"Mẫu {block}", DoorIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            _viewModel.Load(state);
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

        /// <summary>Nạp lại số trên panel đang mở (sau lệnh áp) — giữ nguyên chỗ, cờ giữ panel.</summary>
        public void Refresh(PartnerOpeningState state)
        {
            if (IsEditing)
            {
                _viewModel.Load(state);
            }
        }

        public void Hide()
        {
            if (!IsEditing)
            {
                return;
            }

            IsEditing = false;
            HoldOnEmpty = false;
            Owner = null;
            _sent = false;
            _pending.Clear();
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
            window.SetBody(new PartnerOpeningQuickPanel(_viewModel));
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

        private void OnSampleRequested(object? sender, string view)
        {
            if (!IsEditing)
            {
                return;
            }

            _sampleRequest = (Key, Block, view);
            HoldOnEmpty = true;
            QuickPanelWindow.FocusDrawing(); // con trỏ về bản vẽ để quét chọn ngay
            _commands.Send(ProjectCommandNames.DoorSample);
        }

        private void OnChanged(object? sender, PartnerOpeningPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            _pending.Add((Key, Block, patch));
            HoldOnEmpty = true;
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.PartnerOpening);
            }

            if (patch.Kind != null || patch.Own != null)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
