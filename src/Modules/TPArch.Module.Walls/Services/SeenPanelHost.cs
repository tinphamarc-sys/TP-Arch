using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Mini panel nét thấy (mục 32 — mọi đối tượng tool vẽ có mini panel; chốt 01/12): bấm chọn nét thấy tool chuẩn hóa (không lệnh) → bảng Loại nét. Đổi ô = lệnh
    /// <c>TPA_SEEN_EDIT</c> (một bước UNDO) áp cho các nét đang chọn. Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class SeenPanelHost : IDisposable
    {
        private const string LineIcon = "M3,15 L17,5 M3,10 H8 M12,10 H17";

        private readonly ICommandSender _commands;
        private readonly SeenQuickViewModel _viewModel = new SeenQuickViewModel();
        private QuickPanelWindow? _window;

        public SeenPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.KindChanged += OnKindChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Handle các nét đang chọn.</summary>
        public IReadOnlyList<long> Handles { get; private set; } = Array.Empty<long>();

        /// <summary>Loại nét chờ lệnh TPA_SEEN_EDIT lấy ra.</summary>
        public string? PendingKind { get; set; }

        public void ShowEdit(Document doc, IReadOnlyList<long> handles, string kind)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            WallsRuntime.Panel?.Hide();
            WallsRuntime.DoorPanel?.Hide();
            IsEditing = true;
            Owner = doc;
            Handles = handles;
            QuickPanelWindow window = Window();
            window.PositionKey = "wall.seen";
            window.SetHeader(SeenLineKinds.Label(kind), "nét chuẩn hóa từ đối tác", LineIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            _viewModel.Load(kind, handles.Count);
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
                    // Không lấy được cửa sổ chính: bảng vẫn hiện.
                }

                window.ShowNear(owner, x, y);
            }
        }

        public void Hide()
        {
            IsEditing = false;
            Owner = null;
            Handles = Array.Empty<long>();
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
            window.SetBody(new SeenQuickPanel(_viewModel));
            window.CloseRequested += (sender, args) =>
            {
                try
                {
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<Autodesk.AutoCAD.DatabaseServices.ObjectId>());
                }
                catch (System.Exception)
                {
                    // Không bỏ chọn được: người dùng nhấn Esc trên bản vẽ.
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnKindChanged(object? sender, string kind)
        {
            if (!IsEditing)
            {
                return;
            }

            PendingKind = kind;
            _window?.SetHeader(SeenLineKinds.Label(kind), "nét chuẩn hóa từ đối tác", LineIcon);
            _commands.Send(WallCommandNames.SeenEdit);
            QuickPanelWindow.FocusDrawing();
        }
    }
}
