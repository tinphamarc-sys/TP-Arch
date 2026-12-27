using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho KÝ HIỆU COS và TÊN BẢN VẼ (ADR-0011 I7) — một lớp, đăng ký hai loại:
    /// <list type="bullet">
    /// <item>cos: sửa COS (gắn tầng / lệch cos), dời / xoay / lật (tư thế ký hiệu của bạn theo phép biến đổi), xóa, bản sao → ký hiệu mới;</item>
    /// <item>tên bản vẽ: sửa TEN_BAN_VE / TY_LE, dời / xoay / lật; xóa → xóa khung mặt bằng; bản sao → chưa hỗ trợ.</item>
    /// </list>
    /// Kiểm tra sau: đối tượng còn vân tay.
    /// </summary>
    internal sealed class SymbolPartnerApplier : IPartnerApplier
    {
        public SymbolPartnerApplier(string kind)
        {
            Kind = kind;
        }

        public string Kind { get; }

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added)
            {
                return PartnerApplyResult.NotSupported("Ký hiệu đối tác chèn thêm chưa có dữ liệu BIM — đặt bằng tool (nhận nuôi block: bước I8).");
            }

            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    return new PartnerApplyResult();
                }

                myId = Live(db, change.TheirHandle);
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn ký hiệu này trong file của bạn.");
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            var renderer = new ViewRenderer(tr, db, settings, project);
            var reference = (BlockReference)tr.GetObject(myId, OpenMode.ForWrite, false, true);
            var result = new PartnerApplyResult();
            ObjectId target = myId;
            List<FieldChange> edits = change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
            bool moved = change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror);

            if (Kind == BimKinds.LevelMark)
            {
                if (!(ViewReader.TryReadMark(tr, reference) is LevelMark mark))
                {
                    return PartnerApplyResult.Failed("Ký hiệu cos trong file của bạn không đọc được dữ liệu BIM.");
                }

                switch (change.ChangeType)
                {
                    case ChangeTypes.Deleted:
                        reference.Erase();
                        return result;
                    case ChangeTypes.Copied:
                    {
                        if (change.InOpenFile && !Live(db, change.TheirHandle).IsNull)
                        {
                            target = Live(db, change.TheirHandle);
                            var copyRef = (BlockReference)tr.GetObject(target, OpenMode.ForWrite, false, true);
                            renderer.UpdateMark(copyRef, ViewReader.TryReadMark(tr, copyRef) ?? mark.Clone()); // nhận ra bản sao → mã mới
                            break;
                        }

                        if (change.Base is null || change.Theirs is null)
                        {
                            return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của bản sao.");
                        }

                        LevelMark copy = mark.Clone();
                        copy.Id = string.Empty;
                        (Vector2 at, double rotation, _) = NewPose(reference, change);
                        target = renderer.CreateMark(copy, at.ToPoint3d(), rotation);
                        break;
                    }

                    default:
                    {
                        SymbolSyncResult edited = SymbolObjects.ApplyLevelMark(mark, edits, project);
                        if (!edited.Ok)
                        {
                            return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                        }

                        result.Warnings.AddRange(edited.Notes);

                        // Ký hiệu cos block động (I8c): tham số đối tác kéo (vị trí chữ, lật…) → đặt lên ký hiệu của bạn.
                        bool dynamicChanged = change.Fields.Any(f => f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase));
                        if (dynamicChanged && !change.InOpenFile)
                        {
                            var dynamicWarnings = new List<string>();
                            dynamicChanged = DynamicBlocks.ApplyChanges(reference, change.Fields, dynamicWarnings) > 0;
                            result.Warnings.AddRange(dynamicWarnings);
                        }

                        if (moved && !change.InOpenFile)
                        {
                            if (change.Base is null || change.Theirs is null)
                            {
                                return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của ký hiệu.");
                            }

                            MoveTo(reference, change);
                        }

                        if (!(moved || edited.Changed || dynamicChanged))
                        {
                            return PartnerApplyResult.NotSupported(edited.Notes.Count > 0 ? string.Join(" ", edited.Notes) : "Không có thay đổi nào áp được.");
                        }

                        renderer.UpdateMark(reference, mark);
                        break;
                    }
                }
            }
            else
            {
                if (!(ViewReader.TryReadPlan(tr, reference) is PlanView view))
                {
                    return PartnerApplyResult.Failed("Khung mặt bằng trong file của bạn không đọc được dữ liệu BIM.");
                }

                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    reference.Erase();
                    return result;
                }

                if (change.ChangeType == ChangeTypes.Copied)
                {
                    return PartnerApplyResult.NotSupported("Khung mặt bằng mới tạo bằng tool (Khung nhìn › Mặt bằng tầng).");
                }

                double scaleBefore = view.Scale;
                SymbolSyncResult edited = SymbolObjects.ApplyPlanTitle(view, edits, project);
                if (!edited.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                }

                if (GridSync.AdoptPlanScale(tr, db, project, settings, view, scaleBefore))
                {
                    // Đối tác sửa TY_LE = đổi tỷ lệ tầng (B6c) — tên vẽ lại ngay; hatch / chữ / nét đứt của tầng ngay (B6c2); lưới / dim / tag của tầng ở lần ⟳ sau.
                    TPArch.Cad.AutoCAD.LevelScaleFollowers.Redraw(tr, db, settings, view.LevelId, result.Warnings);
                    result.Warnings.Add("Tỷ lệ tầng đổi theo tên bản vẽ — bấm ⟳ để bóng trục / dim / tag vẽ lại theo tỷ lệ mới.");
                }

                if (moved && !change.InOpenFile)
                {
                    if (change.Base is null || change.Theirs is null)
                    {
                        return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của tên bản vẽ.");
                    }

                    MoveTo(reference, change);
                }

                if (!(moved || edited.Changed))
                {
                    return PartnerApplyResult.NotSupported(result.Warnings.Count > 0 ? string.Join(" ", result.Warnings) : "Không có thay đổi nào áp được.");
                }

                renderer.UpdatePlanView(reference, view);
            }

            result.Warnings.AddRange(renderer.Warnings);
            return Fingerprints.Read(tr, tr.GetObject(target, OpenMode.ForRead)) is null
                ? PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.")
                : result;
        }

        /// <summary>Dời, xoay, lật ký hiệu của bạn như đối tác đã làm với bản của họ (chữ đi theo, vẫn đọc xuôi).</summary>
        private static void MoveTo(BlockReference reference, PartnerChange change)
        {
            (Vector2 at, double rotation, double scaleY) = NewPose(reference, change);
            BlockPose now = reference.ToPose(), then = new BlockPose(at, rotation, reference.ScaleFactors.X, scaleY);
            bool flip = now.Mirrored != then.Mirrored;
            double turn = flip ? then.X.Angle + now.X.Angle : then.X.Angle - now.X.Angle;
            reference.TransformBy(new PlanarMap(now.At, then.At, turn, 1, flip).ToMatrix3d());
        }

        private static (Vector2 At, double Rotation, double ScaleY) NewPose(BlockReference reference, PartnerChange change) =>
            BimPose.Apply(BimPose.Map(change.Base!, change.Theirs!), new Vector2(reference.Position.X, reference.Position.Y), reference.Rotation,
                reference.ScaleFactors.X, reference.ScaleFactors.Y);

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
