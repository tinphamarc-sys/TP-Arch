using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Grids;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel trục + lưới (G3, spec grid-v2 mục Giao diện 4; V4 06/12 — spec free-drawing câu V4-1, V4-2, câu 6): bấm chọn một trục khi không có lệnh → bảng của TRỤC đó
    /// + LƯỚI chứa nó (Đồng bộ | Riêng, Lưu, ▸ đoạn thò…) + dim ảo tới trục trước / sau (Tab gõ số — <see cref="ITempDimEditor"/> dùng chung với tường). Đổi ô = lệnh
    /// <c>TPA_GRID_AXIS_EDIT</c> (một bước UNDO; lưới Đồng bộ → mọi lưới Đồng bộ cập nhật, lưới Riêng → chỉ lưới đó). Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class GridAxisPanelHost : IDisposable
    {
        private const string AxisIcon = "M10,2 V18 M4,4 A2,2 0 1 1 4,4.01 M10,2 A2,2 0 1 1 10,2.01";

        private readonly ICommandSender _commands;
        private readonly GridAxisQuickViewModel _viewModel = new GridAxisQuickViewModel();
        private QuickPanelWindow? _window;

        public GridAxisPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        public bool IsEditing { get; private set; }

        /// <summary>Trục đang sửa (mã trong lưới của chỗ đặt).</summary>
        public string? AxisId { get; private set; }

        /// <summary>Handle block neo của lưới chứa trục đang sửa (0 = không rõ — sửa theo lưới chung).</summary>
        public long Anchor { get; private set; }

        /// <summary>Lưới đang sửa là lưới Riêng.</summary>
        public bool Own { get; private set; }

        /// <summary>Lưới cho lệnh vừa gửi từ panel (Bảng đầy đủ / Kiểm tra / Lưu / Vẽ trục) — lệnh lấy một lần (<see cref="TakeTarget"/>).</summary>
        private long _target;

        /// <summary>Lấy (và xóa) lưới đích của lệnh vừa gửi từ panel; 0 = lệnh gõ tay.</summary>
        public long TakeTarget()
        {
            long target = _target;
            _target = 0;
            return target;
        }

        public Document? Owner { get; private set; }

        /// <summary>Thay đổi chờ lệnh TPA_GRID_AXIS_EDIT lấy ra.</summary>
        public GridAxisPatch? Pending { get; set; }

        public void ShowEdit(Document doc, GridAxisInfo info, long anchor, PlacedGrid? placed)
        {
            bool wasEditing = IsEditing && _window != null && _window.IsVisible;
            IsEditing = true;
            Owner = doc;
            AxisId = info.Id;
            Anchor = anchor;
            Own = placed?.Own == true;
            GridSystem system = placed?.System ?? new GridSystem();
            QuickPanelWindow window = Window();
            window.PositionKey = "grid.axis";
            window.SetHeader("Trục " + info.Name, Own ? "lưới riêng — chỉ lưới này" : "lưới chung — mọi lưới đồng bộ cập nhật", AxisIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn"), ("Tab", "Sửa khoảng"), (string.Empty, "Kéo grip để dời") });
            _viewModel.Load(info, new GridPanelInfo
            {
                Own = Own,
                Overhang = system.Overhang,
                Rotation = placed?.Angle ?? 0,
                FollowComponents = system.FollowComponents,
                Scale = placed?.ScaleOr(ProjectRuntime.Settings?.GetCurrent()?.DrawingScale ?? GridScales.Default) ?? GridScales.Default,
                Summary = GridTable.Summary(system),
                ErasedBubbles = ErasedBubbles(doc, anchor, info.Id),
            });
            ShowDims(doc, info.Id, placed);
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

        private static (bool Start, bool End) ErasedBubbles(Document doc, long anchor, string axisId)
        {
            try
            {
                return anchor != 0 && doc.Database.TryGetObjectId(new Handle(anchor), out ObjectId id) && !id.IsErased
                    ? doc.ReadOnly(tr => GridAxisReader.ErasedBubbles(tr, tr.GetObject(id, OpenMode.ForRead), axisId))
                    : (false, false);
            }
            catch (System.Exception)
            {
                return (false, false); // không đọc được → ô bóng theo lưới
            }
        }

        public void Hide()
        {
            IsEditing = false;
            AxisId = null;
            Anchor = 0;
            Owner = null;
            ClearDims();
            GridSelectionWatcher.HideGuides(); // nét đứt gióng của trục đang sửa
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

            var window = new QuickPanelWindow { PanelWidth = 274 }; // tên + Giảm dần + Đánh tiếp một hàng (11/12)
            window.SetBody(new GridAxisQuickPanel(_viewModel));
            _viewModel.CommandRequested += OnCommandRequested;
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

        private void OnChanged(object? sender, GridAxisPatch patch)
        {
            if (!IsEditing)
            {
                return;
            }

            Pending = patch;
            _commands.Send(ProjectCommandNames.GridAxisEdit);
            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Nút mở lệnh trên panel: lệnh nhận lưới đang chọn qua <see cref="TakeTarget"/>.</summary>
        private void OnCommandRequested(object? sender, GridPanelCommand command)
        {
            if (!IsEditing)
            {
                return;
            }

            _target = Anchor;
            _commands.Send(command switch
            {
                GridPanelCommand.Save => ProjectCommandNames.GridSave,
                GridPanelCommand.Check => ProjectCommandNames.GridCheck,
                GridPanelCommand.DrawAxis => ProjectCommandNames.GridAxis,
                _ => ProjectCommandNames.GridForm,
            });
            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>
        /// Dim ảo tới trục trước / sau (V4 câu 6): gõ số (Tab / số) trên dim → <see cref="GridAxisPatch.Gap"/> / <see cref="GridAxisPatch.NextGap"/> kèm "Cả dãy" đang chọn.
        /// Chỉ trục trong nhóm song song; dùng chung bộ dim ảo của tường (<see cref="ITempDimEditor"/>) — module Tường chưa nạp thì thôi.
        /// </summary>
        private void ShowDims(Document doc, string axisId, PlacedGrid? placed)
        {
            ITempDimEditor? editor = ProjectRuntime.Host?.GetService<ITempDimEditor>();
            if (editor is null)
            {
                return;
            }

            List<TempDim> dims = placed is null ? new List<TempDim>() : GridAxisDims.For(placed, axisId, (ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings()).Grid);
            if (dims.Count == 0)
            {
                editor.Clear();
                return;
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            double height = SettingsRules.TextHeight(settings);
            editor.Show(dims, height > 0 ? height : 250, (index, value) =>
            {
                if (!IsEditing || index < 0 || index >= dims.Count || !(value > 0))
                {
                    return;
                }

                bool next = dims[index].Segment == GridAxisDims.Next;
                Pending = dims[index].Segment == GridAxisDims.Neighbor
                    ? new GridAxisPatch { DistanceTo = dims[index].Target, Distance = value } // trục phụ (11/12)
                    : next
                    ? new GridAxisPatch { NextGap = value, Chain = _viewModel.Chain }
                    : new GridAxisPatch { Gap = value, Chain = _viewModel.Chain };
                EditSync.SendFollowUp(doc, ProjectCommandNames.GridAxisEdit);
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
    }
}
