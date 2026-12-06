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
    /// Mini panel dầm (R3b) — Vẽ (<see cref="ShowPlace"/>, trong TPA_BEAM_DRAW: kiểu, lệch tim) và Sửa (<see cref="ShowEdit"/>, bấm chọn
    /// dầm: kiểu, lệch, dài, xóa = TPA_BEAM_QUICKEDIT cho mọi dầm đang chọn). Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class BeamQuickPanelHost : IDisposable
    {
        private const string BeamIcon = "M2,7 H18 M2,13 H18 M2,7 V13 M18,7 V13 M6,7 V13 M14,7 V13";

        private readonly ICommandSender _commands;
        private readonly BeamQuickViewModel _viewModel = new BeamQuickViewModel();
        private QuickPanelWindow? _window;
        private Mode _mode;
        private Action<BeamQuickPatch>? _placeChanged;

        public BeamQuickPanelHost(ICommandSender commands)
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

                if (ComponentsRuntime.BeamTypes != null)
                {
                    ComponentsRuntime.BeamTypes.PendingSelect = _viewModel.SelectedType?.Id ?? string.Empty;
                }

                TPArch.Cad.AutoCAD.CommandResume.Send(ComponentCommandNames.BeamTypes, _mode == Mode.Edit ? string.Empty : ComponentCommandNames.BeamDraw);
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

        private static IReadOnlyList<BeamType> Types =>
            ComponentsRuntime.BeamTypes?.Types ?? (IReadOnlyList<BeamType>)Array.Empty<BeamType>();

        /// <summary>Bảng khi vẽ dầm; <paramref name="changed"/> nhận kiểu / lệch mới (patch). Dispose = ẩn.</summary>
        public IDisposable ShowPlace(BeamType current, double offset, string levelText, Action<BeamQuickPatch> changed)
        {
            _mode = Mode.Place;
            _placeChanged = changed;
            QuickPanelWindow window = Window();
            window.PositionKey = "beam.place";
            window.SetHeader("Vẽ dầm", levelText, BeamIcon);
            window.SetHints(new[] { ("L", "lệch tim"), ("T", "mọi nhịp trong khung"), ("Enter", "xong") });
            RefreshPlace(current, offset);
            Show(window);
            return new Closer(this);
        }

        public void RefreshPlace(BeamType current, double offset)
        {
            if (_mode == Mode.Place && current != null)
            {
                _viewModel.Load(false, Types, current.Id, current.SizeText + " · nối tiếp từng nhịp, hút giao trục / tâm cột", offset, 0);
            }
        }

        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, Beam Beam, double ClearLength)> beams)
        {
            if (beams is null || beams.Count == 0)
            {
                Hide();
                return;
            }

            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            Owner = doc;
            EditingHandles = beams.Select(b => b.Handle).ToList();
            Beam first = beams[0].Beam;
            QuickPanelWindow window = Window();
            window.PositionKey = "beam.edit";
            string title = beams.Count > 1 ? $"{beams.Count} dầm" : first.Mark.Length > 0 ? "Dầm " + first.Mark : "Dầm";
            window.SetHeader(title, first.SizeText, BeamIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            _viewModel.Load(true, Types, first.TypeId, Describe(beams), first.Offset, BeamRules.AxisLength(first)); // dầm cong: dài cung (G7)
            if (!wasEditing)
            {
                Show(window);
            }
        }

        public void Hide()
        {
            _mode = Mode.None;
            _placeChanged = null;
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

        private static string Describe(IReadOnlyList<(long Handle, Beam Beam, double ClearLength)> beams)
        {
            Beam first = beams[0].Beam;
            double volume = beams.Sum(b => BeamRules.ConcreteVolume(b.Beam, b.ClearLength));
            string type = BeamRules.Find(Types, first.TypeId) != null ? string.Empty : " — tiết diện riêng (kiểu đã xóa)";
            string top = $" · đỉnh {first.TopElevation:0}, đáy {first.BottomElevation:0}";
            return (beams.Count == 1 ? $"thông thủy {beams[0].ClearLength:0}" : $"{beams.Count} dầm") + top
                + " · BT " + volume.ToString("0.###", CultureInfo.InvariantCulture) + " m³" + type;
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
            window.SetBody(new BeamQuickPanel(_viewModel));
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

        private void OnChanged(object? sender, BeamQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                if (patch.TypeId != null && ComponentsRuntime.BeamTypes != null)
                {
                    ComponentsRuntime.BeamTypes.CurrentId = patch.TypeId;
                }

                _placeChanged?.Invoke(patch);
                QuickPanelWindow.FocusDrawing();
                return;
            }

            if (_mode == Mode.Edit)
            {
                ComponentsRuntime.PendingBeamPatch = patch;
                _commands.Send(ComponentCommandNames.BeamQuickEdit);
                QuickPanelWindow.FocusDrawing();
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly BeamQuickPanelHost _host;

            public Closer(BeamQuickPanelHost host)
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
