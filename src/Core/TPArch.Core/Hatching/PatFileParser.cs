using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace TPArch.Core.Hatching
{
    /// <summary>Đọc nội dung file .pat của AutoCAD. Dòng lỗi bị bỏ qua (không làm hỏng cả file).</summary>
    public static class PatFileParser
    {
        public static List<HatchPattern> Parse(string content)
        {
            var patterns = new List<HatchPattern>();
            if (string.IsNullOrEmpty(content))
            {
                return patterns;
            }

            string? name = null;
            string description = string.Empty;
            var families = new List<HatchLineFamily>();

            void Flush()
            {
                if (name != null)
                {
                    patterns.Add(new HatchPattern(name, description, families.ToArray()));
                }

                families.Clear();
            }

            using (var reader = new StringReader(content))
            {
                string? raw;
                while ((raw = reader.ReadLine()) != null)
                {
                    string line = StripComment(raw).Trim();
                    if (line.Length == 0)
                    {
                        continue;
                    }

                    if (line[0] == '*')
                    {
                        Flush();
                        int comma = line.IndexOf(',');
                        name = (comma < 0 ? line.Substring(1) : line.Substring(1, comma - 1)).Trim();
                        description = comma < 0 ? string.Empty : line.Substring(comma + 1).Trim();
                        if (name.Length == 0)
                        {
                            name = null;
                        }

                        continue;
                    }

                    if (name != null && TryParseFamily(line, out HatchLineFamily family))
                    {
                        families.Add(family);
                    }
                }
            }

            Flush();
            return patterns;
        }

        private static string StripComment(string line)
        {
            int index = line.IndexOf(';');
            return index < 0 ? line : line.Substring(0, index);
        }

        private static bool TryParseFamily(string line, out HatchLineFamily family)
        {
            family = null!;
            string[] parts = line.Split(',');
            if (parts.Length < 5)
            {
                return false;
            }

            var values = new double[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!double.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                {
                    return false;
                }
            }

            var dashes = new double[values.Length - 5];
            Array.Copy(values, 5, dashes, 0, dashes.Length);
            family = new HatchLineFamily(values[0], values[1], values[2], values[3], values[4], dashes);
            return true;
        }
    }
}
