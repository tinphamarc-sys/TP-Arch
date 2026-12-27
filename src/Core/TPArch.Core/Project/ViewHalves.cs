using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Dựng lại nửa đã xóa của một cặp (đường cắt và mặt cắt, vùng trích và trích đoạn) từ nửa còn lại: nút "Vẽ lại…" trên bảng nhỏ "Khung nhìn" (spec docs/specs/project/view-panel.md).
    /// Thuần, test <c>ViewHalfTests</c>.
    /// </summary>
    public static class ViewHalves
    {
        /// <summary>Đường cắt đúng chỗ hình đang cắt: gốc ở điểm đầu, xoay theo <see cref="SectionPaths.Direction"/>.</summary>
        public static SectionCut CutOf(SectionView view)
        {
            var path = view.PathPoints;
            var cut = new SectionCut { SectionId = view.CutKey, Name = view.Name, Length = view.Length, LookLeft = view.LookLeft, Kind = view.Kind };
            if (SectionPaths.IsStepped(path))
            {
                cut.Path = SectionPaths.ToLocal(path).SelectMany(p => new[] { p.X, p.Y }).ToList();
            }

            if (view.NameEnd.Length > 0)
            {
                cut.Texts[ViewSymbolAttributeTags.CutNameEnd] = view.NameEnd;
            }

            return cut;
        }

        /// <summary>Vùng trích đúng chỗ trích đoạn đang chép: tâm ở <see cref="DetailView.Center"/>, xoay <see cref="DetailView.Angle"/>.</summary>
        public static CalloutBoundary CalloutOf(DetailView view) =>
            new CalloutBoundary { DetailId = view.BoundaryKey, Name = view.Name, Width = view.Width, Height = view.Height };

        /// <summary>Hình mới cho đường cắt chưa có hình.</summary>
        /// <param name="at">Tư thế của đường cắt trên bản vẽ.</param>
        /// <param name="id">Mã của hình (trùng mã đường cắt = hình chính của nó).</param>
        public static SectionView SectionOf(SectionCut cut, BlockPose at, string id)
        {
            var view = new SectionView { Id = id, CutId = Link(id, cut.SectionId), Kind = cut.Kind, LookLeft = cut.LookLeft != at.Mirrored };
            view.SetPath(CutShape.Local(cut).Select(at.Apply).ToList());
            view.TakeName(cut);
            return view;
        }

        /// <summary>Hình mới cho vùng trích chưa có hình.</summary>
        public static DetailView DetailOf(CalloutBoundary callout, BlockPose at, string id) => new DetailView
        {
            Id = id,
            BoundaryId = Link(id, callout.DetailId),
            Name = callout.Name,
            Region = (at.At, FrameFollow.Angle(at), callout.Width * at.ScaleX, callout.Height * at.Y.Length),
        };

        private static string Link(string id, string symbol) => id == symbol ? string.Empty : symbol;
    }
}
