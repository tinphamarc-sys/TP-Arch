using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel trục cos (V4 06/12, spec free-drawing câu V4-4): bấm chọn MỘT nét trục cos khi không có lệnh → panel (<see cref="GridSelectionWatcher"/> gọi). Đổi ô = lệnh
    /// <c>TPA_LEVEL_AXIS_EDIT</c> (một bước UNDO); Bảng cao độ = <c>TPA_LEVELS_FORM</c>. Mọi lúc chỉ một bảng nhỏ (<see cref="QuickPanelWindow.AnyShown"/>).
    /// </summary>
    internal sealed class LevelAxisPanelHost : IDisposable
    {
        private const string LevelIcon = "M10,15 L6.5,9 H13.5 Z M3,9 H17 M10,4 V7";

        private readonly ICommandSender _commands;
        private readonly LevelAxisQuickViewModel _viewModel = new LevelAxisQuickViewModel();
        private readonly List<LevelAxisPatch> _pending = new List<LevelAxisPatch>();
        private readonly SpreadControl<LevelAxisPatch> _spread;
        private QuickPanelWindow? _window;
        private bool _sent;
        private long _target;

        public LevelAxisPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _spread = new SpreadControl<LevelAxisPatch>(_viewModel.Spread, patches =>
            {
                LevelAxisPatch patch = LevelAxisPatch.Merge(patches);
                patch.Spread = true;
                OnChanged(this, patch);
            });
            _viewModel.FocusDrawingRequested += (sender, args) => QuickPanelWindow.FocusDrawing();
            _viewModel.LevelsRequested += (sender, args) =>
            {
                _target = IsEditing ? Anchor : 0; // trục Riêng → bảng của BỘ đang chọn (14/12); Đồng bộ → Bảng cao độ dự án
                _commands.Send(ProjectCommandNames.LevelsForm);
            };
            _viewModel.SaveRequested += (sender, args) =>
            {
                if (IsEditing)
                {
                    _target = Anchor; // lệnh ★ Lưu lấy bộ của nét đang chọn (TakeTarget)
                    _commands.Send(ProjectCommandNames.LevelSave);
                    QuickPanelWindow.FocusDrawing();
                }
            };
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Handle nét trục cos đang sửa.</summary>
        public long Anchor { get; private set; }

        /// <summary>Nút "Áp cho …" (lệnh sửa ghi thay đổi + đặt chữ).</summary>
        public SpreadControl<LevelAxisPatch> Spread => _spread;

        /// <summary>Khóa trục đang sửa.</summary>
        public string MarkKey => Anchor.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Nét trục cos cho lệnh vừa gửi từ panel (★ Lưu) — lệnh lấy một lần.</summary>
        public long TakeTarget()
        {
            long target = _target;
            _target = 0;
            return target;
        }

        public List<LevelAxisPatch> TakePending()
        {
            var patches = _pending.ToList();
            _pending.Clear();
            _sent = false;
            return patches;
        }

        public void ShowEdit(Document doc, LevelAxisInfo info, long anchor)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            if (anchor != Anchor)
            {
                _pending.Clear();
            }

            _sent = false; // lệnh trước đã chạy (hoặc bị hủy) — lần đổi ô sau gửi lệnh lại

            IsEditing = true;
            Owner = doc;
            Anchor = anchor;
            _spread.Follow(doc, MarkKey);
            QuickPanelWindow window = Window();
            window.PositionKey = "level.axis";
            window.SetHeader("Trục cos", info.Synced ? $"theo tầng \"{info.LevelName}\" — Bảng cao độ" : "cos riêng — chỉ nét này", LevelIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn"), ("Tab", "Sửa khoảng") });
            _viewModel.Load(info);
            ShowDims(doc, info);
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
            Anchor = 0;
            _sent = false;
            _pending.Clear();
            ClearDims();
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
            window.SetBody(new LevelAxisQuickPanel(_viewModel));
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

        /// <summary>
        /// Dim ảo tới trục cos dưới / trên (người dùng 14/12: "thêm dim ảo nhập số giữa các cao độ" — như dim ảo của trục mặt bằng): gõ số (Tab / số) → cos mới của trục đang chọn
        /// (<see cref="LevelAxisDims.NewCos"/>), áp như ô Cos (chỉ nét này; nút "Áp cho …" mới ghi vào Bảng cao độ). Dùng chung bộ dim ảo của tường (<see cref="ITempDimEditor"/>).
        /// </summary>
        private void ShowDims(Document doc, LevelAxisInfo info)
        {
            ITempDimEditor? editor = ProjectRuntime.Host?.GetService<ITempDimEditor>();
            if (editor is null)
            {
                return;
            }

            List<TempDim> dims = info.Dims;
            if (dims.Count == 0)
            {
                editor.Clear();
                return;
            }

            double cos = info.CosValue;
            double height = SettingsRules.TextHeight(ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings());
            editor.Show(dims, height > 0 ? height : 250, (index, value) =>
            {
                if (!IsEditing || !ReferenceEquals(Owner, doc) || index < 0 || index >= dims.Count || !(LevelAxisDims.NewCos(cos, dims[index], value) is double next))
                {
                    return;
                }

                _pending.Add(new LevelAxisPatch { CosValue = next, Anchor = Anchor });
                if (!_sent)
                {
                    _sent = true;
                    EditSync.SendFollowUp(doc, ProjectCommandNames.LevelAxisEdit); // một bước UNDO như grip / ô số (AGENTS mục 20)
                }
            });
        }

        private static void ClearDims()
        {
            try
            {
                ProjectRuntime.Host?.GetService<ITempDimEditor>()?.Clear();
            }
            catch (System.Exception)
            {
                // Module Tường chưa nạp.
            }
        }

        private void OnChanged(object? sender, LevelAxisPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            patch.Anchor = Anchor;
            _pending.Add(patch);
            if (!_sent)
            {
                _sent = true;
                _commands.Send(ProjectCommandNames.LevelAxisEdit);
            }

            if (!patch.Typed)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
