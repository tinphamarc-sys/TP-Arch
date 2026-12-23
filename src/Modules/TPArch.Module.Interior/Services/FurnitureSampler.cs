using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using TPArch.UI.Feedback;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Lấy hình trên bản vẽ làm mẫu đồ (spec furniture-free-place "Lấy mẫu"): bấm MỘT hình (block, polyline kín) hoặc kéo khung quanh 1–3 hình; xong lần chọn là lấy ngay, không cần Enter. Chỉ đọc, nét gốc
    /// không bị sửa. Đọc theo hệ trục người dùng (UCS xoay vẫn ra hình thẳng).
    /// </summary>
    internal static class FurnitureSampler
    {
        private const string ToastGroup = "furniture-sample";

        /// <summary>Nhiều nét hơn = quét nhầm cả bản vẽ.</summary>
        private const int MaxShapes = 1500;

        /// <summary>Lần chọn vừa rồi không trúng gì (ERRNO 7) — khác với người dùng bấm Enter / Space (ERRNO 52).</summary>
        private static bool Missed()
        {
            try
            {
                return Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("ERRNO"), System.Globalization.CultureInfo.InvariantCulture) == 7;
            }
            catch (System.Exception)
            {
                return false; // không biết chắc: thôi lấy mẫu, không giữ người dùng trong vòng hỏi
            }
        }

        /// <returns>Mỗi đối tượng đã chọn một nhóm nét; Esc → null.</returns>
        public static List<IReadOnlyList<DoorSampleShape>>? Pick(Editor ed, string hint)
        {
            Database db = ed.Document.Database;
            using (CursorHint.Show(ed, hint))
            {
                while (true)
                {
                    var options = new PromptSelectionOptions { MessageForAdding = "\n" + hint, SingleOnly = true };
                    PromptSelectionResult picked = ed.GetSelection(options);
                    if (picked.Status == PromptStatus.Cancel)
                    {
                        return null;
                    }

                    if (picked.Status != PromptStatus.OK || picked.Value is null || picked.Value.Count == 0)
                    {
                        if (picked.Status == PromptStatus.Error && Missed())
                        {
                            continue; // bấm trượt / khung không trúng gì: hỏi lại
                        }

                        return null; // Enter / Space = thôi
                    }

                    ObjectId[] ids = picked.Value.GetObjectIds();
                    Matrix3d toUcs = ed.CurrentUserCoordinateSystem.Inverse();
                    bool alone = false;
                    List<IReadOnlyList<DoorSampleShape>> parts = db.Run(tr =>
                    {
                        var result = new List<IReadOnlyList<DoorSampleShape>>();
                        int total = 0;
                        foreach (ObjectId id in ids)
                        {
                            if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity && total <= MaxShapes)
                            {
                                alone = ids.Length == 1 && entity is Curve curve && !curve.Closed;
                                List<DoorSampleShape> shapes = DoorSampleReader.Read(tr, entity, toUcs);
                                total += shapes.Count;
                                result.Add(shapes);
                            }
                        }

                        return result;
                    });
                    int count = parts.Sum(p => p.Count);
                    if (alone)
                    {
                        Toasts.Info("Món vẽ bằng nét rời — kéo khung quanh cả hình", group: ToastGroup);
                        continue;
                    }

                    if (count == 0)
                    {
                        Toasts.Info("Không có nét để lấy (chữ, dim bỏ qua)", group: ToastGroup);
                        continue;
                    }

                    if (count > MaxShapes)
                    {
                        Toasts.Info("Nhiều nét quá — kéo khung nhỏ hơn", group: ToastGroup);
                        continue;
                    }

                    return parts;
                }
            }
        }
    }
}
