using System;
using TPArch.Core.Project;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Mini panel CỬA của cửa xref ở file tổng + ô cửa nền đối tác (đợt 2b, spec partner-base) — bố cục + logic chung ở <see cref="DoorPanelModel"/> / <see cref="DoorPanel"/> (giống hệt
    /// panel cửa tool vẽ trong file — người dùng chốt 11/12). Lớp này chỉ nối các thao tác vào lệnh của module Dự án: mỗi thay đổi → <see cref="Changed"/> (áp ngay bằng lệnh).
    /// </summary>
    public sealed class PartnerOpeningQuickViewModel : DoorPanelModel
    {
        public event EventHandler<PartnerOpeningPatch>? Changed;

        /// <summary>Bấm ô mẫu một mặt → lệnh quét nét mẫu trên bản vẽ (spec walls/door-views.md). Tham số = mặt cửa ("mb" / "md" / "mc").</summary>
        public event EventHandler<string>? SampleRequested;

        public event EventHandler<string>? LibraryPicked;

        public event EventHandler? SaveRequested;

        /// <summary>Cửa trong xref: mở tab xref sửa vị trí / bản lề.</summary>
        public event EventHandler? SourceRequested;

        /// <summary>Nút mở bảng / lệnh chung (⚙ lanh tô). Tham số = tên lệnh TPA_….</summary>
        public event EventHandler<string>? CommandRequested;

        /// <summary>Cửa xref: nhấn giữ ô mẫu kéo ra bản vẽ (14/12 — spec walls/door-views.md "Kéo cửa từ mọi nơi"). Tham số = mặt ("mb" / "md" / "mc").</summary>
        public event EventHandler<string>? DragRequested;

        internal void Load(PartnerOpeningState state) =>
            LoadState(DoorPanelState.From(state ?? new PartnerOpeningState(), state?.Xref == true ? DoorPanelSource.Xref : DoorPanelSource.Partner));

        protected override void OnEdit(PartnerOpeningPatch patch) => Raise(patch);

        protected override void OnSample(DoorPanelSample sample)
        {
            if (sample.Pick)
            {
                SampleRequested?.Invoke(this, sample.View);
            }
            else if (sample.Placement != null)
            {
                Raise(new PartnerOpeningPatch { DepthPlacement = sample.Placement });
            }
            else if (sample.Transform != null)
            {
                Raise(new PartnerOpeningPatch { SampleView = sample.View, SampleTransform = sample.Transform }); // xoay / lật mẫu đang có (30/11)
            }
            else if (sample.Clear)
            {
                Raise(new PartnerOpeningPatch { SampleView = sample.View, Sample = null });
            }
        }

        protected override void OnAction(DoorPanelAction action)
        {
            switch (action)
            {
                case DoorPanelAction.Delete:
                    Raise(new PartnerOpeningPatch { Kind = PartnerOpeningType.Skip }); // ô cửa tự thêm: xóa = bỏ ô
                    break;
                case DoorPanelAction.Source:
                    SourceRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case DoorPanelAction.Save:
                    SaveRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case DoorPanelAction.LintelSettings:
                    CommandRequested?.Invoke(this, TPArch.Core.Abstractions.TpaCommandNames.LintelSettings);
                    break;
            }
        }

        protected override void OnLibraryPicked(string modelId) => LibraryPicked?.Invoke(this, modelId);

        protected override void OnOpenLibrary() => CommandRequested?.Invoke(this, TPArch.Core.Abstractions.TpaCommandNames.DoorLibrary);

        protected override void OnDragOut(string view) => DragRequested?.Invoke(this, view);

        protected override void OnConstruction(string text) => Raise(new PartnerOpeningPatch { Construction = text, BuildCode = Code });

        private void Raise(PartnerOpeningPatch patch)
        {
            if (!Loading)
            {
                Changed?.Invoke(this, patch);
            }
        }
    }
}
