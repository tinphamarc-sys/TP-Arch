using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_SECTION_SYMBOL — gắn BLOCK ĐỘNG ký hiệu mặt cắt của công ty (ADR-0011 I8d, spec interop "Ghi chú I8d"): bấm block động đã chèn trong bản
    /// vẽ → tool dò tham số dài / lật + thuộc tính ký hiệu → người dùng xác nhận / sửa bảng ánh xạ → lưu vào khung công trình → mọi đường cắt vẽ lại
    /// bằng block đó (⟳). "Bỏ" → về đường cắt của tool.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string CutOk = "OK";
        private const string CutLength = "Length";
        private const string CutFlip = "Flip";
        private const string CutName = "Name";
        private const string CutNameEnd = "NameEnd";
        private const string CutSide = "Side";
        private const string CutRemove = "Remove";

        [CommandMethod(ProjectCommandNames.SectionSymbol, CommandFlags.Modal)]
        public void SectionSymbol()
        {
            Run("gắn ký hiệu mặt cắt", (doc, ed, service) =>
            {
                Database db = doc.Database;
                var pick = new PromptEntityOptions("\nBấm block ĐỘNG ký hiệu mặt cắt của công ty đã chèn trong bản vẽ (Bỏ = dùng đường cắt của tool)")
                {
                    AppendKeywordsToMessage = true,
                };
                pick.Keywords.Add(CutRemove, "Bo", "Bỏ");
                pick.SetRejectMessage("\nChỉ chọn block.");
                pick.AddAllowedClass(typeof(BlockReference), false);
                PromptEntityResult picked = ed.GetEntity(pick);
                ProjectModel stored = service.GetCurrent();
                if ((picked.Status == PromptStatus.Keyword || picked.Status == PromptStatus.OK)
                    && db.Run(tr => ViewReader.All(tr, db).Cuts.Count(c => HasUnsyncedCut(tr, (BlockReference)tr.GetObject(c.Id, OpenMode.ForRead)))) is int pending
                    && pending > 0)
                {
                    // Đổi kiểu ký hiệu sẽ vẽ lại đường cắt → mất sửa chưa quét (ADR-0011 nguyên tắc 4).
                    ed.WriteMessage($"\nTP-Arch: {pending} đường cắt có sửa chưa quét (file đối tác?) — tab Đối tác › Quét file đang mở rồi áp trước khi đổi ký hiệu.");
                    return;
                }

                if (picked.Status == PromptStatus.Keyword)
                {
                    stored.SectionCutBlock = new SectionCutBlockMap();
                    if (service.Pending != null)
                    {
                        service.Pending.SectionCutBlock = new SectionCutBlockMap();
                    }

                    WriteAndRefresh(doc, ed, stored);
                    ed.WriteMessage("\nTP-Arch: đường cắt dùng lại ký hiệu của tool.");
                    service.RaiseChanged();
                    return;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                string blockName = string.Empty;
                var parameters = new List<DynamicParameterInfo>();
                var attributes = new List<string>();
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
                    ed.WriteMessage($"\nTP-Arch: block \"{blockName}\" không phải block động (cần tham số dài để kéo theo đường cắt).");
                    return;
                }

                ed.WriteMessage($"\nTP-Arch: block động \"{blockName}\" — tham số: "
                    + (parameters.Count == 0 ? "(không có)" : string.Join(", ", parameters.Select(p => $"{p.Name} [{CutKindLabel(p.Kind)}]")))
                    + (attributes.Count == 0 ? string.Empty : "; thuộc tính: " + string.Join(", ", attributes)) + ".");
                SectionCutBlockMap map = SectionCutBlocks.Suggest(blockName, parameters, attributes);
                if (!EditCutMap(ed, map, parameters, attributes))
                {
                    return;
                }

                stored.SectionCutBlock = map.Clone();
                if (service.Pending != null)
                {
                    service.Pending.SectionCutBlock = map.Clone();
                }

                WriteAndRefresh(doc, ed, stored); // mọi đường cắt đổi sang block công ty, khung mặt cắt cắt lại
                ed.WriteMessage($"\nTP-Arch: đường cắt dùng block \"{blockName}\" ({map.Describe()}). Quy ước: gốc block = điểm ĐẦU đường cắt, X dọc "
                    + "đường cắt về điểm cuối, tham số dài kéo về +X. Kéo tay nắm / bấm lật / sửa ký hiệu bằng AutoCAD → mặt cắt cập nhật theo.");
                service.RaiseChanged();
            });
        }

        /// <summary>Hiện bảng ánh xạ; Enter = đồng ý, chọn mục để gõ tên khác (Enter trống = bỏ), đổi phía nhìn mặc định. ESC = hủy.</summary>
        private static bool EditCutMap(Editor ed, SectionCutBlockMap map, IReadOnlyList<DynamicParameterInfo> parameters, IReadOnlyList<string> attributes)
        {
            while (true)
            {
                var options = new PromptKeywordOptions($"\nÁnh xạ: {map.Describe()}")
                {
                    AllowNone = true,
                    AppendKeywordsToMessage = true,
                };
                // Chữ tắt khác nhau (O / D / L / K / C / P) — gõ một chữ là chọn đúng mục.
                options.Keywords.Add(CutOk, "Ok", "Ok (đồng ý)");
                options.Keywords.Add(CutLength, "Dai", "Dài");
                options.Keywords.Add(CutFlip, "Lat", "Lật");
                options.Keywords.Add(CutName, "Kyhieu", "Ký hiệu");
                options.Keywords.Add(CutNameEnd, "Cuoi", "Ký hiệu đầu Cuối");
                options.Keywords.Add(CutSide, "Phianhin", "Phía nhìn");
                options.Keywords.Default = CutOk;
                PromptResult choice = ed.GetKeywords(options);
                if (choice.Status == PromptStatus.None || (choice.Status == PromptStatus.OK && choice.StringResult == CutOk))
                {
                    if (map.LengthParam.Length == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: chưa có tham số dài — đường cắt giữ chiều dài mặc định của block (khung mặt cắt vẫn theo chiều dài bạn bấm).");
                    }

                    return true;
                }

                if (choice.Status != PromptStatus.OK)
                {
                    return false;
                }

                if (choice.StringResult == CutSide)
                {
                    map.LooksLeft = !map.LooksLeft;
                    continue;
                }

                bool attribute = choice.StringResult == CutName || choice.StringResult == CutNameEnd;
                IEnumerable<string> names = attribute ? attributes : parameters.Select(p => p.Name);
                var input = new PromptStringOptions($"\nTên {(attribute ? "thuộc tính" : "tham số")} ({string.Join(", ", names)}; Enter trống = không dùng): ")
                {
                    AllowSpaces = true,
                };
                PromptResult typed = ed.GetString(input);
                if (typed.Status == PromptStatus.Cancel)
                {
                    return false; // ESC = hủy lệnh
                }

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
                    case CutLength:
                        map.LengthParam = exact;
                        break;
                    case CutFlip:
                        map.FlipParam = exact;
                        break;
                    case CutName:
                        map.NameAttribute = exact;
                        break;
                    case CutNameEnd:
                        map.NameEndAttribute = exact;
                        break;
                }
            }
        }

        /// <summary>Đường cắt có chữ / tham số động sửa mà chưa đồng bộ (cùng handle, khác vân tay).</summary>
        private static bool HasUnsyncedCut(Transaction tr, BlockReference reference) =>
            ViewUpdater.HasPendingText(tr, reference) || ViewUpdater.HasPendingDynamic(tr, reference);

        private static string CutKindLabel(DynamicParameterKind kind)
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
