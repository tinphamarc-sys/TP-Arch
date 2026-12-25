using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Palette;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.UI.State;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Thứ quanh đồ trên mặt cắt / mặt đứng (spec ui/draw-any-view.md mục 11): nét sàn, trần, tường, cửa (<see cref="SectionSceneReader"/>) và các món đã vẽ ở đó. Đọc MỘT lượt khi vào lệnh / khi cần
    /// số đo ảo (AGENTS mục 33); chỉ đọc. Luật đứng sàn, sát tường ở Core (<see cref="FurnitureStanding"/>).
    /// </summary>
    internal sealed class FurnitureFaceScene
    {
        // Đọc quanh một món: đủ rộng để thấy cả phòng và phòng bên cạnh; món kế bên còn nằm trong vùng này thì khỏi đọc lại.
        private const double ReadX = 14000;
        private const double ReadY = 8000;
        private const double KeepX = 8000;
        private const double KeepY = 4000;
        private const double Same = 1;

        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        private readonly SectionScene _lines;
        private readonly List<(long Handle, ObjectId Block, IReadOnlyList<Vector2> Corners)> _items;
        private readonly Extents3d? _region;

        private FurnitureFaceScene(SectionScene lines, List<(long, ObjectId, IReadOnlyList<Vector2>)> items, Extents3d? region)
        {
            _lines = lines;
            _items = items;
            _region = region;
        }

        /// <param name="around">Bốn góc của món đang sửa: chỉ đọc quanh nó; null = cả bản vẽ.</param>
        public static FurnitureFaceScene Read(Transaction tr, Database db, ProjectSettings settings, IReadOnlyList<Vector2>? around = null)
        {
            var timer = new SyncTimer();
            Extents3d? region = around is null ? (Extents3d?)null : Around(around, ReadX, ReadY);
            SectionScene lines = SectionSceneReader.Read(tr, db, settings, region).Scene;
            timer.Step("net");
            var items = new List<(long, ObjectId, IReadOnlyList<Vector2>)>();
            var boxes = new Dictionary<ObjectId, FurnitureBox?>();
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead))
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (FurnitureStore.TryReadAny(tr, reference) is Furniture item && item.View != FurnitureView.Plan
                    && FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord, boxes) is FurnitureBox box)
                {
                    items.Add((id.Handle.Value, reference.BlockTableRecord, FurnitureSurroundings.Placed(reference, box).Corners));
                }
            }

            timer.Step("do");
            timer.Log($"Đọc cảnh đặt đồ trên mặt cắt ({lines.Count} nét, {items.Count} món)");
            return new FurnitureFaceScene(lines, items, region);
        }

        /// <summary>Vùng đã đọc còn đủ rộng quanh món này.</summary>
        public bool Covers(IReadOnlyList<Vector2> corners)
        {
            if (!(_region is Extents3d region))
            {
                return true;
            }

            Extents3d need = Around(corners, KeepX, KeepY);
            return need.MinPoint.X >= region.MinPoint.X && need.MinPoint.Y >= region.MinPoint.Y && need.MaxPoint.X <= region.MaxPoint.X && need.MaxPoint.Y <= region.MaxPoint.Y;
        }

        /// <summary>Phòng quanh con trỏ; không thấy sàn → null (món đứng đúng con trỏ).</summary>
        public StandingRoom? RoomAt(Vector2 cursor, double slack, bool elevation) => FurnitureStanding.RoomAt(_lines, Others(0), cursor, slack, elevation);

        /// <summary>Phòng chứa một món đã vẽ (không tính chính nó).</summary>
        public StandingRoom? RoomOf(IReadOnlyList<Vector2> corners, long except) =>
            FurnitureStanding.RoomOf(_lines, Others(except), corners, DrawViewState.Current == DrawViews.Elevation);

        /// <summary>Đang dời một món: độ nhích đứng để nó vẫn đứng đúng sàn / đúng cách sàn cũ ở phòng đang rê tới (<see cref="FurnitureStanding.KeepLevel"/>); muốn nâng, hạ hẳn → null.</summary>
        public double? KeepLevel(IReadOnlyList<Vector2> corners, long except, double lift, double reach) =>
            FurnitureStanding.KeepLevel(_lines, Others(except), corners, lift, reach, DrawViewState.Current == DrawViews.Elevation);

        /// <summary>Thứ để đo và hút quanh một món: phòng chứa nó (<see cref="RoomOf"/>); ngoài mọi phòng → chỉ các món khác.</summary>
        public FurnitureScene SceneOf(StandingRoom? room, long except) => room?.Scene ?? new FurnitureScene(null, Others(except).Select(c => new PlacedFurniture(c, Vector2.UnitX)));

        /// <summary>Đúng chỗ này đã có đúng hình này (bấm hai lần một chỗ không được sinh hai món chồng nhau).</summary>
        public bool Has(ObjectId block, IReadOnlyList<Vector2> corners) => _items.Any(i => i.Block == block && Alike(i.Corners, corners));

        public void Add(ObjectId block, IReadOnlyList<Vector2> corners) => _items.Add((0, block, corners));

        private IEnumerable<IReadOnlyList<Vector2>> Others(long except) => _items.Where(i => except == 0 || i.Handle != except).Select(i => i.Corners);

        private static bool Alike(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b)
        {
            bool Near(Func<Vector2, double> of) => Math.Abs(a.Min(of) - b.Min(of)) <= Same && Math.Abs(a.Max(of) - b.Max(of)) <= Same;
            return Near(p => p.X) && Near(p => p.Y);
        }

        private static Extents3d Around(IReadOnlyList<Vector2> corners, double x, double y) => new Extents3d(
            new Point3d(corners.Min(p => p.X) - x, corners.Min(p => p.Y) - y, 0), new Point3d(corners.Max(p => p.X) + x, corners.Max(p => p.Y) + y, 0));
    }
}
