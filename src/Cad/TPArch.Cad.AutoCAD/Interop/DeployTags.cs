using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>Đọc thẻ nguồn (XData <see cref="DeployTag.App"/>) của nét bộ triển khai phòng — dùng chung module Dự án (vẽ / theo dõi) và Nội thất (bấm nét trần, nét chỉ trên hình).</summary>
    public static class DeployTags
    {
        public static DeployTag? Read(DBObject obj)
        {
            using (ResultBuffer? data = obj?.GetXDataForApplication(DeployTag.App))
            {
                if (data is null)
                {
                    return null;
                }

                List<string> values = data.AsArray().Skip(1).Select(v => Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? string.Empty).ToList();
                return DeployTag.FromValues(values);
            }
        }
    }
}
