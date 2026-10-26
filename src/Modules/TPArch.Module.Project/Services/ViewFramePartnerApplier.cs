using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho ĐƯỜNG CẮT, KHUNG MẶT CẮT, KHUNG VÙNG TRÍCH, KHUNG TRÍCH ĐOẠN (ADR-0011 I7b) — một lớp, đăng ký bốn loại:
    /// <list type="bullet">
    /// <item>đường cắt / vùng trích: sửa ký hiệu (đổi tên, khung đi kèm vẽ lại), dời / xoay (lật đường cắt = đổi phía nhìn), xóa;</item>
    /// <item>khung mặt cắt / trích đoạn: sửa TEN_BAN_VE / TY_LE, dời, xóa.</item>
    /// </list>
    /// Bản sao / chèn thêm → chưa hỗ trợ (tạo bằng tool). Kiểm tra sau: đối tượng còn vân tay.
    /// </summary>
    internal sealed class ViewFramePartnerApplier : IPartnerApplier
    {
        public ViewFramePartnerApplier(string kind)
        {
            Kind = kind;
        }

        public string Kind { get; }

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added || change.ChangeType == ChangeTypes.Copied)
            {
                return PartnerApplyResult.NotSupported("Mặt cắt / trích đoạn mới tạo bằng tool (Khung nhìn) — bản đối tác chép / chèn chưa có dữ liệu riêng.");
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
                return PartnerApplyResult.Failed("Không còn đối tượng này trong file của bạn.");
            }

            var reference = (BlockReference)tr.GetObject(myId, OpenMode.ForWrite, false, true);
            if (ViewFrameSync.KindOf(tr, reference) != Kind)
            {
                return PartnerApplyResult.Failed("Đối tượng trong file của bạn không đọc được dữ liệu BIM.");
            }

            var result = new PartnerApplyResult();
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                reference.Erase();
                if (Kind == BimKinds.SectionCut || Kind == BimKinds.Callout)
                {
                    result.Warnings.Add("Khung mặt cắt / trích đoạn đi kèm vẫn giữ (xóa riêng nếu không dùng).");
                }

                return result;
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            var renderer = new ViewRenderer(tr, db, settings, project);
            List<FieldChange> edits = change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
            bool moved = change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror
                || ((Kind == BimKinds.Section || Kind == BimKinds.Detail) && f.Field == ChangeFields.Scale && change.InOpenFile));
            bool frame = Kind == BimKinds.Section || Kind == BimKinds.Detail;
            if (frame && change.Fields.Any(f => f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale))
            {
                result.Warnings.Add("Khung mặt cắt / trích đoạn luôn thẳng, tỷ lệ 1 — bỏ xoay / lật / co giãn (đổi tỷ lệ: sửa TY_LE).");
            }
            else if (change.Fields.Any(f => f.Field == ChangeFields.Scale) && !change.InOpenFile)
            {
                result.Warnings.Add("Bỏ qua co giãn (SCALE) — đổi cỡ vùng trích / chiều dài đường cắt bằng tool.");
            }

            if (moved && !change.InOpenFile && (change.Base is null || change.Theirs is null))
            {
                return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của đối tượng.");
            }

            DataEnvelope envelope = EnvelopeStore.Read(tr, reference)!;
            SymbolSyncResult edited;
            BlockReference? follow = null;
            switch (Kind)
            {
                case BimKinds.SectionCut:
                {
                    SectionCut cut = SectionStorage.Cuts.Unwrap(envelope);
                    bool custom = renderer.IsCustomCut(reference); // I8d: block động ký hiệu mặt cắt của công ty
                    edited = SymbolObjects.ApplyCutName(cut, SectionCutBlocks.ToCutFields(renderer.CutBlockMap, edits)); // tool / block công ty
                    if (!edited.Ok)
                    {
                        return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                    }

                    if (moved && !change.InOpenFile)
                    {
                        Move(reference, change, keepMirror: true);
                    }

                    bool reshaped = false;
                    if (custom && change.Fields.Any(f => f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase)))
                    {
                        if (!change.InOpenFile)
                        {
                            DynamicBlocks.ApplyChanges(reference, change.Fields, result.Warnings); // tham số đối tác kéo → block của bạn
                        }

                        double length = cut.Length;
                        bool lookLeft = cut.LookLeft;
                        renderer.ReadCustomCut(reference, cut);
                        reshaped = Math.Abs(cut.Length - length) > TPArch.Core.Geometry.Tolerance.Length || cut.LookLeft != lookLeft;
                    }

                    moved |= reshaped;
                    if (!(moved || edited.Changed))
                    {
                        break;
                    }

                    myId = renderer.UpdateCut(reference, cut); // đổi kiểu ký hiệu → reference mới
                    follow = ViewFrameSync.FindSection(tr, db, cut.SectionId); // khung mặt cắt bám đường cắt (tên, vị trí, phía nhìn)
                    break;
                }

                case BimKinds.Callout:
                {
                    CalloutBoundary callout = DetailStorage.Callouts.Unwrap(envelope);
                    edited = SymbolObjects.ApplyCalloutName(callout, edits);
                    if (!edited.Ok)
                    {
                        return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                    }

                    if (moved && !change.InOpenFile)
                    {
                        if (BimPose.MirrorChanged(change.Base!, change.Theirs!))
                        {
                            MoveFrame(reference, change); // lật: chỉ dời tâm, giữ góc (góc ảnh trục X lật ngược → nét chép xoay ngược 180°)
                            result.Warnings.Add("Bỏ qua lật khung vùng trích (chữ luôn đọc xuôi) — chỉ dời theo.");
                        }
                        else
                        {
                            Move(reference, change, keepMirror: false);
                        }
                    }

                    if (!(moved || edited.Changed))
                    {
                        break;
                    }

                    renderer.UpdateCallout(reference, callout);
                    follow = ViewFrameSync.FindDetail(tr, db, callout.DetailId);
                    break;
                }

                case BimKinds.Section:
                {
                    SectionView view = SectionStorage.Sections.Unwrap(envelope);
                    edited = SymbolObjects.ApplySectionTitle(view, edits, renderer.SectionAutoTitle(view));
                    if (!edited.Ok)
                    {
                        return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                    }

                    if (moved && !change.InOpenFile)
                    {
                        MoveFrame(reference, change);
                    }

                    if (moved || edited.Changed)
                    {
                        renderer.UpdateSection(reference, view);
                    }

                    break;
                }

                default:
                {
                    DetailView view = DetailStorage.Details.Unwrap(envelope);
                    edited = SymbolObjects.ApplyDetailTitle(view, edits);
                    if (!edited.Ok)
                    {
                        return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                    }

                    if (moved && !change.InOpenFile)
                    {
                        MoveFrame(reference, change);
                    }

                    if (moved || edited.Changed)
                    {
                        renderer.UpdateDetail(reference, view);
                    }

                    break;
                }
            }

            result.Warnings.AddRange(edited.Notes);
            if (!(moved || edited.Changed))
            {
                return PartnerApplyResult.NotSupported(result.Warnings.Count > 0 ? string.Join(" ", result.Warnings) : "Không có thay đổi nào áp được.");
            }

            var messages = new List<string>();
            ViewFrameSync.Follow(tr, renderer, follow, messages);
            result.Warnings.AddRange(messages);
            result.Warnings.AddRange(renderer.Warnings);
            return Fingerprints.Read(tr, tr.GetObject(myId, OpenMode.ForRead)) is null
                ? PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.")
                : result;
        }

        /// <summary>Dời / xoay đường cắt / vùng trích của bạn theo phép biến đổi đối tác làm; lật (tỷ lệ Y âm) chỉ giữ cho đường cắt.</summary>
        private static void Move(BlockReference reference, PartnerChange change, bool keepMirror)
        {
            Scale3d scale = reference.ScaleFactors;
            (Vector2 at, double rotation, double scaleY) = BimPose.Apply(BimPose.Map(change.Base!, change.Theirs!),
                new Vector2(reference.Position.X, reference.Position.Y), reference.Rotation, scale.X, scale.Y);
            reference.Position = at.ToPoint3d();
            reference.Rotation = rotation;
            double y = keepMirror && scaleY < 0 ? -Math.Abs(scale.Y) : Math.Abs(scale.Y);
            reference.ScaleFactors = new Scale3d(Math.Abs(scale.X), y, scale.Z);
        }

        /// <summary>Chỉ dời điểm chèn theo phép biến đổi (khung mặt cắt / trích đoạn luôn thẳng, góc 0; vùng trích bị lật).</summary>
        private static void MoveFrame(BlockReference reference, PartnerChange change)
        {
            Vector2 at = BimPose.Map(change.Base!, change.Theirs!)(new Vector2(reference.Position.X, reference.Position.Y));
            reference.Position = at.ToPoint3d();
        }

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
