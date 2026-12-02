using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// <c>TPA_DOOR_SAMPLE</c> — chọn mẫu một mặt cửa trên bản vẽ (spec <c>docs/specs/walls/door-views.md</c>, chặng DV3): bấm ô mẫu trên mini panel cửa → quét nét mẫu người dùng vẽ sẵn
    /// (chữ / dim bỏ qua, hatch nhận) → mặt bằng thêm một điểm gần góc bản lề phía cửa mở → tool chuẩn hóa (khung bao = ô cửa), nhận vật liệu cho hatch (hỏi hatch lạ, nhớ trên máy)
    /// → ghi vào kiểu cửa (Đồng bộ) hoặc ô này (Riêng) → vẽ lại mọi bộ triển khai. Nét mẫu KHÔNG bị sửa. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {

        /// <summary>Bề rộng ô cửa bấm khi gõ lệnh trực tiếp (mã theo cỡ — 30/11).</summary>
        private static double _typedWidth;

        [CommandMethod(ProjectCommandNames.DoorSample)]
        public void DoorSampleCommand()
        {
            Run("chọn mẫu cửa", (doc, ed, service) =>
            {
                PartnerOpeningPanelHost? panel = ProjectRuntime.PartnerOpeningPanel;
                (string Key, string Block, string View)? asked = panel != null && ReferenceEquals(panel.Owner, doc) ? panel.TakeSampleRequest() : null;
                _typedWidth = 0;
                if (!((asked ?? AskDoorAndView(ed)) is (string Key, string Block, string View) request))
                {
                    return; // gõ lệnh trực tiếp: chưa bấm cửa / Esc
                }

                string label = DoorSamplePicker.Label(request.View);
                DoorSample? sample = DoorSamplePicker.Pick(ed, request.View);
                if (sample is null)
                {
                    return;
                }

                if (XrefDoorEdits.IsKey(request.Key))
                {
                    ApplyXrefDoors(doc, ed, service, panel, new[] { (request.Key, new PartnerOpeningPatch { SampleView = request.View, Sample = sample }) }); // cửa trong xref (02/12)
                    return;
                }

                Database db = doc.Database;
                PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db));
                string block = request.Block;
                if (block.StartsWith(PartnerRooms.ManualPrefix, StringComparison.Ordinal)
                    && !PartnerRooms.TryParseOpeningId(PartnerRooms.OpeningIdPrefix + request.Key, partner, out _, out block))
                {
                    return; // ô tự thêm đã bị xóa
                }

                double width = panel != null && asked != null ? panel.Width : _typedWidth;
                PartnerOpeningState before = PartnerOpeningEdits.Current(partner, request.Key, block, width);
                sample.ForHeight = request.View == DoorViewKind.Plan ? 0 : before.Height; // cửa cùng cao lúc gán → block gốc <Mã>_CUA_<mã>_<mặt>
                PartnerOpeningEdits.Apply(partner, request.Key, block, new PartnerOpeningPatch { SampleView = request.View, Sample = sample });
                int redrawn = SavePartnerAndRedraw(db, service, partner, out List<string> warnings);
                if (panel != null)
                {
                    Reload(panel, doc, partner, request.Key, block);
                }

                PartnerOpeningState state = PartnerOpeningEdits.Current(partner, request.Key, block, width);
                string scope = state.Manual ? string.Empty : state.Own ? " (riêng ô này)" : " (mọi ô cùng mẫu)";
                ReportPartner(ed, $"{state.Code}: mẫu {label} {sample.Width:0} × {(request.View == DoorViewKind.Plan ? sample.Depth : sample.Height):0}{scope}", redrawn, warnings);
            });
        }

        /// <summary>
        /// Gõ lệnh trực tiếp (không qua ô mẫu của panel): bấm cửa nền đối tác trên hình triển khai (kể cả nét trong block mặt cắt / block mẫu cửa) → chọn mặt. null = Esc / không phải cửa.
        /// </summary>
        private static (string Key, string Block, string View)? AskDoorAndView(Editor ed)
        {
            Database db = ed.Document.Database;
            while (true)
            {
                PromptNestedEntityResult hit = ed.GetNestedEntity(new PromptNestedEntityOptions("\nBấm cửa trên hình triển khai"));
                if (hit.Status != PromptStatus.OK)
                {
                    return null;
                }

                string? id = db.Run(tr =>
                {
                    // Nét trong cùng → các block chứa nó (block mẫu cửa, block mặt cắt): lấy thẻ nguồn "opening" đầu tiên gặp.
                    foreach (ObjectId candidate in new[] { hit.ObjectId }.Concat(hit.GetContainers()))
                    {
                        if (!candidate.IsErased && DeployRepresentation.Read(tr.GetObject(candidate, OpenMode.ForRead)) is DeployTag tag && tag.SourceKind == "opening")
                        {
                            return tag.SourceId;
                        }
                    }

                    return null;
                });
                PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db));
                string block = string.Empty;
                string key = string.Empty;
                if (id != null && db.Run(tr => XrefDoorState(tr, db, id)) != null)
                {
                    key = XrefDoorEdits.Key(id); // cửa trong xref (02/12)
                }
                else if (id is null || !PartnerRooms.TryParseOpeningId(id, partner, out key, out block, out _typedWidth))
                {
                    ed.WriteMessage("\nTP-Arch: đó không phải cửa nền đối tác / cửa xref trên hình triển khai — bấm lại (Esc thoát).");
                    continue;
                }

                var ask = new PromptKeywordOptions("\nMặt cửa") { AllowNone = true, AppendKeywordsToMessage = true };
                ask.Keywords.AddKey("Plan", "B", "Mặt bằng");
                ask.Keywords.AddKey("Elevation", "D", "Mặt đứng");
                ask.Keywords.AddKey("Section", "C", "Mặt cắt");
                ask.Keywords.Default = "Elevation";
                PromptResult answer = ed.GetKeywords(ask);
                if (answer.Status != PromptStatus.OK && answer.Status != PromptStatus.None)
                {
                    return null;
                }

                string view = answer.StringResult == "Plan" ? DoorViewKind.Plan : answer.StringResult == "Section" ? DoorViewKind.Section : DoorViewKind.Elevation;
                return (key, block, view);
            }
        }
    }
}
