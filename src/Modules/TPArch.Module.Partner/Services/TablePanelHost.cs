using System;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Sheets;
using TPArch.Module.Partner.ViewModels;
using TPArch.Module.Partner.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Partner.Services
{
    /// <summary>
    /// Mini panel của bảng thống kê / danh mục (AGENTS mục 32): bấm chọn MỘT bảng của tool khi không có lệnh → hiện. Mỗi lần bấm = lệnh <c>TPA_TABLE_QUICKEDIT</c> (một
    /// bước Ctrl+Z); bấm liền tay thì dồn vào một lệnh. Bỏ chọn / chọn thứ khác → ẩn.
    /// </summary>
    internal sealed class TablePanelHost : IDisposable
    {
        private const string TableIcon = "M3,4 H17 V16 H3 Z M3,8 H17 M3,12 H17 M8,4 V16";

        private readonly ICommandSender _commands;
        private readonly TableQuickViewModel _viewModel = new TableQuickViewModel();
        private QuickPanelWindow? _window;
        private TableChange? _pending;

        public TablePanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        /// <summary>Bảng đang hiện mini panel (0 = không).</summary>
        public long Handle { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Lệnh lấy việc đang chờ (null = không có, hoặc đã sang bản vẽ khác).</summary>
        public TableChange? TakePending(Document doc)
        {
            TableChange? change = ReferenceEquals(Owner, doc) ? _pending : null;
            _pending = null;
            return change;
        }

        public void Show(Document doc, long handle, TableSketch sketch)
        {
            bool shown = _window?.IsVisible == true && Handle == handle && ReferenceEquals(Owner, doc);
            if (!shown)
            {
                _pending = null;
            }

            Handle = handle;
            Owner = doc;
            _viewModel.Load(sketch);
            QuickPanelWindow window = Window();
            window.PanelWidth = _viewModel.Width + 60; // cột mắt bên trái, thanh cuộn, lề
            window.SetHeader("Bảng thống kê", Subtitle(sketch), TableIcon);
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

        private static string Subtitle(TableSketch sketch) => string.Join(" · ", new[]
        {
            $"{sketch.DataRows} dòng",
            sketch.Typed > 0 ? $"{sketch.Typed} ô bạn gõ" : string.Empty,
            sketch.HiddenColumns + sketch.HiddenRows > 0 ? $"ẩn {sketch.HiddenColumns + sketch.HiddenRows}" : string.Empty,
        }.Where(t => t.Length > 0));

        public void Hide()
        {
            Handle = 0;
            Owner = null;
            _pending = null;
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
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
            if (_window != null && Handle != 0 && !ReferenceEquals(sender, _window))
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

            var window = new QuickPanelWindow { PositionKey = "table.edit" };
            window.SetBody(new TableQuickPanel(_viewModel));
            window.SetHints(new[] { ("Bấm đúp", "sửa ô"), ("Esc", "bỏ chọn") });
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

        private void OnChanged(object? sender, TableChange change)
        {
            if (Handle == 0)
            {
                return;
            }

            bool waiting = _pending != null;
            _pending ??= new TableChange();
            _pending.Add(change);
            if (!waiting)
            {
                _commands.Send(PartnerCommandNames.TableQuickEdit);
            }
        }
    }
}
