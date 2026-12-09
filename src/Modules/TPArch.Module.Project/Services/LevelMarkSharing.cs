using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// MỘT mẫu ký hiệu cos mặt cắt cho cả bản vẽ (người dùng 07/12: "đồng bộ về mọi mặt trục cote này với trục cote triển khai phòng nhanh và toàn bộ tool liên quan tới trục cote" —
    /// AGENTS mục 31): mẫu của trục cos tab Trục &amp; Cos (<see cref="LevelAxisLook.Template"/>) = mẫu chung "*" của mọi bộ triển khai (<see cref="LevelMarkRules.Shared"/>) = mẫu
    /// ký hiệu cos của mặt cắt / mặt đứng công trình. Đổi ở mini panel nào → cả ba nơi cùng đổi, trong CÙNG giao dịch của lệnh đó (một bước UNDO). Ký hiệu đang "Riêng" (bộ triển
    /// khai) và cos mặt bằng ("*mb") không theo. Luật thuần ở Core (<see cref="LevelMarkRules.SetSharedSectionTemplate"/>).
    /// </summary>
    internal static class LevelMarkSharing
    {
        /// <summary>
        /// Mini panel trục cos vừa đổi mẫu (đã ghi <see cref="LevelAxisLook"/>) → mọi bộ triển khai đang dùng mẫu chung khác vẽ lại theo mẫu mới + mặt cắt / mặt đứng công trình vẽ
        /// lại. Trả mã các bộ đã vẽ lại — bên gọi <see cref="DeploySheets.DeploySheetSync.Sync"/> SAU giao dịch.
        /// </summary>
        public static List<string> ToDrawings(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, string template)
        {
            var redrawn = new List<string>();
            ViewSet set = ViewReader.All(tr, db);
            if (set.RoomDeploys.Count == 0 && set.Sections.Count == 0)
            {
                return redrawn;
            }

            var renderer = new ViewRenderer(tr, db, settings, project);
            foreach ((ObjectId id, RoomDeploy deploy) in set.RoomDeploys)
            {
                if (!LevelMarkRules.SetSharedSectionTemplate(deploy.LevelMarks, template))
                {
                    continue; // đã đúng mẫu → không mở ghi, không vẽ lại (AGENTS mục 33)
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (renderer.UpdateRoomDeploy(reference, deploy))
                {
                    redrawn.Add(deploy.Id);
                }
                else
                {
                    EnvelopeStore.Write(tr, reference, RoomDeployStorage.Serializer.Wrap(deploy)); // không vẽ lại được (phòng đã xóa…) vẫn giữ mẫu chung
                }
            }

            RedrawSections(tr, db, renderer, set);
            return redrawn;
        }

        /// <summary>
        /// Mini panel cos của bộ triển khai vừa đổi mẫu CHUNG mặt cắt → trục cos tab Trục &amp; Cos + mặt cắt / mặt đứng công trình theo mẫu đó. Bản vẽ đang đúng mẫu → không làm gì.
        /// </summary>
        public static void ToAxes(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, ViewRenderer renderer, ViewSet set, string template)
        {
            LevelAxisLook look = LevelAxes.ReadLook(tr, db);
            if (look.Template == LevelMarkTemplates.Normalize(template))
            {
                return;
            }

            look.Template = LevelMarkTemplates.Normalize(template);
            LevelAxes.WriteLook(tr, db, look);
            var context = new LevelAxisContext(settings, project, look);
            foreach ((ObjectId id, LevelAxis axis) in LevelAxes.All(tr, db))
            {
                if (axis.Legacy)
                {
                    LevelAxes.Convert(tr, db, context, id, axis);
                }
                else
                {
                    LevelAxes.RefreshMarks(tr, db, context, (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true), axis, keepUserErased: true);
                }
            }

            if (context.LookChanged)
            {
                LevelAxes.WriteLook(tr, db, context.Look);
            }

            RedrawSections(tr, db, renderer, set);
        }

        /// <summary>
        /// Thiết lập chung của trục cos khi VẼ trục: bản vẽ chưa lưu thiết lập mà đã có bộ triển khai đặt mẫu chung → lấy mẫu đó (trục cos đầu tiên ra đúng mẫu đang dùng trên
        /// mặt cắt phòng) và đánh dấu để bên gọi ghi lại.
        /// </summary>
        public static LevelAxisLook LookForNewAxes(Transaction tr, Database db, out bool seeded)
        {
            seeded = false;
            LevelAxisLook look = LevelAxes.ReadLook(tr, db);
            if (EnvelopeStore.ReadNamed(tr, db, LevelAxisMarks.LookKey) != null)
            {
                return look;
            }

            foreach ((ObjectId _, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
            {
                if (LevelMarkRules.SharedSectionTemplate(deploy.LevelMarks) is string template)
                {
                    look.Template = template;
                    break;
                }
            }

            seeded = true; // ghi lại một lần — lần vẽ sau không phải quét bộ triển khai nữa (mục 33)
            return look;
        }

        /// <summary>Bộ triển khai MỚI lấy mẫu ký hiệu cos mặt cắt đang dùng của bản vẽ (trục cos / bộ khác đã đổi sang tròn chia 4 → bộ mới cũng vậy). Chỉ đọc, không khóa bản vẽ.</summary>
        public static void Seed(RoomDeploy deploy)
        {
            Document? doc = Application.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            string template = doc.ReadOnly(tr => LevelAxes.ReadLook(tr, doc.Database).Template);
            LevelMarkRules.SetSharedSectionTemplate(deploy.LevelMarks, template);
        }

        /// <summary>Mặt cắt / mặt đứng công trình vẽ lại (ký hiệu cos theo mẫu chung) — bỏ bản COPY / khung có sửa chưa quét như ⟳.</summary>
        private static void RedrawSections(Transaction tr, Database db, ViewRenderer renderer, ViewSet set)
        {
            int before = renderer.Warnings.Count;
            foreach ((ObjectId id, SectionView view) in set.Sections)
            {
                if (ViewUpdater.WritableFrame(tr, db, id, BimKinds.Section) is BlockReference reference)
                {
                    renderer.UpdateSection(reference, view);
                }
            }

            renderer.Warnings.RemoveRange(before, renderer.Warnings.Count - before); // lời nhắc của mặt cắt đã in lúc vẽ — không lặp lại khi chỉ đổi mẫu ký hiệu
        }
    }
}
