using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.Feedback;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel ghi chú vật liệu của mặt cắt (25/11): bấm chọn MỘT Multileader ghi chú khi không có lệnh → panel. Đổi ô = lệnh <c>TPA_ROOM_DEPLOY_NOTE</c> (một bước UNDO).
    /// Lưu / bỏ mẫu chỉ ghi thư viện trên máy (không đụng bản vẽ). Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class DeployNotePanelHost : IDisposable
    {
        private const string NoteIcon = "M3,15 L8,10 M8,10 H17 M3,15 A1.5,1.5 0 1 1 3,15.01 M10,7 H16";

        private readonly ICommandSender _commands;
        private readonly DeployNoteQuickViewModel _viewModel = new DeployNoteQuickViewModel();
        private readonly List<DeployNotePatch> _pending = new List<DeployNotePatch>();
        private readonly SpreadControl<DeployNotePatch> _spread;
        private QuickPanelWindow? _window;
        private bool _sent;

        public DeployNotePanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _spread = new SpreadControl<DeployNotePatch>(_viewModel.Spread, patches =>
            {
                foreach (DeployNotePatch patch in patches)
                {
                    patch.Spread = true;
                    OnChanged(this, patch);
                }
            });
            _viewModel.SavePresetRequested += OnSavePreset;
            _viewModel.RemovePresetRequested += OnRemovePreset;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Handle Multileader ghi chú đang sửa.</summary>
        public long Entity { get; private set; }

        /// <summary>Handle neo bộ triển khai của ghi chú.</summary>
        public long Anchor { get; private set; }

        public string View { get; private set; } = string.Empty;

        public string Kind { get; private set; } = string.Empty;

        /// <summary>Nút "Áp cho N … khác" (lệnh sửa ghi thay đổi + đặt chữ).</summary>
        public SpreadControl<DeployNotePatch> Spread => _spread;

        /// <summary>Khóa ký hiệu đang sửa (không theo handle — vẽ lại đổi handle).</summary>
        public string MarkKey => Anchor + "/" + View + "/" + Kind;

        /// <summary>Lấy hết thay đổi đang chờ (lệnh gọi).</summary>
        public List<DeployNotePatch> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        public void ShowEdit(Document doc, DeployNoteInfo info, long entity, long anchor)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            if (entity != Entity)
            {
                _pending.Clear(); // ghi chú khác → bỏ thay đổi chưa áp của ghi chú cũ
                _sent = false;
            }

            IsEditing = true;
            Owner = doc;
            Entity = entity;
            Anchor = anchor;
            View = info.View;
            Kind = info.Kind;
            _spread.Follow(doc, MarkKey);
            QuickPanelWindow window = Window();
            window.PositionKey = "deploy.note";
            window.SetHeader("Ghi chú " + KindTitle(info.Kind), info.Title, NoteIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn"), (string.Empty, "Kéo grip chấm / vai / chữ để dời") });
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
            Entity = 0;
            Anchor = 0;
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

        private static string KindTitle(string kind) => kind == RoomDeployRules.NoteCeiling ? "trần" : kind == RoomDeployRules.NoteFloor ? "sàn" : "tường thấy";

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
            window.SetBody(new DeployNoteQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, DeployNotePatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            patch.Entity = Entity; // ghi chú đang chọn lúc đổi ô (vùng chọn có thể đổi trước khi lệnh chạy)
            patch.Anchor = Anchor;
            patch.View = View;
            patch.Kind = Kind;
            _pending.Add(patch);
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.RoomDeployNote);
            }

            if (!patch.Typed)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }

        private void OnSavePreset(object? sender, string text)
        {
            NotePresetLibrary library = NotePresetStore.Load();
            if (library.Add(Kind, text))
            {
                NotePresetStore.Save(library);
                _viewModel.SetPresets(library.Of(Kind));
                Toasts.Success("Đã lưu mẫu ghi chú " + KindTitle(Kind), "deploy.note");
            }
        }

        private void OnRemovePreset(object? sender, string text)
        {
            NotePresetLibrary library = NotePresetStore.Load();
            if (library.Remove(Kind, text))
            {
                NotePresetStore.Save(library);
                _viewModel.SetPresets(library.Of(Kind));
                Toasts.Info("Đã bỏ mẫu \"" + text.Trim() + "\"", "deploy.note");
            }
        }
    }
}
