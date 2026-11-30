using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Hỏi người dùng một mẫu cửa trên bản vẽ (spec walls/door-views.md câu 3–4) — dùng chung cho cửa nền đối tác (module Công trình) và cửa tool vẽ (module Tường): quét nét
    /// (chữ / dim bỏ qua, hatch nhận) → mặt bằng thêm điểm gần góc bản lề phía cửa mở → chuẩn hóa → hatch giữ mẫu / góc / mật độ như mẫu vẽ
    /// (layer theo ⚙ khi vẽ). Nét mẫu KHÔNG bị sửa. null = Esc / không đọc được (đã báo trên dòng lệnh).
    /// </summary>
    public static class DoorSamplePicker
    {
        public static string Label(string view) => view == DoorViewKind.Plan ? "mặt bằng" : view == DoorViewKind.Section ? "mặt cắt" : "mặt đứng";

        public static DoorSample? Pick(Editor ed, string view)
        {
            PromptSelectionResult picked;
            Vector2? hinge = null;
            using (CursorHint hint = CursorHint.Show(ed, $"Quét chọn nét mẫu {Label(view)}, Enter xong")) // chữ nhắc theo con trỏ (30/11)
            {
                picked = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = $"\nQuét chọn nét mẫu {Label(view)} của cửa (chữ, dim bỏ qua)" });
                if (picked.Status != PromptStatus.OK || picked.Value.Count == 0)
                {
                    return null;
                }

                if (view == DoorViewKind.Plan)
                {
                    hint.Set("Bấm góc bản lề, phía cửa mở");
                    PromptPointResult point = ed.GetPoint(new PromptPointOptions("\nBấm gần góc bản lề, phía cửa mở"));
                    if (point.Status != PromptStatus.OK)
                    {
                        return null;
                    }

                    Point3d p = point.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    hinge = new Vector2(p.X, p.Y);
                }
            }

            Database db = ed.Document.Database;
            List<DoorSampleShape> shapes = db.Run(tr => DoorSampleReader.Read(tr, picked.Value.GetObjectIds()));
            DoorSample? sample = DoorSamples.Normalize(view, shapes, hinge);
            if (sample is null || sample.Width < 1 || (view != DoorViewKind.Plan && sample.Height < 1))
            {
                ed.WriteMessage("\nTP-Arch: không đọc được nét mẫu (cần đường / polyline / cung / hatch).");
                return null;
            }

            // Hatch giữ đúng mẫu / góc / mật độ như mẫu vẽ, chỉ đưa layer + nét về ⚙ (ảnh 30/11 — tự khớp vật liệu theo tên mẫu đã gán nhầm kính GOST_GLASS thành "BT lót").
            if (view != DoorViewKind.Plan && SingleDynamic(db, picked.Value.GetObjectIds()) is ObjectId one && DoorDynamicSamples.Measure(db, one) is DoorSampleDynamic dynamic)
            {
                // DV4: mẫu là MỘT block động → vẽ bằng chính block đó, đổi tham số theo cỡ cửa (nét đã bung vẫn giữ cho ảnh xem trước / bản vẽ không có block).
                sample.Dynamic = dynamic;
                string size = (dynamic.WidthParam.Length > 0 ? "rộng = " + dynamic.WidthParam : "rộng: không có tham số")
                    + ", " + (dynamic.HeightParam.Length > 0 ? "cao = " + dynamic.HeightParam : "cao: không có tham số");
                ed.WriteMessage($"\nTP-Arch: mẫu là block động {dynamic.Block} ({size}).");
            }

            return sample;
        }

        /// <summary>Vùng chọn chỉ có MỘT nét / hatch / bản chèn và đó là bản chèn block động → mã của nó; khác → null.</summary>
        private static ObjectId? SingleDynamic(Database db, IEnumerable<ObjectId> ids) => db.Run(tr =>
        {
            var drawn = new List<Entity>();
            foreach (ObjectId id in ids)
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity && (entity is Curve || entity is Hatch || entity is BlockReference))
                {
                    drawn.Add(entity);
                }
            }

            return drawn.Count == 1 && drawn[0] is BlockReference reference && reference.IsDynamicBlock ? reference.ObjectId : (ObjectId?)null;
        });
    }
}
