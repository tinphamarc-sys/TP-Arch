using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// <c>TPA_DOOR_BLOCK_SYNC</c> — đọc ngược block cửa theo mẫu bị sửa (spec walls/door-views.md, DV4: "đối tác sửa block bằng BEDIT → đọc lại"). Tự gửi sau BCLOSE / REFCLOSE
    /// (<see cref="EditSync.AfterBlockEdit"/>); gõ tay sau khi mở file đối tác gửi lại. Block <c>…_CUA_&lt;mã&gt;_MB/MD/MC</c> có nội dung khác lúc tool vẽ → nét trong block thành mẫu
    /// mới cho mặt đó (cỡ gán = cỡ block) → cửa nền đối tác: kiểu (Đồng bộ) hoặc ô Riêng như ô mẫu trên panel; cửa tool vẽ: module Tường ghi (kiểu + mọi cửa cùng kiểu) → vẽ
    /// lại các bộ triển khai (cửa cùng mã khác cỡ giãn từ mẫu mới). Chữ / dim trong block bỏ qua như khi quét mẫu. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.DoorBlockSync)]
        public void DoorBlockSyncCommand()
        {
            Run("đọc lại block cửa", (doc, ed, service) =>
            {
                if (BlockEditState.IsEditing())
                {
                    return; // còn trong Block Editor (BSAVE) — đóng rồi lệnh tự chạy lại
                }

                Database db = doc.Database;
                var edits = db.Run(tr => DoorBlockRecords.Edited(tr, db));
                if (edits.Count == 0)
                {
                    return; // tự gửi sau BCLOSE mà không phải block cửa — im lặng
                }

                PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db));
                bool partnerChanged = false;
                bool toolChanged = false;
                var read = new List<string>();
                var skipped = new List<string>();
                foreach ((ObjectId id, string name, DoorBlockInfo info, List<DoorSampleShape> shapes) in edits)
                {
                    DoorSample? sample = DoorSamples.FromBlock(info.View, info.Mirror ? DoorSamples.MirrorAboutY(shapes) : shapes, info.Width, info.Height, info.Shift); // block lật sẵn (mẫu có chữ) → lật trả
                    string what = DoorSamplePicker.Label(info.View);
                    if (sample is null)
                    {
                        skipped.Add($"{name}: block trống — giữ mẫu cũ");
                    }
                    else if (PartnerRooms.TryParseOpeningId(info.OpeningId, partner, out string key, out string block, out double width))
                    {
                        sample.ForWidth = 0; // nền đối tác: mã đã tách theo bề rộng (D1 / D2…) — như ô mẫu trên panel, không thêm hậu tố cỡ
                        PartnerOpeningEdits.Apply(partner, key, block, new PartnerOpeningPatch { SampleView = info.View, Sample = sample });
                        partnerChanged = true;
                        read.Add($"{PartnerOpeningEdits.Current(partner, key, block, width).Code} {what}");
                    }
                    else if (db.Run(tr => XrefDoorState(tr, db, info.OpeningId)) is (PartnerOpeningState State, double _) xrefDoor)
                    {
                        // Cửa trong xref (02/12): mẫu mới nhớ ở file tổng, chờ Cập nhật xref.
                        if (WriteXrefDoors(db, new[] { (XrefDoorEdits.Key(info.OpeningId), new PartnerOpeningPatch { SampleView = info.View, Sample = sample }) }, out _))
                        {
                            toolChanged = true;
                        }

                        read.Add($"{xrefDoor.State.Code} {what}");
                    }
                    else if (DoorSampleWriters.Write(db, info.OpeningId, info.View, sample) is string label)
                    {
                        toolChanged = true;
                        read.Add($"{label} {what}");
                    }
                    else
                    {
                        skipped.Add($"{name}: không còn cửa nguồn — giữ nguyên block");
                    }

                    db.Run(tr => DoorBlockRecords.Accept(tr, (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite))); // đã xét — không đọc lại lần nữa
                }

                var warnings = new List<string>(skipped);
                int redrawn = 0;
                if (partnerChanged || toolChanged)
                {
                    redrawn = RedrawForDoorSamples(db, service, partnerChanged ? partner : null, toolChanged, warnings);
                }

                string text = read.Count > 0 ? "đọc lại block cửa sửa tay: " + string.Join(", ", read.Distinct()) : "block cửa sửa tay: không đọc được";
                ReportPartner(ed, text, redrawn, warnings);
            });
        }

        /// <summary>Ghi thiết lập nền đối tác (nếu có) + vẽ lại bộ triển khai liên quan (nền đối tác; mọi bộ khi cửa tool vẽ đổi) trong MỘT giao dịch. Trả số bộ đã vẽ lại.</summary>
        private static int RedrawForDoorSamples(Database db, ProjectService service, PartnerBaseSettings? partner, bool all, List<string> warnings)
        {
            ProjectModel project = service.GetCurrent();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var redrawn = new List<string>();
            db.Run(tr =>
            {
                if (partner != null)
                {
                    PartnerBaseStore.Write(tr, db, partner);
                }

                var renderer = new ViewRenderer(tr, db, settings, project);
                foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys.Where(d => all || d.Deploy.PartnerBase))
                {
                    if (renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy))
                    {
                        redrawn.Add(deploy.Id);
                    }
                }

                warnings.AddRange(renderer.Warnings.Distinct());
                SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
            });

            DeploySheetSync.Sync(db, redrawn);
            return redrawn.Count;
        }
    }
}
