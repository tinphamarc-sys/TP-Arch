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
    /// (chữ / dim bỏ qua, hatch nhận) → mặt bằng thêm điểm gần góc bản lề phía cửa mở → chuẩn hóa → hatch nhận vật liệu ⚙ Tiêu chuẩn (lựa chọn đã nhớ / trùng mẫu hatch; còn lạ thì
    /// hỏi, chữ tắt ≤ 3 chữ từ mã vật liệu). Nét mẫu KHÔNG bị sửa. null = Esc / không đọc được (đã báo trên dòng lệnh).
    /// </summary>
    public static class DoorSamplePicker
    {
        public static string Label(string view) => view == DoorViewKind.Plan ? "mặt bằng" : view == DoorViewKind.Section ? "mặt cắt" : "mặt đứng";

        /// <param name="remembered">Mẫu hatch → id vật liệu đã chọn (đọc + ghi thêm); <paramref name="rememberedChanged"/> = có lựa chọn mới cần lưu.</param>
        public static DoorSample? Pick(Editor ed, string view, IReadOnlyList<MaterialDefinition>? materials, IDictionary<string, string> remembered, out bool rememberedChanged)
        {
            rememberedChanged = false;
            PromptSelectionResult picked = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = $"\nQuét chọn nét mẫu {Label(view)} của cửa (chữ, dim bỏ qua)" });
            if (picked.Status != PromptStatus.OK || picked.Value.Count == 0)
            {
                return null;
            }

            Vector2? hinge = null;
            if (view == DoorViewKind.Plan)
            {
                PromptPointResult point = ed.GetPoint(new PromptPointOptions("\nBấm gần góc bản lề, phía cửa mở"));
                if (point.Status != PromptStatus.OK)
                {
                    return null;
                }

                Point3d p = point.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                hinge = new Vector2(p.X, p.Y);
            }

            Database db = ed.Document.Database;
            List<DoorSampleShape> shapes = db.Run(tr => DoorSampleReader.Read(tr, picked.Value.GetObjectIds()));
            DoorSample? sample = DoorSamples.Normalize(view, shapes, hinge);
            if (sample is null || sample.Width < 1 || (view != DoorViewKind.Plan && sample.Height < 1))
            {
                ed.WriteMessage("\nTP-Arch: không đọc được nét mẫu (cần đường / polyline / cung / hatch).");
                return null;
            }

            List<MaterialDefinition> list = (materials ?? new List<MaterialDefinition>()).Where(m => m != null).ToList();
            var known = new Dictionary<string, string>(remembered, System.StringComparer.OrdinalIgnoreCase);
            foreach (string pattern in DoorSamples.AssignMaterials(sample, list, known))
            {
                if (AskHatchMaterial(ed, pattern, list) is string chosen)
                {
                    DoorSamples.SetMaterial(sample, pattern, chosen);
                    remembered[pattern] = chosen;
                    rememberedChanged = true;
                }
            }

            return sample;
        }

        /// <summary>Hỏi vật liệu cho một mẫu hatch lạ: từ khóa = 3 chữ đầu mã vật liệu (trùng → chữ cuối thành số); Enter / Esc = giữ mẫu gốc (null).</summary>
        private static string? AskHatchMaterial(Editor ed, string pattern, List<MaterialDefinition> materials)
        {
            var choices = new List<(string Letter, MaterialDefinition Material)>();
            foreach (MaterialDefinition material in materials.Where(m => m.HasHatch))
            {
                string code = new string((material.Code ?? string.Empty).ToUpperInvariant().Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')).ToArray());
                if (code.Length == 0 || !char.IsLetter(code[0]))
                {
                    continue;
                }

                string letter = code.Length > 3 ? code.Substring(0, 3) : code;
                for (int k = 2; choices.Any(c => c.Letter == letter) && k < 10; k++)
                {
                    letter = (letter.Length >= 3 ? letter.Substring(0, 2) : letter) + k.ToString(CultureInfo.InvariantCulture);
                }

                if (choices.All(c => c.Letter != letter) && choices.Count < 20)
                {
                    choices.Add((letter, material));
                }
            }

            if (choices.Count == 0)
            {
                return null;
            }

            var ask = new PromptKeywordOptions($"\nHatch \"{pattern}\" chưa có vật liệu — chọn vật liệu (Enter = giữ mẫu gốc)") { AllowNone = true, AppendKeywordsToMessage = true };
            foreach ((string letter, MaterialDefinition material) in choices)
            {
                ask.Keywords.AddKey(letter, letter, material.Name);
            }

            PromptResult answer = ed.GetKeywords(ask);
            return answer.Status == PromptStatus.OK ? choices.FirstOrDefault(c => c.Letter == answer.StringResult).Material?.Id : null;
        }
    }
}
