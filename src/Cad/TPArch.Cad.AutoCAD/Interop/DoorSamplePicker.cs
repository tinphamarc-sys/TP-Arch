using System;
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

        /// <summary>
        /// Ô chọn nhanh thư viện cửa TP_Doors cạnh mini panel (module Tường đăng ký — spec walls/door-folder-library.md câu 4): (mặt, báo mẫu đã chọn) → vật đóng ô.
        /// Mở cùng lúc với dòng lệnh quét / bấm nét: chọn hình trong ô = hủy lời nhắc chọn trên bản vẽ và dùng mẫu thư viện (bản chép).
        /// </summary>
        public static Func<string, Action<DoorSample>, IDisposable?>? Library { get; set; }

        /// <param name="useLibrary">false = chỉ chọn trên bản vẽ (thêm mẫu từ chính cửa sổ Thư viện).</param>
        public static DoorSample? Pick(Editor ed, string view, bool useLibrary = true)
        {
            DoorSample? chosen = null;
            IDisposable? library = null;
            try
            {
                try
                {
                    library = !useLibrary ? null : Library?.Invoke(view, sample =>
                    {
                        if (chosen != null)
                        {
                            return; // bấm hai lần / nháy đúp: chỉ hủy lời nhắc MỘT lần (Ctrl+C thứ hai sẽ hủy lời nhắc kế tiếp của lệnh)
                        }

                        chosen = sample;
                        library?.Dispose(); // đóng ô trước — không nhận thêm lần bấm
                        ed.Document.SendStringToExecute("\x03", true, false, false); // hủy lời nhắc chọn nét đang chờ → Pick trả mẫu thư viện
                    });
                }
                catch (System.Exception ex)
                {
                    library = null; // ô chọn nhanh lỗi (thư mục, cửa sổ) → vẫn chọn trên bản vẽ như cũ
                    ed.WriteMessage($"\nTP-Arch: không mở được thư viện cửa ({ex.Message}) — bấm / quét nét trên bản vẽ.");
                }

                return PickOnDrawing(ed, view, () => chosen, () => library?.Dispose());
            }
            finally
            {
                library?.Dispose();
            }
        }

        private static DoorSample? PickOnDrawing(Editor ed, string view, Func<DoorSample?> chosen, Action closeLibrary)
        {
            PromptSelectionResult picked;
            ObjectId[] before = new ObjectId[0]; // vùng chọn sẵn lúc vào lệnh (cửa đang sửa) — trả lại khi thôi quét
            Vector2? hinge = null;
            bool dynamicMode = false; // mặc định quét nét thường (người dùng 30/11); D trên dòng lệnh = lấy block động
            string plainHint = $"Bấm / quét nét mẫu {Label(view)}, Enter xong";
            using (CursorHint hint = CursorHint.Show(ed, plainHint)) // chữ nhắc theo con trỏ (30/11)
            {
                var options = new PromptSelectionOptions();
                if (view != DoorViewKind.Plan)
                {
                    options.Keywords.AddKey("Dynamic", "D", "Block động");
                    options.KeywordInput += (sender, e) =>
                    {
                        dynamicMode = !dynamicMode;
                        hint.Set(dynamicMode ? "Chọn MỘT block động, Enter xong" : plainHint);
                        ed.WriteMessage(dynamicMode
                            ? "\nTP-Arch: lấy BLOCK ĐỘNG — tool đổi tham số Rộng / Cao theo từng cửa (D lần nữa = quét nét thường)."
                            : "\nTP-Arch: quét nét thường (D = lấy block động).");
                    };
                }

                options.MessageForAdding = $"\nBấm / quét nét mẫu {Label(view)} của cửa" + (view == DoorViewKind.Plan ? " (chữ, dim bỏ qua)" : " (dim bỏ qua)")
                    + (view != DoorViewKind.Plan ? " " + options.Keywords.GetDisplayString(true) : string.Empty);
                // Lệnh gọi có UsePickSet (giữ cửa đang sửa): bỏ vùng chọn sẵn trước khi quét — không thì GetSelection lấy luôn block cửa đang chọn làm mẫu, không cho quét
                // (người dùng 11/12: "bấm vào mặt đứng thì tool tự lấy cái cửa mặt bằng đưa vào mặt đứng luôn"). Lệnh tự chọn lại cửa khi xong.
                PromptSelectionResult implied = ed.SelectImplied();
                before = implied.Status == PromptStatus.OK && implied.Value != null ? implied.Value.GetObjectIds() : new ObjectId[0];
                ed.SetImpliedSelection(new ObjectId[0]);
                picked = ed.GetSelection(options);
                closeLibrary(); // chọn xong trên bản vẽ (hoặc đã chọn trong ô) → đóng ô chọn nhanh trước lời nhắc góc bản lề
                if (chosen() is DoorSample fromLibrary)
                {
                    ed.WriteMessage($"\nTP-Arch: lấy mẫu {Label(view)} từ thư viện cửa.");
                    return fromLibrary;
                }

                if (picked.Status != PromptStatus.OK || picked.Value.Count == 0)
                {
                    Restore(ed, before); // Esc: cửa đang sửa vẫn được chọn như trước
                    return null;
                }

                if (view == DoorViewKind.Plan)
                {
                    hint.Set("Bấm góc bản lề, phía cửa mở");
                    PromptPointResult point = ed.GetPoint(new PromptPointOptions("\nBấm gần góc bản lề, phía cửa mở"));
                    if (point.Status != PromptStatus.OK)
                    {
                        Restore(ed, before);
                        return null;
                    }

                    Point3d p = point.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    hinge = new Vector2(p.X, p.Y);
                }
            }

            Database db = ed.Document.Database;
            List<DoorSampleShape> shapes = db.Run(tr => DoorSampleReader.Read(tr, picked.Value.GetObjectIds(), notes: true)); // giữ chữ / ký hiệu người dùng (10/12)
            DoorSample? sample = DoorSamples.Normalize(view, shapes, hinge);
            if (sample is null || sample.Width < 1 || (view != DoorViewKind.Plan && sample.Height < 1))
            {
                ed.WriteMessage("\nTP-Arch: không đọc được nét mẫu (cần đường / polyline / cung / hatch).");
                Restore(ed, before);
                return null;
            }

            // Hatch giữ đúng mẫu / góc / mật độ như mẫu vẽ, chỉ đưa layer + nét về ⚙ (ảnh 30/11 — tự khớp vật liệu theo tên mẫu đã gán nhầm kính GOST_GLASS thành "BT lót").
            if (!dynamicMode)
            {
                return sample; // nét thường: block (kể cả block động) bung thành nét như trước DV4
            }

            if (SingleDynamic(db, picked.Value.GetObjectIds()) is ObjectId one && DoorDynamicSamples.Measure(db, one) is DoorSampleDynamic dynamic)
            {
                // DV4: mẫu là MỘT block động → vẽ bằng chính block đó, đổi tham số theo cỡ cửa (nét đã bung vẫn giữ cho ảnh xem trước / bản vẽ không có block).
                sample.Dynamic = dynamic;
                string size = (dynamic.WidthParam.Length > 0 ? "rộng = " + dynamic.WidthParam : "rộng: không có tham số")
                    + ", " + (dynamic.HeightParam.Length > 0 ? "cao = " + dynamic.HeightParam : "cao: không có tham số");
                ed.WriteMessage($"\nTP-Arch: mẫu là block động {dynamic.Block} ({size}).");
            }
            else
            {
                ed.WriteMessage("\nTP-Arch: vùng chọn không phải MỘT block động — dùng nét đã quét như mẫu thường.");
            }

            return sample;
        }

        /// <summary>Vùng chọn chỉ có MỘT nét / hatch / bản chèn và đó là bản chèn block động → mã của nó; khác → null.</summary>
        /// <summary>Chọn lại vùng chọn lúc vào lệnh (cửa đang sửa) khi thôi quét mẫu — mini panel giữ đúng cửa.</summary>
        private static void Restore(Editor ed, ObjectId[] ids)
        {
            if (ids.Length == 0)
            {
                return;
            }

            try
            {
                ed.SetImpliedSelection(ids.Where(id => !id.IsErased).ToArray());
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không chọn lại được: người dùng bấm lại cửa.
            }
        }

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
