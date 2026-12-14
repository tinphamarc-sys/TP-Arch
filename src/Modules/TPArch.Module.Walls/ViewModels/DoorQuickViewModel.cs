using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Mini panel cửa tool vẽ trong file (R2c) — bố cục + logic chung ở <see cref="DoorPanelModel"/> / <see cref="DoorPanel"/> (giống hệt panel cửa xref ở file tổng — người dùng chốt
    /// 11/12). Lớp này chỉ nối các thao tác vào lệnh của module Tường: mỗi thay đổi → <see cref="Changed"/> mang một <see cref="DoorQuickPatch"/> (TPA_OPENING_QUICKEDIT).
    /// </summary>
    public sealed class DoorQuickViewModel : DoorPanelModel
    {
        public event EventHandler<DoorQuickPatch>? Changed;

        public event EventHandler? TypesRequested;

        public event EventHandler? MoveRequested;

        /// <summary>Nút mở bảng / lệnh: Loại cửa, Lanh tô, Thay nhiều cửa. Tham số = tên lệnh TPA_….</summary>
        public event EventHandler<string>? CommandRequested;

        /// <summary>Ô mẫu cửa (spec walls/door-views.md): quét mẫu / bỏ mẫu / xoay lật / vị trí trong tường → lệnh TPA_OPENING_SAMPLE.</summary>
        public event EventHandler<DoorSampleRequest>? SampleRequested;

        public event EventHandler<string>? LibraryPicked;

        public event EventHandler? SaveRequested;

        /// <summary>Nhấn giữ ô mẫu kéo ra bản vẽ (14/12) — tham số = mặt ("mb" / "md" / "mc") → lệnh TPA_DOOR_DRAG.</summary>
        public event EventHandler<string>? DragRequested;

        /// <summary>Nạp panel: lúc đặt (<paramref name="opening"/> null — chỉ kiểu) hoặc lúc sửa một cửa.</summary>
        /// <param name="coated">Tường chứa cửa có trát → hiện ô "Vữa má cửa".</param>
        internal void Load(bool isEdit, IEnumerable<DoorType> types, string typeId, WallOpening? opening = null, bool coated = false)
        {
            List<DoorType> list = (types ?? Enumerable.Empty<DoorType>()).ToList();
            DoorPanelState state = opening is null
                ? new DoorPanelState { Source = DoorPanelSource.Tool, Edit = false }
                : DoorPanelState.From(XrefDoorEdits.State(opening, list), DoorPanelSource.Tool);
            state.Edit = isEdit && opening != null;
            state.Depth = opening?.Depth;
            state.JambCoat = opening != null && coated ? !opening.NoJambCoat : (bool?)null;
            LoadState(state);
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            SetTypes(list.Select(t => new DoorTypeItem(t, settings)).ToList(), typeId);
        }

        protected override void OnEdit(PartnerOpeningPatch patch) => Raise(new DoorQuickPatch
        {
            Kind = patch.Kind, Width = patch.Width, Height = patch.Height, Sill = patch.Sill, Own = patch.Own, LintelTop = patch.LintelTop, LintelBottom = patch.LintelBottom,
        });

        protected override void OnSample(DoorPanelSample sample) =>
            SampleRequested?.Invoke(this, new DoorSampleRequest { View = sample.View, Clear = sample.Clear, Transform = sample.Transform, Placement = sample.Placement });

        protected override void OnAction(DoorPanelAction action)
        {
            switch (action)
            {
                case DoorPanelAction.FlipHinge:
                    Raise(new DoorQuickPatch { FlipHinge = true });
                    break;
                case DoorPanelAction.FlipSwing:
                    Raise(new DoorQuickPatch { FlipSwing = true });
                    break;
                case DoorPanelAction.Delete:
                    Raise(new DoorQuickPatch { Delete = true });
                    break;
                case DoorPanelAction.Move:
                    MoveRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case DoorPanelAction.Types:
                    TypesRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case DoorPanelAction.Categories:
                    CommandRequested?.Invoke(this, TPArch.Core.Abstractions.TpaCommandNames.DoorCategories);
                    break;
                case DoorPanelAction.LintelSettings:
                    CommandRequested?.Invoke(this, TPArch.Core.Abstractions.TpaCommandNames.LintelSettings);
                    break;
                case DoorPanelAction.Replace:
                    CommandRequested?.Invoke(this, WallCommandNames.OpeningReplace);
                    break;
                case DoorPanelAction.Save:
                    SaveRequested?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }

        protected override void OnLibraryPicked(string modelId) => LibraryPicked?.Invoke(this, modelId);

        protected override void OnOpenLibrary() => CommandRequested?.Invoke(this, TPArch.Core.Abstractions.TpaCommandNames.DoorLibrary);

        protected override void OnConstruction(string text) => Raise(new DoorQuickPatch { Construction = text });

        protected override void OnTypePicked(string typeId) => Raise(new DoorQuickPatch { TypeId = typeId });

        protected override void OnJambCoat(bool value) => Raise(new DoorQuickPatch { JambCoat = value });

        protected override void OnDragOut(string view) => DragRequested?.Invoke(this, view);

        private void Raise(DoorQuickPatch patch)
        {
            if (!Loading)
            {
                Changed?.Invoke(this, patch);
            }
        }
    }
}
