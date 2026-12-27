using System;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Một đường cắt, khung mặt cắt, vùng trích hay trích đoạn trong Model: dữ liệu, vân tay lúc tool ghi lần cuối, vừa bị làm gì. Chỉ dùng trong giao dịch đã đọc nó
    /// (<see cref="ViewFrameSet"/>).
    /// </summary>
    internal sealed class ViewFrameItem
    {
        private ViewFrameItem(BlockReference reference, string kind, BimFingerprint? stamp)
        {
            Reference = reference;
            Kind = kind;
            Stamp = stamp;
            Before = stamp is null ? (BlockPose?)null : BlockPose.Of(stamp);
        }

        public BlockReference Reference { get; private set; }

        /// <summary><see cref="BimKinds"/>.</summary>
        public string Kind { get; }

        /// <summary>Vân tay đọc lúc đầu lượt (bản chép: của bản gốc).</summary>
        public BimFingerprint? Stamp { get; }

        public SectionCut? Cut { get; private set; }

        public SectionView? Section { get; private set; }

        public CalloutBoundary? Callout { get; private set; }

        public DetailView? Detail { get; private set; }

        /// <summary>Khung hình; không phải thì là ký hiệu trên mặt bằng (đường cắt, vùng trích).</summary>
        public bool IsFrame => Section != null || Detail != null;

        public long Handle => Reference.Handle.Value;

        /// <summary>Mã riêng của đối tượng.</summary>
        public string Id => Cut?.SectionId ?? Section?.Id ?? Callout?.DetailId ?? Detail?.Id ?? string.Empty;

        /// <summary>Khung: mã đường cắt / vùng trích nó bám.</summary>
        public string Link => Section?.CutKey ?? Detail?.BoundaryKey ?? Id;

        public string BimId => Cut != null ? SymbolObjects.CutBimId(Cut.SectionId) : Callout != null ? SymbolObjects.CalloutBimId(Callout.DetailId) : Id;

        /// <summary>Tư thế lúc tool ghi lần cuối (bản chép: tư thế của bản gốc); null = bản vẽ cũ chưa có vân tay.</summary>
        public BlockPose? Before { get; }

        public BlockPose After => Reference.ToPose();

        /// <summary>Vừa được chép ra, đã nhận mã riêng.</summary>
        public bool Copied { get; private set; }

        /// <summary>Người dùng vừa dời, xoay, lật, phóng, kéo dài.</summary>
        public bool Moved { get; set; }

        /// <summary>Người dùng vừa sửa chữ / tham số của khối.</summary>
        public bool Edited { get; set; }

        /// <summary>Có chữ sửa ngoài phiên này (file đối tác): để yên, chờ quét ở tab Đối tác (ADR-0011 nguyên tắc 4).</summary>
        public bool Held { get; set; }

        /// <summary>Phải vẽ lại trong lượt này.</summary>
        public bool Redraw { get; set; }

        /// <summary>Vẽ lại từ đầu: bỏ nét, chỗ chữ người dùng đã sửa trong khối.</summary>
        public bool Fresh { get; set; }

        /// <summary>Đọc đối tượng (mở để đọc); không phải bốn loại này, hoặc dữ liệu của bản mới hơn → null.</summary>
        public static ViewFrameItem? Read(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference) || reference.ExtensionDictionary.IsNull || !(EnvelopeStore.Read(tr, reference) is DataEnvelope data)
                || !(KindOf(data) is string kind))
            {
                return null;
            }

            var item = new ViewFrameItem(reference, kind, Fingerprints.Read(tr, reference));
            try
            {
                switch (kind)
                {
                    case BimKinds.SectionCut:
                        item.Cut = SectionStorage.Cuts.Unwrap(data);
                        break;
                    case BimKinds.Section:
                        item.Section = SectionStorage.Sections.Unwrap(data);
                        break;
                    case BimKinds.Callout:
                        item.Callout = DetailStorage.Callouts.Unwrap(data);
                        break;
                    default:
                        item.Detail = DetailStorage.Details.Unwrap(data);
                        break;
                }
            }
            catch (System.Exception)
            {
                return null; // ghi bằng bản tool mới hơn: không đọc được thì để yên
            }

            return item;
        }

        public static string? KindOf(DataEnvelope? data) =>
            SectionStorage.IsCut(data) ? BimKinds.SectionCut
            : SectionStorage.IsSection(data) ? BimKinds.Section
            : DetailStorage.IsCallout(data) ? BimKinds.Callout
            : DetailStorage.IsDetail(data) ? BimKinds.Detail
            : null;

        /// <summary>Bản chép thành đối tượng riêng, mã <paramref name="id"/>.</summary>
        /// <param name="link">Khung: mã đường cắt / vùng trích nó bám.</param>
        public void Become(string id, string? link = null)
        {
            string follow = string.IsNullOrEmpty(link) || string.Equals(link, id, StringComparison.Ordinal) ? string.Empty : link!;
            if (Cut != null)
            {
                Cut.SectionId = id;
            }
            else if (Callout != null)
            {
                Callout.DetailId = id;
            }
            else if (Section != null)
            {
                Section.Id = id;
                Section.CutId = follow;
            }
            else if (Detail != null)
            {
                Detail.Id = id;
                Detail.BoundaryId = follow;
            }

            Copied = true;
        }

        /// <summary>Khung bám đúng ký hiệu này trên bản vẽ (chép, đổi kiểu ký hiệu, cắt rồi dán thì handle đã khác).</summary>
        public void Follow(ViewFrameItem symbol)
        {
            if (Section != null)
            {
                Section.CutHandle = symbol.Handle;
            }
            else if (Detail != null)
            {
                Detail.BoundaryHandle = symbol.Handle;
            }
        }

        /// <summary>Đổi kiểu ký hiệu: bản chèn mới thay bản cũ.</summary>
        public void Replace(BlockReference reference) => Reference = reference;

        public DataEnvelope Wrap() =>
            Cut != null ? SectionStorage.Cuts.Wrap(Cut)
            : Section != null ? SectionStorage.Sections.Wrap(Section)
            : Callout != null ? DetailStorage.Callouts.Wrap(Callout)
            : DetailStorage.Details.Wrap(Detail!);
    }
}
