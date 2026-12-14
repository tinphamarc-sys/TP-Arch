using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Gắn BLOCK ĐỘNG của bạn / công ty vào model cửa (ADR-0011 I8a, spec interop "Ghi chú I8a"): bấm một block động đã chèn trong bản vẽ → tool dò
    /// tham số rộng / góc mở / lật bản lề / lật hướng mở + thuộc tính tên / kích thước → người dùng xác nhận / sửa bảng ánh xạ → chép NGUYÊN định
    /// nghĩa block động vào thư viện (giữ tham số động). Mở từ cửa sổ Thư viện cửa (nút "Gắn block động…").
    /// </summary>
    public sealed partial class WallCommands
    {
        private const string MapOk = "OK";
        private const string MapWidth = "Width";
        private const string MapAngle = "Angle";
        private const string MapHinge = "Hinge";
        private const string MapSwing = "Swing";
        private const string MapName = "Name";
        private const string MapSize = "Size";

        /// <summary>Trả về id model đã gắn (null nếu hủy).</summary>
        private static string? AttachDynamicBlock(Editor ed, Database db, ProjectSettings settings, string? modelId)
        {
            var pick = new PromptEntityOptions("\nBấm block cửa ĐỘNG đã chèn trong bản vẽ (block của bạn / công ty)");
            pick.SetRejectMessage("\nChỉ chọn block.");
            pick.AddAllowedClass(typeof(BlockReference), false);
            PromptEntityResult picked = ed.GetEntity(pick);
            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            string blockName = string.Empty;
            List<DynamicParameterInfo> parameters = new List<DynamicParameterInfo>();
            List<string> attributes = new List<string>();
            bool dynamic = db.Run(tr =>
            {
                var reference = (BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                blockName = Fingerprints.EffectiveName(tr, reference);
                if (!reference.IsDynamicBlock)
                {
                    return false;
                }

                parameters = DynamicBlocks.Parameters(reference);
                var definition = (BlockTableRecord)tr.GetObject(reference.DynamicBlockTableRecord, OpenMode.ForRead);
                foreach (ObjectId id in definition)
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition attribute && !attribute.Constant)
                    {
                        attributes.Add(attribute.Tag);
                    }
                }

                return true;
            });

            if (!dynamic)
            {
                ed.WriteMessage($"\nTP-Arch: block \"{blockName}\" không phải block động — dùng \"Gắn block từ nét vẽ…\" (block thường co giãn theo B).");
                return null;
            }

            ed.WriteMessage($"\nTP-Arch: block động \"{blockName}\" — tham số: "
                + (parameters.Count == 0 ? "(không có)" : string.Join(", ", parameters.Select(p => $"{p.Name} [{KindLabel(p.Kind)}]")))
                + (attributes.Count == 0 ? string.Empty : "; thuộc tính: " + string.Join(", ", attributes)) + ".");
            DoorBlockMap map = DynamicDoors.Suggest(parameters, attributes);
            if (!EditMap(ed, map, parameters, attributes))
            {
                return null;
            }

            var warnings = new List<string>();
            DoorLibrary library = WallsRuntime.Library.Load(warnings);
            PrintWarnings(ed, warnings);
            DoorModel? model = library.Find(modelId);
            string? name = model?.Name ?? AskName(ed, library.UniqueName(blockName));
            if (name is null)
            {
                return null;
            }

            try
            {
                DoorBlocks.ExportDefinition(db, blockName, WallsRuntime.Library.BlockFile(blockName));
            }
            catch (System.Exception ex) when (ex is ArgumentException || ex is Autodesk.AutoCAD.Runtime.Exception || ex is System.IO.IOException)
            {
                ed.WriteMessage($"\nTP-Arch: không lưu được block \"{blockName}\" vào thư viện — {ex.Message}");
                return null;
            }

            DynamicParameterInfo? width = parameters.FirstOrDefault(p => DynamicDoors.Is(p.Name, map.WidthParam));
            if (model is null)
            {
                model = DoorModel.FromTemplate(WallsRuntime.CurrentOpening(settings), library.UniqueName(name));
                if (width != null && width.Value > 0)
                {
                    model.Width = Math.Round(width.Value, 1);
                }

                library.Models.Add(model);
            }

            model.Style.BlockName = blockName;
            model.Style.BlockBaseWidth = width != null && width.Value > 0 ? width.Value : model.Width > 0 ? model.Width : 900;
            model.Style.Dynamic = map.Clone();
            warnings.Clear();
            WallsRuntime.Library.Save(library, warnings);
            PrintWarnings(ed, warnings);
            ed.WriteMessage($"\nTP-Arch: model \"{model.Name}\" dùng block động \"{blockName}\" ({map.Describe()}). Quy ước: gốc block = mép ô cửa phía "
                + "BẢN LỀ trên mặt tường phía cửa MỞ, X dọc ô cửa, Y ra phía mở, tham số rộng kéo về +X (hướng dẫn: docs/user-guide/block-dong-cua.md).");
            return model.Id;
        }

        /// <summary>Hiện bảng ánh xạ; Enter = đồng ý, chọn mục để gõ tên khác (Enter trống = bỏ). ESC = hủy.</summary>
        private static bool EditMap(Editor ed, DoorBlockMap map, IReadOnlyList<DynamicParameterInfo> parameters, IReadOnlyList<string> attributes)
        {
            while (true)
            {
                var options = new PromptKeywordOptions($"\nÁnh xạ: {map.Describe()}")
                {
                    AllowNone = true,
                    AppendKeywordsToMessage = true,
                };
                options.Keywords.AddKey(MapOk, "D", "Đồng ý");
                options.Keywords.AddKey(MapWidth, "R", "Rộng");
                options.Keywords.AddKey(MapAngle, "G", "Góc mở");
                options.Keywords.AddKey(MapHinge, "B", "Bản lề");
                options.Keywords.AddKey(MapSwing, "H", "Hướng mở");
                options.Keywords.AddKey(MapName, "T", "Tên");
                options.Keywords.AddKey(MapSize, "K", "Kích thước");
                options.Keywords.Default = MapOk;
                PromptResult choice = ed.GetKeywords(options);
                if (choice.Status == PromptStatus.None || (choice.Status == PromptStatus.OK && choice.StringResult == MapOk))
                {
                    if (map.WidthParam.Length == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: chưa có tham số rộng — cửa sẽ co giãn đều theo B như block thường.");
                    }

                    return true;
                }

                if (choice.Status != PromptStatus.OK)
                {
                    return false;
                }

                bool attribute = choice.StringResult == MapName || choice.StringResult == MapSize;
                IEnumerable<string> names = attribute ? attributes : parameters.Select(p => p.Name);
                var input = new PromptStringOptions($"\nTên {(attribute ? "thuộc tính" : "tham số")} ({string.Join(", ", names)}; Enter trống = không dùng): ")
                {
                    AllowSpaces = true,
                };
                PromptResult typed = ed.GetString(input);
                if (typed.Status != PromptStatus.OK)
                {
                    continue;
                }

                string value = (typed.StringResult ?? string.Empty).Trim();
                if (value.Length > 0 && !names.Any(n => DynamicDoors.Is(n, value)))
                {
                    ed.WriteMessage($"\nTP-Arch: block không có \"{value}\".");
                    continue;
                }

                string exact = names.FirstOrDefault(n => DynamicDoors.Is(n, value)) ?? string.Empty;
                switch (choice.StringResult)
                {
                    case MapWidth:
                        map.WidthParam = exact;
                        break;
                    case MapAngle:
                        map.AngleParam = exact;
                        break;
                    case MapHinge:
                        map.HingeParam = exact;
                        break;
                    case MapSwing:
                        map.SwingParam = exact;
                        break;
                    case MapName:
                        map.NameAttribute = exact;
                        break;
                    case MapSize:
                        map.SizeAttribute = exact;
                        break;
                }
            }
        }

        private static string KindLabel(DynamicParameterKind kind)
        {
            switch (kind)
            {
                case DynamicParameterKind.Distance:
                    return "khoảng cách";
                case DynamicParameterKind.Angle:
                    return "góc";
                case DynamicParameterKind.Flip:
                    return "lật";
                default:
                    return "khác";
            }
        }
    }
}
