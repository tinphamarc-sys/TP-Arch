using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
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
                };
                if (key == PlanKey || key.Length == 0) // khung riêng của mặt bằng / khung chung của bộ (chứa mặt bằng)
                {
                    // R3 (spec câu 23): ẩn / hiện riêng hình mặt bằng phòng — tag phòng, cos mặt bằng.
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.TagPart, "Tag phòng", !deploy.PartHidden(PlanKey, RoomDeployRules.TagPart)));
                    info.Toggles.Add(new SheetContentToggle(RoomDeployRules.LevelPart, "Cos", !deploy.PartHidden(PlanKey, RoomDeployRules.LevelPart)));
                    info.CanViewScale = true; // R3b: tỷ lệ hình riêng (phóng như trích đoạn)
                    info.ViewScale = deploy.DetailScale(PlanKey);
                }

                return info;
            });
        }

        /// <summary>Viền trích đoạn mặt bằng của bộ (nét có thẻ nguồn <see cref="RoomDeployRules.BorderSourceKind"/> — 24/11). Chỉ đọc (OpenCloseTransaction, không khóa).</summary>
        public bool IsViewBorder(long entityHandle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || entityHandle == 0)
            {
                return false;
            }

            Database db = doc.Database;
            return doc.ReadOnly(tr =>
                db.TryGetObjectId(new Handle(entityHandle), out ObjectId id) && !id.IsErased
                && tr.GetObject(id, OpenMode.ForRead) is Curve curve
                && DeployRepresentation.Read(curve) is DeployTag tag && tag.SourceKind == RoomDeployRules.BorderSourceKind);
        }

        /// <summary>Khóa hình mặt bằng phòng của bộ (<c>RoomViewDrawing.Key</c> của mặt bằng chính).</summary>
        private const string PlanKey = "plan";

        /// <summary>Nút mắt trên mini panel khung / viền mặt bằng phòng (R3): ẩn / hiện tag phòng hoặc cos của RIÊNG hình này, vẽ lại bộ.</summary>
        public SheetContentResult? Toggle(long sheetHandle, string id, bool on)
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
                if (hit is null || (hit.Value.Item.Key != PlanKey && hit.Value.Item.Key.Length > 0))
                {
                    return;
                }

                owned = true;
                RoomDeploy deploy = hit.Value.Item.Deploy;
                if (!deploy.SetPartHidden(PlanKey, id, !on))
                {
                    return;
                }

                var renderer = new ViewRenderer(tr, db, settings, project);
                bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(hit.Value.AnchorId, OpenMode.ForWrite), deploy);
                warnings.AddRange(renderer.Warnings.Distinct());
                SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                if (!ok)
                {
                    text = Title(deploy, PlanKey) + " — chưa vẽ lại được bộ";
                    return;
                }

                deployId = deploy.Id;
                string part = id == RoomDeployRules.TagPart ? "tag phòng" : "cos";
                text = Title(deploy, PlanKey) + ": " + (on ? "hiện " : "ẩn ") + part;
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

        /// <summary>Tỷ lệ hình của mặt bằng phòng (R3b — phóng như trích đoạn): hình dựng ở tỷ lệ này, phóng theo tỷ lệ khung; 0 = theo khung. Vẽ lại bộ (viền theo cỡ mới).</summary>
        public SheetContentResult? SetViewScale(long sheetHandle, double scale)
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
                if (hit is null || (hit.Value.Item.Key != PlanKey && hit.Value.Item.Key.Length > 0))
                {
                    return;
                }

                owned = true;
                RoomDeploy deploy = hit.Value.Item.Deploy;
                if (Math.Abs(deploy.DetailScale(PlanKey) - Math.Max(0, scale)) < 1e-9)
                {
                    return;
                }

                deploy.KeepOtherSheets(PlanKey); // khung các hình khác giữ khổ / tỷ lệ đang có (mục 29)
                deploy.SetDetailScale(PlanKey, scale);

                var renderer = new ViewRenderer(tr, db, settings, project);
                bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(hit.Value.AnchorId, OpenMode.ForWrite), deploy, discardBorder: true); // đổi cỡ hình: viền theo cỡ mới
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
