using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Module.Components.ViewModels;
using TPArch.Module.Components.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Mini panel sàn (R3c) — Tạo (<see cref="ShowPlace"/>, trong TPA_SLAB_PICK: chọn kiểu) và Sửa (<see cref="ShowEdit"/>, bấm chọn sàn:
    /// kiểu, cos mặt, xóa = TPA_SLAB_QUICKEDIT). Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class SlabQuickPanelHost : IDisposable
    {
        private const string SlabIcon = "M3,6 H17 V14 H3 Z M3,10 H17 M6,6 L3,9 M10,6 L5,11 M14,6 L9,11";

        private readonly ICommandSender _commands;
        private readonly SlabQuickViewModel _viewModel = new SlabQuickViewModel();
        private QuickPanelWindow? _window;
        private Mode _mode;
        private Action<SlabType>? _typePicked;

        public SlabQuickPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _viewModel.TypesRequested += (sender, args) =>
            {
                // Bảng kiểu mở được cả lúc vẽ (V3: mini panel lúc vẽ và lúc chọn cùng bố cục) — đóng bảng là vẽ tiếp.
                if (_mode == Mode.None)
                {
                    return;
                }

                if (ComponentsRuntime.SlabTypes != null)
                {
                    ComponentsRuntime.SlabTypes.PendingSelect = _viewModel.SelectedType?.Id ?? string.Empty;
                }

                TPArch.Cad.AutoCAD.CommandResume.Send(ComponentCommandNames.SlabTypes, _mode == Mode.Edit ? string.Empty : ComponentCommandNames.SlabPick);
            };
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        private enum Mode
        {
            None,
            Place,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        public IReadOnlyList<long> EditingHandles { get; private set; } = Array.Empty<long>();

        public Document? Owner { get; private set; }

        private static IReadOnlyList<SlabType> Types =>
            ComponentsRuntime.SlabTypes?.Types ?? (IReadOnlyList<SlabType>)Array.Empty<SlabType>();

        public IDisposable ShowPlace(SlabType current, string levelText, Action<SlabType> typePicked)
        {
            _mode = Mode.Place;
            _typePicked = typePicked;
            QuickPanelWindow window = Window();
            window.PositionKey = "slab.place";
            window.SetHeader("Tạo sàn", levelText, SlabIcon);
            window.SetHints(new[] { ("Bấm", "trong vùng tường kín"), ("P", "polyline kín"), ("Enter", "xong") });
            _viewModel.Load(false, Types, current.Id, current.SizeText + " · biên = tim tường / trục dầm", 0, true, string.Empty);
            Show(window);
            return new Closer(this);
        }

        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, Slab Slab)> slabs, string levelText)
        {
            if (slabs is null || slabs.Count == 0)
            {
                Hide();
                return;
            }

            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            Owner = doc;
            EditingHandles = slabs.Select(s => s.Handle).ToList();
            Slab first = slabs[0].Slab;
            QuickPanelWindow window = Window();
            window.PositionKey = "slab.edit";
            string title = slabs.Count > 1 ? $"{slabs.Count} sàn" : first.Mark.Length > 0 ? "Sàn " + first.Mark : "Sàn";
            window.SetHeader(title, "dày " + first.Thickness.ToString("0", CultureInfo.InvariantCulture), SlabIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            double area = slabs.Sum(s => SlabRules.Area(s.Slab));
            double volume = slabs.Sum(s => SlabRules.ConcreteVolume(s.Slab));
            string type = SlabRules.Find(Types, first.TypeId) != null ? string.Empty : " — dày riêng (kiểu đã xóa)";
            string info = $"{area.ToString("0.##", CultureInfo.InvariantCulture)} m² · BT {volume.ToString("0.###", CultureInfo.InvariantCulture)} m³{type}";
            _viewModel.Load(true, Types, first.TypeId, info, first.TopElevation, first.TopByLevel, levelText);
            if (!wasEditing)
            {
                Show(window);
            }
        }

        public void Hide()
        {
            _mode = Mode.None;
            _typePicked = null;
            EditingHandles = Array.Empty<long>();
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

            var window = new QuickPanelWindow { PanelWidth = 268 };
            window.SetBody(new SlabQuickPanel(_viewModel));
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
                        // Không bỏ chọn được.
                    }
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnChanged(object? sender, SlabQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                if (patch.TypeId != null && SlabRules.Find(Types, patch.TypeId) is SlabType type)
                {
                    if (ComponentsRuntime.SlabTypes != null)
                    {
                        ComponentsRuntime.SlabTypes.CurrentId = type.Id;
                    }

                    _typePicked?.Invoke(type);
                }

                QuickPanelWindow.FocusDrawing();
                return;
            }

            if (_mode == Mode.Edit)
            {
                ComponentsRuntime.PendingSlabPatch = patch;
                _commands.Send(ComponentCommandNames.SlabQuickEdit);
                QuickPanelWindow.FocusDrawing();
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly SlabQuickPanelHost _host;

            public Closer(SlabQuickPanelHost host)
            {
                _host = host;
            }

            public void Dispose()
            {
                if (_host._mode == Mode.Place)
                {
                    _host.Hide();
                }
            }
        }
    }
}
