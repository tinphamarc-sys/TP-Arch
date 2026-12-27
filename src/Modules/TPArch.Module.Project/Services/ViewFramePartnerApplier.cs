using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho ĐƯỜNG CẮT, KHUNG MẶT CẮT, KHUNG VÙNG TRÍCH, KHUNG TRÍCH ĐOẠN (ADR-0011 I7b) — một lớp, đăng ký bốn loại. Đối tác làm gì với bản của họ thì
    /// làm y như vậy với bản của bạn (dời, xoay, lật, phóng, gõ chữ, kéo tham số khối động), rồi để <see cref="ViewFrameSync"/> nhận và vẽ lại như khi chính bạn vừa sửa. Bản chép
    /// trong file riêng của đối tác → chưa hỗ trợ (tạo bằng tool).
    /// </summary>
    internal sealed class ViewFramePartnerApplier : IPartnerApplier
    {
        public ViewFramePartnerApplier(string kind)
        {
            Kind = kind;
        }

        public string Kind { get; }

        private bool IsFrame => Kind == BimKinds.Section || Kind == BimKinds.Detail;

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            bool copied = change.ChangeType == ChangeTypes.Copied;
            if (change.ChangeType == ChangeTypes.Added || (copied && !change.InOpenFile))
            {
                return PartnerApplyResult.NotSupported("Mặt cắt / trích đoạn mới tạo bằng tool (Khung nhìn) — bản đối tác chép / chèn chưa có dữ liệu riêng.");
            }

            ObjectId myId = copied ? ObjectId.Null : Live(db, change.MyHandle);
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

            var reference = tr.GetObject(myId, OpenMode.ForRead) as BlockReference;
            if (reference is null || !(ViewFrameItem.Read(tr, reference) is ViewFrameItem item) || item.Kind != Kind)
            {
                return PartnerApplyResult.Failed("Đối tượng trong file của bạn không đọc được dữ liệu BIM.");
            }

            var result = new PartnerApplyResult();
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                tr.ForWriting(reference).Erase();
                if (!IsFrame)
                {
                    result.Warnings.Add("Khung mặt cắt / trích đoạn đi kèm vẫn giữ (xóa riêng nếu không dùng).");
                }

                return result;
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            var renderer = new ViewRenderer(tr, db, settings, project);
            if (!change.InOpenFile) // file đang mở: bản vẽ đã mang sẵn thay đổi, chỉ còn nhận
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của đối tượng.");
                }

                if (!Repeat(tr, renderer, item, change, result.Warnings))
                {
                    return PartnerApplyResult.NotSupported(result.Warnings.Count > 0 ? string.Join(" ", result.Warnings) : "Không có thay đổi nào áp được.");
                }
            }

            ViewFrameSync.Run(tr, db, renderer, new[] { reference.Handle.Value }, all: false, result.Warnings);
            result.Warnings.AddRange(renderer.Warnings);
            return !reference.IsErased && Fingerprints.Read(tr, reference) is null // đã xóa = đường cắt đổi kiểu ký hiệu, bản chèn mới thay
                ? PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.")
                : result;
        }

        /// <summary>Làm lại trên bản của bạn đúng điều đối tác đã làm trên bản của họ. Không có gì làm được → false.</summary>
        private bool Repeat(Transaction tr, ViewRenderer renderer, ViewFrameItem item, PartnerChange change, ICollection<string> warnings)
        {
            BlockPose mine = item.After, pose = Follow(renderer, item, BlockPose.Of(change.Base!), BlockPose.Of(change.Theirs!), warnings);
            bool any = !pose.Near(mine);
            if (any)
            {
                renderer.Place(item.Reference, pose);
            }

            if (change.Fields.Any(f => f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase)))
            {
                any |= DynamicBlocks.ApplyChanges(tr.ForWriting(item.Reference), change.Fields, warnings) > 0; // khối động ký hiệu mặt cắt của công ty (I8d)
            }

            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (FieldChange typed in change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)))
            {
                texts[typed.Field.Substring(ChangeFields.AttributePrefix.Length)] = typed.After;
            }

            if (texts.Count > 0 && !ToolBlocks.HasTexts(tr, item.Reference, texts))
            {
                ToolBlocks.SetTexts(tr, item.Reference, texts);
                any = true;
            }

            return any;
        }

        /// <summary>
        /// Chỗ mới của bản của bạn. Khung hình: chỉ dời và xoay quanh tâm hình. Đối tác lật, phóng cả bản vẽ thì đường cắt của họ cũng lật, cũng to → hình vẽ lại theo đường cắt đã lật, đã
        /// to rồi, khung lật hay to thêm nữa là sai hai lần (<see cref="FrameFollow"/>); mà ở đây chỉ thấy từng thay đổi một.
        /// </summary>
        private BlockPose Follow(ViewRenderer renderer, ViewFrameItem item, BlockPose before, BlockPose after, ICollection<string> warnings)
        {
            BlockPose mine = item.After, pose = mine.Carried(before, after);
            bool flipped = pose.Mirrored != mine.Mirrored;
            if (!IsFrame || !(flipped || Math.Abs((pose.Size / mine.Size) - 1) > 1e-6))
            {
                return pose;
            }

            warnings.Add("Khung hình chỉ dời / xoay theo, không lật / phóng (hình vẽ lại theo đường cắt).");
            Vector2 middle = renderer.FrameMiddle(item);
            var turned = new BlockPose(pose.At, flipped ? mine.Turn : pose.Turn, mine.ScaleX, mine.ScaleY); // lật: ảnh của trục X quay ngược, không phải ý xoay
            return new BlockPose(turned.At + pose.Apply(middle) - turned.Apply(middle), turned.X, turned.Y);
        }

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
