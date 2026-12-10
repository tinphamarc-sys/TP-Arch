using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Cửa của NỀN ĐỐI TÁC, đợt 2b (spec <c>docs/specs/project/partner-base.md</c>, người dùng 28/11 "làm 2b"):
    /// <list type="bullet">
    /// <item><c>TPA_PARTNER_OPENING</c> — áp thay đổi từ mini panel cửa (bấm cửa trên hình triển khai): Đồng bộ = sửa mẫu block (mọi ô cùng mẫu), Riêng = chỉ ô này.</item>
    /// <item><c>TPA_PARTNER_OPENING_ADD</c> — ô cửa KHÔNG có block: bấm 2 mép → loại / cao / bậu; ô đó khép phòng khi dò và thành cửa trên mặt cắt.</item>
    /// </list>
    /// Ghi thiết lập nền đối tác (NOD) rồi vẽ lại mọi bộ triển khai nền đối tác. Một lệnh = một bước UNDO. Không sửa nét đối tác.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.PartnerOpening, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void PartnerOpeningCommand()
        {
            Run("sửa cửa nền đối tác", (doc, ed, service) =>
            {
                PartnerOpeningPanelHost? panel = ProjectRuntime.PartnerOpeningPanel;
                var patches = panel?.TakePending() ?? new List<(string Key, string Block, PartnerOpeningPatch Patch)>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                // Ô ▸ Cấu tạo (10/12): ghi theo mã vào bản ghi cấu tạo của bản vẽ (một bước UNDO với lệnh); bảng cửa tự vẽ lại hàng CẤU TẠO qua bộ theo dõi.
                var builds = patches.Where(p => p.Patch.Construction != null).ToList();
                if (builds.Count > 0)
                {
                    Database buildDb = doc.Database;
                    if (builds.Any(p => string.IsNullOrWhiteSpace(p.Patch.BuildCode)))
                    {
                        TPArch.UI.Feedback.Toasts.Warning("Cửa chưa có mã — đặt mã rồi ghi cấu tạo", "door.build");
                    }

                    var written = new List<PartnerOpeningPatch>();
                    buildDb.Run(tr =>
                    {
                        foreach (var p in builds.Where(p => !string.IsNullOrWhiteSpace(p.Patch.BuildCode)))
                        {
                            if (DoorBuildStore.Set(tr, buildDb, p.Patch.BuildCode, p.Patch.Construction))
                            {
                                written.Add(p.Patch);
                            }
                        }
                    });
                    if (written.Count > 0)
                    {
                        PartnerOpeningPatch last = written[written.Count - 1];
                        string code = (last.BuildCode ?? string.Empty).Trim();
                        TPArch.UI.Feedback.Toasts.Success((last.Construction ?? string.Empty).Trim().Length > 0 ? $"Cấu tạo {code}: đã ghi" : $"Cấu tạo {code}: đã bỏ", "door.build");
                    }

                    patches.RemoveAll(p => p.Patch.Construction != null);
                    if (patches.Count == 0)
                    {
                        return;
                    }
                }

                ApplyXrefDoors(doc, ed, service, panel, patches.Where(p => XrefDoorEdits.IsKey(p.Key)).Select(p => (p.Key, p.Patch)).ToList()); // cửa trong xref (02/12)
                patches.RemoveAll(p => XrefDoorEdits.IsKey(p.Key));
                if (patches.Count == 0)
                {
                    return;
                }

                Database db = doc.Database;
                PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db));
                string key = patches[patches.Count - 1].Key;
                string block = patches[patches.Count - 1].Block;
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi đổi lại", "partner.opening");
                    Reload(panel, doc, partner, key, block); // panel về số đang có trong bản vẽ
                    return;
                }

                bool changed = false;
                bool removed = false;
                foreach ((string Key, string Block, PartnerOpeningPatch Patch) item in patches)
                {
                    // Ô cửa tự thêm: tìm lại theo VỊ TRÍ — chỉ số "tay:n" lúc mở panel có thể đã lệch (U, ô khác bị xóa).
                    string itemBlock = item.Block;
                    if (itemBlock.StartsWith(PartnerRooms.ManualPrefix, StringComparison.Ordinal)
                        && !PartnerRooms.TryParseOpeningId(PartnerRooms.OpeningIdPrefix + item.Key, partner, out _, out itemBlock))
                    {
                        continue; // ô đã xóa
                    }

                    int before = partner.ManualOpenings.Count;
                    changed |= PartnerOpeningEdits.Apply(partner, item.Key, itemBlock, item.Patch, item.Key == panel.Key ? panel.Width : 0); // bề rộng: đổi tên mã đúng cỡ của ô (09/12)
                    removed |= partner.ManualOpenings.Count < before;
                    if (item.Key == key)
                    {
                        block = itemBlock;
                    }
                }

                if (!changed)
                {
                    Reload(panel, doc, partner, key, block);
                    return;
                }

                bool manual = block.StartsWith(PartnerRooms.ManualPrefix, StringComparison.Ordinal);
                PartnerOpeningState state = removed ? new PartnerOpeningState() : PartnerOpeningEdits.Current(partner, key, block, panel.Width);
                int redrawn = SavePartnerAndRedraw(db, service, partner, out List<string> warnings);
                string text = removed ? "Đã xóa ô cửa"
                    : state.Kind == PartnerOpeningType.Skip ? (state.Own ? "Ô này không phải cửa" : $"Mẫu \"{block}\" không phải cửa")
                    : $"{state.Code}: {(state.Kind == PartnerOpeningType.Window ? "cửa sổ" : "cửa đi")} cao {state.Height:0}, bậu {state.Sill:0}"
                        + (manual ? string.Empty : state.Own ? " (riêng ô này)" : " (mọi ô cùng mẫu)");
                if (removed)
                {
                    panel.Hide();
                }
                else
                {
                    Reload(panel, doc, partner, key, block); // mã có thể đổi (D → S)
                }

                ReportPartner(ed, text, redrawn, warnings);
            });
        }

        [CommandMethod(ProjectCommandNames.PartnerOpeningAdd)]
        public void PartnerOpeningAddCommand()
        {
            Run("thêm ô cửa nền đối tác", (doc, ed, service) =>
            {
                Database db = doc.Database;
                PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db));
                if (!partner.HasLayers)
                {
                    ed.WriteMessage("\nTP-Arch: bản vẽ chưa chỉ layer đối tác — chạy Triển khai phòng, bấm vào phòng trên nền đối tác trước.");
                    TPArch.UI.Feedback.Toasts.Info("Chưa chỉ layer đối tác", "partner.opening");
                    return;
                }

                PartnerManualOpening? added = AskManualOpening(ed, partner);
                if (added is null)
                {
                    return;
                }

                int redrawn = SavePartnerAndRedraw(db, service, partner, out List<string> warnings);
                ReportPartner(ed, $"Đã thêm {added.Code} ({(added.Kind == PartnerOpeningType.Window ? "cửa sổ" : "cửa đi")} rộng {added.Gap.Length:0})", redrawn, warnings);
            });
        }

        /// <summary>Nạp lại mini panel cửa theo dữ liệu bản vẽ (không áp được / mã đổi).</summary>
        private static void Reload(PartnerOpeningPanelHost panel, Autodesk.AutoCAD.ApplicationServices.Document doc, PartnerBaseSettings partner, string key, string block)
        {
            if (panel.IsEditing && ReferenceEquals(panel.Owner, doc) && panel.Key == key)
            {
                panel.Refresh(PartnerOpeningEdits.Current(partner, key, block, panel.Width));
            }
        }

        /// <summary>Mép ô cửa tự thêm cách nét tường đối tác tối đa (mm) — bấm nhầm lên hình triển khai / chỗ trống thì báo.</summary>
        private const double JambReach = 50;

        /// <summary>
        /// Bấm 2 mép ô cửa (đường nối nhảy theo chuột; mép phải nằm trên nét tường đối tác) → loại D / S → cao → bậu (số sẵn theo loại, Enter = nhận) → thêm vào
        /// <paramref name="partner"/> (chưa ghi). null = Esc / bấm sai chỗ / quá hẹp, quá rộng (đã báo).
        /// </summary>
        private static PartnerManualOpening? AskManualOpening(Editor ed, PartnerBaseSettings partner)
        {
            Database db = ed.Document.Database;
            List<Segment2> faces = db.Run(tr => PartnerBaseReader.Scan(tr, db, partner).Outline.Walls);
            PromptPointResult first = ed.GetPoint(new PromptPointOptions("\nBấm mép thứ nhất của ô cửa"));
            if (first.Status != PromptStatus.OK)
            {
                return null;
            }

            PromptPointResult second = ed.GetPoint(new PromptPointOptions("\nBấm mép thứ hai") { UseBasePoint = true, BasePoint = first.Value });
            if (second.Status != PromptStatus.OK)
            {
                return null;
            }

            Matrix3d ucs = ed.CurrentUserCoordinateSystem;
            Point3d a = first.Value.TransformBy(ucs), b = second.Value.TransformBy(ucs);
            double width = new Vector2(a.X, a.Y).DistanceTo(new Vector2(b.X, b.Y));
            if (width < PartnerRooms.MinBridge || width > PartnerRooms.MaxBridge)
            {
                ed.WriteMessage($"\nTP-Arch: ô cửa rộng {width:0} mm — cần {PartnerRooms.MinBridge:0}…{PartnerRooms.MaxBridge:0} mm.");
                TPArch.UI.Feedback.Toasts.Warning($"Ô cửa rộng {width:0} mm — quá hẹp / quá rộng", "partner.opening");
                return null;
            }

            bool OnWall(Point3d p) => faces.Any(f => f.DistanceTo(new Vector2(p.X, p.Y)) <= JambReach);
            if (!OnWall(a) || !OnWall(b))
            {
                ed.WriteMessage("\nTP-Arch: mép ô cửa phải bấm trên nét tường của đối tác (bắt điểm cuối nét tường).");
                TPArch.UI.Feedback.Toasts.Warning("Bấm mép trên nét tường đối tác", "partner.opening");
                return null;
            }

            var ask = new PromptKeywordOptions("\nLoại ô cửa") { AllowNone = true, AppendKeywordsToMessage = true };
            ask.Keywords.AddKey(KeywordDoor, "D", "Cửa đi");
            ask.Keywords.AddKey(KeywordWindow, "S", "Cửa sổ");
            ask.Keywords.Default = KeywordDoor;
            PromptResult answer = ed.GetKeywords(ask);
            if (answer.Status != PromptStatus.OK && answer.Status != PromptStatus.None)
            {
                return null;
            }

            string kind = answer.Status == PromptStatus.OK && answer.StringResult == KeywordWindow ? PartnerOpeningType.Window : PartnerOpeningType.Door;
            (double height, double sill) = PartnerOpeningType.Defaults(kind);
            double? h = AskMm(ed, "\nCao ô cửa (mm)", height, zero: false);
            double? s = h is null ? null : AskMm(ed, "\nBậu (mm)", sill, zero: true);
            if (h is null || s is null)
            {
                return null;
            }

            var opening = new PartnerManualOpening
            {
                Ax = a.X, Ay = a.Y, Bx = b.X, By = b.Y, Kind = kind, Height = h.Value, Sill = s.Value,
                Code = PartnerOpeningType.NextCode(partner, kind),
            };
            partner.ManualOpenings.Add(opening);
            return opening;
        }

        /// <summary>Ghi thiết lập nền đối tác + vẽ lại mọi bộ triển khai nền đối tác (cùng giao dịch) → khung tên đi theo. Trả số bộ đã vẽ lại.</summary>
        private static int SavePartnerAndRedraw(Database db, ProjectService service, PartnerBaseSettings partner, out List<string> warnings)
        {
            ProjectModel project = service.GetCurrent();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var found = new List<string>();
            var redrawn = new List<string>();
            if (BlockEditState.IsEditing())
            {
                db.Run(tr => PartnerBaseStore.Write(tr, db, partner)); // nét vẽ lại lúc REFEDIT / BEDIT lọt vào block đang sửa → chỉ ghi, ⟳ sau
                warnings = new List<string> { "đang sửa block — đóng rồi bấm ⟳ để vẽ lại" };
                return 0;
            }

            db.Run(tr =>
            {
                PartnerBaseStore.Write(tr, db, partner);
                var renderer = new ViewRenderer(tr, db, settings, project);
                foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys.Where(d => d.Deploy.PartnerBase))
                {
                    if (renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy))
                    {
                        redrawn.Add(deploy.Id);
                    }
                }

                found.AddRange(renderer.Warnings.Distinct());
                SectionMatchNotice.Show(renderer.SectionMismatches, found);
            });

            DeploySheetSync.Sync(db, redrawn);
            warnings = found;
            return redrawn.Count;
        }

        private static void ReportPartner(Editor ed, string text, int redrawn, List<string> warnings)
        {
            ed.WriteMessage("\nTP-Arch: " + text + (redrawn > 0 ? $" — vẽ lại {redrawn} bộ triển khai." : "."));
            if (warnings.Count > 0)
            {
                TPArch.UI.Feedback.Toasts.Warning(text + " — " + warnings[0], "partner.opening");
            }
            else
            {
                TPArch.UI.Feedback.Toasts.Success(text, "partner.opening");
            }
        }
    }
}
