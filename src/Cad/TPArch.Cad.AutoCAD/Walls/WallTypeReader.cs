using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>Bộ kiểu tường lưu trong bản vẽ — đọc chung cho module Tường và nơi khác cần kiểu tường (vẽ tường trên mặt cắt). Ghi vẫn chỉ ở lệnh kiểu tường của module Tường.</summary>
    public static class WallTypeReader
    {
        /// <summary>Chưa có / hỏng → bộ mặc định (<paramref name="stored"/> = false).</summary>
        public static List<WallType> Read(Transaction tr, Database db, ProjectSettings settings, out bool stored)
        {
            stored = false;
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, WallTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, WallTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<WallType> types = WallTypeStorage.Serializer.Unwrap(envelope).Types;
                    if (types.Count > 0)
                    {
                        stored = true;
                        return types;
                    }
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng / bản mới hơn: dùng mặc định, lệnh lưu sẽ ghi đè.
                }
            }

            return WallTypeRules.Defaults(settings);
        }
    }
}
