using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đường cắt / khung mặt cắt / khung vùng trích / khung trích đoạn sửa bằng lệnh AutoCAD trong phiên (ADR-0011 I7b): sửa ký hiệu trên đường cắt /
    /// vùng trích → đổi tên, khung đi kèm vẽ lại theo; sửa TEN_BAN_VE / TY_LE dưới khung → tên riêng / tỷ lệ (sai → về như cũ + báo); dời / xoay →
    /// vân tay mới (khung đi kèm bám theo ở lần ⟳ như trước); COPY → bỏ bản sao (mặt cắt / trích đoạn mới tạo bằng tool). Gọi từ
    /// <see cref="SymbolEditSync"/>.
    /// </summary>
    internal static class ViewFrameSync
    {
        /// <summary>Loại khung (<see cref="BimKinds"/>) theo dữ liệu trên block reference; null nếu không phải.</summary>
        public static string? KindOf(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference) || reference.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            return SectionStorage.IsCut(envelope) ? BimKinds.SectionCut
                : SectionStorage.IsSection(envelope) ? BimKinds.Section
                : DetailStorage.IsCallout(envelope) ? BimKinds.Callout
                : DetailStorage.IsDetail(envelope) ? BimKinds.Detail
                : null;
        }

        /// <summary>Khung mặt cắt / trích đoạn bị xoay / lật / co giãn (khung luôn thẳng, tỷ lệ 1 — vẽ lại sẽ dựng thẳng lại).</summary>
        public static bool IsTilted(Transaction tr, BlockReference reference)
        {
            string? kind = KindOf(tr, reference);
            return (kind == BimKinds.Section || kind == BimKinds.Detail) && ViewUpdater.HasPendingTilt(tr, reference);
        }

        public static void Sync(Transaction tr, Database db, ViewRenderer renderer, BlockReference reference, BimFingerprint stored,
            List<FieldChange> edits, List<string> messages)
        {
            string? kind = KindOf(tr, reference);
            if (kind is null)
            {
                return;
            }

            string label = BimKinds.DisplayName(kind).ToLowerInvariant();
            if (stored.Handle != reference.Handle.Value && ToolBlocks.IsCopy(tr, db, reference, o => KindOf(tr, o) == kind))
            {
                EnvelopeStore.StripData(tr, reference); // hai bản cùng mã sẽ chồng nhau ở ⟳ → bản chép thành block thường, không xóa của người dùng (02/12)
                messages.Add($"bản sao {label} để thành block thường — mặt cắt / trích đoạn mới tạo bằng tool (Khung nhìn)");
                return;
            }

            bool tilted = IsTilted(tr, reference);
            if (tilted)
            {
                messages.Add($"giữ {label} bạn xoay / lật / co giãn — khung này không tự cập nhật nữa (xoay thẳng lại để cập nhật tiếp; đổi tỷ lệ: sửa TY_LE)");
                return; // 02/12: không dựng thẳng lại hình người dùng xoay
            }

            DataEnvelope envelope = EnvelopeStore.Read(tr, reference)!;
            SymbolSyncResult result;
            switch (kind)
            {
                case BimKinds.SectionCut when renderer.IsCustomCut(reference):
                {
                    SyncCustomCut(tr, db, renderer, reference, stored, edits, messages, label);
                    return;
                }

                case BimKinds.SectionCut:
                {
                    SectionCut cut = SectionStorage.Cuts.Unwrap(envelope);
                    result = SymbolObjects.ApplyCutName(cut, edits);
                    if (!Stamp(tr, reference, stored, edits, result, label, messages, tilted))
                    {
                        renderer.UpdateCut(reference, result.Ok ? cut : SectionStorage.Cuts.Unwrap(envelope));
                        if (result.Ok && result.Changed)
                        {
                            Follow(tr, renderer, FindSection(tr, db, cut.SectionId), messages);
                        }
                    }

                    break;
                }

                case BimKinds.Section:
                {
                    SectionView view = SectionStorage.Sections.Unwrap(envelope);
                    result = SymbolObjects.ApplySectionTitle(view, edits, renderer.SectionAutoTitle(view));
                    if (!Stamp(tr, reference, stored, edits, result, label, messages, tilted))
                    {
                        renderer.UpdateSection(reference, result.Ok ? view : SectionStorage.Sections.Unwrap(envelope));
                    }

                    break;
                }

                case BimKinds.Callout:
                {
                    CalloutBoundary callout = DetailStorage.Callouts.Unwrap(envelope);
                    result = SymbolObjects.ApplyCalloutName(callout, edits);
                    if (!Stamp(tr, reference, stored, edits, result, label, messages, tilted))
                    {
                        renderer.UpdateCallout(reference, result.Ok ? callout : DetailStorage.Callouts.Unwrap(envelope));
                        if (result.Ok && result.Changed)
                        {
                            Follow(tr, renderer, FindDetail(tr, db, callout.DetailId), messages);
                        }
                    }

                    break;
                }

                default:
                {
                    DetailView view = DetailStorage.Details.Unwrap(envelope);
                    result = SymbolObjects.ApplyDetailTitle(view, edits);
                    if (!Stamp(tr, reference, stored, edits, result, label, messages, tilted))
                    {
                        renderer.UpdateDetail(reference, result.Ok ? view : DetailStorage.Details.Unwrap(envelope));
                    }

                    break;
                }
            }
        }

        /// <summary>
        /// Đường cắt là block động công ty (I8d): sửa thuộc tính ký hiệu → tên mặt cắt; kéo tham số dài / bấm lật → chiều dài / phía nhìn; khung mặt cắt
        /// vẽ lại theo. Thuộc tính / tham số ngoài ánh xạ (số bản vẽ…) giữ như người dùng sửa. Ký hiệu sai → về như cũ + báo.
        /// </summary>
        private static void SyncCustomCut(Transaction tr, Database db, ViewRenderer renderer, BlockReference reference, BimFingerprint stored,
            List<FieldChange> edits, List<string> messages, string label)
        {
            SectionCut cut = SectionStorage.Cuts.Unwrap(EnvelopeStore.Read(tr, reference)!);
            List<FieldChange> cutEdits = SectionCutBlocks.ToCutFields(renderer.CutBlockMap, edits);
            bool reshaped = ToolBlocks.DynamicChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0;
            SymbolSyncResult result = SymbolObjects.ApplyCutName(cut, cutEdits);
            if (!result.Ok)
            {
                messages.AddRange(result.Errors.Select(e => $"{label}: {e} — trả về như cũ"));
                SectionCut previous = SectionStorage.Cuts.Unwrap(EnvelopeStore.Read(tr, reference)!);
                if (reshaped)
                {
                    renderer.ReadCustomCut(reference, previous); // chỉ trả chữ ký hiệu về, giữ phần kéo tay nắm
                }

                renderer.UpdateCut(reference, previous);
                Follow(tr, renderer, FindSection(tr, db, previous.SectionId), messages);
                return;
            }

            double length = cut.Length;
            bool lookLeft = cut.LookLeft;
            if (reshaped)
            {
                renderer.ReadCustomCut(reference, cut);
            }

            bool changed = result.Changed || Math.Abs(cut.Length - length) > Tolerance.Length || cut.LookLeft != lookLeft;
            if (!changed)
            {
                Fingerprints.Stamp(tr, reference, stored.BimId, stored.Kind); // chỉ dời / xoay / sửa chữ ngoài ánh xạ: giữ như người dùng đặt
                return;
            }

            messages.Add($"cập nhật {label}");
            messages.AddRange(result.Notes);
            renderer.UpdateCut(reference, cut);
            Follow(tr, renderer, FindSection(tr, db, cut.SectionId), messages); // khung mặt cắt cắt lại theo chiều dài / phía nhìn mới
        }

        /// <summary>Khung mặt cắt có mã <paramref name="id"/> trong Model (mở để ghi); null nếu không có.</summary>
        public static BlockReference? FindSection(Transaction tr, Database db, string? id) =>
            Find(tr, ViewReader.All(tr, db).Sections.Where(s => s.View.Id == id).Select(s => s.Id));

        /// <summary>Khung trích đoạn có mã <paramref name="id"/> trong Model (mở để ghi); null nếu không có.</summary>
        public static BlockReference? FindDetail(Transaction tr, Database db, string? id) =>
            Find(tr, ViewReader.All(tr, db).Details.Where(d => d.View.Id == id).Select(d => d.Id));

        /// <summary>
        /// Vẽ lại khung mặt cắt / trích đoạn đi kèm (bám đường cắt / vùng trích vừa đổi). Khung có chữ đối tác sửa chưa quét → giữ nguyên + báo
        /// (ADR-0011 nguyên tắc 4).
        /// </summary>
        public static void Follow(Transaction tr, ViewRenderer renderer, BlockReference? frame, List<string> messages)
        {
            if (frame is null)
            {
                return;
            }

            if (ViewUpdater.HasPendingText(tr, frame))
            {
                messages.Add("khung đi kèm có chữ sửa chưa quét — chưa vẽ lại (tab Đối tác › Quét file đang mở rồi áp)");
                return;
            }

            if (IsTilted(tr, frame))
            {
                messages.Add("khung đi kèm bạn đã xoay / lật / co giãn — giữ nguyên, không vẽ lại");
                return;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, frame);
            if (SectionStorage.IsSection(envelope))
            {
                renderer.UpdateSection(frame, SectionStorage.Sections.Unwrap(envelope!));
            }
            else if (DetailStorage.IsDetail(envelope))
            {
                renderer.UpdateDetail(frame, DetailStorage.Details.Unwrap(envelope!));
            }
        }

        /// <summary>Chỉ dời / xoay (không sửa chữ) → vân tay mới, giữ hình (true). Có sửa → báo kết quả, trả false để vẽ lại.</summary>
        private static bool Stamp(Transaction tr, BlockReference reference, BimFingerprint stored, List<FieldChange> edits, SymbolSyncResult result,
            string label, List<string> messages, bool tilted)
        {
            if (edits.Count == 0 && tilted)
            {
                return false; // khung bị xoay / lật / co giãn → vẽ lại thẳng
            }

            if (edits.Count == 0)
            {
                Fingerprints.Stamp(tr, reference, stored.BimId, stored.Kind);
                return true;
            }

            if (!result.Ok)
            {
                messages.AddRange(result.Errors.Select(e => $"{label}: {e} — trả về như cũ"));
            }
            else
            {
                messages.Add($"cập nhật {label}");
                messages.AddRange(result.Notes);
            }

            return false;
        }

        private static BlockReference? Find(Transaction tr, IEnumerable<ObjectId> ids)
        {
            ObjectId id = ids.FirstOrDefault();
            return id.IsNull ? null : (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
        }
    }
}
