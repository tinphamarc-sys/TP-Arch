using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>
    /// Cấu tạo cửa theo mã của bản vẽ (Core <see cref="DoorBuildRules"/>, NOD <see cref="DoorBuildRules.NodKey"/>): panel cửa tool vẽ (module Tường) và panel cửa xref / nền đối tác
    /// (module Dự án) ghi chung một chỗ; bảng thống kê cửa đọc hàng CẤU TẠO từ đây.
    /// </summary>
    public static class DoorBuildStore
    {
        /// <summary>Đọc (chưa có / hỏng / bản mới hơn → bộ rỗng). Dùng được trong giao dịch chỉ đọc.</summary>
        public static DoorBuildSet Read(Transaction tr, Database db)
        {
            try
            {
                if (EnvelopeStore.ReadNamed(tr, db, DoorBuildRules.NodKey) is DataEnvelope envelope && envelope.Type == DoorBuildRules.DataType)
                {
                    return DoorBuildRules.Serializer.Unwrap(envelope);
                }
            }
            catch (System.Exception)
            {
                // Hỏng / bản mới hơn: coi như chưa có (không ghi đè trừ khi người dùng đổi).
            }

            return new DoorBuildSet();
        }

        /// <summary>Đổi mã cửa → cấu tạo của mã cũ chép sang mã mới (mã mới chưa có). true = có đổi.</summary>
        public static bool Rename(Transaction tr, Database db, string? from, string? to)
        {
            if (EnvelopeStore.ReadNamed(tr, db, DoorBuildRules.NodKey) is null)
            {
                return false;
            }

            DoorBuildSet set = Read(tr, db);
            if (!DoorBuildRules.Rename(set, from, to))
            {
                return false;
            }

            EnvelopeStore.WriteNamed(tr, db, DoorBuildRules.NodKey, DoorBuildRules.Serializer.Wrap(set));
            return true;
        }

        /// <summary>Ghi cấu tạo của một mã (trống = bỏ). true = có đổi. Gọi trong giao dịch ghi của lệnh (một bước UNDO).</summary>
        /// <remarks>Bản ghi có mà đọc không được (hỏng / bản tool mới hơn) → KHÔNG ghi (ghi đè = mất cấu tạo của mọi mã khác), ném lỗi để lệnh báo.</remarks>
        public static bool Set(Transaction tr, Database db, string? code, string? text)
        {
            if (EnvelopeStore.ReadNamed(tr, db, DoorBuildRules.NodKey) is DataEnvelope stored
                && (stored.Type != DoorBuildRules.DataType || stored.SchemaVersion > DoorBuildRules.Serializer.CurrentVersion))
            {
                throw new System.InvalidOperationException("Bản ghi cấu tạo cửa của bản vẽ do bản tool mới hơn ghi — cập nhật tool rồi sửa.");
            }

            DoorBuildSet set = Read(tr, db);
            if (!DoorBuildRules.Set(set, code, text))
            {
                return false;
            }

            EnvelopeStore.WriteNamed(tr, db, DoorBuildRules.NodKey, DoorBuildRules.Serializer.Wrap(set));
            return true;
        }
    }
}
