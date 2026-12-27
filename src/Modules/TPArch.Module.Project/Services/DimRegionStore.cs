using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Sổ các bộ dim quét chọn của bản vẽ (V8a, spec <c>docs/specs/project/annotate-free.md</c> mục 1) — một XRecord trong NOD <see cref="DimRegionRules.NodKey"/>.
    /// Dữ liệu có mà không đọc được (bản TP-Arch mới hơn / hỏng) → <see cref="Read"/> trả null: bên gọi KHÔNG ghi đè.
    /// </summary>
    internal static class DimRegionStore
    {
        public const string UnreadableMessage = "Dữ liệu bộ dim của bản vẽ không đọc được (bản TP-Arch mới hơn?) — không ghi đè. Cập nhật TP-Arch rồi thử lại.";

        /// <summary>Sổ bộ dim; chưa có → sổ trống; không đọc được → null.</summary>
        public static DimRegionSet? Read(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, DimRegionRules.NodKey);
            if (envelope is null)
            {
                return new DimRegionSet();
            }

            try
            {
                return DimRegionRules.Serializer.Unwrap(envelope);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Đối tượng đã quét vừa sang handle khác mà vẫn là nó (EXPLODE khối tầng) → bộ dim theo handle mới, không đứng lại với hình cũ trong định nghĩa.</summary>
        public static void Relink(Transaction tr, Database db, HandleMap moved)
        {
            if (Read(tr, db) is DimRegionSet set && set.Regions.Count(r => moved.Apply(r.Members)) > 0)
            {
                Write(tr, db, set);
            }
        }

        public static void Write(Transaction tr, Database db, DimRegionSet set) =>
            EnvelopeStore.WriteNamed(tr, db, DimRegionRules.NodKey, DimRegionRules.Serializer.Wrap(set ?? new DimRegionSet()));
    }
}
