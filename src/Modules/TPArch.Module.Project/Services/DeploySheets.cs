using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Khung tên của bộ triển khai đi theo hình (B6b): mỗi lần vẽ, bộ ghi khung cần có (<see cref="RoomDeploy.SheetLayout"/>); sau giao dịch, lệnh gọi <see cref="Sync"/> →
    /// module Bộ bản vẽ chỉnh khổ / hướng / tỷ lệ / chỗ của khung cho khớp (tỷ lệ chung đổi, hình có tỷ lệ riêng…). Khung đã khớp → không đụng.
    /// </summary>
    internal static class DeploySheetSync
    {
        /// <summary>
        /// Đồng bộ khung của mọi bộ (hoặc chỉ bộ <paramref name="deployIds"/>). Gọi trong lệnh, NGOÀI transaction. Trả số khung đã đổi. Khung mà hai bộ cùng trỏ tới (COPY cả bộ
        /// — hai bộ chung danh sách khung) → không dời, để hai bộ không giành nhau mỗi lần vẽ lại.
        /// </summary>
        public static int Sync(Database db, ICollection<string>? deployIds = null)
        {
            ISheetPlacer? placer = ProjectRuntime.Host?.GetService<ISheetPlacer>();
            if (placer is null || db is null)
            {
                return 0;
            }

            var places = new List<DeploySheetPlace>();
            var shared = new HashSet<long>();
            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                List<RoomDeploy> all = ViewReader.All(tr, db).RoomDeploys.Select(d => d.Deploy).ToList();
                shared = new HashSet<long>(all.SelectMany(d => d.SheetLayout.Select(p => p.Handle).Where(h => h != 0).Distinct())
                    .GroupBy(h => h).Where(g => g.Count() > 1).Select(g => g.Key));
                places = all.Where(d => deployIds is null || deployIds.Contains(d.Id))
                    .SelectMany(d => d.SheetLayout)
                    .Where(p => p.Handle != 0 && p.Paper.Length > 0 && p.Scale > 0 && !shared.Contains(p.Handle) && !Matches(tr, db, p))
                    .Select(p => p.Clone())
                    .ToList();
                tr.Commit();
            }

            if (shared.Count > 0)
            {
                ProjectRuntime.Logger?.Info($"Đồng bộ khung bộ triển khai: {shared.Count} khung thuộc hai bộ (bộ chép) — không dời.");
            }

            int changed = 0;
            foreach (DeploySheetPlace place in places)
            {
                try
                {
                    if (placer.UpdateSheet(place.Handle, place.Paper, place.Landscape, place.Scale, place.X, place.Y))
                    {
                        changed++;
                    }
                }
                catch (System.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Đồng bộ khung bản vẽ của bộ triển khai.", ex);
                }
            }

            return changed;
        }

        /// <summary>Khung đã đúng khổ / hướng / tỷ lệ / chỗ (đọc nhanh một khung — gọi Sync sau mọi lần vẽ lại mà không quét cả Model mỗi lần).</summary>
        private static bool Matches(Transaction tr, Database db, DeploySheetPlace place)
        {
            if (!db.TryGetObjectId(new Handle(place.Handle), out ObjectId id) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference))
            {
                return true; // khung đã xóa → không có gì để dời
            }

            DataEnvelope? envelope = reference.ExtensionDictionary.IsNull ? null : EnvelopeStore.Read(tr, reference);
            if (!SheetStorage.IsSheet(envelope))
            {
                return true;
            }

            SheetFrame frame = SheetStorage.Sheets.Unwrap(envelope!);
            // Chỗ so là chỗ module đã đặt lần trước (SheetFrame.Placed — 24/11), KHÔNG phải chỗ khung đang nằm: người dùng dời khung thì tool không kéo về. Chưa ghi → gọi để ghi.
            return string.Equals(frame.Paper, place.Paper, StringComparison.OrdinalIgnoreCase) && frame.Landscape == place.Landscape
                && Math.Abs(frame.Scale - place.Scale) < 1e-6
                && frame.Placed && Math.Abs(frame.PlacedX - place.X) < 0.5 && Math.Abs(frame.PlacedY - place.Y) < 0.5;
        }
    }

    /// <summary>
    /// Mini panel khung tên cho khung của bộ triển khai (B6b, <see cref="ISheetContent"/>): đổi khổ / hướng / tỷ lệ của MỘT hình (mỗi hình một khung) hoặc cả bộ (khung chung);
    /// "Tự" = về khổ chuẩn + tỷ lệ chung. Hình vẽ lại, khung đi theo.
    /// </summary>
    internal sealed class DeploySheetContent : ISheetContent
    {
        public SheetContentInfo? Describe(long sheetHandle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || sheetHandle == 0)
            {
                return null;
            }

            return doc.ReadOnly(tr =>
            {
                (RoomDeploy Deploy, string Key)? found = Find(tr, doc.Database, sheetHandle)?.Item;
                if (found is null)
                {
                    return null;
                }

                RoomDeploy deploy = found.Value.Deploy;
                string key = found.Value.Key;
                var info = new SheetContentInfo
                {
                    Title = Title(deploy, key),
                    CanAuto = true,
                    Auto = key.Length > 0 ? deploy.AutoScale && deploy.ViewSheet(key) is null : deploy.AutoScale,
                    View = ViewId(deploy.Id, key.Length > 0 ? key : PlanKey), // hình chính của khung — không còn viền thì panel khung hiện phần riêng hình
                };
                return info; // phần riêng hình (tỷ lệ hình, nút mắt) ở panel VIỀN — DescribeView (26/11: tách panel khung / viền)
            });
        }

        /// <summary>
        /// Panel VIỀN (26/11 — người dùng: "tách minitab viền"): mặt bằng phòng = Tỷ lệ hình + Tag phòng + Cos; mặt cắt = Cos + Ghi chú. Tỷ lệ hình mặt cắt chưa có (block mặt cắt
        /// đọc ngược sửa tay theo toạ độ — phóng sẽ lệch, xem plan.md).
        /// </summary>
        public SheetContentInfo? DescribeView(long sheetHandle, string view)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || sheetHandle == 0 || string.IsNullOrEmpty(view))
            {
                return null;
            }

            return doc.ReadOnly(tr =>
            {
                if (!(FindView(tr, doc.Database, view) is { } hit))
                {
                    return null;
                }

                RoomDeploy deploy = hit.Deploy;
                view = hit.View;
                var info = new SheetContentInfo { Title = Title(deploy, view), View = ViewId(deploy.Id, view) };
                if (view == PlanKey)
                {
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.TagPart, "Tag phòng", !deploy.PartHidden(view, RoomDeployRules.TagPart)));
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.LevelPart, "Cos", !deploy.PartHidden(view, RoomDeployRules.LevelPart)));
                    AddFinishLineToggles(info, deploy, view);
                    AddCeilingLineToggle(info, deploy, view, false);
                    info.CanViewScale = true; // R3b: tỷ lệ hình riêng (phóng như trích đoạn)
                    info.ViewScale = deploy.DetailScale(view);
                }
                else if (deploy.PlanTemplateIds.Contains(view))
                {
                    AddFinishLineToggles(info, deploy, view); // mặt bằng kịch bản (vd. mặt bằng trần): bật nét phào / len ở đây cũng được (người dùng 28/11)
                    AddCeilingLineToggle(info, deploy, view, IsCeilingPlan(tr, doc.Database, view));
                }
                else if (deploy.Elevations.Any(e => e.Name == view))
                {
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.LevelPart, "Cos", !deploy.PartHidden(view, RoomDeployRules.LevelPart)));
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.NotePart, "Ghi chú", !deploy.PartHidden(view, RoomDeployRules.NotePart)));
                    // Ảnh thử 28/11 ("bỏ trần, len, phào … làm cách nào để mở lại"): bật / tắt ở đây luôn được, kể cả khi phần đó đang ẩn (không còn nét để bấm).
                    Room? room = new ViewRenderer(tr, doc.Database, ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings(), ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel())
                        .ReadRoom(deploy.RoomId);
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.CeilingPart, "Trần", room?.NoCeiling != true));
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.HangerPart, "Ty treo", !deploy.PartHidden(view, RoomDeployRules.HangerPart)));
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.SkirtingPart, "Len", !deploy.PartHidden(view, RoomDeployRules.SkirtingPart)));
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.CornicePart, "Phào", !deploy.PartHidden(view, RoomDeployRules.CornicePart)));
                    // Nét bị khối cắt / tường phía trước che (04/12): mặc định bỏ hẳn, bật = nét đứt.
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.HiddenLinePart, "Nét khuất", deploy.PartShown(view, RoomDeployRules.HiddenLinePart)));
                }
                else
                {
                    return null;
                }

                return info;
            });
        }

        /// <summary>Nút mắt nét len / phào SỬA ĐƯỢC trên mặt bằng (mặc định ẩn — spec "Len / phào tùy chỉnh" câu 3).</summary>
        private static void AddFinishLineToggles(SheetContentInfo info, RoomDeploy deploy, string view)
        {
            info.Toggles.Add(new SheetContentToggle(RoomDeployRules.SkirtingLinePart, "Nét len", deploy.PartShown(view, RoomDeployRules.SkirtingLinePart)));
            info.Toggles.Add(new SheetContentToggle(RoomDeployRules.CorniceLinePart, "Nét phào", deploy.PartShown(view, RoomDeployRules.CorniceLinePart)));
        }

        /// <summary>Nút mắt "Nét trần" (giật cấp, khe rèm, khe LED + chữ cao trần — spec "Trần nâng cao" câu 5): mặt bằng trần mặc định hiện, mặt bằng khác mặc định ẩn.</summary>
        private static void AddCeilingLineToggle(SheetContentInfo info, RoomDeploy deploy, string view, bool ceilingPlan) =>
            info.Toggles.Add(new SheetContentToggle(RoomDeployRules.CeilingLinePart, "Nét trần", RoomDeployRules.CeilingLinesShown(deploy, view, ceilingPlan)));

        /// <summary>Hình là mặt bằng TRẦN (kịch bản lớp phủ trần). Chỉ đọc.</summary>
        internal static bool IsCeilingPlan(Transaction tr, Database db, string view) =>
            ViewTemplateStore.Read(tr, db, out _).Any(t => t.Id == view && t.Overlay == ViewOverlays.Ceiling);

        /// <summary>Phần mặc định ẩn (có trong danh sách = đang hiện). Nét trần: mặc định ẩn trừ mặt bằng trần.</summary>
        private static bool ShownPart(string id, bool ceilingPlan = false) =>
            id == RoomDeployRules.SkirtingLinePart || id == RoomDeployRules.CorniceLinePart || id == RoomDeployRules.HiddenLinePart
            || (id == RoomDeployRules.CeilingLinePart && !ceilingPlan);

        /// <summary>Mã hình của viền (thẻ nguồn <see cref="RoomDeployRules.BorderSourceKind"/>, <c>tag.View</c>); không phải viền → rỗng. Chỉ đọc.</summary>
        public string BorderView(long entityHandle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || entityHandle == 0)
            {
                return string.Empty;
            }

            Database db = doc.Database;
            return doc.ReadOnly(tr =>
                db.TryGetObjectId(new Handle(entityHandle), out ObjectId id) && !id.IsErased
                && tr.GetObject(id, OpenMode.ForRead) is Curve curve
                && DeployRepresentation.Read(curve) is DeployTag tag && tag.SourceKind == RoomDeployRules.BorderSourceKind
                && ViewReader.All(tr, db).RoomDeploys.Any(d => d.Deploy.Id == tag.DeployId && d.Deploy.Handles.Contains(entityHandle)) // viền chép rời (xoay, lật…): không điều khiển hình gốc
                    ? ViewId(tag.DeployId, tag.View ?? string.Empty)
                    : string.Empty);
        }

        /// <summary>Viền trích đoạn mặt bằng của bộ (nét có thẻ nguồn <see cref="RoomDeployRules.BorderSourceKind"/> — 24/11). Chỉ đọc (OpenCloseTransaction, không khóa).</summary>
        public bool IsViewBorder(long entityHandle) => BorderView(entityHandle).Length > 0;

        /// <summary>Khóa hình mặt bằng phòng của bộ (<c>RoomViewDrawing.Key</c> của mặt bằng chính).</summary>
        private const string PlanKey = "plan";

        /// <summary>Nút mắt trên mini panel khung / viền mặt bằng phòng (R3): ẩn / hiện tag phòng hoặc cos của RIÊNG hình này, vẽ lại bộ.</summary>
        public SheetContentResult? Toggle(long sheetHandle, string view, string id, bool on)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || sheetHandle == 0)
            {
                return null;
            }

            Database db = doc.Database;
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            if (id == RoomDeployRules.CeilingPart)
            {
                return ToggleCeiling(db, settings, project, view, on);
            }

            string? deployId = null;
            bool owned = false;
            string text = string.Empty;
            var warnings = new List<string>();
            db.Run(tr =>
            {
                // Bộ + hình theo VIỀN (mã bộ trong mã hình), không theo khung chứa viền (25/11 mục 29: hình bộ này có thể bị dời sang khung bộ khác).
                if (!(FindView(tr, db, view) is { } hit))
                {
                    return;
                }

                owned = true;
                RoomDeploy deploy = hit.Deploy;
                string key = hit.View;
                if (!deploy.SetPartHidden(key, id, ShownPart(id, id == RoomDeployRules.CeilingLinePart && IsCeilingPlan(tr, db, key)) ? on : !on))
                {
                    return;
                }

                var renderer = new ViewRenderer(tr, db, settings, project);
                bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(hit.AnchorId, OpenMode.ForWrite), deploy);
                warnings.AddRange(renderer.Warnings.Distinct());
                SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                if (!ok)
                {
                    text = Title(deploy, key) + " — chưa vẽ lại được bộ";
                    return;
                }

                deployId = deploy.Id;
                string part = id == RoomDeployRules.TagPart ? "tag phòng" : id == RoomDeployRules.NotePart ? "ghi chú"
                    : id == RoomDeployRules.HangerPart ? "ty treo" : id == RoomDeployRules.SkirtingPart ? "len" : id == RoomDeployRules.CornicePart ? "phào"
                    : id == RoomDeployRules.SkirtingLinePart ? "nét len (sửa bằng lệnh CAD)" : id == RoomDeployRules.CorniceLinePart ? "nét phào (sửa bằng lệnh CAD)"
                    : id == RoomDeployRules.CeilingLinePart ? "nét trần (sửa bằng lệnh CAD)" : id == RoomDeployRules.HiddenLinePart ? "nét khuất (nét đứt)" : "cos";
                text = Title(deploy, key) + ": " + (on ? "hiện " : "ẩn ") + part;
            });

            if (!owned)
            {
                return null;
            }

            if (deployId is null)
            {
                return new SheetContentResult { Message = text, Warning = text.Length > 0 };
            }

            DeploySheetSync.Sync(db, new[] { deployId });
            return new SheetContentResult { Message = text + (warnings.Count > 0 ? " — " + warnings[0] : string.Empty), Warning = warnings.Count > 0 };
        }

        /// <summary>
        /// Nút mắt "Trần" của panel viền mặt cắt: trần là của PHÒNG (<see cref="Room.NoCeiling"/> — cùng nút "Không trần" của mini panel Trần) → ghi phòng qua dịch vụ phòng (ngoài
        /// giao dịch) rồi vẽ lại mọi bộ của phòng.
        /// </summary>
        private static SheetContentResult? ToggleCeiling(Database db, ProjectSettings settings, ProjectModel project, string view, bool on)
        {
            (string DeployId, Room? Room)? found = db.Run(tr => FindView(tr, db, view) is { } hit
                ? (hit.Deploy.Id, new ViewRenderer(tr, db, settings, project).ReadRoom(hit.Deploy.RoomId))
                : ((string, Room?)?)null);
            if (!(found is (string _, Room room)))
            {
                return null;
            }

            if (room.NoCeiling == !on)
            {
                return new SheetContentResult { Message = on ? "Phòng đang có trần" : "Phòng đang không trần" };
            }

            IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
            if (rooms is null || !DeployParts.Apply(room, new DeployPartPatch { CeilingType = on ? DeployParts.CeilingGypsum : DeployParts.CeilingNone })
                || !rooms.SaveRoom(room, out string error))
            {
                return new SheetContentResult { Message = "Chưa ghi được phòng", Warning = true };
            }

            var redrawn = new List<string>();
            var warnings = new List<string>();
            db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys.Where(d => d.Deploy.RoomId == room.Id))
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
            string text = on ? "Đã bật lại trần" : "Đã bỏ trần";
            return new SheetContentResult { Message = text + (warnings.Count > 0 ? " — " + warnings[0] : string.Empty), Warning = warnings.Count > 0 };
        }

        /// <summary>Tỷ lệ hình của mặt bằng phòng (R3b — phóng như trích đoạn): hình dựng ở tỷ lệ này, phóng theo tỷ lệ khung; 0 = theo khung. Vẽ lại bộ (viền theo cỡ mới).</summary>
        public SheetContentResult? SetViewScale(long sheetHandle, string view, double scale)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || sheetHandle == 0)
            {
                return null;
            }

            Database db = doc.Database;
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            string? deployId = null;
            bool owned = false;
            string text = string.Empty;
            var warnings = new List<string>();
            db.Run(tr =>
            {
                if (!(FindView(tr, db, view) is { } hit) || hit.View != PlanKey) // tỷ lệ hình: hiện chỉ mặt bằng phòng
                {
                    return;
                }

                owned = true;
                RoomDeploy deploy = hit.Deploy;
                if (Math.Abs(deploy.DetailScale(PlanKey) - Math.Max(0, scale)) < 1e-9)
                {
                    return;
                }

                deploy.KeepOtherSheets(PlanKey); // khung các hình khác giữ khổ / tỷ lệ đang có (mục 29)
                deploy.SetDetailScale(PlanKey, scale);

                var renderer = new ViewRenderer(tr, db, settings, project);
                bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(hit.AnchorId, OpenMode.ForWrite), deploy, discardBorder: true); // đổi cỡ hình: viền theo cỡ mới
                warnings.AddRange(renderer.Warnings.Distinct());
                SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                if (!ok)
                {
                    text = Title(deploy, PlanKey) + " — chưa vẽ lại được bộ";
                    return;
                }

                deployId = deploy.Id;
                text = Title(deploy, PlanKey) + (scale > 0 ? " — tỷ lệ hình 1:" + scale.ToString("0.##", CultureInfo.InvariantCulture) : " — tỷ lệ hình theo khung");
            });

            if (!owned)
            {
                return null;
            }

            if (deployId is null)
            {
                return new SheetContentResult { Message = text, Warning = text.Length > 0 };
            }

            DeploySheetSync.Sync(db, new[] { deployId });
            return new SheetContentResult { Message = text + (warnings.Count > 0 ? " — " + warnings[0] : string.Empty), Warning = warnings.Count > 0 };
        }

        public SheetContentResult? Apply(long sheetHandle, string paper, bool landscape, double scale, bool auto)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || sheetHandle == 0)
            {
                return null;
            }

            Database db = doc.Database;
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            string? deployId = null;
            bool owned = false;
            string text = string.Empty;
            var warnings = new List<string>();
            db.Run(tr =>
            {
                var hit = Find(tr, db, sheetHandle);
                if (hit is null)
                {
                    return;
                }

                owned = true;
                RoomDeploy deploy = hit.Value.Item.Deploy;
                string key = hit.Value.Item.Key;
                if (key.Length > 0)
                {
                    // Mỗi hình một khung: khổ / tỷ lệ riêng của hình (B6b) — "Tự" = theo bộ. Khung khác giữ nguyên khổ / tỷ lệ đang có (24/11 — không vẽ lại làm lệch khung).
                    deploy.KeepOtherSheets(key);
                    deploy.ViewSheets.RemoveAll(v => v.Key == key);
                    if (!auto)
                    {
                        deploy.ViewSheets.Add(new DeployViewSheet { Key = key, Paper = SheetPapers.Normalize(paper), Landscape = landscape, Scale = scale });
                    }
                }
                else
                {
                    // Khung chung của bộ: Tự = khổ chuẩn (khổ chọn) + tỷ lệ chung; không Tự = khổ / tỷ lệ cố định.
                    deploy.Paper = SheetPapers.Normalize(paper);
                    deploy.Landscape = landscape;
                    deploy.AutoScale = auto;
                    if (!auto)
                    {
                        deploy.Scale = scale;
                    }
                }

                var renderer = new ViewRenderer(tr, db, settings, project);
                bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(hit.Value.AnchorId, OpenMode.ForWrite), deploy, discardBorder: true); // đổi tỷ lệ: viền theo cỡ mới
                warnings.AddRange(renderer.Warnings.Distinct());
                SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                if (!ok)
                {
                    text = Title(deploy, key) + " — chưa vẽ lại được bộ";
                    return; // dữ liệu bộ không ghi (UpdateRoomDeploy chỉ ghi khi thành công) → không báo xong
                }

                deployId = deploy.Id;
                DeploySheetPlace? place = deploy.SheetLayout.FirstOrDefault(p => p.Handle == sheetHandle);
                text = Title(deploy, key) + (place is null ? string.Empty
                    : $" → {place.Paper} {(place.Landscape ? "ngang" : "dọc")} 1:{place.Scale.ToString("0", CultureInfo.InvariantCulture)}" + (auto ? " (tự)" : string.Empty));
            });

            if (!owned)
            {
                return null; // không phải khung của bộ triển khai → module Bộ bản vẽ tự đổi khung
            }

            if (deployId is null)
            {
                return new SheetContentResult { Message = text + (warnings.Count > 0 ? ": " + warnings[0] : string.Empty), Warning = true };
            }

            DeploySheetSync.Sync(db, new[] { deployId });
            return new SheetContentResult { Message = text + (warnings.Count > 0 ? " — " + warnings[0] : string.Empty), Warning = warnings.Count > 0 };
        }

        /// <summary>Mọi khung của bộ triển khai có khung <paramref name="sheetHandle"/> (mỗi hình một khung); bộ một khung / không phải khung bộ → rỗng.</summary>
        public IReadOnlyList<long> Row(long sheetHandle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || sheetHandle == 0)
            {
                return Array.Empty<long>();
            }

            return doc.ReadOnly(tr =>
            {
                foreach ((ObjectId _, RoomDeploy deploy) in ViewReader.All(tr, doc.Database).RoomDeploys)
                {
                    if (deploy.SheetHandles.Contains(sheetHandle))
                    {
                        return (IReadOnlyList<long>)deploy.SheetHandles.Where(h => h != 0).Distinct().ToList();
                    }
                }

                return Array.Empty<long>();
            });
        }

        public bool CanMoveContent(long sheetHandle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            return doc != null && sheetHandle != 0 && doc.ReadOnly(tr => Find(tr, doc.Database, sheetHandle) != null);
        }

        /// <summary>
        /// Sắp xếp khung (27/11): dời các nét của ĐÚNG hình trong từng khung (thẻ hình — không đụng ký hiệu trên mặt bằng gốc), mặt bằng → dời cả neo; rồi vẽ lại bộ NGAY (cùng lệnh)
        /// để bộ ghim hình ở chỗ mới (<c>ViewMoves</c>) và đặt khung theo (<see cref="DeploySheetSync"/>) — lần ⟳ sau không kéo hình / khung về.
        /// </summary>
        public IReadOnlyCollection<long> MoveContent(IReadOnlyList<(long Sheet, double Dx, double Dy)> moves)
        {
            var moved = new HashSet<long>();
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || moves is null || moves.Count == 0)
            {
                return moved;
            }

            Database db = doc.Database;
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var touched = new List<string>();
            db.Run(tr =>
            {
                var anchors = new Dictionary<ObjectId, RoomDeploy>();
                foreach ((long sheet, double dx, double dy) in moves)
                {
                    if (!(Find(tr, db, sheet) is (ObjectId anchorId, (RoomDeploy deploy, string key))))
                    {
                        continue;
                    }

                    if (anchors.TryGetValue(anchorId, out RoomDeploy? known))
                    {
                        deploy = known; // nhiều khung của cùng một bộ: một bản dữ liệu, vẽ lại một lần
                    }

                    anchors[anchorId] = deploy;
                    Matrix3d move = Matrix3d.Displacement(new Vector3d(dx, dy, 0));
                    foreach (long handle in deploy.Handles)
                    {
                        if (moved.Contains(handle) || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                            || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(DeployRepresentation.Read(entity) is DeployTag tag)
                            || tag.View == DeployMarkupRules.ViewKey || (key.Length > 0 && !string.Equals(tag.View, key, StringComparison.Ordinal)))
                        {
                            continue;
                        }

                        ((Entity)tr.GetObject(id, OpenMode.ForWrite, false, true)).TransformBy(move); // layer khóa vẫn dời
                        moved.Add(handle);
                    }

                    if (key.Length == 0 || key == PlanKey)
                    {
                        // Mặt bằng theo neo: dời neo (thuộc tính đi theo) — hình khác đứng yên nhờ bù chung (RoomDeploy.ViewOrigin).
                        ((Entity)tr.GetObject(anchorId, OpenMode.ForWrite, false, true)).TransformBy(move);
                        moved.Add(anchorId.Handle.Value);
                    }
                }

                var renderer = new ViewRenderer(tr, db, settings, project);
                foreach (KeyValuePair<ObjectId, RoomDeploy> entry in anchors)
                {
                    if (renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(entry.Key, OpenMode.ForWrite), entry.Value))
                    {
                        touched.Add(entry.Value.Id);
                    }
                }
            });

            if (touched.Count > 0)
            {
                DeploySheetSync.Sync(db, touched);
            }

            return moved;
        }

        /// <summary>Bộ có khung <paramref name="sheetHandle"/> + hình của khung (rỗng = khung chung) + neo.</summary>
        private static (ObjectId AnchorId, (RoomDeploy Deploy, string Key) Item)? Find(Transaction tr, Database db, long sheetHandle)
        {
            foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
            {
                int at = deploy.SheetHandles.IndexOf(sheetHandle);
                if (at >= 0)
                {
                    // Mỗi hình một khung: luôn là khung của MỘT hình (lỗi thử 16/11: bộ cũ chưa có khóa → bị coi là khung chung, đổi tỷ lệ cả bộ).
                    string key = deploy.SheetLayout.FirstOrDefault(p => p.Handle == sheetHandle && p.Key.Length > 0)?.Key ?? RoomDeployRules.SheetKey(deploy, at);
                    if (key.Length == 0)
                    {
                        return null; // bộ cũ, số khung lệch số hình → không biết khung của hình nào: đổi riêng khung (module Bộ bản vẽ), không đổi nhầm hình
                    }

                    return (id, (deploy, key));
                }

                if (deploy.SheetHandle == sheetHandle && deploy.SheetHandles.Count == 0)
                {
                    return (id, (deploy, string.Empty));
                }
            }

            return null;
        }

        /// <summary>Mã hình cho module Bộ bản vẽ: "&lt;mã bộ&gt;|&lt;hình&gt;".</summary>
        private static string ViewId(string deployId, string view) => (deployId ?? string.Empty) + "|" + (view ?? string.Empty);

        /// <summary>Bộ + neo + hình theo mã hình <see cref="ViewId"/>; không có → null.</summary>
        private static (ObjectId AnchorId, RoomDeploy Deploy, string View)? FindView(Transaction tr, Database db, string viewId)
        {
            int bar = (viewId ?? string.Empty).IndexOf('|');
            if (bar <= 0 || bar >= viewId!.Length - 1)
            {
                return null;
            }

            string deployId = viewId.Substring(0, bar);
            string view = viewId.Substring(bar + 1);
            foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
            {
                if (deploy.Id == deployId && (view == PlanKey || deploy.Elevations.Any(e => e.Name == view)))
                {
                    return (id, deploy, view);
                }
            }

            return null;
        }

        private static string Title(RoomDeploy deploy, string key)
        {
            string name = string.IsNullOrWhiteSpace(deploy.Title) ? "Bộ triển khai" : deploy.Title.Trim();
            if (key.Length == 0)
            {
                return name;
            }

            return key == "plan" ? "Mặt bằng · " + name : deploy.Elevations.Any(e => e.Name == key) ? "Mặt cắt " + key + " · " + name : "Mặt bằng kịch bản · " + name;
        }
    }
}
