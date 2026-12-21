using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đọc mô hình MỘT lần cho nhiều bộ triển khai (người dùng 16/12 — kế hoạch tối ưu B2): trước đây mỗi bộ tự quét cả bản vẽ 4–5 lượt (phòng, tường, cấu kiện, lưới, đồ) — 13 bộ
    /// ≈ 50 lượt quét, đồng bộ mất tới 8 giây. Chỉ bật trong vòng xét / vẽ lại bộ triển khai (<see cref="CacheModel"/>), nơi mô hình không đổi giữa các bộ; tool tự ghi phòng giữa
    /// chừng (len / phào / trần đọc lại từ nét) thì <see cref="ForgetModel"/>. Ngoài vòng đó mọi hàm đọc như cũ (không nhớ gì).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private ModelSnapshot? _model;

        /// <summary>Bắt đầu nhớ dữ liệu mô hình đọc được cho tới hết đời bộ vẽ này (một giao dịch).</summary>
        internal void CacheModel() => _model ??= new ModelSnapshot();

        /// <summary>Thôi nhớ (bước sau có thể sửa mô hình).</summary>
        internal void EndCacheModel() => _model = null;

        /// <summary>Tool vừa ghi dữ liệu mô hình (phòng…) trong giao dịch → đọc lại ở lần sau.</summary>
        internal void ForgetModel()
        {
            if (_model != null)
            {
                _model = new ModelSnapshot();
            }

            _solidGroups = null;
        }

        /// <summary>Mô hình xref đã chuẩn hóa (bộ nhớ chung theo bản vẽ) — trong vòng nhớ mô hình chỉ dò dấu xref MỘT lần (dò dấu duyệt cả bảng block: 5 ms mỗi bộ, đo 16/12).</summary>
        private IReadOnlyList<TPArch.Cad.AutoCAD.Interop.XrefModel> SharedXrefs() =>
            _model is null ? TPArch.Cad.AutoCAD.Interop.XrefModels.ReadShared(_tr, _db) : _model.Xrefs ??= TPArch.Cad.AutoCAD.Interop.XrefModels.ReadShared(_tr, _db);

        private sealed class ModelSnapshot
        {
            public IReadOnlyList<TPArch.Cad.AutoCAD.Interop.XrefModel>? Xrefs;

            public List<Room>? Rooms;

            public List<Wall>? Walls;

            /// <summary>Hốc tường theo bản chèn (spec walls/niche.md).</summary>
            public List<PlacedNiche>? Niches;

            /// <summary>Chỉ trần mặt bằng gắn phòng (CT3 — toạ độ thật).</summary>
            public List<(CeilingMolding Molding, List<Vector2> Edge, bool Closed)>? Moldings;

            public List<(ObjectId Id, PlacedGrid Grid)>? Grids;

            public List<FurnitureEntry>? Furniture;

            /// <summary>Khối cấu kiện đã đổi về toạ độ lưới (khóa: theo lưới hay không) — 12 bộ từng đổi lại cả công trình mỗi bộ (156 ms, đo 16/12).</summary>
            public Dictionary<bool, (List<SectionSolid> Solids, int Skipped)>? LocalSolids;
        }

        /// <summary>Đồ nội thất đọc từ bản vẽ (chưa lọc vùng, chưa đổi toạ độ).</summary>
        private sealed class FurnitureEntry
        {
            public FurnitureEntry(Furniture data, ObjectId blockId, BlockReference reference, Extents3d extents)
            {
                Data = data;
                BlockId = blockId;
                Handle = reference.Handle.ToString();
                X = reference.Position.X;
                Y = reference.Position.Y;
                Rotation = reference.Rotation;
                ScaleX = reference.ScaleFactors.X;
                ScaleY = reference.ScaleFactors.Y;
                Extents = extents;
            }

            public Furniture Data { get; }

            public ObjectId BlockId { get; }

            public string Handle { get; }

            public double X { get; }

            public double Y { get; }

            public double Rotation { get; }

            public double ScaleX { get; }

            public double ScaleY { get; }

            public Extents3d Extents { get; }
        }
    }
}
